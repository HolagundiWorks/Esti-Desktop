using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static (string Label, string Value)[][] PropertyFields(ProjectProperty property) =>
    [
        [("Title", property.Title), ("Client name as per Aadhaar", property.ClientNameOnAadhaar),
         ("Plot No.", property.PlotNumber), ("Assessment No.", property.AssessmentNumber),
         ("Area / locality", property.AreaOrLocality), ("Sy. No.", property.SurveyNumber),
         ("PID No.", property.PidNumber), ("Ward", property.Ward), ("Khata", property.Khata)],
        [("Site area (m²)", DimensionText(property.SiteArea)), ("Depth (m)", DimensionText(property.Depth)),
         ("Width (m)", DimensionText(property.Width)), ("Average depth (m)", DimensionText(property.AverageDepth)),
         ("Average width (m)", DimensionText(property.AverageWidth))],
        [("Check Bandi North", property.CheckBandiNorth), ("Check Bandi East", property.CheckBandiEast),
         ("Check Bandi South", property.CheckBandiSouth), ("Check Bandi West", property.CheckBandiWest)]
    ];

    private static readonly string[] PropertySections = ["Property identifiers", "Surveyed site dimensions", "Check Bandi boundaries"];

    private static readonly string[] SurveyAxes = ["North–south", "East–west"];

    private static string DimensionText(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";

    private StackPanel[] ShowProperty(ProjectProperty property, string address)
    {
        return PropertyFields(property).Select((group, index) =>
        {
            var section = WorkspaceSection(PropertySections[index]);
            foreach (var (label, value) in group) section.Children.Add(SummaryRow(label, value));
            if (index == 0) section.Children.Add(SummaryRow("Site address", address));
            if (index == 1) section.Children.Add(SummaryRow("Survey depth axis", SurveyAxes[property.DepthRunsEastWest ? 1 : 0]));
            return section;
        }).ToArray();
    }

    private (StackPanel[] Sections, Func<ProjectProperty> Read, Func<bool> Changed) EditProperty(ProjectProperty property)
    {
        var originals = PropertyFields(property);
        var sections = PropertySections.Select(heading => WorkspaceSection(heading)).ToArray();
        var fields = originals.Select((group, index) =>
            group.Select(field => AddText(sections[index], field.Label, field.Value)).ToArray()).ToArray();
        var identity = fields[0];
        var dimensions = fields[1];
        var depthAxis = AddChoice(sections[1], "Survey depth axis", SurveyAxes[property.DepthRunsEastWest ? 1 : 0], SurveyAxes);
        var boundaries = fields[2];
        return (sections, () => new ProjectProperty
        {
            Title = identity[0].Text, ClientNameOnAadhaar = identity[1].Text,
            PlotNumber = identity[2].Text, AssessmentNumber = identity[3].Text, AreaOrLocality = identity[4].Text,
            SurveyNumber = identity[5].Text, PidNumber = identity[6].Text, Ward = identity[7].Text, Khata = identity[8].Text,
            SiteArea = ReadOptionalDimension(dimensions[0]), Depth = ReadOptionalDimension(dimensions[1]),
            Width = ReadOptionalDimension(dimensions[2]), AverageDepth = ReadOptionalDimension(dimensions[3]),
            AverageWidth = ReadOptionalDimension(dimensions[4]), DepthRunsEastWest = Equals(depthAxis.SelectedItem, SurveyAxes[1]),
            CheckBandiNorth = boundaries[0].Text, CheckBandiEast = boundaries[1].Text,
            CheckBandiSouth = boundaries[2].Text, CheckBandiWest = boundaries[3].Text
        }, () => (Equals(depthAxis.SelectedItem, SurveyAxes[1])) != property.DepthRunsEastWest || !fields.SelectMany(group => group).Select(field => field.Text)
            .SequenceEqual(originals.SelectMany(group => group).Select(field => field.Value)));
    }

    private static decimal? ReadOptionalDimension(TextBox field)
    {
        if (string.IsNullOrWhiteSpace(field.Text)) return null;
        if (decimal.TryParse(field.Text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite |
            NumberStyles.AllowTrailingWhite, CultureInfo.CurrentCulture, out var value) && value > 0) return value;
        throw new ArgumentException($"Enter a positive value for {field.Header}.");
    }

    private static string AuthorityName(PlanningAuthority authority) =>
        authority == PlanningAuthority.HubballiDharwad ? "Hubballi–Dharwad" : authority.ToString();

    private void ShowProjectZoning()
    {
        if (project is not { } current || projectPath is not { } path) return;

        Show("project-zoning", "Project zoning", ProjectBreadcrumbs());
        var stored = current.Details.Profile;
        var authority = SummaryRow("Planning authority", AuthorityName(stored.ZoningAuthority));
        authority.Margin = new Microsoft.UI.Xaml.Thickness(WorkspaceSpacing.Padding, 0,
            WorkspaceSpacing.Padding, WorkspaceSpacing.Related);
        var layout = new Grid { Children = { authority } };
        layout.RowDefinitions.Add(new() { Height = Microsoft.UI.Xaml.GridLength.Auto });
        layout.RowDefinitions.Add(new());

        var view = stored.ZoningAuthority switch
        {
            PlanningAuthority.Hampi => HampiZoningWindow.CreateContent(AppWindow.Id, stored.HampiZoning,
                (read, changed, accept) => Bind(p => p with { HampiZoning = read() }, changed, accept), current.Details),
            PlanningAuthority.BBMP => BengaluruZoningWindow.CreateContent(AppWindow.Id, stored.BbmpZoning,
                (read, changed, accept) => Bind(p => p with { BbmpZoning = read() }, changed, accept), current.Details),
            PlanningAuthority.Belagavi => RegionalZoningWindow.CreateContent(AppWindow.Id, RegionalPlanningArea.Belagavi,
                stored.BelagaviZoning, (read, changed, accept) => Bind(p => p with { BelagaviZoning = read() }, changed, accept), current.Details),
            PlanningAuthority.HubballiDharwad => RegionalZoningWindow.CreateContent(AppWindow.Id, RegionalPlanningArea.HubballiDharwad,
                stored.HubballiDharwadZoning, (read, changed, accept) => Bind(p => p with { HubballiDharwadZoning = read() }, changed, accept), current.Details),
            _ => HospetZoningWindow.CreateContent(AppWindow.Id, projectDetails: current.Details,
                bindEditor: (read, changed, accept) => Bind(p => p with { Zoning = read() }, changed, accept))
        };
        var edit = UseViewMode(view, "Edit project zoning", () => { ShowProjectZoning(); return Task.CompletedTask; });
        if (edit is not null)
        {
            authority.Margin = new Microsoft.UI.Xaml.Thickness(WorkspaceSpacing.Padding, 0, WorkspaceSpacing.Padding, 0);
            var header = new StackPanel { Spacing = WorkspaceSpacing.Related, Margin = new Microsoft.UI.Xaml.Thickness(0, 0, 0, WorkspaceSpacing.Related) };
            layout.Children.Remove(authority);
            header.Children.Add(authority);
            header.Children.Add(new StackPanel { Margin = new Microsoft.UI.Xaml.Thickness(WorkspaceSpacing.Padding, 0, 0, 0), Children = { edit } });
            layout.Children.Add(header);
        }
        Grid.SetRow(view, 1);
        layout.Children.Add(view);
        Workspace.Content = layout;

        void Bind(Func<ProjectProfile, ProjectProfile> apply, Func<bool> changed, Action accept)
        {
            if (readOnly) return;
            hasPendingEdit = changed;
            SaveEditor = () =>
            {
                var profile = apply(project!.Details.Profile);
                project = workbook.Save(path, project with { Details = project.Details with { Profile = profile } });
                accept();
                ShowProjectZoning();
                ReportStatus("Project zoning saved.");
                return Task.CompletedTask;
            };
            SetFormActions(Action("Save project zoning", SaveEditor, true));
        }
    }
}
