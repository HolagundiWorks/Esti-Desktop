using Dapper;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

public sealed partial class SqliteProjectWorkbook : IProjectWorkbook
{
    // SQLite application file identifier "ESTI".
    private const int ApplicationId = 0x45535449;
    // 12 adds the profile's sync link and drawing standards, which an earlier version would drop on saving.
    private const int SchemaVersion = 12;
    private const string EstimateSchema = """
        CREATE TABLE estimate (
            id TEXT PRIMARY KEY,
            project_id TEXT NOT NULL REFERENCES project(id),
            name TEXT NOT NULL CHECK (length(trim(name)) > 0),
            type INTEGER NOT NULL CHECK (type BETWEEN 1 AND 9),
            purpose TEXT NOT NULL,
            version INTEGER NOT NULL CHECK (version > 0)
        ) STRICT;
        CREATE INDEX estimate_project_id ON estimate(project_id);
        """;

    public Project Create(string path, ProjectDetails details)
    {
        var project = new Project(Guid.NewGuid().ToString("D"), details.Validated(), 1);
        using (File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            // Reserve a new path so an existing workbook cannot be overwritten.
        }

        try
        {
            using var connection = Connect(path, SqliteOpenMode.ReadWrite);
            using var transaction = connection.BeginTransaction();
            connection.Execute($"""
                CREATE TABLE project (
                    singleton INTEGER PRIMARY KEY CHECK (singleton = 1),
                    id TEXT NOT NULL UNIQUE,
                    number TEXT NOT NULL,
                    name TEXT NOT NULL CHECK (length(trim(name)) > 0),
                    location TEXT NOT NULL,
                    client TEXT NOT NULL,
                    version INTEGER NOT NULL CHECK (version > 0)
                ) STRICT;
                PRAGMA application_id = {ApplicationId};
                """, transaction: transaction);
            ApplySchema(connection, transaction, 1);
            connection.Execute("""
                INSERT INTO project (singleton, id, number, name, location, client, version)
                VALUES (1, @Id, @Number, @Name, @Location, @Client, @Version);
                """, Parameters(project), transaction);
            SaveProfile(connection, transaction, project.Details.Profile);
            transaction.Commit();
            return project;
        }
        catch
        {
            // The database reserved above is ours. Preserve the original error if cleanup fails.
            DeleteIncompleteFile(path);
            throw;
        }
    }

    public Project Open(string path)
    {
        Project project;
        int version;
        using (var connection = Connect(path, SqliteOpenMode.ReadOnly))
        using (var transaction = connection.BeginTransaction(deferred: true))
        {
            version = ReadSchemaVersion(connection, transaction);
            project = ReadProject(connection, transaction);
        }

        if (version < SchemaVersion)
        {
            Upgrade(path);
            return Open(path);
        }

        return project;
    }

    private static Project ReadProject(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (connection.ExecuteScalar<string>("PRAGMA quick_check;", transaction: transaction) != "ok")
            throw new InvalidDataException("The ARTO project failed its integrity check.");

        var row = connection.QuerySingleOrDefault<ProjectRow>("""
            SELECT id, number, name, location, client, version FROM project WHERE singleton = 1;
            """, transaction: transaction);
        if (row is null)
            throw new InvalidDataException("The ARTO file has no project record.");

        var profile = ReadSchemaVersion(connection, transaction) < 7 ? null :
            connection.ExecuteScalar<string>("SELECT payload FROM project_profile WHERE singleton=1",transaction: transaction);
        var details = new ProjectDetails(row.Number,row.Name,row.Location,row.Client)
        { Profile = profile is null ? new() : Stored<ProjectProfile>(profile, "profile") };
        return new Project(row.Id,details,row.Version);
    }

    /// <summary>
    /// Reads a JSON payload stored in the workbook. A damaged payload (malformed, or the literal null) is reported as
    /// a damaged project rather than surfacing later as a null reference.
    /// </summary>
    internal static T Stored<T>(string? payload, string what) where T : class
    {
        try
        {
            return payload is null ? throw new InvalidDataException($"The project's {what} is missing.")
                : JsonSerializer.Deserialize<T>(payload) ?? throw new InvalidDataException($"The project's {what} is damaged.");
        }
        catch (JsonException error) { throw new InvalidDataException($"The project's {what} is damaged.", error); }
    }

