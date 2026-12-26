using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>The company's materials: purchase orders, stock in the warehouses, and the lists both draw on.</summary>
public sealed partial class ProjectWindow
{
    private StoresDatabase Stores => new(Path.Combine(company.Folder, "stores.sqlite"));

    private static string Quantity(decimal value) => value.ToString("N2", CultureInfo.CurrentCulture);

    private sealed record Choice(string Id, string Label)
    {
        public override string ToString() => Label;
    }

    private static ComboBox Pick(Panel page, string title, IEnumerable<Choice> choices, string selected = "")
    {
        var items = choices.ToArray();
        var box = new ComboBox { Header = title, ItemsSource = items, HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedItem = items.FirstOrDefault(item => item.Id == selected) };
        page.Children.Add(page is WorkspaceGrid ? box : FormColumn(box));
        return box;
    }

    private static string Chosen(ComboBox box, string what) =>
        (box.SelectedItem as Choice)?.Id ?? throw new ArgumentException($"Choose {what}.");

    private IEnumerable<Choice> ProjectChoices(StackPanel page, string current) =>
        CompanyProjects(page).Select(item => item.Code).Append(current).Where(code => code.Length > 0).Distinct()
            .Select(code => new Choice(code, code)).Prepend(new Choice("", "No project"));

    private static IEnumerable<Choice> ItemChoices(IEnumerable<StockItem> items) =>
        items.Select(item => new Choice(item.Id, $"{item.Code} · {item.Name} ({item.Unit})"));

    private static IEnumerable<Choice> WarehouseChoices(IEnumerable<Warehouse> warehouses) =>
        warehouses.Select(item => new Choice(item.Id, item.Name));

    private void ShowStoreLists()
    {
        var page = CompanyPage("stores-items", "Items and warehouses");
        var items = Stores.Items();
        var warehouses = Stores.Warehouses();

        var itemSection = WorkspaceSection("Stock items");
        if (items.Count > 0)
        {
            var list = new ListView { ItemsSource = items.ToArray(), MaxHeight = 280 };
            AutomationProperties.SetName(list, "Stock items");
            AsTable(list, Column<StockItem>("Code", 1, item => item.Code), Column<StockItem>("Item", 3, item => item.Name),
                Column<StockItem>("Unit", 0.8, item => item.Unit), Column<StockItem>("Reorder level", 1.2, item => Quantity(item.ReorderLevel), true));
            itemSection.Children.Add(list);
        }
        var itemFields = FormFields(itemSection);
        var code = AddText(itemFields, "Item code", "");
        var name = AddText(itemFields, "Item name", "");
        var unit = AddText(itemFields, "Unit", "");
        var reorder = AddText(itemFields, "Reorder level", "0");
        itemSection.Children.Add(Actions(Action("Add item", () =>
        {
            RequireRole(UserRole.Estimator, "change stores records");
            Stores.AddItem(code.Text, name.Text, unit.Text, ParseNumber(reorder.Text, "the reorder level"));
            ShowStoreLists();
            ReportStatus("Item added.");
            return Task.CompletedTask;
        }, true)));
        page.Children.Add(itemSection);

        var warehouseSection = WorkspaceSection("Warehouses");
        if (warehouses.Count > 0)
        {
            var list = new ListView { ItemsSource = warehouses.ToArray(), MaxHeight = 200 };
            AutomationProperties.SetName(list, "Warehouses");
            AsTable(list, Column<Warehouse>("Warehouse", 2, item => item.Name), Column<Warehouse>("Location", 3, item => item.Location));
            warehouseSection.Children.Add(list);
        }
        var warehouseFields = FormFields(warehouseSection);
        var warehouse = AddText(warehouseFields, "Warehouse name", "");
        var location = AddText(warehouseFields, "Location", "");
        warehouseSection.Children.Add(Actions(Action("Add warehouse", () =>
        {
            RequireRole(UserRole.Estimator, "change stores records");
            Stores.AddWarehouse(warehouse.Text, location.Text);
            ShowStoreLists();
            ReportStatus("Warehouse added.");
            return Task.CompletedTask;
        })));
        page.Children.Add(warehouseSection);
    }

