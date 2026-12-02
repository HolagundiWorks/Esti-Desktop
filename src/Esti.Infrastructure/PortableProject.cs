using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Esti.Application;

namespace Esti.Infrastructure;

public static class PortableProject
{
    private const long Limit = 512L * 1024 * 1024;
    private const string Payload = "workbook.esti";
    private sealed record Manifest(int Format, string ProjectId, string Hash, long Bytes);

    public static void Export(IProjectWorkbook store, string source, string output)
    {
        var destination = Path.GetFullPath(output);
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".esti-{Guid.NewGuid():N}.tmp");
        using var workspace = new Scratch();
        try
        {
            store.CopySnapshot(source, workspace.Workbook);
            using var workbook = File.OpenRead(workspace.Workbook);
            if (workbook.Length > Limit) throw new InvalidDataException("Portable workbooks are limited to 512 MiB.");
            var manifest = new Manifest(1,store.OpenReadOnly(workspace.Workbook).Project.Id,
                Convert.ToHexString(SHA256.HashData(workbook)),workbook.Length);
            workbook.Position = 0;
            using (var file = File.Open(temporary,FileMode.CreateNew))
            using (var archive = new ZipArchive(file,ZipArchiveMode.Create))
            {
                using (var header = archive.CreateEntry("manifest.json").Open()) JsonSerializer.Serialize(header,manifest);
                using var content = archive.CreateEntry(Payload).Open();
                workbook.CopyTo(content);
            }
            File.Move(temporary,destination);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static void Restore(IProjectWorkbook store, string package, string destination)
    {
        if (new FileInfo(package).Length > Limit + 1024 * 1024)
            throw new InvalidDataException("Portable project packages exceed the supported file size.");
        using var workspace = new Scratch();
        using var archive = ZipFile.OpenRead(package);
        if (archive.Entries.Count != 2 || archive.GetEntry("manifest.json") is not { Length: > 0 and <= 4096 } header ||
            archive.GetEntry(Payload) is not { } content)
            throw new InvalidDataException("Invalid ESTI project package layout.");
        Manifest manifest;
        try
        {
            using var stream = header.Open();
            var data = new byte[(int)header.Length];
            stream.ReadExactly(data);
            if (stream.ReadByte() != -1) throw new InvalidDataException("Manifest exceeds its declared size.");
            manifest = JsonSerializer.Deserialize<Manifest>(data) ?? throw new InvalidDataException("Project manifest is missing.");
        }
        catch (JsonException error) { throw new InvalidDataException("Invalid ESTI project manifest.",error); }
        if (manifest.Format != 1 || manifest.Bytes is <= 0 or > Limit || manifest.Bytes != content.Length)
            throw new InvalidDataException("The workbook length or package version is unsupported.");
        using (var input = content.Open())
        using (var output = File.Open(workspace.Workbook,FileMode.CreateNew))
        {
            var buffer = new byte[64*1024];
            long remaining = manifest.Bytes;
            while (remaining > 0)
            {
                var count = input.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));
                if (count == 0) throw new InvalidDataException("Workbook payload is incomplete.");
                remaining -= count;
                output.Write(buffer,0,count);
            }
            if (input.ReadByte() != -1) throw new InvalidDataException("Workbook payload exceeds its declared size.");
        }
        using (var workbook = File.OpenRead(workspace.Workbook))
            if (Convert.ToHexString(SHA256.HashData(workbook)) != manifest.Hash)
                throw new InvalidDataException("Workbook package failed its SHA-256 check.");
        if (store.OpenReadOnly(workspace.Workbook).Project.Id != manifest.ProjectId)
            throw new InvalidDataException("Workbook identity does not match the manifest.");
        store.CopySnapshot(workspace.Workbook,destination);
    }

    private sealed class Scratch : IDisposable
    {
        private readonly string directory = Directory.CreateTempSubdirectory("esti-exchange-").FullName;
        public string Workbook => Path.Combine(directory,Payload);
        public void Dispose() { File.Delete(Workbook); Directory.Delete(directory); }
    }
}
