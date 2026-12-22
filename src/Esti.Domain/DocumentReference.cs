namespace Esti.Domain;

/// <summary>
/// The reference printed on a shared document and used in its file name: the project code that ESTI and ESTI-Builder share,
/// then what the document is and its version, for example PRJ-00001-TDR-R1.
/// </summary>
public static class DocumentReference
{
    public static string For(string projectCode, params string[] parts) =>
        string.Join("-", parts.Prepend(projectCode).Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));
}
