using Esti.Domain;

namespace Esti.Application;

public interface IResourceLibrary
{
    IReadOnlyList<WorkDefinition> List(string codePrefix = "", string catalogue = "");
    IReadOnlyList<string> CatalogueCodes(string catalogue, string edition);
    void Import(SorPreview preview, CancellationToken token);
    WorkDefinition Publish(WorkDefinition draft);
}
