using System.Globalization;
using Dapper;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed record Warehouse(string Id, string Name, string Location);

public sealed record Supplier(string Id, string Name, string Contact, string Phone, string Email, string Address, string Gstin);

public sealed record StockItem(string Id, string Code, string Name, string Unit, decimal ReorderLevel);

public sealed record OrderLine(string ItemId, decimal Quantity, decimal Rate)
{
    public decimal Received { get; init; }
    public decimal Outstanding => Quantity - Received;
    public decimal Amount => MoneyRounding.Round(Quantity * Rate);
}

public sealed record PurchaseOrder(string Id, int Number, string Date, string Supplier, string ProjectCode, string Status,
    long Version, IReadOnlyList<OrderLine> Lines)
{
    /// <summary>The supplier record the order was made to. The name above stays as it was ordered.</summary>
    public string SupplierId { get; init; } = "";
    public string Reference => $"PO-{Number:0000}";
    public decimal Total => Lines.Sum(line => line.Amount);
}

public sealed record StockMovement(string Date, string WarehouseId, string ItemId, decimal Quantity, string Kind, string Reference,
    string ProjectCode, string Note)
{
    /// <summary>What a unit cost, for stock coming in at a known rate.</summary>
    public decimal? Rate { get; init; }
}

/// <summary>
/// The company's materials: warehouses, stock items, purchase orders and the movements stock is summed from. Movements are
/// only ever added, and every change that depends on the current stock or order is made in one transaction.
/// </summary>
public sealed class StoresDatabase(string path)
{
    private const int Version = 2;

    private const string Schema = """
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
        """;

    // Version 2 adds suppliers, the rate stock came in at, and which stock item a material of an estimate is bought as.
    private const string Upgrade = """
        CREATE TABLE supplier (id TEXT PRIMARY KEY, name TEXT NOT NULL UNIQUE COLLATE NOCASE, contact TEXT NOT NULL, phone TEXT NOT NULL,
            email TEXT NOT NULL, address TEXT NOT NULL, gstin TEXT NOT NULL) STRICT;
        CREATE TABLE material_item (resource_id TEXT PRIMARY KEY, item_id TEXT NOT NULL REFERENCES item(id)) STRICT;
        ALTER TABLE purchase_order ADD COLUMN supplier_id TEXT NOT NULL DEFAULT '';
        ALTER TABLE movement ADD COLUMN rate TEXT NOT NULL DEFAULT '';
        INSERT INTO supplier SELECT lower(hex(randomblob(16))), min(supplier), '', '', '', '', '' FROM purchase_order GROUP BY supplier COLLATE NOCASE;
        UPDATE purchase_order SET supplier_id = (SELECT id FROM supplier WHERE supplier.name = purchase_order.supplier);
        UPDATE movement SET rate = coalesce((SELECT line.rate FROM order_line line JOIN purchase_order po ON po.id = line.order_id
            WHERE printf('PO-%04d', po.number) = movement.reference AND line.item_id = movement.item_id), '') WHERE kind = 'Receipt';
        """;
    public IReadOnlyList<Warehouse> Warehouses() => Read(db => db.Query<Warehouse>(
        "SELECT id Id, name Name, location Location FROM warehouse ORDER BY name").ToArray(), []);

    public IReadOnlyList<StockItem> Items() => Read(db => db.Query<(string Id, string Code, string Name, string Unit, string Reorder)>(
            "SELECT id, code, name, unit, reorder FROM item ORDER BY code")
        .Select(row => new StockItem(row.Id, row.Code, row.Name, row.Unit, Parse(row.Reorder))).ToArray(), []);

    public IReadOnlyList<Supplier> Suppliers() => Read(ReadSuppliers, []);

    /// <summary>The stock item each linked material of an estimate is bought as, by resource identity.</summary>
    public IReadOnlyDictionary<string, string> MaterialItems() => Read(db =>
        (IReadOnlyDictionary<string, string>)db.Query<(string Resource, string Item)>("SELECT resource_id, item_id FROM material_item")
            .ToDictionary(row => row.Resource, row => row.Item), new Dictionary<string, string>());

    public IReadOnlyList<PurchaseOrder> Orders() => Read(db => ReadOrders(db, null), []);

    public IReadOnlyList<StockMovement> Movements() => Read(db => ReadMovements(db, null), []);

