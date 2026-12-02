namespace Esti.Application;

public sealed record RecentProject(string Path, string ProjectId, string Name);

public interface IProjectHistory
{
    bool RememberProjects { get; }
    IReadOnlyList<RecentProject> ReadRecent();
    void SetRememberProjects(bool enabled);
    void Record(RecentProject project, string? previousPath = null);
    void Archive(string path);
}
