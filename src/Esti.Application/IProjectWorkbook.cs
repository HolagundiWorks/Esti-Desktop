using Esti.Domain;

namespace Esti.Application;

public sealed record WorkbookView(Project Project, IReadOnlyList<Estimate> Estimates, IReadOnlyList<WorkDefinition> Resources);

public sealed record MapperState(long Version, MapperGraph Graph);

/// <summary>Items a mapped item brings into an estimate, or takes out, together with saving the mapper.</summary>
public sealed record MapperItemChange(IReadOnlyList<DraftItem> Add, IReadOnlyList<WorkDefinition> Pins, IReadOnlyList<string> RemoveEmpty);

public interface IProjectWorkbook
{
    Project Create(string path, ProjectDetails details);
    Project Open(string path);
    WorkbookView OpenReadOnly(string path);
    void PinResource(string path, string projectId, WorkDefinition resource);
    void PinResources(string path, string projectId, IReadOnlyList<WorkDefinition> resources);
    Project Save(string path, Project project);
    IReadOnlyList<Estimate> ListEstimates(string path, string projectId);
    Estimate CreateEstimate(string path, string projectId, EstimateDetails details);
    Estimate CreateEstimateFromSpecifications(string path, Project project, EstimateDetails details);
    Estimate CreateEstimateFromElements(string path, Project project, EstimateDetails details,
        IReadOnlyList<ElementDraftDecision>? decisions = null);
    CadPushChanges PreviewCadPush(string path, Project project, CadTakeoffBatch batch);
    Estimate ApplyCadPush(string path, Project project, CadTakeoffBatch batch);
    ProjectSyncResult SyncProject(string path, Project project);
    Estimate CreateEstimateFromCadTakeoff(string path, Project project, EstimateDetails details, CadTakeoffBatch batch);
    Estimate SaveEstimate(string path, Estimate estimate);
    DraftEstimate ReadDraft(string path, string projectId, string estimateId);
    /// <summary>The estimate's quantity mapper; an empty graph at version 0 when none is saved.</summary>
    MapperState ReadMapper(string path, string projectId, string estimateId);
    /// <summary>Saves the mapper and writes its quantities into the draft, refusing approved or stale data.</summary>
    DraftEstimate SaveMapper(string path, string projectId, string estimateId, MapperGraph graph, long mapperVersion, long draftVersion,
        MapperItemChange? change = null);
    /// <summary>True when any estimate's mapper sends a quantity to an item.</summary>
    bool HasMappedQuantities(string path);
    DraftEstimate SaveDraft(string path, string projectId, string estimateId, DraftEstimate draft);
    IReadOnlyList<TenderRecord> ReadTenders(string path, string projectId);
    TenderRecord SaveTender(string path, string projectId, TenderRecord tender);
    ApprovedEstimate Approve(string path, string projectId, string estimateId, long version, string approver);
    IReadOnlyList<ApprovedEstimate> ReadApprovals(string path, string projectId, string estimateId);
    void StartNextRevision(string path, string projectId, string estimateId, long version);
    IReadOnlyList<DrawingEntry> ListDrawings(string path);
    DrawingEntry AddDrawing(string path, string projectId, string number, string label, string sourcePath);
    byte[] ReadDrawing(string path, string drawingId);
    void CopySnapshot(string sourcePath, string destinationPath);
    void Duplicate(string sourcePath, string destinationPath, Project project);
    IReadOnlyList<AgreementSchedule> ReadAgreements(string path, string projectId);
    AgreementSchedule SaveAgreement(string path, string projectId, AgreementSchedule agreement, bool freeze, bool beginRevision = false);
    IReadOnlyList<RaBill> ReadBills(string path, string projectId);
    RaBill CreateBill(string path, string projectId, string contractor, string billDate);
    RaBill SaveBill(string path, string projectId, RaBill bill);
    RaBill FinaliseBill(string path, string projectId, RaBill bill, string certifiedBy);
    void DiscardBill(string path, string projectId, RaBill bill);
    AgreementSchedule BillAgreement(string path, string projectId, RaBill bill);
}