    /// <summary>Quantity held, by warehouse and item.</summary>
    public IReadOnlyDictionary<(string Warehouse, string Item), decimal> Stock() =>
        Movements().GroupBy(move => (move.WarehouseId, move.ItemId)).ToDictionary(group => group.Key, group => group.Sum(move => move.Quantity));

    /// <summary>The average rate of what is held of each item, over all warehouses. Null when no rate is known.</summary>
    public IReadOnlyDictionary<string, decimal?> AverageRates() => StockValue.AverageRates(Movements().Reverse());

    public Supplier AddSupplier(Supplier supplier)
    {
        var added = Checked(supplier) with { Id = Guid.NewGuid().ToString("D") };
        Write((db, tx) =>
        {
            RequireNewName(db, tx, added);
            Insert(db, tx, added);
        });
        return added;
    }

    /// <summary>Changes a supplier that has not changed since it was read. Orders already made keep the name they were made with.</summary>
    public Supplier UpdateSupplier(Supplier original, Supplier changed)
    {
        var saved = Checked(changed) with { Id = original.Id };
        Write((db, tx) =>
        {
            if (ReadSuppliers(db, tx).FirstOrDefault(item => item.Id == original.Id) != original)
                throw new InvalidOperationException("This supplier changed. Reopen it before saving.");
            RequireNewName(db, tx, saved);
            db.Execute("""
                UPDATE supplier SET name=@Name, contact=@Contact, phone=@Phone, email=@Email, address=@Address, gstin=@Gstin WHERE id=@Id
                """, saved, tx);
        });
        return saved;
    }

    /// <summary>Remembers which stock item a material is bought as, or forgets it when <paramref name="itemId"/> is empty.</summary>
    public void LinkMaterial(string resourceId, string itemId) => Write((db, tx) =>
    {
        if (itemId.Length == 0) db.Execute("DELETE FROM material_item WHERE resource_id=@resourceId", new { resourceId }, tx);
        else db.Execute("""
            INSERT INTO material_item VALUES (@resourceId,@itemId) ON CONFLICT(resource_id) DO UPDATE SET item_id=excluded.item_id
            """, new { resourceId = Required(resourceId, "a material"), itemId }, tx);
    });

    public Warehouse AddWarehouse(string name, string location)
    {
        var warehouse = new Warehouse(Guid.NewGuid().ToString("D"), Required(name, "a warehouse name"), location.Trim());
        Write((db, tx) =>
        {
            if (db.ExecuteScalar<int>("SELECT count(*) FROM warehouse WHERE name=@Name", warehouse, tx) > 0)
                throw new ArgumentException("A warehouse with that name already exists.");
            db.Execute("INSERT INTO warehouse VALUES (@Id,@Name,@Location)", warehouse, tx);
        });
        return warehouse;
    }

    public StockItem AddItem(string code, string name, string unit, decimal reorderLevel)
    {
        if (reorderLevel < 0) throw new ArgumentException("Enter a reorder level of zero or more.");
        var item = new StockItem(Guid.NewGuid().ToString("D"), Required(code, "an item code"), Required(name, "an item name"),
            Required(unit, "a unit"), reorderLevel);
        Write((db, tx) =>
        {
            if (db.ExecuteScalar<int>("SELECT count(*) FROM item WHERE code=@Code", item, tx) > 0)
                throw new ArgumentException("An item with that code already exists.");
            db.Execute("INSERT INTO item VALUES (@Id,@Code,@Name,@Unit,@reorder)",
                new { item.Id, item.Code, item.Name, item.Unit, reorder = Text(item.ReorderLevel) }, tx);
        });
        return item;
    }

