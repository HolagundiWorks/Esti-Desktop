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
        Assert.DoesNotContain(report.Cover, field => field.Label == "Project code");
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

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
