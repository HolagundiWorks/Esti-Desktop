using System.Globalization;
using System.Text.Json.Serialization;

namespace Esti.Domain;

/// <summary>A task's dates as they stood when a baseline was saved.</summary>
public sealed record BaselineTask(string TaskId, string Name, string Start, string Finish);

/// <summary>A task beside its baseline. <paramref name="Slip"/> is in calendar days, later being positive, and null for a new task.</summary>
public sealed record BaselineComparison(ScheduledTask Task, string BaselineFinish, int? Slip);

/// <summary>A copy of the calculated programme, kept to measure later changes against. It is never recalculated.</summary>
public sealed record ScheduleBaseline(string Id, string Name, string Saved, IReadOnlyList<BaselineTask> Tasks)
{
    public const int MaximumPerProject = 20;

    [JsonIgnore] public DateOnly Finish => Tasks.Max(task => Schedule.Date(task.Finish));

    public static ScheduleBaseline Create(string name, DateOnly saved, IReadOnlyList<ScheduledTask> tasks) =>
        Checked(new(Guid.NewGuid().ToString("N"), name, Text(saved),
            tasks.Select(row => new BaselineTask(row.Task.Id, row.Task.Name, Text(row.Start), Text(row.Finish))).ToArray()));

    public IReadOnlyList<BaselineComparison> Compare(IReadOnlyList<ScheduledTask> tasks)
    {
        var before = Tasks.ToDictionary(task => task.TaskId, StringComparer.Ordinal);
        return tasks.Select(row => before.TryGetValue(row.Task.Id, out var task)
            ? new BaselineComparison(row, task.Finish, row.Finish.DayNumber - Schedule.Date(task.Finish).DayNumber)
            : new BaselineComparison(row, "", null)).ToArray();
    }

    /// <summary>Tasks in the baseline that are no longer in the programme.</summary>
    public IReadOnlyList<BaselineTask> Removed(IReadOnlyList<ScheduledTask> tasks)
    {
        var now = tasks.Select(row => row.Task.Id).ToHashSet(StringComparer.Ordinal);
        return Tasks.Where(task => !now.Contains(task.TaskId)).ToArray();
    }

    public static IReadOnlyList<ScheduleBaseline>? Validate(IReadOnlyList<ScheduleBaseline>? baselines)
    {
        if (baselines is null) return null;
        if (baselines.Count > MaximumPerProject)
            throw new ArgumentException($"A project may keep up to {MaximumPerProject} baselines. Delete one first.");
        var checkedBaselines = baselines.Select(Checked).ToArray();
        if (checkedBaselines.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != baselines.Count ||
            checkedBaselines.Select(item => item.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != baselines.Count)
            throw new ArgumentException("Give each baseline its own name.");
        return checkedBaselines;
    }

    private static ScheduleBaseline Checked(ScheduleBaseline baseline)
    {
        if (baseline is null || string.IsNullOrWhiteSpace(baseline.Id) || string.IsNullOrWhiteSpace(baseline.Name))
            throw new ArgumentException("Enter a baseline name.");
        if (baseline.Tasks is not { Count: > 0 and <= ProjectTask.MaximumPerProject })
            throw new ArgumentException("Add tasks before saving a baseline.");
        _ = Schedule.Date(baseline.Saved);
        if (baseline.Tasks.Any(task => string.IsNullOrWhiteSpace(task.TaskId) || Schedule.Date(task.Finish) < Schedule.Date(task.Start)) ||
            baseline.Tasks.Select(task => task.TaskId).Distinct(StringComparer.Ordinal).Count() != baseline.Tasks.Count)
            throw new ArgumentException("The baseline holds tasks that cannot be read.");
        return baseline with { Name = baseline.Name.Trim() };
    }

    private static string Text(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