    /// <summary>Saves a new order, or a draft that has not changed since it was read.</summary>
    public PurchaseOrder SaveDraft(PurchaseOrder order)
    {
        _ = Schedule.Date(order.Date);
        var supplier = Required(order.Supplier, "the supplier");
        if (order.Lines.Count == 0) throw new ArgumentException("Add at least one item to the order.");
        if (order.Lines.Any(line => line.Quantity <= 0 || line.Rate < 0))
            throw new ArgumentException("Order quantities must be above zero and rates zero or more.");
        if (order.Lines.Select(line => line.ItemId).Distinct().Count() != order.Lines.Count)
            throw new ArgumentException("List each item once on an order.");
        var saved = order;
        Write((db, tx) =>
        {
            var id = order.Id.Length > 0 ? order.Id : Guid.NewGuid().ToString("D");
            var stored = ReadOrders(db, tx).FirstOrDefault(item => item.Id == id);
            if (stored is null ? order.Id.Length > 0 : stored.Status != "Draft" || stored.Version != order.Version)
                throw new InvalidOperationException("This order changed. Reopen it before saving.");
            var number = stored?.Number ?? db.ExecuteScalar<int>("SELECT coalesce(max(number),0)+1 FROM purchase_order", transaction: tx);
            var record = ReadSuppliers(db, tx).FirstOrDefault(item => item.Name.Equals(supplier, StringComparison.OrdinalIgnoreCase));
            if (record is null) Insert(db, tx, record = new(Guid.NewGuid().ToString("D"), supplier, "", "", "", "", ""));
            saved = order with { Id = id, Number = number, Supplier = record.Name, SupplierId = record.Id, ProjectCode = order.ProjectCode.Trim(),
                Status = "Draft", Version = (stored?.Version ?? 0) + 1 };
            db.Execute("""
                INSERT INTO purchase_order (id,number,date,supplier,project,status,version,supplier_id)
                VALUES (@Id,@Number,@Date,@Supplier,@ProjectCode,@Status,@Version,@SupplierId)
                ON CONFLICT(id) DO UPDATE SET date=excluded.date, supplier=excluded.supplier, supplier_id=excluded.supplier_id, project=excluded.project, version=excluded.version
                """, saved, tx);
            db.Execute("DELETE FROM order_line WHERE order_id=@id", new { id }, tx);
            foreach (var line in saved.Lines)
                db.Execute("INSERT INTO order_line VALUES (@id,@ItemId,@quantity,@rate,'0')",
                    new { id, line.ItemId, quantity = Text(line.Quantity), rate = Text(line.Rate) }, tx);
        });
        return saved;
    }

    public void PlaceOrder(string orderId, long version) => ChangeStatus(orderId, version, "Ordered", "Draft");

    public void CancelOrder(string orderId, long version) => ChangeStatus(orderId, version, "Cancelled", "Draft", "Ordered");

    /// <summary>Receives part or all of an ordered item into a warehouse.</summary>
    public void Receive(string orderId, long version, string itemId, decimal quantity, string warehouseId, string date, string note)
    {
        _ = Schedule.Date(date);
        if (quantity <= 0) throw new ArgumentException("Enter a quantity above zero.");
        Write((db, tx) =>
        {
            var order = Current(db, tx, orderId, version);
            if (order.Status is not ("Ordered" or "Part received")) throw new ArgumentException("Place the order before receiving against it.");
            var line = order.Lines.FirstOrDefault(item => item.ItemId == itemId)
                ?? throw new ArgumentException("That item is not on the order.");
            if (quantity > line.Outstanding) throw new ArgumentException($"Only {line.Outstanding} is still to come on this order.");
            db.Execute("UPDATE order_line SET received=@received WHERE order_id=@orderId AND item_id=@itemId",
                new { received = Text(line.Received + quantity), orderId, itemId }, tx);
            var complete = order.Lines.All(item => item.Outstanding == (item.ItemId == itemId ? quantity : 0));
            db.Execute("UPDATE purchase_order SET status=@status, version=version+1 WHERE id=@orderId",
                new { status = complete ? "Received" : "Part received", orderId }, tx);
            Add(db, tx, new(date, warehouseId, itemId, quantity, "Receipt", order.Reference, order.ProjectCode, note.Trim())
                { Rate = line.Rate });
        });
    }

    public void Issue(string warehouseId, string itemId, decimal quantity, string date, string projectCode, string note)
    {
        _ = Schedule.Date(date);
        if (quantity <= 0) throw new ArgumentException("Enter a quantity above zero.");
        Write((db, tx) =>
        {
            Require(db, tx, warehouseId, itemId, quantity);
            Add(db, tx, new(date, warehouseId, itemId, -quantity, "Issue", "", projectCode.Trim(), note.Trim()));
        });
    }