    private static void SaveProfile(SqliteConnection db, SqliteTransaction tx, ProjectProfile profile) =>
        db.Execute("""
            INSERT INTO project_profile VALUES (1,@payload)
            ON CONFLICT(singleton) DO UPDATE SET payload=excluded.payload
            """,new { payload = JsonSerializer.Serialize(profile) },tx);

    public WorkbookView OpenReadOnly(string path)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = connection.BeginTransaction(deferred: true);
        var version = ReadSchemaVersion(connection, transaction);
        var project = ReadProject(connection, transaction);
        return new WorkbookView(project, version == 1 ? [] : ReadEstimates(connection, transaction, project.Id),
            version < 3 ? [] : connection.Query<WorkDefinition>("SELECT * FROM resource_snapshot ORDER BY name, id, version",
                transaction: transaction).AsList());
    }

    public void PinResource(string path, string projectId, WorkDefinition resource)
        => SaveResourcePins(path,projectId,[resource]);

    public void PinResources(string path, string projectId, IReadOnlyList<WorkDefinition> resources)
    {
        DefinitionExchange.ValidateResources(resources);
        SaveResourcePins(path,projectId,resources);
    }

    private static void SaveResourcePins(string path, string projectId, IReadOnlyList<WorkDefinition> resources)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        if (connection.ExecuteScalar<string>("SELECT id FROM project", transaction: transaction) != projectId)
            throw new InvalidOperationException("The workbook has changed. Reopen it before pinning resources.");
        InsertResourcePins(connection, transaction, resources);
        transaction.Commit();
    }

    private static void InsertResourcePins(SqliteConnection connection, SqliteTransaction transaction,
        IReadOnlyList<WorkDefinition> resources)
    {
        foreach (var resource in resources)
        {
            if (connection.Execute($"INSERT INTO resource_snapshot VALUES {SqliteResourceLibrary.Values} ON CONFLICT(id,version) DO NOTHING",
                    resource, transaction) != 0) continue;
            if (connection.QuerySingle<WorkDefinition>("SELECT * FROM resource_snapshot WHERE id=@Id AND version=@Version",
                    resource,transaction) != resource)
                throw new InvalidDataException("A resource ID and version already exists with different data.");
        }
    }

    public Project Save(string path, Project project)
    {
        project = project with { Details = project.Details.Validated() };
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        var savedProfile = connection.ExecuteScalar<string>(
            "SELECT payload FROM project_profile WHERE singleton=1", transaction: transaction);
        var existingProfile = savedProfile is null ? new ProjectProfile() : Stored<ProjectProfile>(savedProfile, "profile");
        var updatedProfile = project.Details.Profile;
        if (existingProfile.SpecificationsFrozenAt is not null &&
            (updatedProfile.SpecificationsFrozenAt != existingProfile.SpecificationsFrozenAt ||
                JsonSerializer.Serialize(updatedProfile.Specifications) != JsonSerializer.Serialize(existingProfile.Specifications)))
            throw new InvalidOperationException("The project's frozen specifications cannot be changed.");
        if (existingProfile.SpecificationsFrozenAt is null && updatedProfile.SpecificationsFrozenAt is not null)
            _ = BuildSpecifiedDraft(project);
        if (existingProfile.UnitSystem.Length > 0 && updatedProfile.UnitSystem != existingProfile.UnitSystem)
            throw new InvalidOperationException("The project's units are fixed once chosen.");
        var rows = connection.Execute("""
            UPDATE project
            SET number = @Number, name = @Name, location = @Location, client = @Client,
                version = version + 1
            WHERE singleton = 1 AND id = @Id AND version = @Version;
            """, Parameters(project), transaction);
        if (rows != 1)
            throw new InvalidOperationException("The project file changed on disk. Reopen it before saving again.");

        SaveProfile(connection, transaction, project.Details.Profile);
        transaction.Commit();
        return project with { Version = project.Version + 1 };
    }

    public IReadOnlyList<Estimate> ListEstimates(string path, string projectId)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = connection.BeginTransaction(deferred: true);
        RequireCurrentSchema(connection, transaction);
        return ReadEstimates(connection, transaction, projectId);
    }

    private static IReadOnlyList<Estimate> ReadEstimates(SqliteConnection connection, SqliteTransaction transaction,
        string projectId)
    {
        return connection.Query<EstimateRow>("""
            SELECT id, project_id AS ProjectId, name, type, purpose, version
            FROM estimate WHERE project_id = @projectId
            ORDER BY name COLLATE NOCASE, id;
            """, new { projectId }, transaction).Select(row => new Estimate(row.Id, row.ProjectId,
                new EstimateDetails(row.Name, (EstimateType)row.Type, row.Purpose), row.Version)).ToArray();
    }

    public Estimate CreateEstimate(string path, string projectId, EstimateDetails details)
        => CreateEstimate(path, projectId, details, expectedProjectVersion: null);

    public Estimate CreateEstimateFromSpecifications(string path, Project project, EstimateDetails details)
        => CreateEstimate(path, project.Id, details, project.Version);

    public Estimate CreateEstimateFromElements(string path, Project project, EstimateDetails details,
        IReadOnlyList<ElementDraftDecision>? decisions = null)
        => CreateEstimate(path, project.Id, details, project.Version, fromElements: true, decisions: decisions);

    public Estimate CreateEstimateFromCadTakeoff(string path, Project project, EstimateDetails details, CadTakeoffBatch batch)
        => CreateEstimate(path, project.Id, details, project.Version, cadTakeoff: batch);

    private Estimate CreateEstimate(string path, string projectId, EstimateDetails details, long? expectedProjectVersion,
        bool fromElements = false, CadTakeoffBatch? cadTakeoff = null, IReadOnlyList<ElementDraftDecision>? decisions = null)
    {
        var estimate = new Estimate(Guid.NewGuid().ToString("D"), projectId, details.Validated(), 1);
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        DraftItem[] items = [];
        if (expectedProjectVersion is not null)
        {
            var owner = ReadProject(connection, transaction);
            if (owner.Id != projectId || owner.Version != expectedProjectVersion)
                throw new InvalidOperationException("The project changed on disk. Reopen it before creating the estimate.");
            if (cadTakeoff is not null)
            {
                items = CadTakeoffCsv.CreateItems(cadTakeoff);
                var profile = owner.Details.Profile;
                var imports = profile.CadTakeoffImports ?? [];
                if (imports.Contains(cadTakeoff.ContentHash, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidOperationException("This CAD takeoff file was already imported into the project.");
                if (imports.Count >= 10_000) throw new InvalidOperationException("The project has reached its CAD import limit.");
                var drawings = profile.CadTakeoffDrawings ?? [];
                var drawing = cadTakeoff.DrawingId.ToString("D");
                SaveProfile(connection, transaction, profile with
                {
                    CadTakeoffImports = imports.Append(cadTakeoff.ContentHash).ToArray(),
                    CadTakeoffDrawings = drawings.Contains(drawing, StringComparer.OrdinalIgnoreCase) ? drawings : drawings.Append(drawing).ToArray()
                });
                connection.Execute("UPDATE project SET version = version + 1 WHERE singleton = 1", transaction: transaction);
            }
            else
            {
                var draft = fromElements ? ElementEstimateDraft.Build(owner, decisions) : BuildSpecifiedDraft(owner);
                if (fromElements)
                    ValidateEvidence(connection, transaction, draft.Items.Select(item => item.SourceDrawing).OfType<DrawingEvidence>(), requireCurrent: true);
                InsertResourcePins(connection, transaction, draft.Resources);
                items = draft.Items;
            }
        }
        connection.Execute("""
            INSERT INTO estimate (id, project_id, name, type, purpose, version)
            VALUES (@Id, @ProjectId, @Name, @Type, @Purpose, @Version);
            """, EstimateParameters(estimate), transaction);
        connection.Execute("INSERT INTO estimate_draft VALUES (@Id,0,@payload)",
            new { estimate.Id, payload = JsonSerializer.Serialize(items) }, transaction);
        transaction.Commit();
        return estimate;
    }

    private static (WorkDefinition[] Resources, DraftItem[] Items) BuildSpecifiedDraft(Project project)
    {
        var profile = project.Details.Profile;
        var frozen = profile.SpecificationsFrozenAt
            ?? throw new InvalidOperationException("Freeze the project's specifications before creating an estimate.");
        var specifications = profile.EstimatableSpecifications();
        var resources = specifications.Select(spec => spec.CatalogueWork ?? new WorkDefinition(
            new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{project.Id}:{spec.SourceId}")).AsSpan(0, 16)).ToString("D"),
            1, string.Join(Environment.NewLine, spec.ParentSpecifications.Append(spec.Specification)), spec.Unit,
            "Project specifications", "", $"{spec.Source} · {spec.SourceId}", "Project specification snapshot", frozen.ToString("O"))
            { Code = spec.Code, OriginalUnit = spec.Unit }).ToArray();
        DefinitionExchange.ValidateResources(resources);
        var items = specifications.Select((spec, index) => new DraftItem(Guid.NewGuid().ToString("N"), "", spec.Category,
            spec.Specification, MeasurementTemplate.Suggest(spec.Unit,
                string.Join(" ", spec.ParentSpecifications.Append(spec.Specification))).Key,
            resources[index].Id, resources[index].Version, [])).ToArray();
        return (resources, items);
    }

    public Estimate SaveEstimate(string path, Estimate estimate)
    {
        estimate = estimate with { Details = estimate.Details.Validated() };
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        RequireCurrentSchema(connection, transaction);
        var rows = connection.Execute("""
            UPDATE estimate SET name = @Name, type = @Type, purpose = @Purpose, version = version + 1
            WHERE id = @Id AND project_id = @ProjectId AND version = @Version;
            """, EstimateParameters(estimate), transaction);
        if (rows != 1)
            throw new InvalidOperationException("The estimate changed on disk. Reopen the project before saving it again.");

        transaction.Commit();
        return estimate with { Version = estimate.Version + 1 };
    }

    public DraftEstimate ReadDraft(string path, string projectId, string estimateId)
    {
        using var db = Connect(path, SqliteOpenMode.ReadOnly);
        using var transaction = db.BeginTransaction(deferred: true);
        var schema = ReadSchemaVersion(db, transaction);
        RequireEstimate(db, transaction, projectId, estimateId);
        if (schema < 5) return new DraftEstimate(0, []);
        var row = db.QuerySingle<DraftRow>("SELECT version, payload FROM estimate_draft WHERE estimate_id=@estimateId",
            new { estimateId }, transaction);
        try
        {
            var draft = new DraftEstimate(row.Version, JsonSerializer.Deserialize<DraftItem[]>(row.Payload)
                ?? throw new InvalidDataException("The draft does not contain a valid item register."));
            return schema < 6 ? draft : ReadDraftState(db, transaction, estimateId, draft);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The draft does not contain a valid item register.", error);
        }
    }

    public DraftEstimate SaveDraft(string path, string projectId, string estimateId, DraftEstimate draft)
    {
        using var db = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = db.BeginTransaction();
        RequireCurrentSchema(db, transaction);
        RequireEstimate(db, transaction, projectId, estimateId);
        var current = ReadDraftState(db, transaction, estimateId, draft);
        if (current.Approved || current.RevisionNumber != draft.RevisionNumber)
            throw new InvalidOperationException("This revision is approved or has changed. Open the current draft.");
        draft = draft with { Items = Calculated(ReadMapper(db, transaction, estimateId).Graph, draft.Items) };
        ValidateEvidence(db, transaction, draft);
        if (draft.Items.Select(item => item.Id).Distinct().Count() != draft.Items.Count)
            throw new ArgumentException("Draft item identifiers must be unique.");
        foreach (var item in draft.Items)
        {
            var template = MeasurementTemplate.Find(item.Template);
            if (item.TemplateVersion != MeasurementTemplate.Version)
                throw new ArgumentException("This measurement template version is unsupported.");
            var outputs = item.Rows.Count(row => row.AssemblyOutput);
            if (item.Assembly is { } graph)
            {
                var result = AssemblyCalculator.Evaluate(graph).Single(value => value.Id == graph.Output);
                if (outputs != 1 || result.Unit != template.Unit)
                    throw new ArgumentException("An assembly requires one generated row with a matching unit.");
            }
            else if (outputs != 0)
                throw new ArgumentException("A generated row requires an assembly.");
            if (string.IsNullOrWhiteSpace(item.Description)
                || item.Rows.Select(row => row.Id).Distinct().Count() != item.Rows.Count)
                throw new ArgumentException("Draft items need descriptions and unique item and row identifiers.");
            if (item.ResourceId is not null)
            {
                var unit = db.QuerySingleOrDefault<string>("SELECT unit FROM resource_snapshot WHERE id=@ResourceId AND version=@ResourceVersion",
                    item, transaction);
                if (unit is null || !MeasurementCalculator.Compatible(unit, template))
                    throw new ArgumentException("Select a pinned work item with a unit compatible with the template.");
            }
        }
        var updated = db.Execute("""
            UPDATE estimate_draft SET version=version+1, payload=@payload
            WHERE estimate_id=@estimateId AND version=@Version
            """, new { estimateId, draft.Version, payload = JsonSerializer.Serialize(draft.Items) }, transaction);
        if (updated != 1)
            throw new InvalidOperationException("The estimate draft changed on disk. Reopen it before editing again.");
        db.Execute("""
            INSERT INTO draft_policy VALUES (@estimateId,@policy)
            ON CONFLICT(estimate_id) DO UPDATE SET policy=excluded.policy
            """, new { estimateId, policy = JsonSerializer.Serialize(draft.PricingPolicy) }, transaction);
        transaction.Commit();
        return draft with { Version = draft.Version + 1 };
    }

    private static void RequireEstimate(SqliteConnection db, SqliteTransaction transaction, string projectId, string estimateId)
    {
        if (db.ExecuteScalar<long>("SELECT count(*) FROM estimate WHERE id=@estimateId AND project_id=@projectId",
                new { estimateId, projectId }, transaction) != 1)
            throw new InvalidOperationException("The selected estimate does not belong to this project.");
    }

    private sealed record DraftRow(long Version, string Payload);

    public void CopySnapshot(string sourcePath, string destinationPath)
        => CopyWorkbook(sourcePath, destinationPath, null);

    public void Duplicate(string sourcePath, string destinationPath, Project project)
        => CopyWorkbook(sourcePath, destinationPath, project with { Details = project.Details.Validated() });

    private static void CopyWorkbook(string sourcePath, string destinationPath, Project? duplicate)
    {
        var destination = Path.GetFullPath(destinationPath);
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $"{Guid.NewGuid():N}.esti-tmp");
        using (File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
        }

        try
        {
            using (var source = Connect(sourcePath, SqliteOpenMode.ReadOnly))
            using (var read = source.BeginTransaction(deferred: true))
            using (var copy = Connect(temporary, SqliteOpenMode.ReadWrite))
            {
                ReadSchemaVersion(source, read);
                ReadProject(source, read);
                source.BackupDatabase(copy);
                if (duplicate is not null)
                {
                    using var transaction = copy.BeginTransaction();
                    RequireCurrentSchema(copy, transaction);
                    var newId = Guid.NewGuid().ToString("D");
                    copy.Execute("PRAGMA defer_foreign_keys=ON", transaction: transaction);
                    var updated = copy.Execute("""
                        UPDATE project SET id=@newId, number=@Number, name=@Name, location=@Location,
                            client=@Client, version=1 WHERE id=@Id AND version=@Version
                        """, new { newId, duplicate.Id, duplicate.Version, duplicate.Details.Number,
                            duplicate.Details.Name, duplicate.Details.Location, duplicate.Details.Client }, transaction);
                    if (updated != 1)
                        throw new InvalidOperationException("The source project changed. Reopen it before duplicating.");
                    copy.Execute("UPDATE estimate SET project_id=@newId WHERE project_id=@Id",
                        new { newId, duplicate.Id }, transaction);
                    SaveProfile(copy,transaction,duplicate.Details.Profile);
                    transaction.Commit();
                }
            }

            File.Move(temporary, destination);
        }
        finally
        {
            DeleteIncompleteFile(temporary);
        }
    }

    private void Upgrade(string path)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction();
        var version = ReadSchemaVersion(connection, transaction);
        if (version == SchemaVersion)
            return;

        // The write reservation keeps the separate backup reader on the schema being upgraded.
        var backupName = $"{Path.GetFileNameWithoutExtension(path)}.schema{version}.{Guid.NewGuid():N}.estibak";
        CopySnapshot(path, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, backupName));
        ApplySchema(connection, transaction, version);
        transaction.Commit();
    }

    private static void ApplySchema(SqliteConnection connection, SqliteTransaction transaction, int fromVersion)
    {
        if (fromVersion == 1)
            connection.Execute(EstimateSchema, transaction: transaction);
        if (fromVersion < 3)
            connection.Execute($"CREATE TABLE resource_snapshot ({SqliteResourceLibrary.DefinitionColumns}) STRICT", transaction: transaction);
        if (fromVersion < 4)
            SqliteResourceLibrary.AddSorColumns(connection, transaction, "resource_snapshot");
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS estimate_draft (
                estimate_id TEXT PRIMARY KEY REFERENCES estimate(id),
                version INTEGER NOT NULL CHECK(version >= 0),
                payload TEXT NOT NULL CHECK(json_valid(payload))
            ) STRICT;
            INSERT OR IGNORE INTO estimate_draft SELECT id,0,'[]' FROM estimate;
            """, transaction: transaction);
        AddIssueSchema(connection, transaction);
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS project_profile (
                singleton INTEGER PRIMARY KEY CHECK(singleton=1),
                payload TEXT NOT NULL CHECK(json_valid(payload))
            ) STRICT;
            """,transaction: transaction);
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS agreement_schedule (
                contractor TEXT PRIMARY KEY COLLATE NOCASE CHECK(length(trim(contractor)) > 0),
                revision INTEGER NOT NULL CHECK(revision > 0),
                frozen_version TEXT UNIQUE,
                payload TEXT NOT NULL CHECK(json_valid(payload))
            ) STRICT;
            """, transaction: transaction);
        connection.Execute(BillSchema, transaction: transaction);
        connection.Execute(TenderSchema, transaction: transaction);
        connection.Execute(MapperSchema, transaction: transaction);
        connection.Execute($"PRAGMA user_version = {SchemaVersion};", transaction: transaction);
    }

    private static void DeleteIncompleteFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(path),
            Mode = mode,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 3
        }.ToString());

        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static int ReadSchemaVersion(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (connection.ExecuteScalar<int>("PRAGMA application_id;", transaction: transaction) != ApplicationId)
            throw new InvalidDataException("The selected file is not an ARTO project.");

        var version = connection.ExecuteScalar<int>("PRAGMA user_version;", transaction: transaction);
        if (version is < 1 or > SchemaVersion)
            throw new InvalidDataException($"This version of ARTO cannot open project schema {version}.");

        return version;
    }

    private static void RequireCurrentSchema(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (ReadSchemaVersion(connection, transaction) != SchemaVersion)
            throw new InvalidDataException("Open the project in ARTO before making changes to upgrade its schema.");
    }

    private static object Parameters(Project project) => new
    {
        project.Id,
        project.Details.Number,
        project.Details.Name,
        project.Details.Location,
        project.Details.Client,
        project.Version
    };

    private sealed record ProjectRow(string Id, string Number, string Name, string Location, string Client, long Version);

    private static object EstimateParameters(Estimate estimate) => new
    {
        estimate.Id,
        estimate.ProjectId,
        estimate.Details.Name,
        estimate.Details.Type,
        estimate.Details.Purpose,
        estimate.Version
    };

    private sealed record EstimateRow(string Id, string ProjectId, string Name, long Type, string Purpose, long Version);
}
