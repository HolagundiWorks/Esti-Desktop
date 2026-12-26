using Esti.Domain;
using Esti.Infrastructure;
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
    /// A mind map of one wall, floor or slab and the items that take their quantities from it: wall, then plaster on each
    /// face, then paint; or slab, then flooring and ceiling plaster.
    /// Selecting a box offers to link another item to it, or to change or remove its own link.
    /// </summary>
    private void ShowLinkedQuantities(Estimate estimate, string? selectedId = null)
    {
        var chains = new LinkChainStore(System.IO.Path.Combine(company.Folder, OfficeRecords.LinkChainsFile));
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
            page.Children.Add(Label("Add a wall, floor or slab item measured in m³ or m² on the Measurements page first."));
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

        var canvas = new Canvas { HorizontalAlignment = HorizontalAlignment.Left };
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
            var (faces, openings) = LinkSettings(page, from, own);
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
        var (newFaces, newOpenings) = LinkSettings(page, selected,
            new ItemLink(selected.Id, 1, LinkedQuantities.OnPlan(selected) ? LinkOpenings.Full : LinkOpenings.ThisFace));
        page.Children.Add(Actions(Action("Add link", () =>
        {
            if (target.SelectedItem is not LinkChoice choice) throw new ArgumentException("Choose an item to link.");
            if (choice.Id.Length == 0 && string.IsNullOrWhiteSpace(newName.Text)) throw new ArgumentException("Describe the new item.");
            var link = new ItemLink(selected.Id, newFaces(), newOpenings());
            return Store(selected.Id, items => choice.Id.Length == 0
                ? items.Append(new DraftItem(Guid.NewGuid().ToString("N"), selected.Package, selected.Chapter, newName.Text.Trim(),
                    LinkedQuantities.OnPlan(root) ? "floor" : "wall", null, null, []) { Link = link })
                : items.Select(item => item.Id == choice.Id ? item with { Link = link } : item));
        }, true)));

        if (selected.Link is null) ChainSection();

        // Chains saved for the company, to give another wall or slab the same finishes.
        void ChainSection()
        {
            var section = WorkspaceSection("Saved chains");
            page.Children.Add(section);
            IReadOnlyList<LinkChain> saved;
            try { saved = chains.Read(); }
            catch (InvalidDataException problem) { section.Children.Add(Label(problem.Message)); return; }
            var usable = saved.Where(chain => chain.OnPlan == LinkedQuantities.OnPlan(selected)).ToArray();
            var fields = FormFields(section);
            if (usable.Length > 0)
            {
                var pick = Pick(fields, "Chain", usable.Select(chain => new Choice(chain.Name, $"{chain.Name} ({chain.Items.Count} item{(chain.Items.Count == 1 ? "" : "s")})")), usable[0].Name);
                section.Children.Add(Actions(Action("Add chain", () =>
                {
                    var name = Chosen(pick, "a chain");
                    return Store(selected.Id, items => usable.First(chain => chain.Name == name).AddTo(items, selected.Id));
                }), Action("Delete chain", async () =>
                {
                    var name = Chosen(pick, "a chain");
                    var dialog = new ContentDialog
                    {
                        Title = $"Delete {name}?", Content = "The saved chain is removed for the whole company. Estimates it was added to keep their items.",
                        PrimaryButtonText = "Delete", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                    };
                    if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
                    RequireOwnLibraries();
                    chains.Delete(name);
                    ShowLinkedQuantities(estimate, selected.Id);
                    ReportStatus($"Deleted the chain {name}.");
                })));
            }
            if (draft.Items.All(item => item.Link?.SourceItemId != selected.Id))
            {
                if (usable.Length == 0) section.Children.Add(Label("Link items to this one, then save them here as a chain to use again."));
                return;
            }
            var chainName = AddText(fields, "Name for these linked items", "");
            section.Children.Add(Actions(Action("Save chain", () =>
            {
                RequireOwnLibraries();
                var chain = LinkChain.From(chainName.Text, draft.Items, selected.Id);
                chains.Save(chain);
                ShowLinkedQuantities(estimate, selected.Id);
                ReportStatus($"Saved the chain {chain.Name}. Add it to another item from here.");
                return Task.CompletedTask;
            })));
        }

        Task Store(string keep, Func<IReadOnlyList<DraftItem>, IEnumerable<DraftItem>> change)
        {
            var latest = workbook.ReadDraft(path, owner.Id, estimate.Id);
            SaveDraftTracked(estimate, latest, latest with { Items = change(latest.Items).ToArray() });
            ShowLinkedQuantities(estimate, keep);
            ReportStatus("Links saved and quantities recalculated.");
            return Task.CompletedTask;
        }

        // Faces and openings of a link. The opening rule applies only where the source is the measured wall.
        (Func<int>, Func<LinkOpenings>) LinkSettings(Panel panel, DraftItem source, ItemLink link)
        {
            if (source.Link is not null) return (() => 1, () => LinkOpenings.ThisFace);
            if (LinkedQuantities.OnPlan(source))
            {
                var surfaces = new ComboBox { Header = "Surfaces", ItemsSource = new[] { "One: floor or ceiling", "Two: floor and ceiling, same finish" },
                    SelectedIndex = link.Faces - 1, MinWidth = 260 };
                panel.Children.Add(surfaces);
                panel.Children.Add(Label("Takes length × width. Cut-outs are deducted in full; type rows for any that the method of measurement leaves in."));
                return (() => surfaces.SelectedIndex + 1, () => LinkOpenings.Full);
            }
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
                : LinkedQuantities.OnPlan(root) ? link.Faces == 2 ? "Two surfaces" : "One surface"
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