    public void Transfer(string fromWarehouseId, string toWarehouseId, string itemId, decimal quantity, string date, string note)
    {
        _ = Schedule.Date(date);
        if (quantity <= 0) throw new ArgumentException("Enter a quantity above zero.");
        if (fromWarehouseId == toWarehouseId) throw new ArgumentException("Choose two different warehouses.");
        Write((db, tx) =>
        {
            Require(db, tx, fromWarehouseId, itemId, quantity);
            Add(db, tx, new(date, fromWarehouseId, itemId, -quantity, "Transfer", "", "", note.Trim()));
            Add(db, tx, new(date, toWarehouseId, itemId, quantity, "Transfer", "", "", note.Trim()));
        });
    }

    /// <summary>
    /// Corrects stock to what was counted. A reason is required. <paramref name="rate"/> gives the cost of stock found or
    /// brought in without an order; left out, it takes the average of what is held.
    /// </summary>
    public void Adjust(string warehouseId, string itemId, decimal counted, string date, string reason, decimal? rate = null)
    {
        if (rate < 0) throw new ArgumentException("Enter a rate of zero or more.");
        _ = Schedule.Date(date);
        if (counted < 0) throw new ArgumentException("Counted stock cannot be below zero.");
        var why = Required(reason, "the reason for the adjustment");
        Write((db, tx) =>
        {
            var difference = counted - Held(db, tx, warehouseId, itemId);
            if (difference == 0) throw new ArgumentException("The counted quantity matches the stock.");
            if (difference < 0 && rate is not null) throw new ArgumentException("Leave the rate empty when the count is below the stock.");
            Add(db, tx, new(date, warehouseId, itemId, difference, "Adjustment", "", "", why) { Rate = rate });
        });
    }

    private void ChangeStatus(string orderId, long version, string status, params string[] from) => Write((db, tx) =>
    {
        var order = Current(db, tx, orderId, version);
        if (!from.Contains(order.Status)) throw new ArgumentException($"An order that is {order.Status.ToLowerInvariant()} cannot be changed this way.");
        db.Execute("UPDATE purchase_order SET status=@status, version=version+1 WHERE id=@orderId", new { status, orderId }, tx);
    });

    private static PurchaseOrder Current(SqliteConnection db, SqliteTransaction tx, string id, long version) =>
        ReadOrders(db, tx).FirstOrDefault(order => order.Id == id && order.Version == version)
            ?? throw new InvalidOperationException("This order changed. Reopen it and try again.");

    private static PurchaseOrder[] ReadOrders(SqliteConnection db, SqliteTransaction? tx)
    {
        var lines = db.Query<(string Order, string Item, string Quantity, string Rate, string Received)>(
                "SELECT order_id, item_id, quantity, rate, received FROM order_line ORDER BY rowid", transaction: tx)
            .ToLookup(row => row.Order, row => new OrderLine(row.Item, Parse(row.Quantity), Parse(row.Rate)) { Received = Parse(row.Received) });
        return db.Query<(string Id, long Number, string Date, string Supplier, string Project, string Status, long Version, string SupplierId)>(
                "SELECT id, number, date, supplier, project, status, version, supplier_id FROM purchase_order ORDER BY number DESC", transaction: tx)
            .Select(row => new PurchaseOrder(row.Id, (int)row.Number, row.Date, row.Supplier, row.Project, row.Status, row.Version,
                lines[row.Id].ToArray()) { SupplierId = row.SupplierId }).ToArray();
    }

    private static Supplier[] ReadSuppliers(SqliteConnection db) => ReadSuppliers(db, null);

    private static Supplier[] ReadSuppliers(SqliteConnection db, SqliteTransaction? tx) => db.Query<Supplier>("""
        SELECT id Id, name Name, contact Contact, phone Phone, email Email, address Address, gstin Gstin FROM supplier ORDER BY name
        """, transaction: tx).ToArray();

    private static void Insert(SqliteConnection db, SqliteTransaction tx, Supplier supplier) =>
        db.Execute("INSERT INTO supplier VALUES (@Id,@Name,@Contact,@Phone,@Email,@Address,@Gstin)", supplier, tx);

    private static void RequireNewName(SqliteConnection db, SqliteTransaction tx, Supplier supplier)
    {
        if (db.ExecuteScalar<int>("SELECT count(*) FROM supplier WHERE name=@Name AND id<>@Id", supplier, tx) > 0)
            throw new ArgumentException("A supplier with that name already exists.");
    }

