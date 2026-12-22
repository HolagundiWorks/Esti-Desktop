using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record LinkChoice(string Id, string Label);

    private const double NodeWidth = 260, NodeHeight = 84, NodeGapX = 64, NodeGapY = 16;

    /// <summary>
    /// A mind map of one wall and the items that take their quantities from it: wall, then plaster on each face, then paint.
    /// Selecting a box offers to link another item to it, or to change or remove its own link.
    /// </summary>
    private void ShowLinkedQuantities(Estimate estimate, string? selectedId = null)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var editable = !readOnly && !draft.Approved;
        var page = Show("links", $"{estimate.Details.Name} · Linked quantities",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate))], "Linked quantities", estimateTabContext: estimate);

        var items = draft.Items.ToDictionary(item => item.Id);
        var sources = draft.Items.Where(LinkedQuantities.CanSupply).ToArray();
        if (sources.Length == 0)
        {
            page.Children.Add(Label("Add a wall item measured in m³ or m² on the Measurements page first."));
            return;
        }
        // Start on an item that already has followers.
        var selected = selectedId is not null && items.ContainsKey(selectedId) ? items[selectedId]
            : sources.FirstOrDefault(item => draft.Items.Any(other => other.Link?.SourceItemId == item.Id)) ?? sources[0];
        var root = selected;
        var seen = new HashSet<string> { root.Id };
        while (root.Link is { } up && items.TryGetValue(up.SourceItemId, out var parent) && seen.Add(parent.Id)) root = parent;

        var start = new ComboBox
        {
            Header = "Start from", DisplayMemberPath = nameof(LinkChoice.Label), MinWidth = 420,
            ItemsSource = sources.Where(item => item.Link is null).Select(item => new LinkChoice(item.Id, Title(item))).ToArray()
        };
        start.SelectedItem = ((LinkChoice[])start.ItemsSource).FirstOrDefault(choice => choice.Id == root.Id);
        start.SelectionChanged += (_, _) =>
        {
            if (start.SelectedItem is LinkChoice choice && choice.Id != root.Id) ShowLinkedQuantities(estimate, choice.Id);
        };
        page.Children.Add(start);
        page.Children.Add(Label("Select a box to link another item to it. Linked quantities are recalculated on every save."));

        var canvas = new Canvas();
        var leaves = 0;
        var depthMost = 0;
        Place(root, 0);
        canvas.Width = (depthMost + 1) * (NodeWidth + NodeGapX);
        canvas.Height = Math.Max(1, leaves) * (NodeHeight + NodeGapY);
        page.Children.Add(new ScrollViewer
        {
            Content = canvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        });

        page.Children.Add(SectionHeading(Short(selected.Description, 80)));
        if (!editable)
        {
            page.Children.Add(Label(draft.Approved ? "This revision is approved. Start the next revision to change links." : "This project is open read-only."));
            return;
        }
        if (selected.Link is { } own && items.TryGetValue(own.SourceItemId, out var from))
        {
            page.Children.Add(Label($"Follows {Short(from.Description, 80)}."));
            var (faces, openings) = LinkSettings(page, from.Link is null, own);
            page.Children.Add(Actions(
                Action("Save link", () => Store(selected.Id, items => items.Select(item => item.Id == selected.Id
                    ? item with { Link = own with { Faces = faces(), Openings = openings() } } : item))),
                Action("Remove link", () => Store(selected.Id, items => items.Select(item => item.Id == selected.Id
                    ? item with { Link = null, Rows = item.Rows.Where(row => row.LinkedFrom is null).ToArray() } : item)))));
        }

        page.Children.Add(SectionHeading("Link an item to this"));
        var ancestors = new HashSet<string> { selected.Id };
        for (var at = selected; at.Link is { } up && items.TryGetValue(up.SourceItemId, out var parent) && ancestors.Add(parent.Id);) at = parent;
        var targets = draft.Items.Where(item => LinkedQuantities.CanFollow(item) && item.Link is null && !ancestors.Contains(item.Id))
            .Select(item => new LinkChoice(item.Id, Title(item))).Prepend(new LinkChoice("", "New item…")).ToArray();
        var target = new ComboBox { Header = "Item in m²", ItemsSource = targets, DisplayMemberPath = nameof(LinkChoice.Label), MinWidth = 420,
            PlaceholderText = "Choose an item" };
        page.Children.Add(target);
        var newName = AddText(page, "Description of the new item", "");
        newName.Visibility = Visibility.Collapsed;
        target.SelectionChanged += (_, _) =>
            newName.Visibility = target.SelectedItem is LinkChoice { Id: "" } ? Visibility.Visible : Visibility.Collapsed;
        var (newFaces, newOpenings) = LinkSettings(page, selected.Link is null, new ItemLink(selected.Id));
        page.Children.Add(Actions(Action("Add link", () =>
        {
            if (target.SelectedItem is not LinkChoice choice) throw new ArgumentException("Choose an item to link.");
            if (choice.Id.Length == 0 && string.IsNullOrWhiteSpace(newName.Text)) throw new ArgumentException("Describe the new item.");
            var link = new ItemLink(selected.Id, newFaces(), newOpenings());
            return Store(selected.Id, items => choice.Id.Length == 0
                ? items.Append(new DraftItem(Guid.NewGuid().ToString("N"), selected.Package, selected.Chapter, newName.Text.Trim(),
                    "wall", null, null, []) { Link = link })
                : items.Select(item => item.Id == choice.Id ? item with { Link = link } : item));
        }, true)));

        Task Store(string keep, Func<IReadOnlyList<DraftItem>, IEnumerable<DraftItem>> change)
        {
            var latest = workbook.ReadDraft(path, owner.Id, estimate.Id);
            SaveDraftTracked(estimate, latest, latest with { Items = change(latest.Items).ToArray() });
            ShowLinkedQuantities(estimate, keep);
            ReportStatus("Links saved and quantities recalculated.");
            return Task.CompletedTask;
        }

        // Faces and openings of a link. The opening rule applies only where the source is the measured wall.
        (Func<int>, Func<LinkOpenings>) LinkSettings(Panel panel, bool fromWall, ItemLink link)
        {
            if (!fromWall) return (() => 1, () => LinkOpenings.ThisFace);
            var faces = new ComboBox { Header = "Faces", ItemsSource = new[] { "One face", "Both faces, same finish" },
                SelectedIndex = link.Faces - 1, MinWidth = 260 };
            var openings = new ComboBox
            {
                Header = "Openings from 0.5 to 3 m²", MinWidth = 420,
                ItemsSource = new[]
                {
                    "IS 1200: deduct on this face", "IS 1200: deducted on the other face", "IS 1200: half on each face",
                    "Deduct every opening in full"
                },
                SelectedIndex = (int)link.Openings
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related };
            row.Children.Add(faces);
            row.Children.Add(openings);
            panel.Children.Add(row);
            panel.Children.Add(Label("IS 1200 (Part 12): openings up to 0.5 m² are not deducted and those above 3 m² are deducted on each face; "
                + "measure their jambs, soffits and sills as typed rows. Use full deduction where the door frame is as wide as the wall."));
            return (() => faces.SelectedIndex + 1, () => (LinkOpenings)openings.SelectedIndex);
        }

        // Places a box and everything that follows it; returns the box's vertical centre.
        double Place(DraftItem item, int depth)
        {
            depthMost = Math.Max(depthMost, depth);
            var followers = draft.Items.Where(other => other.Link?.SourceItemId == item.Id).ToArray();
            var centres = followers.Select(other => Place(other, depth + 1)).ToArray();
            var centre = centres.Length == 0 ? leaves++ * (NodeHeight + NodeGapY) + NodeHeight / 2 : (centres[0] + centres[^1]) / 2;
            var left = depth * (NodeWidth + NodeGapX);
            var line = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["AccentFillColorDefaultBrush"];
            foreach (var child in centres)
            {
                var elbow = new Polyline { Stroke = line, StrokeThickness = 2 };
                var middle = left + NodeWidth + NodeGapX / 2;
                foreach (var point in new[] { new Windows.Foundation.Point(left + NodeWidth, centre), new(middle, centre),
                             new(middle, child), new(left + NodeWidth + NodeGapX, child) })
                    elbow.Points.Add(point);
                canvas.Children.Add(elbow);
            }

            var sheet = MeasurementCalculator.Calculate(item);
            var unit = MeasurementTemplate.Find(item.Template).Unit;
            var quantity = sheet.Net is { } net ? $"{net:0.00} {unit}" : $"— {unit}";
            var rule = item.Link is not { } link ? "Measured"
                : items.TryGetValue(link.SourceItemId, out var parent) && parent.Link is not null ? "Same area"
                : link.Faces == 2 ? "Both faces" : "One face";
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = Short(item.Description, 60), TextTrimming = TextTrimming.CharacterEllipsis });
            text.Children.Add(new TextBlock { Text = $"{quantity} · {rule}" });
            var box = new Button
            {
                Content = text, Width = NodeWidth, Height = NodeHeight, HorizontalContentAlignment = HorizontalAlignment.Left,
                FontFamily = CarbonDesktop.Font, FontSize = CarbonDesktop.BodySize
            };
            if (item.Id == selected.Id) box.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"];
            AutomationProperties.SetName(box, $"{item.Description} · {quantity}");
            ToolTipService.SetToolTip(box, item.Description);
            box.Click += (_, _) => ShowLinkedQuantities(estimate, item.Id);
            Canvas.SetLeft(box, left);
            Canvas.SetTop(box, centre - NodeHeight / 2);
            canvas.Children.Add(box);
            return centre;
        }

        static string Short(string value, int most)
        {
            var one = value.ReplaceLineEndings(" ");
            return one.Length <= most ? one : one[..(most - 1)] + "…";
        }

        static string Title(DraftItem item) => $"{Short(item.Description, 70)} · {MeasurementTemplate.Find(item.Template).Unit}";
    }
}
