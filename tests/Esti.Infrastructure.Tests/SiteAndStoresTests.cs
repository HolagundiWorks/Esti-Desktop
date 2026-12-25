using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ScheduleTests
{
    private static ProjectTask Task(string id, int days, params string[] after) => new(id, id, "", days, "", 0, after);
    private static readonly DateOnly Start = new(2027, 1, 1);

    [Fact]
    public void AnOrderPrintsItsItemsAndTotal()
    {
        var order = new PurchaseOrder("o", 7, "2026-01-02", "Synthetic Supplier", "", "Ordered", 1,
            [new("c", 10m, 400.5m), new("s", 2m, 100m)]);
        var items = new Dictionary<string, StockItem> { ["c"] = new("c", "CEM", "Cement", "bag", 0), ["s"] = new("s", "SND", "Sand", "m³", 0) };

        var report = Reports.ProjectReports.Order(order, items, "Synthetic Builders");

        Assert.Equal("Purchase order PO-0007", report.Title);
        Assert.Equal(3, report.Tables[0].Rows.Count);
        Assert.Equal(4205m, report.Tables[0].Rows[^1].Cells[^1].Number);
        Assert.DoesNotContain(report.Cover, field => field.Label is "Project code" or "Supplier address" or "Supplier contact");
        var known = Reports.ProjectReports.Order(order, items, "Synthetic Builders", new("x", "Synthetic Supplier", "", "000", "", "Synthetic town", ""));
        Assert.Contains(known.Cover, field => field == ("Supplier address", "Synthetic town"));
        Assert.Contains(known.Cover, field => field == ("Supplier contact", "000"));
    }

    [Fact]
    public void DatesFollowPredecessorsAndTheLongestChainIsCritical()
    {
        var scheduled = Schedule.Calculate([Task("excavate", 5), Task("survey", 2), Task("foundation", 10, "excavate", "survey"),
            Task("handover", 0, "foundation")], Start);
        Assert.Equal([new DateOnly(2027, 1, 1), Start, new DateOnly(2027, 1, 6), new DateOnly(2027, 1, 16)], scheduled.Select(item => item.Start));
        Assert.Equal(new DateOnly(2027, 1, 15), scheduled[2].Finish);
        Assert.Equal([0, 3, 0, 0], scheduled.Select(item => item.Float));
    }

    [Fact]
    public void ANotBeforeDateDelaysATaskAndLateWorkIsFlagged()
    {
        var task = Schedule.Calculate([Task("a", 3) with { NotBefore = "2027-01-10", Progress = 50 }], Start).Single();
        Assert.Equal((new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 12)), (task.Start, task.Finish));
        Assert.Equal("In progress", task.Status(new DateOnly(2027, 1, 12)));
        Assert.Equal("Late", task.Status(new DateOnly(2027, 1, 13)));
    }

    private static readonly DayOfWeek[] SixDays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
        DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];

    [Fact]
    public void DaysOffAndHolidaysAreSkipped()
    {
        // 1 January 2027 is a Friday. Sundays are off, and 4 and 5 January are holidays.
        var calendar = new WorkCalendar(SixDays, [new("2027-01-04", "2027-01-05", "Festival")]);
        var scheduled = Schedule.Calculate([Task("excavate", 3), Task("survey", 1), Task("foundation", 2, "excavate", "survey"),
            Task("handover", 0, "foundation"), Task("paint", 1) with { NotBefore = "2027-01-03" }], Start, calendar);
        Assert.Equal((Start, new DateOnly(2027, 1, 6)), (scheduled[0].Start, scheduled[0].Finish));
        Assert.Equal((new DateOnly(2027, 1, 7), new DateOnly(2027, 1, 8)), (scheduled[2].Start, scheduled[2].Finish));
        Assert.Equal(new DateOnly(2027, 1, 9), scheduled[3].Start);
        Assert.Equal(new DateOnly(2027, 1, 6), scheduled[4].Start);
        Assert.Equal([0, 2, 0, 0, 2], scheduled.Select(item => item.Float));

        var sunday = Schedule.Calculate([Task("a", 1)], new DateOnly(2027, 1, 3), calendar with { Holidays = [] }).Single();
        Assert.Equal(new DateOnly(2027, 1, 4), sunday.Start);
    }

    [Fact]
    public void ACalendarOfEveryDayChangesNothingAndBadOnesAreRejected()
    {
        var everyDay = new WorkCalendar(Enum.GetValues<DayOfWeek>(), []);
        Assert.Null(WorkCalendar.Validate(everyDay));
        ProjectTask[] tasks = [Task("a", 5), Task("b", 2, "a") with { NotBefore = "2027-02-01" }];
        Assert.Equal(Schedule.Calculate(tasks, Start), Schedule.Calculate(tasks, Start, everyDay));
        // The same dates also come from counting day by day.
        var counted = everyDay with { Holidays = [new("2030-01-01", "", "")] };
        Assert.Equal(Schedule.Calculate(tasks, Start), Schedule.Calculate(tasks, Start, counted));

        Assert.Throws<ArgumentException>(() => WorkCalendar.Validate(new WorkCalendar([], [])));
        Assert.Throws<ArgumentException>(() => WorkCalendar.Validate(new WorkHoliday("2027-01-05", "2027-01-04", "")));
        Assert.Throws<ArgumentException>(() => WorkCalendar.Validate(new WorkHoliday("2027-01-05", "2028-01-06", "")));
        Assert.Throws<ArgumentException>(() => WorkCalendar.Validate(new WorkHoliday("05-01-2027", "", "")));
        Assert.Throws<ArgumentException>(() => Schedule.Calculate([Task("a", 3650)], new DateOnly(9999, 1, 1), new WorkCalendar(SixDays, [])));
    }

    [Fact]
    public void ACalendarIsKeptInTheProjectAndReachesTheCompanyPages()
    {
        var folder = Directory.CreateTempSubdirectory("esti-calendar").FullName;
        try
        {
            var path = Path.Combine(folder, "calendar.esti");
            var store = new SqliteProjectWorkbook();
            var calendar = new WorkCalendar(SixDays, [new("2027-01-04", "", " Festival ")]);
            store.Create(path, new ProjectDetails("P-1", "Synthetic works", "", "")
            { Profile = new() { Tasks = [Task("a", 3)], ScheduleStart = "2027-01-01", WorkCalendar = calendar } });

            var saved = store.Open(path).Details.Profile.WorkCalendar!;
            Assert.Equal(SixDays, saved.WorkDays);
            Assert.Equal(new WorkHoliday("2027-01-04", "2027-01-04", "Festival"), Assert.Single(saved.Holidays));
            Assert.Equal(SixDays, ProjectOverview.Read(store, path, true).WorkCalendar!.WorkDays);

            // Worked on 1, 2 and 5 January, so the task is late on the 6th and not on the 5th.
            var view = store.OpenReadOnly(path);
            Assert.DoesNotContain(ProjectOverview.NeedsAttention(store, path, view, new DateOnly(2027, 1, 5), true), item => item.Section == "schedule");
            Assert.Contains(ProjectOverview.NeedsAttention(store, path, view, new DateOnly(2027, 1, 6), true), item => item.Section == "schedule");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ABaselineShowsWhatSlippedWasAddedOrRemoved()
    {
        var before = Schedule.Calculate([Task("excavate", 3), Task("foundation", 2, "excavate"), Task("fence", 1)], Start);
        var baseline = ScheduleBaseline.Create(" Contract ", Start, before);
        Assert.Equal(("Contract", new DateOnly(2027, 1, 5)), (baseline.Name, baseline.Finish));

        var now = Schedule.Calculate([Task("excavate", 5), Task("foundation", 1, "excavate"), Task("paint", 1)], Start);
        Assert.Equal([2, 1, null], baseline.Compare(now).Select(row => row.Slip));
        Assert.Equal("2027-01-05", baseline.Compare(now)[1].BaselineFinish);
        Assert.Equal("fence", Assert.Single(baseline.Removed(now)).Name);

        Assert.Throws<ArgumentException>(() => ScheduleBaseline.Create("Empty", Start, []));
        Assert.Throws<ArgumentException>(() => ScheduleBaseline.Create(" ", Start, before));
        Assert.Throws<ArgumentException>(() => ScheduleBaseline.Validate([baseline, baseline with { Id = "other", Name = "CONTRACT" }]));

        // Kept with the project, through the same checks as the rest of the profile.
        var profile = new ProjectProfile { Baselines = [baseline] }.Trimmed();
        Assert.Equal(baseline.Tasks, Assert.Single(profile.Baselines!).Tasks);
    }

    [Fact]
    public void CirclesUnknownLinksAndBadValuesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ProjectTask.Validate([Task("a", 1, "b"), Task("b", 1, "a")]));
        Assert.Throws<ArgumentException>(() => ProjectTask.Validate([Task("a", 1, "missing")]));
        Assert.Throws<ArgumentException>(() => ProjectTask.Validate([Task("a", -1)]));
        Assert.Throws<ArgumentException>(() => ProjectTask.Validate([Task("a", 1) with { Progress = 101 }]));
        Assert.Throws<ArgumentException>(() => ProjectTask.Validate([Task("a", 1) with { NotBefore = "31-01-2027" }]));
    }
}