    private static Supplier Checked(Supplier supplier) => new(supplier.Id, Required(supplier.Name, "the supplier name"),
        supplier.Contact.Trim(), supplier.Phone.Trim(), supplier.Email.Trim(), supplier.Address.Trim(), supplier.Gstin.Trim().ToUpperInvariant());

    private static StockMovement[] ReadMovements(SqliteConnection db, SqliteTransaction? tx) =>
        db.Query<(string Date, string Warehouse, string Item, string Quantity, string Kind, string Reference, string Project, string Note, string Rate)>(
                "SELECT date, warehouse_id, item_id, quantity, kind, reference, project, note, rate FROM movement ORDER BY id DESC", transaction: tx)
            .Select(row => new StockMovement(row.Date, row.Warehouse, row.Item, Parse(row.Quantity), row.Kind, row.Reference, row.Project, row.Note)
                { Rate = row.Rate.Length == 0 ? null : Parse(row.Rate) }).ToArray();

    private static decimal Held(SqliteConnection db, SqliteTransaction tx, string warehouseId, string itemId) =>
        db.Query<string>("SELECT quantity FROM movement WHERE warehouse_id=@warehouseId AND item_id=@itemId",
            new { warehouseId, itemId }, tx).Sum(Parse);

    private static void Require(SqliteConnection db, SqliteTransaction tx, string warehouseId, string itemId, decimal quantity)
    {
        var held = Held(db, tx, warehouseId, itemId);
        if (quantity > held) throw new ArgumentException($"Only {held} is in that warehouse.");
    }

    private static void Add(SqliteConnection db, SqliteTransaction tx, StockMovement move) => db.Execute("""
        INSERT INTO movement (date,warehouse_id,item_id,quantity,kind,reference,project,note,rate)
        VALUES (@Date,@WarehouseId,@ItemId,@quantity,@Kind,@Reference,@ProjectCode,@Note,@rate)
        """, new { move.Date, move.WarehouseId, move.ItemId, quantity = Text(move.Quantity), move.Kind, move.Reference, move.ProjectCode, move.Note,
            rate = move.Rate is decimal rate ? Text(rate) : "" }, tx);

    private static string Required(string value, string what) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"Enter {what}.") : value.Trim();

    private static string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static decimal Parse(string value) => decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = mode, Pooling = false, ForeignKeys = true }.ToString());
        db.Open();
        var version = db.ExecuteScalar<long>("PRAGMA user_version");
        if (version > Version)
        {
            db.Dispose();
            throw new InvalidDataException("These stores were saved by a newer ARTO. Update ARTO to open them.");
        }
        if (version is > 0 and < Version)
        {
            try { UpgradeFrom(db, version); }
            catch { db.Dispose(); throw; }
        }
        return db;
    }

    private void UpgradeFrom(SqliteConnection db, long version)
    {
        using (var backup = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = $"{path}.v{version}.{Guid.NewGuid():N}.bak", Pooling = false }.ToString()))
        {
            backup.Open();
            db.BackupDatabase(backup);
        }
        using var tx = db.BeginTransaction();
        // Another PC or window may have upgraded the file since it was opened.
        if (db.ExecuteScalar<long>("PRAGMA user_version", transaction: tx) == version)
            db.Execute(Upgrade + $"PRAGMA user_version = {Version};", transaction: tx);
        tx.Commit();
    }

    // Looking at the stores does not create the file.
    private T Read<T>(Func<SqliteConnection, T> query, T empty)
    {
        if (!File.Exists(path)) return empty;
        using var db = Open(SqliteOpenMode.ReadWrite);
        return db.ExecuteScalar<long>("PRAGMA user_version") == 0 ? empty : query(db);
    }

    private void Write(Action<SqliteConnection, SqliteTransaction> change)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var db = Open(SqliteOpenMode.ReadWriteCreate);
        using var tx = db.BeginTransaction();
        if (db.ExecuteScalar<long>("PRAGMA user_version", transaction: tx) == 0)
            db.Execute(Schema + Upgrade + $"PRAGMA user_version = {Version};", transaction: tx);
        change(db, tx);
        tx.Commit();
    }
}