    private void ShowSuppliers()
    {
        var page = CompanyPage("stores-suppliers", "Suppliers");
        page.Children.Add(Action("New supplier", () => { EditSupplier(null); return Task.CompletedTask; }, true));
        var suppliers = Stores.Suppliers().ToArray();
        if (suppliers.Length == 0)
        {
            page.Children.Add(EmptyState("folder", "No suppliers yet. A supplier named on a purchase order is added here."));
            return;
        }
        var ordered = Stores.Orders().Where(order => order.Status is "Ordered" or "Part received" or "Received").ToLookup(order => order.SupplierId);
        var list = new ListView { ItemsSource = suppliers, MaxHeight = 460, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Suppliers");
        AsTable(list, Column<Supplier>("Supplier", 2.4, item => item.Name), Column<Supplier>("Contact", 1.6, item => item.Contact),
            Column<Supplier>("Phone", 1.3, item => item.Phone), Column<Supplier>("Email", 1.8, item => item.Email),
            Column<Supplier>("Orders", 0.7, item => Number(ordered[item.Id].Count()), true),
            Column<Supplier>("Ordered (₹)", 1.3, item => MeasurementBook.Money(ordered[item.Id].Sum(order => order.Total)), true));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Edit supplier", () =>
        {
            EditSupplier(list.SelectedItem as Supplier ?? throw new ArgumentException("Select a supplier."));
            return Task.CompletedTask;
        })));
    }

    private void EditSupplier(Supplier? existing)
    {
        var page = Show("stores-supplier", existing is null ? "New supplier" : "Edit supplier", [new("Suppliers", ShowSuppliers)], showProjectTabs: false);
        var section = WorkspaceSection("Supplier");
        var fields = FormFields(section);
        var name = AddText(fields, "Supplier name", existing?.Name ?? "");
        var contact = AddText(fields, "Contact person", existing?.Contact ?? "");
        var phone = AddText(fields, "Phone", existing?.Phone ?? "");
        var email = AddText(fields, "Email", existing?.Email ?? "");
        var gstin = AddText(fields, "GSTIN", existing?.Gstin ?? "");
        var address = AddText(fields, "Address", existing?.Address ?? "");
        address.AcceptsReturn = true;
        address.TextWrapping = TextWrapping.Wrap;
        page.Children.Add(section);
        var dirty = false;
        foreach (var box in new[] { name, contact, phone, email, gstin, address })
            box.TextChanged += (_, _) => dirty |= box.FocusState != FocusState.Unfocused;

        Task Save()
        {
            RequireRole(UserRole.Estimator, "change stores records");
            var value = new Supplier(existing?.Id ?? "", name.Text, contact.Text, phone.Text, email.Text, address.Text, gstin.Text);
            if (existing is null) Stores.AddSupplier(value);
            else Stores.UpdateSupplier(existing, value);
            hasPendingEdit = null;
            ShowSuppliers();
            ReportStatus("Supplier saved.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowSuppliers(); }), Action("Save", Save, true));
    }

    private sealed record StockRow(string Code, string Item, string Unit, string Warehouse, decimal Quantity, string Note, decimal? Rate)
    {
        public decimal? Value => Rate is decimal rate ? MoneyRounding.Round(Quantity * rate) : null;
    }

    private void ShowStock()
    {
        var page = CompanyPage("stores-stock", "Stock");
        var items = Stores.Items().ToDictionary(item => item.Id);
        var warehouses = Stores.Warehouses().ToDictionary(item => item.Id);
        if (items.Count == 0 || warehouses.Count == 0)
        {
            page.Children.Add(EmptyState("folder", "Add stock items and at least one warehouse under Items and warehouses."));
            return;
        }
        page.Children.Add(Actions(
            Action("Issue…", () => { MoveStock("Issue"); return Task.CompletedTask; }, true),
            Action("Transfer…", () => { MoveStock("Transfer"); return Task.CompletedTask; }),
            Action("Adjust…", () => { MoveStock("Adjustment"); return Task.CompletedTask; })));

        var stock = Stores.Stock();
        var rates = Stores.AverageRates();
        var totals = stock.GroupBy(pair => pair.Key.Item).ToDictionary(group => group.Key, group => group.Sum(pair => pair.Value));
        bool Low(StockItem item) => item.ReorderLevel > 0 && totals.GetValueOrDefault(item.Id) <= item.ReorderLevel;
        var rows = stock.Where(pair => pair.Value != 0).Select(pair => new StockRow(items[pair.Key.Item].Code, items[pair.Key.Item].Name,
                items[pair.Key.Item].Unit, warehouses[pair.Key.Warehouse].Name, pair.Value, Low(items[pair.Key.Item]) ? "Reorder" : "", rates[pair.Key.Item]))
            // An item with nothing left anywhere still has to be seen if it is to be reordered.
            .Concat(items.Values.Where(item => Low(item) && totals.GetValueOrDefault(item.Id) == 0)
                .Select(item => new StockRow(item.Code, item.Name, item.Unit, "", 0, "Reorder", null)))
            .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Warehouse, StringComparer.OrdinalIgnoreCase).ToArray();

        page.Children.Add(SectionHeading("In stock"));
        if (rows.Length == 0) page.Children.Add(EmptyState("folder", "No stock yet. Receive a purchase order, or adjust to the quantity counted."));
        else
        {
            var list = new ListView { ItemsSource = rows, MaxHeight = 360 };
            AutomationProperties.SetName(list, "Stock");
            AsTable(list, Column<StockRow>("Code", 1, row => row.Code), Column<StockRow>("Item", 2.2, row => row.Item),
                Column<StockRow>("Warehouse", 1.8, row => row.Warehouse), Column<StockRow>("Quantity", 1, row => Quantity(row.Quantity), true),
                Column<StockRow>("Unit", 0.7, row => row.Unit),
                Column<StockRow>("Average rate (₹)", 1.3, row => row.Rate is decimal rate ? MeasurementBook.Money(rate) : "", true),
                Column<StockRow>("Value (₹)", 1.2, row => row.Value is decimal value ? MeasurementBook.Money(value) : row.Quantity > 0 ? "No rate" : "", true),
                Column<StockRow>("Attention", 1.5, row => row.Note));
            page.Children.Add(list);
            var unvalued = rows.Count(row => row.Quantity > 0 && row.Value is null);
            page.Children.Add(Label($"Stock value ₹ {MeasurementBook.Money(rows.Sum(row => row.Value ?? 0))}, at the weighted average of the rates received."
                + (unvalued > 0 ? $" {unvalued} line{(unvalued == 1 ? " has" : "s have")} no rate and {(unvalued == 1 ? "is" : "are")} not in it." : "")));
        }

        var movements = Stores.Movements().ToArray();
        if (movements.Length == 0) return;
        page.Children.Add(SectionHeading("Movements"));
        var history = new ListView { ItemsSource = movements, MaxHeight = 360 };
        AutomationProperties.SetName(history, "Stock movements");
        AsTable(history, Column<StockMovement>("Date", 1.5, row => row.Date), Column<StockMovement>("Type", 1.6, row => row.Kind),
            Column<StockMovement>("Item", 1.8, row => items[row.ItemId].Name), Column<StockMovement>("Warehouse", 1.6, row => warehouses[row.WarehouseId].Name),
            Column<StockMovement>("Quantity", 1, row => Quantity(row.Quantity), true), Column<StockMovement>("Order", 1.2, row => row.Reference),
            Column<StockMovement>("Project code", 1.4, row => row.ProjectCode), Column<StockMovement>("Note", 2, row => row.Note));
        page.Children.Add(history);
    }

    /// <summary>One form for the three ways stock changes outside a receipt: an issue, a transfer or a counted adjustment.</summary>
    private void MoveStock(string kind)
    {
        var title = kind switch { "Issue" => "Issue stock", "Transfer" => "Transfer stock", _ => "Adjust stock" };
        var page = Show("stores-move", title, [new("Stock", ShowStock)], showProjectTabs: false);
        var section = WorkspaceSection(title);
        var fields = FormFields(section);
        var warehouses = Stores.Warehouses();
        var from = Pick(fields, kind == "Transfer" ? "From warehouse" : "Warehouse", WarehouseChoices(warehouses));
        var to = kind == "Transfer" ? Pick(fields, "To warehouse", WarehouseChoices(warehouses)) : null;
        var item = Pick(fields, "Item", ItemChoices(Stores.Items()));
        var quantity = AddText(fields, kind == "Adjustment" ? "Quantity counted" : "Quantity", "");
        var rate = kind == "Adjustment" ? AddText(fields, "Rate of added stock (₹, optional)", "") : null;
        var date = AddText(fields, "Date (year-month-day)", Today);
        var target = kind == "Issue" ? Pick(fields, "Project code", ProjectChoices(page, ""), "") : null;
        var note = AddText(fields, kind == "Adjustment" ? "Reason" : "Note", "");
        page.Children.Add(section);

        var dirty = false;
        foreach (var box in new[] { quantity, date, note }) box.TextChanged += (_, _) => dirty |= box.FocusState != FocusState.Unfocused;
        if (rate is not null) rate.TextChanged += (_, _) => dirty |= rate.FocusState != FocusState.Unfocused;
        item.SelectionChanged += (_, _) => dirty = true;

        Task Save()
        {
            var warehouse = Chosen(from, "a warehouse");
            var stockItem = Chosen(item, "an item");
            var amount = ParseNumber(quantity.Text, "the quantity");
            RequireRole(UserRole.Estimator, "change stores records");
            if (to is not null) Stores.Transfer(warehouse, Chosen(to, "the warehouse to move to"), stockItem, amount, date.Text.Trim(), note.Text);
            else if (target is not null) Stores.Issue(warehouse, stockItem, amount, date.Text.Trim(), (target.SelectedItem as Choice)?.Id ?? "", note.Text);
            else Stores.Adjust(warehouse, stockItem, amount, date.Text.Trim(), note.Text,
                string.IsNullOrWhiteSpace(rate?.Text) ? null : ParseNumber(rate.Text, "the rate"));
            hasPendingEdit = null;
            ShowStock();
            ReportStatus("Stock updated.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowStock(); }), Action(title, Save, true));
    }

    private void ShowOrders()
    {
        var page = CompanyPage("stores-orders", "Purchase orders");
        var orders = Stores.Orders().ToArray();
        if (Stores.Items().Count == 0)
        {
            page.Children.Add(EmptyState("folder", "Add stock items under Items and warehouses before raising an order."));
            return;
        }
        page.Children.Add(Action("New order", () => { EditOrder(null); return Task.CompletedTask; }, true));
        if (orders.Length == 0)
        {
            page.Children.Add(EmptyState("documentation", "No purchase orders yet."));
            return;
        }
        var list = new ListView { ItemsSource = orders, MaxHeight = 460, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Purchase orders");
        AsTable(list, Column<PurchaseOrder>("Number", 1, order => order.Reference), Column<PurchaseOrder>("Date", 1.1, order => order.Date),
            Column<PurchaseOrder>("Supplier", 2.5, order => order.Supplier), Column<PurchaseOrder>("Project code", 1.4, order => order.ProjectCode),
            Column<PurchaseOrder>("Status", 1.2, order => order.Status),
            Column<PurchaseOrder>("Amount (₹)", 1.3, order => MeasurementBook.Money(order.Total), true));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open order", () =>
        {
            var order = list.SelectedItem as PurchaseOrder ?? throw new ArgumentException("Select an order.");
            if (order.Status == "Draft") EditOrder(order);
            else ShowOrder(order.Id);
            return Task.CompletedTask;
        })));
    }

    private sealed record LineRow(OrderLine Line, string Item, string Unit);

    private static void OrderTable(ProjectWindow window, ListView list, bool received)
    {
        var columns = new List<TableColumn>
        {
            Column<LineRow>("Item", 3, row => row.Item), Column<LineRow>("Unit", 0.7, row => row.Unit),
            Column<LineRow>("Quantity", 1, row => Quantity(row.Line.Quantity), true),
            Column<LineRow>("Rate (₹)", 1.1, row => MeasurementBook.Money(row.Line.Rate), true),
            Column<LineRow>("Amount (₹)", 1.3, row => MeasurementBook.Money(row.Line.Amount), true)
        };
        if (received)
        {
            columns.Add(Column<LineRow>("Received", 1, row => Quantity(row.Line.Received), true));
            columns.Add(Column<LineRow>("To come", 1, row => Quantity(row.Line.Outstanding), true));
        }
        AutomationProperties.SetName(list, "Order items");
        window.AsTable(list, [.. columns]);
    }

    private static LineRow[] LineRows(IEnumerable<OrderLine> lines, IReadOnlyDictionary<string, StockItem> items) =>
        lines.Select(line => new LineRow(line, items[line.ItemId].Name, items[line.ItemId].Unit)).ToArray();

    /// <param name="wanted">Items to start a new order with, for <paramref name="projectCode"/>.</param>
    private void EditOrder(PurchaseOrder? existing, string projectCode = "", IReadOnlyList<OrderLine>? wanted = null)
    {
        projectCode = existing?.ProjectCode ?? projectCode;
        var page = Show("stores-order", existing is null ? "New order" : $"Order {existing.Reference}",
            [new("Purchase orders", ShowOrders)], showProjectTabs: false);
        var items = Stores.Items().ToDictionary(item => item.Id);

        var main = WorkspaceSection("Order");
        var fields = FormFields(main);
        var date = AddText(fields, "Date (year-month-day)", existing?.Date ?? Today);
        // A new name may be typed; it joins the suppliers when the order is saved.
        var names = Stores.Suppliers().Select(value => value.Name).ToList();
        if (existing is not null && !names.Contains(existing.Supplier)) names.Insert(0, existing.Supplier);
        var supplier = new ComboBox { Header = "Supplier", ItemsSource = names, IsEditable = true, SelectedItem = existing?.Supplier,
            HorizontalAlignment = HorizontalAlignment.Stretch };
        fields.Children.Add(supplier);
        var target = Pick(fields, "Project code", ProjectChoices(page, projectCode), projectCode);
        page.Children.Add(main);

        var lines = (existing?.Lines ?? wanted ?? []).ToList();
        var section = WorkspaceSection("Items");
        var list = new ListView { MaxHeight = 280 };
        OrderTable(this, list, false);
        section.Children.Add(list);
        var total = Label("");
        section.Children.Add(total);
        var entry = FormFields(section);
        var item = Pick(entry, "Item", ItemChoices(items.Values.OrderBy(value => value.Code, StringComparer.OrdinalIgnoreCase)));
        var quantity = AddText(entry, "Quantity", "");
        var rate = AddText(entry, "Rate (₹)", "");
        var dirty = wanted is not null;
        void Refresh()
        {
            list.ItemsSource = LineRows(lines, items);
            total.Text = $"Total ₹ {MeasurementBook.Money(lines.Sum(line => line.Amount))}";
        }
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not LineRow row) return;
            item.SelectedItem = ((Choice[])item.ItemsSource).First(choice => choice.Id == row.Line.ItemId);
            (quantity.Text, rate.Text) = (row.Line.Quantity.ToString(CultureInfo.CurrentCulture), row.Line.Rate.ToString(CultureInfo.CurrentCulture));
        };
        Refresh();
        // Adding an item already on the order replaces its quantity and rate.
        section.Children.Add(Actions(Action("Add or update item", () =>
        {
            var line = new OrderLine(Chosen(item, "an item"), ParseNumber(quantity.Text, "the quantity"), ParseNumber(rate.Text, "the rate"));
            var index = lines.FindIndex(value => value.ItemId == line.ItemId);
            if (index < 0) lines.Add(line);
            else lines[index] = line;
            dirty = true;
            (quantity.Text, rate.Text) = ("", "");
            Refresh();
            return Task.CompletedTask;
        }), Action("Remove item", () =>
        {
            var row = list.SelectedItem as LineRow ?? throw new ArgumentException("Select an item to remove.");
            lines.RemoveAll(value => value.ItemId == row.Line.ItemId);
            dirty = true;
            Refresh();
            return Task.CompletedTask;
        })));
        page.Children.Add(section);

        date.TextChanged += (_, _) => dirty |= date.FocusState != FocusState.Unfocused;
        supplier.SelectionChanged += (_, _) => dirty = true;
        supplier.TextSubmitted += (_, _) => dirty = true;
        target.SelectionChanged += (_, _) => dirty = true;

        PurchaseOrder Store()
        {
            RequireRole(UserRole.Estimator, "change stores records");
            var saved = Stores.SaveDraft(new(existing?.Id ?? "", existing?.Number ?? 0, date.Text.Trim(), supplier.Text ?? "",
                (target.SelectedItem as Choice)?.Id ?? "", "Draft", existing?.Version ?? 0, lines.ToArray()));
            hasPendingEdit = null;
            return saved;
        }
        Task Save()
        {
            var saved = Store();
            EditOrder(saved);
            ReportStatus($"{saved.Reference} saved.");
            return Task.CompletedTask;
        }
        Task Place()
        {
            var saved = Store();
            RequireRole(UserRole.Manager, "place or cancel a purchase order");
            Stores.PlaceOrder(saved.Id, saved.Version);
            ShowOrder(saved.Id);
            ReportStatus($"{saved.Reference} is ordered. Receive items here as they arrive.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        var buttons = new List<Button>
        {
            Action("Close", async () => { if (await CanLeave()) ShowOrders(); }), Action("Place order", Place), Action("Save draft", Save, true)
        };
        if (existing is not null) buttons.Insert(0, Action("Cancel order…", () => CancelOrder(existing)));
        SetFormActions([.. buttons]);
    }

    private async Task CancelOrder(PurchaseOrder order)
    {
        var dialog = new ContentDialog
        {
            Title = $"Cancel {order.Reference}?", Content = "A cancelled order cannot be reopened.",
            PrimaryButtonText = "Cancel order", CloseButtonText = "Keep order", DefaultButton = ContentDialogButton.Close
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
        RequireRole(UserRole.Manager, "place or cancel a purchase order");
        Stores.CancelOrder(order.Id, order.Version);
        hasPendingEdit = null;
        ShowOrders();
        ReportStatus($"{order.Reference} cancelled.");
    }

    private void ShowOrder(string orderId)
    {
        var order = Stores.Orders().First(value => value.Id == orderId);
        var items = Stores.Items().ToDictionary(item => item.Id);
        var page = Show("stores-order", $"Order {order.Reference}", [new("Purchase orders", ShowOrders)], showProjectTabs: false);
        var main = WorkspaceSection("Order");
        main.Children.Add(SummaryRow("Status", order.Status));
        main.Children.Add(SummaryRow("Date", order.Date));
        main.Children.Add(SummaryRow("Supplier", order.Supplier));
        main.Children.Add(SummaryRow("Project code", order.ProjectCode.Length > 0 ? order.ProjectCode : "No project"));
        main.Children.Add(SummaryRow("Amount", $"₹ {MeasurementBook.Money(order.Total)}"));
        page.Children.Add(main);
        var list = new ListView { MaxHeight = 280 };
        OrderTable(this, list, true);
        list.ItemsSource = LineRows(order.Lines, items);
        page.Children.Add(SectionHeading("Items"));
        page.Children.Add(list);
        page.Children.Add(Actions(ReportButtons(
            () => Esti.Infrastructure.Reports.ProjectReports.Order(order, items, OwnCompanyName(),
                Stores.Suppliers().FirstOrDefault(value => value.Id == order.SupplierId)), () => order.Reference)));

        if (order.Status is "Ordered" or "Part received")
        {
            var section = WorkspaceSection("Receive");
            var warehouses = Stores.Warehouses();
            if (warehouses.Count == 0) section.Children.Add(Label("Add a warehouse under Items and warehouses before receiving."));
            else
            {
                var outstanding = order.Lines.Where(line => line.Outstanding > 0).ToArray();
                var fields = FormFields(section);
                var item = Pick(fields, "Item", ItemChoices(outstanding.Select(line => items[line.ItemId])), outstanding[0].ItemId);
                var warehouse = Pick(fields, "Warehouse", WarehouseChoices(warehouses), warehouses[0].Id);
                var quantity = AddText(fields, "Quantity received", outstanding[0].Outstanding.ToString(CultureInfo.CurrentCulture));
                var date = AddText(fields, "Date (year-month-day)", Today);
                var note = AddText(fields, "Delivery note", "");
                item.SelectionChanged += (_, _) =>
                {
                    if (item.SelectedItem is Choice choice)
                        quantity.Text = outstanding.First(line => line.ItemId == choice.Id).Outstanding.ToString(CultureInfo.CurrentCulture);
                };
                section.Children.Add(Actions(Action("Receive", () =>
                {
                    RequireRole(UserRole.Estimator, "change stores records");
                    Stores.Receive(order.Id, order.Version, Chosen(item, "an item"), ParseNumber(quantity.Text, "the quantity"),
                        Chosen(warehouse, "a warehouse"), date.Text.Trim(), note.Text);
                    ShowOrder(order.Id);
                    ReportStatus("Received into stock.");
                    return Task.CompletedTask;
                }, true)));
            }
            page.Children.Add(section);
        }
        var buttons = new List<Button> { Action("Close", () => { ShowOrders(); return Task.CompletedTask; }) };
        if (order.Status == "Ordered") buttons.Insert(0, Action("Cancel order…", () => CancelOrder(order)));
        SetFormActions([.. buttons]);
    }
}