public sealed class StoresTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-stores").FullName;
    private StoresDatabase Stores => new(Path.Combine(directory, "stores.sqlite"));

    [Fact]
    public void AnOrderIsReceivedIntoStockWhichIsIssuedTransferredAndCounted()
    {
        Assert.Empty(Stores.Warehouses());
        Assert.False(File.Exists(Path.Combine(directory, "stores.sqlite")));
        var main = Stores.AddWarehouse("Main yard", "Synthetic town");
        var site = Stores.AddWarehouse("Site store", "");
        var cement = Stores.AddItem("CEM", "Cement", "bag", 50);
        var order = Stores.SaveDraft(new("", 0, "2027-01-02", "Synthetic supplier", "PRJ-1", "", 0, [new(cement.Id, 100, 350.125m)]));
        Assert.Equal(("PO-0001", "Draft", 35012.50m), (order.Reference, order.Status, order.Total));
        Assert.Throws<ArgumentException>(() => Stores.Receive(order.Id, order.Version, cement.Id, 1, main.Id, "2027-01-03", ""));

        Stores.PlaceOrder(order.Id, order.Version);
        Assert.Throws<InvalidOperationException>(() => Stores.PlaceOrder(order.Id, order.Version));
        Stores.Receive(order.Id, Stores.Orders()[0].Version, cement.Id, 60, main.Id, "2027-01-03", "");
        Assert.Equal("Part received", Stores.Orders()[0].Status);
        Assert.Throws<ArgumentException>(() => Stores.Receive(order.Id, Stores.Orders()[0].Version, cement.Id, 41, main.Id, "2027-01-04", ""));
        Stores.Receive(order.Id, Stores.Orders()[0].Version, cement.Id, 40, main.Id, "2027-01-04", "");
        Assert.Equal("Received", Stores.Orders()[0].Status);
        Assert.Throws<ArgumentException>(() => Stores.CancelOrder(order.Id, Stores.Orders()[0].Version));

        Assert.Throws<ArgumentException>(() => Stores.Issue(main.Id, cement.Id, 101, "2027-01-05", "PRJ-1", ""));
        Stores.Issue(main.Id, cement.Id, 30, "2027-01-05", "PRJ-1", "");
        Stores.Transfer(main.Id, site.Id, cement.Id, 20.5m, "2027-01-06", "");
        Stores.Adjust(site.Id, cement.Id, 20, "2027-01-07", "Torn bag");
        var stock = Stores.Stock();
        Assert.Equal((49.5m, 20m), (stock[(main.Id, cement.Id)], stock[(site.Id, cement.Id)]));
        Assert.Equal(6, Stores.Movements().Count);
    }

    [Fact]
    public void DuplicatesAndAChangedDraftAreRejected()
    {
        Stores.AddWarehouse("Yard", "");
        Assert.Throws<ArgumentException>(() => Stores.AddWarehouse("yard", ""));
        var item = Stores.AddItem("A", "Sand", "m³", 0);
        Assert.Throws<ArgumentException>(() => Stores.AddItem("a", "Other", "kg", 0));
        var order = Stores.SaveDraft(new("", 0, "2027-01-02", "Supplier", "", "", 0, [new(item.Id, 1, 10)]));
        Stores.SaveDraft(order with { Supplier = "Another" });
        Assert.Throws<InvalidOperationException>(() => Stores.SaveDraft(order));
        Assert.Throws<ArgumentException>(() => Stores.SaveDraft(order with { Lines = [] }));
    }

    [Fact]
    public void StockIsValuedAtTheWeightedAverageOfItsRates()
    {
        var yard = Stores.AddWarehouse("Yard", "");
        var site = Stores.AddWarehouse("Site", "");
        var sand = Stores.AddItem("SND", "Sand", "m³", 0);
        Stores.Adjust(yard.Id, sand.Id, 10, "2027-01-01", "Opening count");
        Assert.Null(Stores.AverageRates()[sand.Id]);

        void Buy(decimal quantity, decimal rate)
        {
            var order = Stores.SaveDraft(new("", 0, "2027-01-02", "Supplier", "PRJ-1", "", 0, [new(sand.Id, quantity, rate)]));
            Stores.PlaceOrder(order.Id, order.Version);
            Stores.Receive(order.Id, order.Version + 1, sand.Id, quantity, yard.Id, "2027-01-03", "");
        }
        // The opening count had no rate, so it takes the first one known.
        Buy(10, 100);
        Assert.Equal(100m, Stores.AverageRates()[sand.Id]);
        Buy(20, 130);
        Assert.Equal(115m, Stores.AverageRates()[sand.Id]);
        Stores.Transfer(yard.Id, site.Id, sand.Id, 5, "2027-01-04", "");
        Stores.Issue(yard.Id, sand.Id, 15, "2027-01-05", "PRJ-1", "");
        Assert.Equal(115m, Stores.AverageRates()[sand.Id]);
        Stores.Adjust(site.Id, sand.Id, 30, "2027-01-06", "Brought in", 95);
        Assert.Equal(105m, Stores.AverageRates()[sand.Id]);
        Assert.Throws<ArgumentException>(() => Stores.Adjust(site.Id, sand.Id, 1, "2027-01-07", "Short", 95));
        Assert.Throws<ArgumentException>(() => Stores.Adjust(site.Id, sand.Id, 40, "2027-01-07", "Found", -1));
    }

    [Fact]
    public void SuppliersAreKeptOnceAndAStaleEditIsRefused()
    {
        var first = Stores.AddSupplier(new("", " Synthetic Traders ", "", "", "", "", " 29abc "));
        Assert.Equal(("Synthetic Traders", "29ABC"), (first.Name, first.Gstin));
        Assert.Throws<ArgumentException>(() => Stores.AddSupplier(first with { Name = "SYNTHETIC TRADERS" }));
        var changed = Stores.UpdateSupplier(first, first with { Name = "Synthetic Traders Ltd", Phone = "000" });
        Assert.Throws<InvalidOperationException>(() => Stores.UpdateSupplier(first, first with { Phone = "111" }));

        var item = Stores.AddItem("A", "Sand", "m³", 0);
        // A known supplier is matched whatever its case, and an unknown one is added.
        var order = Stores.SaveDraft(new("", 0, "2027-01-02", "synthetic traders ltd", "", "", 0, [new(item.Id, 1, 10)]));
        Assert.Equal((changed.Id, changed.Name), (order.SupplierId, Stores.Orders()[0].Supplier));
        Stores.SaveDraft(new("", 0, "2027-01-02", "New Depot", "", "", 0, [new(item.Id, 1, 10)]));
        Assert.Equal(["New Depot", "Synthetic Traders Ltd"], Stores.Suppliers().Select(supplier => supplier.Name));

        Stores.LinkMaterial("cement", item.Id);
        Assert.Equal(item.Id, Stores.MaterialItems()["cement"]);
        Stores.LinkMaterial("cement", "");
        Assert.Empty(Stores.MaterialItems());
    }

    [Fact]
    public void StoresOfTheFirstVersionAreBackedUpAndUpgraded()
    {
        using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(directory, "stores.sqlite")};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                CREATE TABLE warehouse (id TEXT PRIMARY KEY, name TEXT NOT NULL UNIQUE COLLATE NOCASE, location TEXT NOT NULL) STRICT;
                CREATE TABLE item (id TEXT PRIMARY KEY, code TEXT NOT NULL UNIQUE COLLATE NOCASE, name TEXT NOT NULL, unit TEXT NOT NULL,
                    reorder TEXT NOT NULL) STRICT;
                CREATE TABLE purchase_order (id TEXT PRIMARY KEY, number INTEGER NOT NULL UNIQUE, date TEXT NOT NULL, supplier TEXT NOT NULL,
                    project TEXT NOT NULL, status TEXT NOT NULL CHECK(status IN ('Draft','Ordered','Part received','Received','Cancelled')),
                    version INTEGER NOT NULL) STRICT;
                CREATE TABLE order_line (order_id TEXT NOT NULL REFERENCES purchase_order(id), item_id TEXT NOT NULL REFERENCES item(id),
                    quantity TEXT NOT NULL, rate TEXT NOT NULL, received TEXT NOT NULL, PRIMARY KEY(order_id, item_id)) STRICT;
                CREATE TABLE movement (id INTEGER PRIMARY KEY, date TEXT NOT NULL, warehouse_id TEXT NOT NULL REFERENCES warehouse(id),
                    item_id TEXT NOT NULL REFERENCES item(id), quantity TEXT NOT NULL,
                    kind TEXT NOT NULL CHECK(kind IN ('Receipt','Issue','Transfer','Adjustment')), reference TEXT NOT NULL,
                    project TEXT NOT NULL, note TEXT NOT NULL) STRICT;
                PRAGMA user_version = 1;
                INSERT INTO warehouse VALUES ('w','Yard','');
                INSERT INTO item VALUES ('i','CEM','Cement','bag','0');
                INSERT INTO purchase_order VALUES ('a',1,'2027-01-01','Synthetic Traders','P-1','Part received',3);
                INSERT INTO purchase_order VALUES ('b',2,'2027-01-02','SYNTHETIC TRADERS','P-1','Draft',1);
                INSERT INTO order_line VALUES ('a','i','10','350.50','4'), ('b','i','5','360','0');
                INSERT INTO movement VALUES (1,'2027-01-03','w','i','4','Receipt','PO-0001','P-1','');
                INSERT INTO movement VALUES (2,'2027-01-04','w','i','-1','Issue','','P-1','');
                """;
            command.ExecuteNonQuery();
        }

        var supplier = Assert.Single(Stores.Suppliers());
        Assert.All(Stores.Orders(), order => Assert.Equal(supplier.Id, order.SupplierId));
        Assert.Equal(["SYNTHETIC TRADERS", "Synthetic Traders"], Stores.Orders().Select(order => order.Supplier));
        Assert.Equal((3m, 350.50m), (Stores.Stock()[("w", "i")], Stores.AverageRates()["i"]));
        var backup = Assert.Single(Directory.GetFiles(directory, "stores.sqlite.v1.*.bak"));
        using var kept = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={backup};Mode=ReadOnly;Pooling=False");
        kept.Open();
        using var version = kept.CreateCommand();
        version.CommandText = "SELECT user_version || '/' || (SELECT count(*) FROM movement) FROM pragma_user_version";
        Assert.Equal("1/2", version.ExecuteScalar());
    }

    [Fact]
    public void MaterialsAreAddedUpFromTheRateAnalyses()
    {
        static WorkDefinition Resource(string id, long version, string catalogue, string unit, string rate) =>
            new(id, version, id, unit, catalogue, "2027", "", "", "") { Code = id.ToUpperInvariant(), Currency = "INR", Rate = rate };
        static ComponentUse Use(string id, long version, decimal quantity, string unit) => new(id, version, id, quantity, unit);
        static PricedLine Line(string id, decimal? amount, params ComponentUse[] use) =>
            new(id, "", "", "", id, "m³", 1, "m³", amount, amount, amount is null ? "Rate missing." : "Ready", use);
        WorkDefinition[] resources = [Resource("cement", 1, "Materials", "bag", "350"), Resource("cement", 2, "Materials", "bag", "360"),
            Resource("mason", 1, "Labour", "day", "900")];
        var list = MaterialRequirements.For(new(new(), [Line("wall", 10, Use("cement", 1, 4.5m, "bag"), Use("mason", 1, 2, "day")),
            Line("slab", 20, Use("cement", 2, 8, "bag")), Line("door", 30), Line("covered", 0), Line("roof", null)], null), resources);

        Assert.Equal(new MaterialRequirement("cement", "CEMENT", "cement", "bag", 12.5m), Assert.Single(list.Materials));
        Assert.Equal("door", Assert.Single(list.WithoutAnalysis).ItemId);
        Assert.Equal("roof", Assert.Single(list.NotReady).ItemId);
        Assert.Equal(3m, MaterialRequirements.ToOrder(20, 5, 10, 2));
        // Issuing more than was needed does not create a negative need that hides stock or orders.
        Assert.Equal(0m, MaterialRequirements.ToOrder(20, 25, 0, 0));
    }

    [Fact]
    public void AMaterialPlanTakesOffIssuesOrdersAndStock()
    {
        var yard = Stores.AddWarehouse("Yard", "");
        var cement = Stores.AddItem("cem", "Cement", "t", 0);
        var steel = Stores.AddItem("ST", "Steel", "kg", 0);
        void Order(string project, decimal quantity, bool place)
        {
            var order = Stores.SaveDraft(new("", 0, "2027-01-02", "Supplier", project, "", 0, [new(cement.Id, quantity, 10)]));
            if (place) Stores.PlaceOrder(order.Id, order.Version);
        }
        Order("P-1", 2, true);
        Order("P-1", 1, false);
        Order("P-2", 50, true);
        Order("P-2", 50, false);
        Stores.Adjust(yard.Id, cement.Id, 5, "2027-01-03", "Count");
        Stores.Issue(yard.Id, cement.Id, 1.5m, "2027-01-04", "P-1", "");
        Stores.Issue(yard.Id, cement.Id, 0.5m, "2027-01-04", "P-2", "");
        Stores.LinkMaterial("bars", steel.Id);

        // Cement is matched by its code and converted from kilograms; bars through their link.
        MaterialRequirement[] materials = [new("c", "CEM", "Cement", "kg", 12_000), new("bars", "", "Bars", "kg", 40),
            new("paint", "PNT", "Paint", "L", 3)];
        var plan = MaterialPlan.For(materials, Stores, "P-1");
        Assert.Equal(["", "", "Not linked"], plan.Materials.Select(row => row.Problem));
        Assert.Equal(new MaterialNeed(cement, 12, 1.5m, 3, 3), plan.Needs[0]);
        Assert.Equal([4.5m, 40m], plan.Needs.Select(need => need.ToOrder));

        var unnamed = MaterialPlan.For(materials, Stores, "").Needs[0];
        Assert.Equal((0m, 0m, 9m), (unnamed.Issued, unnamed.OnOrder, unnamed.ToOrder));
        Stores.LinkMaterial("paint", steel.Id);
        Assert.Equal("ST is kept in kg", MaterialPlan.For(materials, Stores, "P-1").Materials[2].Problem);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
