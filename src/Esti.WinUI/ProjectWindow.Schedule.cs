using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>A project's tasks and programme, and the unfinished work of every project in the company.</summary>
public sealed partial class ProjectWindow
{
    private static string Today => DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static IReadOnlyList<ScheduledTask> Scheduled(IReadOnlyList<ProjectTask> tasks, string start, WorkCalendar? calendar) =>
        Schedule.Calculate(tasks, Schedule.Date(start.Length > 0 ? start : Today), calendar);

    /// <summary>The baseline the schedule is compared with, or empty for the latest.</summary>
    private string scheduleBaseline = "";

    private void ShowSchedule()
    {
        if (project is null || projectPath is null) return;
        var path = projectPath;
        var owner = project;
        var profile = owner.Details.Profile;
        var rows = Scheduled(profile.Tasks ?? [], profile.ScheduleStart, profile.WorkCalendar);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var page = Show("schedule", "Schedule", ProjectBreadcrumbs());
        if (!readOnly) page.Children.Add(Actions(Action("New task", () => { EditTask(null); return Task.CompletedTask; }, true),
            Action("Work calendar", () => { EditWorkCalendar(); return Task.CompletedTask; })));
        if (rows.Count == 0)
        {
            page.Children.Add(EmptyState("construct", "No tasks yet. Add the work to be done, how long each takes and what it follows."));
            return;
        }

        var finish = rows.Max(row => row.Finish);
        var done = rows.Sum(row => Math.Max(row.Task.Days, 1) * row.Task.Progress);
        var whole = rows.Sum(row => Math.Max(row.Task.Days, 1));
        var summary = WorkspaceSection("Programme");
        summary.Children.Add(SummaryRow("Starts", Day(rows.Min(row => row.Start))));
        summary.Children.Add(SummaryRow("Finishes", Day(finish)));
        summary.Children.Add(SummaryRow("Working days", CalendarText(profile.WorkCalendar)));
        summary.Children.Add(SummaryRow("Work done", $"{done / whole}%"));
        summary.Children.Add(SummaryRow("Late tasks", Number(rows.Count(row => row.Late(today)))));
        if (!readOnly)
        {
            var fields = FormFields(summary);
            var start = AddText(fields, "Project start (year-month-day)", profile.ScheduleStart);
            summary.Children.Add(Actions(Action("Set start date", () =>
            {
                _ = Schedule.Date(start.Text.Trim());
                SaveProfile(path, owner, profile with { ScheduleStart = start.Text.Trim() });
                ShowSchedule();
                ReportStatus("Start date saved.");
                return Task.CompletedTask;
            })));
        }
        var baselines = profile.Baselines ?? [];
        var baseline = baselines.FirstOrDefault(item => item.Id == scheduleBaseline) ?? baselines.LastOrDefault();
        if (baseline is not null)
        {
            var slip = finish.DayNumber - baseline.Finish.DayNumber;
            summary.Children.Add(SummaryRow($"Finish in {baseline.Name}", $"{Day(baseline.Finish)}, {SlipText(slip)}"));
        }
        page.Children.Add(summary);
        if (!readOnly || baseline is not null) page.Children.Add(BaselineSection(path, owner, rows, baselines, baseline));

        var compared = (baseline?.Compare(rows) ?? []).ToDictionary(item => item.Task.Task.Id);
        var list = new ListView { ItemsSource = rows.ToArray(), MaxHeight = 420, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Project tasks");
        TableColumn[] baselineColumns = baseline is null ? [] :
        [
            Column<ScheduledTask>("Baseline finish", 1.7, row => compared[row.Task.Id].BaselineFinish),
            Column<ScheduledTask>("Slip (days)", 1, row => compared[row.Task.Id].Slip is int days ? Number(days) : "New", true)
        ];
        AsTable(list, [Column<ScheduledTask>("Task", 2.6, row => row.Task.Name), Column<ScheduledTask>("Responsible", 1.8, row => row.Task.Owner),
            Column<ScheduledTask>("Start", 1.7, row => Day(row.Start)), Column<ScheduledTask>("Finish", 1.7, row => Day(row.Finish)),
            // The baseline takes the place of the duration, which the dates already show.
            .. baseline is null ? [Column<ScheduledTask>("Days", 0.7, row => Number(row.Task.Days), true)] : baselineColumns,
            Column<ScheduledTask>("Float", 0.7, row => Number(row.Float), true),
            Column<ScheduledTask>("Progress", 0.9, row => $"{row.Task.Progress}%", true),
            Column<ScheduledTask>("Status", 2.1, row => row.Critical && row.Task.Progress < 100 ? $"{row.Status(today)}, critical" : row.Status(today))]);
        page.Children.Add(list);
        if (!readOnly) page.Children.Add(Actions(Action("Edit task", () =>
        {
            EditTask((list.SelectedItem as ScheduledTask ?? throw new ArgumentException("Select a task.")).Task);
            return Task.CompletedTask;
        })));
        page.Children.Add(Timeline(rows));
    }

    private static string SlipText(int days) => days == 0 ? "no change" : $"{Math.Abs(days)} day{(Math.Abs(days) == 1 ? "" : "s")} {(days > 0 ? "later" : "earlier")} now";

    /// <summary>Saves the programme as it stands, and chooses which saved one to compare with.</summary>
    private StackPanel BaselineSection(string path, Project owner, IReadOnlyList<ScheduledTask> rows,
        IReadOnlyList<ScheduleBaseline> baselines, ScheduleBaseline? shown)
    {
        var profile = owner.Details.Profile;
        var section = WorkspaceSection("Baseline");
        var fields = FormFields(section);
        if (shown is not null)
        {
            var compare = Pick(fields, "Compare with", baselines.Select(item => new Choice(item.Id, $"{item.Name}, saved {item.Saved}")), shown.Id);
            compare.SelectionChanged += (_, _) =>
            {
                if (compare.SelectedItem is not Choice choice || choice.Id == shown.Id) return;
                scheduleBaseline = choice.Id;
                ShowSchedule();
            };
            var removed = shown.Removed(rows);
            if (removed.Count > 0) section.Children.Add(Label($"No longer in the programme: {string.Join(", ", removed.Take(10).Select(task => task.Name))}{(removed.Count > 10 ? $" and {removed.Count - 10} more" : "")}."));
        }
        if (readOnly) return section;

        var name = AddText(fields, "New baseline name", baselines.Count == 0 ? "Baseline 1" : "");
        var buttons = new List<Button> { Action("Save baseline", () =>
        {
            var added = ScheduleBaseline.Create(name.Text, DateOnly.FromDateTime(DateTime.Today), rows);
            SaveProfile(path, owner, profile with
            {
                Baselines = [.. baselines, added],
                ScheduleStart = profile.ScheduleStart.Length > 0 ? profile.ScheduleStart : Today
            });
            scheduleBaseline = added.Id;
            ShowSchedule();
            ReportStatus($"{added.Name} saved. Later changes are measured against it.");
            return Task.CompletedTask;
        }) };
        if (shown is not null) buttons.Add(Action("Delete baseline", async () =>
        {
            var dialog = new ContentDialog
            {
                Title = $"Delete {shown.Name}?", Content = "The dates it holds cannot be brought back. The tasks do not change.",
                PrimaryButtonText = "Delete", CloseButtonText = "Keep baseline", DefaultButton = ContentDialogButton.Close
            };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
            SaveProfile(path, owner, profile with { Baselines = baselines.Where(item => item.Id != shown.Id).ToArray() });
            scheduleBaseline = "";
            ShowSchedule();
            ReportStatus($"{shown.Name} deleted.");
        }));
        section.Children.Add(Actions([.. buttons]));
        return section;
    }

    /// <summary>A bar for each task, placed and sized in proportion to the whole programme. Critical work is filled; other work is outlined.</summary>
    private static StackPanel Timeline(IReadOnlyList<ScheduledTask> rows)
    {
        var section = WorkspaceSection("Timeline");
        var first = rows.Min(row => row.Start);
        var span = rows.Max(row => row.Finish).DayNumber - first.DayNumber + 1;
        section.Children.Add(Label($"{Day(first)} to {Day(first.AddDays(span - 1))}. Filled bars are on the critical path; outlined bars have float."));
        foreach (var row in rows.Take(100))
        {
            var before = row.Start.DayNumber - first.DayNumber;
            // A milestone still needs a visible mark.
            var length = row.Finish.DayNumber - row.Start.DayNumber + 1;
            var bars = new Grid { Height = 12, VerticalAlignment = VerticalAlignment.Center };
            foreach (var width in new[] { before, length, Math.Max(0, span - before - length) })
                bars.ColumnDefinitions.Add(new() { Width = new GridLength(width, GridUnitType.Star) });
            // Full-strength accent for both, told apart by shape, so each keeps its contrast against the page.
            var accent = (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources["AccentFillColorDefaultBrush"];
            var bar = new Border { BorderBrush = accent, BorderThickness = new Thickness(2), Background = row.Critical ? accent : null };
            Grid.SetColumn(bar, 1);
            bars.Children.Add(bar);
            var line = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter };
            line.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
            var name = Label(row.Task.Name);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.TextWrapping = TextWrapping.NoWrap;
            Grid.SetColumn(bars, 1);
            line.Children.Add(name);
            line.Children.Add(bars);
            AutomationProperties.SetName(line, $"{row.Task.Name}: {Day(row.Start)} to {Day(row.Finish)}{(row.Critical ? ", critical" : "")}");
            section.Children.Add(line);
        }
        return section;
    }

    private void SaveProfile(string path, Project owner, ProjectProfile profile)
    {
        project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
        hasPendingEdit = null;
    }

    private void EditTask(ProjectTask? existing)
    {
        if (project is null || projectPath is null || readOnly) return;
        var path = projectPath;
        var owner = project;
        var profile = owner.Details.Profile;
        var tasks = profile.Tasks ?? [];
        var page = Show("task-edit", existing is null ? "New task" : "Edit task", [.. ProjectBreadcrumbs(), new("Schedule", ShowSchedule)]);

        var main = WorkspaceSection("Task");
        var fields = FormFields(main);
        var name = AddText(fields, "Task", existing?.Name ?? "");
        var responsible = AddText(fields, "Responsible", existing?.Owner ?? "");
        var days = AddText(fields, "Duration in working days (0 for a milestone)", (existing?.Days ?? 1).ToString(CultureInfo.InvariantCulture));
        var notBefore = AddText(fields, "Not before (year-month-day, optional)", existing?.NotBefore ?? "");
        var progress = AddText(fields, "Progress (%)", (existing?.Progress ?? 0).ToString(CultureInfo.InvariantCulture));
        page.Children.Add(main);

        var follows = WorkspaceSection("Follows");
        var choices = tasks.Where(task => task.Id != existing?.Id).Select(task => (task.Id,
            Box: new CheckBox { Content = task.Name, IsChecked = existing?.After.Contains(task.Id) == true })).ToArray();
        if (choices.Length == 0) follows.Children.Add(Label("There are no other tasks to follow yet."));
        else
        {
            var boxes = new StackPanel();
            foreach (var choice in choices) boxes.Children.Add(choice.Box);
            follows.Children.Add(new ScrollViewer { Content = boxes, MaxHeight = 240 });
        }
        page.Children.Add(follows);

        var dirty = false;
        foreach (var box in new[] { name, responsible, days, notBefore, progress })
            box.TextChanged += (_, _) => dirty |= box.FocusState != FocusState.Unfocused;
        foreach (var choice in choices) choice.Box.Click += (_, _) => dirty = true;

        void Store(IReadOnlyList<ProjectTask> updated, string message)
        {
            SaveProfile(path, owner, profile with
            {
                Tasks = updated,
                // The first task fixes the start, so dates do not move from one day to the next.
                ScheduleStart = profile.ScheduleStart.Length > 0 ? profile.ScheduleStart : Today
            });
            ShowSchedule();
            ReportStatus(message);
        }

        Task Save()
        {
            if (!int.TryParse(days.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var duration) ||
                !int.TryParse(progress.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var percent))
                throw new ArgumentException("Enter the duration and progress as whole numbers.");
            var value = new ProjectTask(existing?.Id ?? Guid.NewGuid().ToString("N"), name.Text.Trim(), responsible.Text.Trim(), duration,
                notBefore.Text.Trim(), percent, choices.Where(choice => choice.Box.IsChecked == true).Select(choice => choice.Id).ToArray());
            var updated = existing is null ? tasks.Append(value).ToArray() : tasks.Select(task => task.Id == value.Id ? value : task).ToArray();
            Store(updated, "Task saved.");
            return Task.CompletedTask;
        }

        async Task Delete()
        {
            var dialog = new ContentDialog
            {
                Title = "Delete this task?", Content = $"{existing!.Name} will be removed, along with links to it.",
                PrimaryButtonText = "Delete", CloseButtonText = "Keep task", DefaultButton = ContentDialogButton.Close
            };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
            Store(tasks.Where(task => task.Id != existing.Id)
                .Select(task => task with { After = task.After.Where(id => id != existing.Id).ToArray() }).ToArray(), "Task deleted.");
        }

        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        var buttons = new List<Button> { Action("Cancel", async () => { if (await CanLeave()) ShowSchedule(); }), Action("Save", Save, true) };
        if (existing is not null) buttons.Insert(0, Action("Delete task", Delete));
        SetFormActions([.. buttons]);
    }

    // Monday first, as the working week is read.
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private static string CalendarText(WorkCalendar? calendar)
    {
        if (calendar is null) return "Every day";
        var days = calendar.WorkDays.Count == 7 ? "Every day" : string.Join(", ", Week.Where(calendar.WorkDays.Contains).Select(day => day.ToString()[..3]));
        return calendar.Holidays.Count == 0 ? days : $"{days}, except {calendar.Holidays.Count} holiday{(calendar.Holidays.Count == 1 ? "" : "s")}";
    }

    private void EditWorkCalendar()
    {
        if (project is null || projectPath is null || readOnly) return;
        var path = projectPath;
        var owner = project;
        var profile = owner.Details.Profile;
        var holidays = (profile.WorkCalendar?.Holidays ?? []).ToList();
        var dirty = false;
        var page = Show("work-calendar", "Work calendar", [.. ProjectBreadcrumbs(), new("Schedule", ShowSchedule)]);

        var week = WorkspaceSection("Working days");
        var boxes = Week.Select(day => (Day: day, Box: new CheckBox
        {
            Content = day.ToString(), IsChecked = profile.WorkCalendar?.WorkDays.Contains(day) ?? true
        })).ToArray();
        var row = new ActionRow();
        week.Children.Add(row);
        foreach (var item in boxes)
        {
            item.Box.Click += (_, _) => dirty = true;
            row.Children.Add(item.Box);
        }
        page.Children.Add(week);

        var section = WorkspaceSection("Holidays");
        var fields = FormFields(section);
        var from = AddText(fields, "First day (year-month-day)", "");
        var to = AddText(fields, "Last day (optional)", "");
        var name = AddText(fields, "Holiday name (optional)", "");
        var none = Label("No holidays yet.");
        var list = new ListView { MaxHeight = 320 };
        AutomationProperties.SetName(list, "Holidays");
        AsTable(list, Column<WorkHoliday>("First day", 1.2, item => item.From), Column<WorkHoliday>("Last day", 1.2, item => item.To),
            Column<WorkHoliday>("Holiday", 3, item => item.Name));
        Button remove = null!;
        remove = Action("Remove holiday", () =>
        {
            holidays.Remove(list.SelectedItem as WorkHoliday ?? throw new ArgumentException("Select a holiday."));
            dirty = true;
            Refresh();
            return Task.CompletedTask;
        });
        section.Children.Add(Actions(Action("Add holiday", () =>
        {
            AddHoliday();
            from.Focus(FocusState.Programmatic);
            ReportStatus("Holiday added. Save the calendar to keep it.");
            return Task.CompletedTask;
        })));
        section.Children.Add(none);
        section.Children.Add(list);
        section.Children.Add(Actions(remove));
        page.Children.Add(section);
        Refresh();

        void AddHoliday()
        {
            holidays.Add(WorkCalendar.Validate(new WorkHoliday(from.Text, to.Text, name.Text)));
            from.Text = to.Text = name.Text = "";
            dirty = true;
            Refresh();
        }

        void Refresh()
        {
            var rows = holidays.OrderBy(item => item.From, StringComparer.Ordinal).ToArray();
            list.ItemsSource = rows;
            if (rows.Length > 0) list.SelectedIndex = 0;
            none.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            list.Visibility = remove.Visibility = rows.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        bool Typed() => from.Text.Trim().Length + to.Text.Trim().Length + name.Text.Trim().Length > 0;

        Task Save()
        {
            // A holiday still in the fields is meant to be kept, so it is added rather than lost.
            if (Typed()) AddHoliday();
            var calendar = new WorkCalendar(boxes.Where(item => item.Box.IsChecked == true).Select(item => item.Day).ToArray(), holidays);
            SaveProfile(path, owner, profile with { WorkCalendar = calendar });
            ShowSchedule();
            ReportStatus("Work calendar saved.");
            return Task.CompletedTask;
        }

        hasPendingEdit = () => dirty || Typed();
        SaveEditor = Save;
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowSchedule(); }), Action("Save", Save, true));
    }

    private sealed record CompanyTask(string Path, string Code, string Project, ScheduledTask Task);

    private void ShowCompanySchedule()
    {
        var page = CompanyPage("company-schedule", "Schedule");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var rows = CompanyProjects(page)
            .SelectMany(item => Scheduled(item.Tasks, item.ScheduleStart, item.WorkCalendar).Where(task => task.Task.Progress < 100)
                .Select(task => new CompanyTask(item.Path, item.Code, item.Name, task)))
            .OrderBy(row => row.Task.Finish).ToArray();
        if (rows.Length == 0)
        {
            page.Children.Add(EmptyState("construct", "No unfinished tasks. Plan the work under Schedule in a project."));
            return;
        }
        var summary = WorkspaceSection("Unfinished work");
        summary.Children.Add(SummaryRow("Tasks", Number(rows.Length)));
        summary.Children.Add(SummaryRow("Late", Number(rows.Count(row => row.Task.Late(today)))));
        summary.Children.Add(SummaryRow("Due in the next seven days",
            Number(rows.Count(row => !row.Task.Late(today) && row.Task.Finish <= today.AddDays(7)))));
        page.Children.Add(summary);
        var list = new ListView { ItemsSource = rows, MaxHeight = 460, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Company schedule");
        AsTable(list, Column<CompanyTask>("Project code", 1.5, row => row.Code), Column<CompanyTask>("Project", 2.2, row => row.Project),
            Column<CompanyTask>("Task", 2.6, row => row.Task.Task.Name), Column<CompanyTask>("Responsible", 1.6, row => row.Task.Task.Owner),
            Column<CompanyTask>("Finish", 1.2, row => Day(row.Task.Finish)),
            Column<CompanyTask>("Progress", 0.9, row => $"{row.Task.Task.Progress}%", true),
            Column<CompanyTask>("Status", 1.1, row => row.Task.Status(today)));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open in project", () => list.SelectedItem is CompanyTask row
            ? OpenFromCompany(row.Path, ShowSchedule) : Task.CompletedTask)));
    }
}
