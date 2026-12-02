using System.IO.Compression;
using System.Text;
using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ReleaseMilestoneTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-release-test-").FullName;

    [Fact]
    public void AssemblyPortsAndCyclesAreValidatedBeforeReplacingTheOutput()
    {
        var graph = AssemblyGraph.Wall("masonry");
        var evaluator = new AssemblyCalculator.AssemblyEvaluation();
        var original = evaluator.Evaluate(graph);
        Assert.Equal(7.4106m, original.Single(node => node.Id == graph.Output).Value);
        AssemblyGraph Change(string id, Func<AssemblyNode,AssemblyNode> change) =>
            graph with { Nodes = graph.Nodes.Select(node => node.Id == id ? change(node) : node).ToArray() };
        Assert.Throws<ArgumentException>(() => evaluator.Evaluate(Change("gross",node => node with { Left = "net" })));
        Assert.Throws<ArgumentException>(() => evaluator.Evaluate(Change("thickness",node => node with { Unit = "m²" })));
        var updated = evaluator.Evaluate(Change("height",node => node with { Value = 4 }));
        Assert.Equal(10.1706m,updated.Single(node => node.Id == graph.Output).Value);
        Assert.Same(original.Single(node => node.Id == "opening"),updated.Single(node => node.Id == "opening"));
    }

    [Fact]
    public void ImportedResourcesTemplatesAndPortableRevisionsReconcile()
    {
        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(directory,"site.esti");
        var project = store.Create(path,new("","Site","",""));
        var estimate = store.CreateEstimate(path,project.Id,new("Estimate",EstimateType.Civil,""));
        var draft = store.ReadDraft(path,project.Id,estimate.Id);
        var resource = new WorkDefinition("masonry",1,"Brick work","m³","Works","Fixture","Synthetic source","Synthetic","");
        var resources = Path.Combine(directory,"works.estires");
        DefinitionExchange.ExportResources(resources,[resource]);
        store.PinResources(path,project.Id,DefinitionExchange.ImportResources(resources));
        var graphPath = Path.Combine(directory,"wall.estiasm");
        DefinitionExchange.ExportAssembly(graphPath,AssemblyGraph.Wall("masonry"));
        var graph = DefinitionExchange.ImportAssembly(graphPath);
        var row = new MeasurementRow("generated","Wall",false,"1","","","","","") { AssemblyOutput = true };
        var item = new DraftItem("work","Building","Wall","Brick work","masonry",resource.Id,1,[row])
        {
            Assembly = graph, Pricing = new(100,"Contract",1,[],[])
        };
        draft = store.SaveDraft(path,project.Id,estimate.Id,draft with { Items = [item] });
        var first = store.Approve(path,project.Id,estimate.Id,draft.Version,"Reviewer");
        store.StartNextRevision(path,project.Id,estimate.Id,draft.Version);
        draft = store.ReadDraft(path,project.Id,estimate.Id);
        var next = item with { Assembly = graph with { Nodes = graph.Nodes.Select(node =>
            node.Id == "height" ? node with { Value = 4 } : node).ToArray() } };
        draft = store.SaveDraft(path,project.Id,estimate.Id,draft with { Items = [next] });
        var second = store.Approve(path,project.Id,estimate.Id,draft.Version,"Reviewer");
        var package = Path.Combine(directory,"portable.estipkg");
        var restored = Path.Combine(directory,"restored.esti");
        PortableProject.Export(store,path,package);
        PortableProject.Restore(store,package,restored);
        var approvals = store.ReadApprovals(restored,project.Id,estimate.Id);
        Assert.Equal(2,approvals.Count);
        Assert.Equal(first.Pricing.Total,approvals[1].Pricing.Total);
        Assert.Equal(second.Pricing.Total,approvals[0].Pricing.Total);
        Assert.Equal(276m,IssueComparison.Compare(approvals[1],approvals[0]).Single().AmountChange);
        var tender = IssueComparison.Tender(approvals[1],[new("work",200),new("extra",1)]);
        Assert.Equal(1482.12m,tender[0].Amount);
        Assert.Equal("Unmatched return",tender[1].Status);
        Assert.Equal("Missing return",Assert.Single(IssueComparison.Tender(approvals[1],[])).Status);
        Assert.Equal("generated",approvals[0].Draft.Items.Single().Rows.Single().Id);

        var conflicting = resource with { Name = "Wrong replacement" };
        Assert.Throws<InvalidDataException>(() => store.PinResources(path,project.Id,[resource with { Id = "new" },conflicting]));
        Assert.Equal(resource,Assert.Single(store.OpenReadOnly(path).Resources));
    }

    [Fact]
    public void CorruptExchangeFilesLeaveNoRestoredProject()
    {
        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(directory,"site.esti");
        var package = Path.Combine(directory,"corrupt.estipkg");
        var destination = Path.Combine(directory,"missing.esti");
        store.Create(path,new("","Site","",""));
        PortableProject.Export(store,path,package);
        using (var archive = ZipFile.Open(package,ZipArchiveMode.Update))
        using (var payload = archive.GetEntry("workbook.esti")!.Open())
            payload.WriteByte(1);
        Assert.Throws<InvalidDataException>(() => PortableProject.Restore(store,package,destination));
        Assert.False(File.Exists(destination));

        var template = Path.Combine(directory,"graph.estiasm");
        DefinitionExchange.ExportAssembly(template,AssemblyGraph.Wall("area"));
        var original = File.ReadAllText(template);
        var offset = original.IndexOf("\"Hash\":\"",StringComparison.Ordinal) + 8;
        File.WriteAllText(template,original[..offset] + (original[offset] == '0' ? '1' : '0') + original[(offset+1)..],Encoding.UTF8);
        Assert.Throws<InvalidDataException>(() => DefinitionExchange.ImportAssembly(template));
    }

    public void Dispose() => Directory.Delete(directory,true);
}
