using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class IssueAndTakeoffTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-issue-").FullName;

    [Fact]
    public void ComponentRatesConvertUnitsAndApplyOrderedMarkups()
    {
        var material = Resource("aggregate", "Materials", "t", "1000");
        var wage = Resource("wage", "Labour", "", "500");
        var item = Item("masonry") with
        {
            Pricing = new(null, "", 2, [new(material.Id,1,500,"kg"), new(wage.Id,1,1,"day")],
                [new("Overhead",10),new("Discount",-5)])
        };
        var draft = new DraftEstimate(0,[item]);
        var price = EstimatePricing.Calculate(draft,[material,wage]);
        Assert.Equal(522.5m, price.Lines.Single().Rate);
        Assert.Equal(1045m, price.Total);
        Assert.Equal(.5m, price.Lines.Single().Resources[0].Quantity);
        Assert.Equal("day", price.Lines.Single().Resources[1].Unit);
        Assert.False(EstimatePricing.Calculate(draft,[material,wage with { Currency="USD" }]).CanApprove);
        var duplicate = item with { Pricing = item.Pricing with { Markups = [new("Tax",5),new("tax",5)] } };
        Assert.Contains("distinct", EstimatePricing.Calculate(draft with { Items=[duplicate] },[material,wage]).Lines.Single().Status);
        var wrongKind = material with { Catalogue="Works" };
        Assert.Contains("machinery", EstimatePricing.Calculate(draft,[wrongKind,wage]).Lines.Single().Status);
    }

    [Fact]
    public void NestedRatesPropagateResourceUseAndDetectCyclesAndDuplicateMarkups()
    {
        var component = Resource("stone","Materials","kg","5");
        var leaf = Item("length") with { Id="leaf", Pricing=new(null,"",1,[new("stone",1,2,"kg")],[new("Tax",10)]) };
        RateComponent Nested(string id) => new("",0,1,"m") { NestedItemId=id };
        var parent = Item("length") with { Id="parent", Pricing=new(null,"",1,[Nested("leaf")],[]) };
        var result = EstimatePricing.Calculate(new(0,[parent,leaf]),[component]);
        Assert.Equal(22,result.Lines[0].Amount);
        Assert.Equal(4,result.Lines[0].Resources.Single().Quantity);
        var duplicate = parent with { Pricing=parent.Pricing with { Markups=[new("tax",10)] } };
        Assert.Contains("distinct",EstimatePricing.Calculate(new(0,[duplicate,leaf]),[component]).Lines[0].Status);
        var cycle = leaf with { Pricing=leaf.Pricing with { Components=[Nested("parent")] } };
        Assert.Contains("Circular",EstimatePricing.Calculate(new(0,[parent,cycle]),[component]).Lines[0].Status);
    }

    [Fact]
    public void MissingAndZeroRatesAndRoundingStayDistinct()
    {
        var item = Item("length");
        var draft = new DraftEstimate(0,[item]);
        Assert.Equal("Rate missing.", EstimatePricing.Calculate(draft,[]).Lines.Single().Status);
        var pinned = Resource("work","Works","m","0");
        var linked = item with { ResourceId=pinned.Id,ResourceVersion=1 };
        Assert.Contains("Zero rate",EstimatePricing.Calculate(draft with { Items=[linked] },[pinned]).Lines.Single().Status);
        var zero = linked with { Pricing=new(0,"Donated",1,[],[]) };
        Assert.Equal(0,EstimatePricing.Calculate(draft with { Items=[zero] },[pinned]).Total);
        var midpoint = item with { Pricing=new(1.0025m,"Contract",1,[],[]) };
        Assert.Equal(2.00m,EstimatePricing.Calculate(draft with { Items=[midpoint] },[]).Total);
        Assert.Equal(2.01m,EstimatePricing.Calculate(draft with { Items=[midpoint], PricingPolicy=new("INR",2,true) },[]).Total);
    }

    [Fact]
    public void ApprovedDrawingIssueIsImmutableAndSurvivesCopyAndNewDrawing()
    {
        var db = new SqliteProjectWorkbook();
        var file = Path.Combine(directory,"test.esti");
        var copy = Path.Combine(directory,"portable.esti");
        var project = db.Create(file,new("","Project","",""));
        var estimate = db.CreateEstimate(file,project.Id,new("Civil",EstimateType.Civil,""));
        var source = Path.Combine(directory,"drawing.dxf");
        File.WriteAllText(source, Dxf);
        var drawing = db.AddDrawing(file,project.Id,"A01","Original",source);
        var geometry = Assert.Single(DxfTakeoff.Read(db.ReadDrawing(file,drawing.Id)).Paths);
        Assert.Equal("Walls",geometry.Layer);
        Assert.Equal(10, geometry.Points[0].X, 8);
        Assert.Equal(4, geometry.Points[1].Y, 8);
        var evidence = new DrawingEvidence(drawing.Id,drawing.Hash,1,"Length","m",1,geometry.Points,geometry.Id);
        var item = Item("length") with { Rows = [Item("length").Rows[0] with { Evidence=evidence }] };
        var draft = db.ReadDraft(file,project.Id,estimate.Id);
        var unpriced = db.SaveDraft(file,project.Id,estimate.Id,draft with { Items=[item] });
        Assert.Throws<InvalidOperationException>(()=>db.Approve(file,project.Id,estimate.Id,unpriced.Version,"QS"));
        var priced = db.SaveDraft(file,project.Id,estimate.Id,unpriced with { Items=[item with { Pricing=new(100,"Contract",1,[],[]) }] });
        var approved = db.Approve(file,project.Id,estimate.Id,priced.Version,"QS");
        Assert.Equal(400,approved.Pricing.Total);
        Assert.Throws<InvalidOperationException>(()=>db.SaveDraft(file,project.Id,estimate.Id,priced));
        db.StartNextRevision(file,project.Id,estimate.Id,priced.Version);
        var revision = db.ReadDraft(file,project.Id,estimate.Id);
        Assert.Equal(2,revision.RevisionNumber);
        var replacement=db.AddDrawing(file,project.Id,"A01","Revised",source);
        Assert.Equal(2,replacement.Revision);
        Assert.Throws<InvalidOperationException>(()=>db.Approve(file,project.Id,estimate.Id,revision.Version,"QS"));
        File.Delete(source);
        db.Duplicate(file,copy,project);
        var copied = db.Open(copy);
        var oldIssue = Assert.Single(db.ReadApprovals(copy,copied.Id,estimate.Id));
        Assert.Equal(approved.Pricing.Total,oldIssue.Pricing.Total);
        Assert.Equal(drawing.Hash,oldIssue.Draft.Items.Single().Rows.Single().Evidence!.Hash);
        Assert.NotEmpty(db.ReadDrawing(copy,drawing.Id));
    }

    [Fact]
    public void ADrawingWhoseStoredBytesNoLongerMatchItsHashBlocksApproval()
    {
        var db = new SqliteProjectWorkbook();
        var file = Path.Combine(directory, "tamper.esti");
        var project = db.Create(file, new("", "Project", "", ""));
        var estimate = db.CreateEstimate(file, project.Id, new("Civil", EstimateType.Civil, ""));
        var source = Path.Combine(directory, "tamper.dxf");
        File.WriteAllText(source, Dxf);
        var drawing = db.AddDrawing(file, project.Id, "A02", "Original", source);
        var geometry = Assert.Single(DxfTakeoff.Read(db.ReadDrawing(file, drawing.Id)).Paths);
        var evidence = new DrawingEvidence(drawing.Id, drawing.Hash, 1, "Length", "m", 1, geometry.Points, geometry.Id);
        var item = Item("length") with { Rows = [Item("length").Rows[0] with { Evidence = evidence }], Pricing = new(100, "Contract", 1, [], []) };
        var saved = db.SaveDraft(file, project.Id, estimate.Id, db.ReadDraft(file, project.Id, estimate.Id) with { Items = [item] });

        var settings = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = file, Pooling = false };
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(settings.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE drawing SET bytes = x'00112233'";
            command.ExecuteNonQuery();
        }

        var error = Assert.Throws<InvalidDataException>(() => db.Approve(file, project.Id, estimate.Id, saved.Version, "QS"));
        Assert.Contains("damaged", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CalibrationAndAreaUseOneStableScale()
    {
        var points = new[] {new DrawingPoint(0,0),new(100,0),new(100,50),new(0,50)};
        var scale = DrawingEvidence.Calibrate(points[0],points[1],10);
        Assert.Equal(.1m,scale);
        Assert.Equal(50m,new DrawingEvidence("fixture","hash",1,"Area","m²",scale,points).Quantity());
        Assert.Throws<ArgumentException>(()=>new DrawingEvidence("fixture","hash",1,"Area","m²",scale,
            [points[0],points[2],points[1],points[3]]).Quantity());
    }

    [Fact]
    public void ExportsReconcileAndUnpricedFormatsOmitPricing()
    {
        var item = Item("length") with { Description="=1+2", Pricing=new(98765.43m,"Contract",1,[],[]) };
        var price = EstimatePricing.Calculate(new(0,[item]),[]);
        foreach(var extension in new[]{".csv",".json",".xlsx",".pdf"})
        {
            var priced = Path.Combine(directory,"priced"+extension);
            var plain = Path.Combine(directory,"plain"+extension);
            EstimateExport.Write(priced,"Estimate","APPROVED",price,true);
            EstimateExport.Write(plain,"Estimate","APPROVED",price,false);
            Assert.True(new FileInfo(priced).Length>30);
            Assert.True(new FileInfo(plain).Length>30);
            var previous=File.ReadAllBytes(priced);
            Assert.Throws<InvalidOperationException>(()=>EstimateExport.Write(priced,"Estimate","DRAFT",price with {Total=null},true));
            Assert.Equal(previous,File.ReadAllBytes(priced));
            if(extension==".xlsx")
            {
                using var p=new XLWorkbook(priced);
                using var u=new XLWorkbook(plain);
                // Abstract: line at row 5, total at row 6 in the Amount column.
                Assert.Equal(197530.86,p.Worksheet("Abstract").Cell(6,4).GetDouble());
                Assert.Equal(197530.86,p.Worksheet("Bill of quantities").Cell(7,7).GetDouble());
                Assert.Single(u.Worksheets);
                // Bill of quantities: package/chapter heading at row 5, the item at row 6, description in column 3.
                Assert.Equal("Shell / Walls",u.Worksheet(1).Cell(5,1).GetString());
                Assert.Equal("=1+2",u.Worksheet(1).Cell(6,3).GetString());
                Assert.False(u.Worksheet(1).Cell(6,3).HasFormula);
                Assert.Equal(5,u.Worksheet(1).LastColumnUsed()!.ColumnNumber());
            }
            if(extension==".json")
            {
                using var json=JsonDocument.Parse(File.ReadAllBytes(priced));
                using var unpriced=JsonDocument.Parse(File.ReadAllBytes(plain));
                Assert.Equal("197530.86",json.RootElement.GetProperty("total").GetString());
                Assert.False(unpriced.RootElement.TryGetProperty("total",out _));
                Assert.False(unpriced.RootElement.TryGetProperty("currency",out _));
            }
            if(extension==".csv")
            {
                Assert.Contains("197530.86",File.ReadAllText(priced));
                Assert.DoesNotContain("98765.43",File.ReadAllText(plain));
                Assert.Contains("'=1+2",File.ReadAllText(plain));
            }
            if(extension==".pdf")
                Assert.StartsWith("%PDF-",Encoding.ASCII.GetString(File.ReadAllBytes(plain)));
        }
    }

    private static WorkDefinition Resource(string id,string catalogue,string unit,string rate) =>
        new(id,1,id,unit,catalogue,"Fixture","Synthetic","Synthetic","") { Currency="INR",Rate=rate };

    [Fact]
    public void ExcelEstimateSheetsHaveNamesAndCompleteHeaderRows()
    {
        var rate = Resource("screen", "Fixture", "sqft", "100");
        var item = Item("area") with { ResourceId = rate.Id, ResourceVersion = rate.Version,
            Rows = [new("r", "Screen", false, "1", "6", "", "", "", "")] };
        var path = Path.Combine(directory, "headers.xlsx");
        EstimateExport.Write(path, "Estimate", "APPROVED", EstimatePricing.Calculate(new(0, [item]), [rate]), true);
        using var workbook = new XLWorkbook(path);
        Assert.NotEmpty(workbook.Worksheets);
        foreach (var sheet in workbook.Worksheets)
        {
            Assert.False(string.IsNullOrWhiteSpace(sheet.Name));
            var header = sheet.RowsUsed().Skip(1).FirstOrDefault(row => row.CellsUsed().Count() >= 3)
                ?? throw new Xunit.Sdk.XunitException($"Sheet {sheet.Name} has no header row.");
            var width = sheet.LastColumnUsed()!.ColumnNumber();
            for (var column = 1; column <= width; column++)
            {
                var cell = header.Cell(column);
                Assert.False(cell.IsEmpty() || cell.DataType != XLDataType.Text, $"{sheet.Name} header column {column} is empty or not text.");
            }
        }
    }

    [Fact]
    public void ExcelEstimateShowsConvertedBillingQuantityBesideTheRate()
    {
        var rate = Resource("screen", "Fixture", "sqft", "100");
        var item = Item("area") with { ResourceId = rate.Id, ResourceVersion = rate.Version,
            Rows = [new("r", "Screen", false, "1", "6", "", "", "", "")] };
        var price = EstimatePricing.Calculate(new(0, [item]), [rate]);
        var path = Path.Combine(directory, "converted.xlsx");
        EstimateExport.Write(path, "Estimate", "APPROVED", price, true);
        using var workbook = new XLWorkbook(path);
        var table = workbook.Worksheet("Bill of quantities");
        Assert.Equal("Billing unit", table.Cell(4, 6).GetString());
        Assert.Equal("Billing quantity", table.Cell(4, 7).GetString());
        Assert.Equal("m²", table.Cell(6, 4).GetString());
        Assert.Equal(6, table.Cell(6, 5).GetDouble());
        Assert.Equal("sqft", table.Cell(6, 6).GetString());
        Assert.Equal(64.58, table.Cell(6, 7).GetDouble(), 2);
        Assert.Equal("0.00", table.Cell(6, 7).Style.NumberFormat.Format);
        Assert.Equal(6458.35, table.Cell(7, 9).GetDouble());
    }

    private static DraftItem Item(string template)=>
        new("item","Shell","Walls","Fixture",template,null,null,[new("row","",false,"1","2","1","1","","")]);

    [Fact]
    public void DxfAcceptsBomWithoutChangingItsMeasurementPaths()
    {
        var payload = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(Dxf)).ToArray();
        var baseline = DxfTakeoff.Read(System.Text.Encoding.UTF8.GetBytes(Dxf));
        var withBom = DxfTakeoff.Read(payload);
        Assert.Equal(baseline.UnitHint, withBom.UnitHint);
        Assert.Equal(baseline.Paths.Select(path => path.Id), withBom.Paths.Select(path => path.Id));
        Assert.Equal(baseline.Paths.SelectMany(path => path.Points), withBom.Paths.SelectMany(path => path.Points));
    }

    [Fact]
    public void DxfSkipsSlopedLineWithoutUnderstatingItsThreeDimensionalLength()
    {
        const string source = """
            0
            SECTION
            2
            ENTITIES
            0
            LINE
            5
            A1
            10
            0
            20
            0
            30
            0
            11
            3
            21
            4
            31
            12
            0
            LINE
            5
            A2
            10
            0
            20
            0
            30
            4
            11
            3
            21
            4
            31
            4
            0
            ENDSEC
            0
            EOF
            """;
        var drawing = DxfTakeoff.Read(System.Text.Encoding.ASCII.GetBytes(source));
        Assert.Equal(1, drawing.Skipped);
        var horizontal = Assert.Single(drawing.Paths);
        Assert.Equal("A2", horizontal.Id);
        Assert.Equal(5m, new DrawingEvidence("", "", 0, "Length", "m", 1m, horizontal.Points).Quantity());
    }

    private const string Dxf = """
        0
        SECTION
        2
        HEADER
        9
        $INSUNITS
        70
        6
        0
        ENDSEC
        0
        SECTION
        2
        BLOCKS
        0
        BLOCK
        2
        Test
        10
        0
        20
        0
        0
        LINE
        8
        0
        10
        0
        20
        0
        11
        2
        21
        0
        0
        ENDBLK
        0
        ENDSEC
        0
        SECTION
        2
        ENTITIES
        0
        INSERT
        5
        A
        2
        Test
        8
        Walls
        10
        10
        20
        0
        41
        2
        50
        90
        0
        ENDSEC
        0
        EOF
        """;

    public void Dispose() => Directory.Delete(directory,true);
}
