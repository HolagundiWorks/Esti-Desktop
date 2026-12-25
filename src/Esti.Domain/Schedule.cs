using System.Globalization;

namespace Esti.Domain;

/// <summary>A piece of work on a project. A task of no days is a milestone.</summary>
public sealed record ProjectTask(string Id, string Name, string Owner, int Days, string NotBefore, int Progress,
    IReadOnlyList<string> After)
{
    public const int MaximumPerProject = 2_000;
    public const int MaximumDays = 3_650;

    public static IReadOnlyList<ProjectTask>? Validate(IReadOnlyList<ProjectTask>? tasks)
    {
        if (tasks is null) return null;
        if (tasks.Count > MaximumPerProject) throw new ArgumentException($"A project may have up to {MaximumPerProject:N0} tasks.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var task in tasks)
        {
            if (task is null || string.IsNullOrWhiteSpace(task.Id) || !ids.Add(task.Id)) throw new ArgumentException("Each task needs its own identity.");
            if (string.IsNullOrWhiteSpace(task.Name)) throw new ArgumentException("Enter a task name.");
            if (task.Days is < 0 or > MaximumDays) throw new ArgumentException($"Enter a duration from 0 to {MaximumDays:N0} days.");
            if (task.Progress is < 0 or > 100) throw new ArgumentException("Enter progress from 0 to 100.");
            if (task.NotBefore.Length > 0) _ = Schedule.Date(task.NotBefore);
        }
        if (tasks.Any(task => task.After.Any(id => id == task.Id || !ids.Contains(id))))
            throw new ArgumentException("A task may follow only other tasks of the project.");
        _ = Schedule.Order(tasks);
        return tasks;
    }
}

/// <summary>Days nobody works, from the first to the last date inclusive.</summary>
public sealed record WorkHoliday(string From, string To, string Name);

/// <summary>The weekdays a project is worked on and its holidays. A project without one works every day.</summary>
public sealed record WorkCalendar(IReadOnlyList<DayOfWeek> WorkDays, IReadOnlyList<WorkHoliday> Holidays)
{
    public const int MaximumHolidays = 1_000;
    public const int MaximumHolidayDays = 366;

    /// <summary>The calendar in date order, or null when every day is worked.</summary>
    public static WorkCalendar? Validate(WorkCalendar? calendar)
    {
        if (calendar is null) return null;
        var days = (calendar.WorkDays ?? []).Distinct().Order().ToArray();
        if (days.Length == 0 || days.Any(day => !Enum.IsDefined(day))) throw new ArgumentException("Choose at least one working day.");
        var holidays = (calendar.Holidays ?? []).Select(Validate).OrderBy(holiday => holiday.From, StringComparer.Ordinal).ToArray();
        if (holidays.Length > MaximumHolidays) throw new ArgumentException($"A project may have up to {MaximumHolidays:N0} holidays.");
        return days.Length == 7 && holidays.Length == 0 ? null : new(days, holidays);
    }

    public static WorkHoliday Validate(WorkHoliday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        var from = Schedule.Date((holiday.From ?? "").Trim());
        var to = string.IsNullOrWhiteSpace(holiday.To) ? from : Schedule.Date(holiday.To.Trim());
        if (to < from) throw new ArgumentException("The last day of a holiday cannot be before its first day.");
        if (to.DayNumber - from.DayNumber >= MaximumHolidayDays) throw new ArgumentException($"A holiday may last up to {MaximumHolidayDays} days.");
        return new(Text(from), Text(to), holiday.Name?.Trim() ?? "");
        static string Text(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}

/// <summary>Numbers the working days from the project start, the first being 0.</summary>
internal sealed class WorkDayCount
{
    private readonly DateOnly start;
    private readonly List<DateOnly>? worked;
    private readonly HashSet<DayOfWeek> weekdays = [];
    private readonly HashSet<DateOnly> holidays = [];
    private DateOnly next;

    public WorkDayCount(DateOnly start, WorkCalendar? calendar)
    {
        this.start = next = start;
        calendar = WorkCalendar.Validate(calendar);
        if (calendar is null) return;
        worked = [];
        weekdays.UnionWith(calendar.WorkDays);
        foreach (var holiday in calendar.Holidays)
            for (var (day, last) = (Schedule.Date(holiday.From), Schedule.Date(holiday.To)); ; day = day.AddDays(1))
            {
                holidays.Add(day);
                if (day == last) break;
            }
    }

    public DateOnly Date(int number)
    {
        if (worked is null) return start.AddDays(number);
        while (worked.Count <= number) FindNext();
        return worked[number];
    }

    /// <summary>The number of the first working day on or after a date.</summary>
    public int OnOrAfter(DateOnly date)
    {
        if (date <= start) return 0;
        if (worked is null) return date.DayNumber - start.DayNumber;
        while (worked.Count == 0 || worked[^1] < date) FindNext();
        var found = worked.BinarySearch(date);
        return found >= 0 ? found : ~found;
    }

    private void FindNext()
    {
        while (true)
        {
            if (next == DateOnly.MaxValue) throw new ArgumentException("The schedule is too long to calculate.");
            var day = next;
            next = next.AddDays(1);
            if (!weekdays.Contains(day.DayOfWeek) || holidays.Contains(day)) continue;
            worked!.Add(day);
            return;
        }
    }
}

/// <summary>A task with its calculated dates. <paramref name="Finish"/> is the last day of work.</summary>
public sealed record ScheduledTask(ProjectTask Task, DateOnly Start, DateOnly Finish, int Float)
{
    public bool Critical => Float == 0;
    public bool Late(DateOnly today) => Task.Progress < 100 && Finish < today;
    public string Status(DateOnly today) => Task.Progress == 100 ? "Done" : Late(today) ? "Late"
        : Task.Progress > 0 ? "In progress" : "Not started";
}

/// <summary>Finish-to-start scheduling in working days, with the float that shows the critical path.</summary>
public static class Schedule
{
    public static DateOnly Date(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date
            : throw new ArgumentException("Enter dates as year-month-day, such as 2027-01-31.");

    /// <summary>The tasks with every predecessor ahead of its successors.</summary>
    public static IReadOnlyList<ProjectTask> Order(IReadOnlyList<ProjectTask> tasks)
    {
        var waiting = tasks.ToDictionary(task => task.Id, task => task.After.Distinct().Count());
        var followers = tasks.SelectMany(task => task.After.Distinct().Select(before => (before, task)))
            .ToLookup(pair => pair.before, pair => pair.task);
        var ready = new Queue<ProjectTask>(tasks.Where(task => waiting[task.Id] == 0));
        var ordered = new List<ProjectTask>(tasks.Count);
        while (ready.TryDequeue(out var task))
        {
            ordered.Add(task);
            foreach (var next in followers[task.Id])
                if (--waiting[next.Id] == 0) ready.Enqueue(next);
        }
        return ordered.Count == tasks.Count ? ordered
            : throw new ArgumentException("These tasks follow each other in a circle. Remove one of the links.");
    }

    /// <summary>Calculates dates from <paramref name="projectStart"/>, in the order the tasks were given.</summary>
    public static IReadOnlyList<ScheduledTask> Calculate(IReadOnlyList<ProjectTask> tasks, DateOnly projectStart,
        WorkCalendar? calendar = null)
    {
        var ordered = Order(tasks);
        var days = new WorkDayCount(projectStart, calendar);
        // Working-day numbers from the start; a task occupies [start, start + days).
        var start = new Dictionary<string, int>();
        var end = new Dictionary<string, int>();
        foreach (var task in ordered)
        {
            var earliest = task.After.Select(id => end[id]).DefaultIfEmpty(0).Max();
            if (task.NotBefore.Length > 0) earliest = Math.Max(earliest, days.OnOrAfter(Date(task.NotBefore)));
            start[task.Id] = earliest;
            end[task.Id] = earliest + task.Days;
        }
        var finish = end.Values.DefaultIfEmpty(0).Max();
        var followers = ordered.SelectMany(task => task.After.Select(before => (before, task.Id))).ToLookup(pair => pair.before, pair => pair.Id);
        var latestStart = new Dictionary<string, int>();
        foreach (var task in ordered.Reverse())
            latestStart[task.Id] = followers[task.Id].Select(id => latestStart[id]).DefaultIfEmpty(finish).Min() - task.Days;
        return tasks.Select(task => new ScheduledTask(task, days.Date(start[task.Id]),
            days.Date(Math.Max(start[task.Id], end[task.Id] - 1)), latestStart[task.Id] - start[task.Id])).ToArray();
    }
}
