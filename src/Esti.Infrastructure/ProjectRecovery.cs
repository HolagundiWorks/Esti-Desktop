using System.Security.Cryptography;
using System.Text;
using Esti.Application;

namespace Esti.Infrastructure;

public sealed class ProjectRecovery(IProjectWorkbook workbook, string directory)
{
    public string Capture(string source, string projectId)
    {
        Directory.CreateDirectory(directory);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(projectId))).ToLowerInvariant();
        var target = Path.Combine(directory, $"{key}.estibak");
        var pending = Path.Combine(directory, $"{Guid.NewGuid():N}.esti-tmp");
        try
        {
            workbook.CopySnapshot(source, pending);
            File.Move(pending, target, overwrite: true);
            return target;
        }
        finally
        {
            if (File.Exists(pending)) File.Delete(pending);
        }
    }
}
