using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>Reads one of the app's own JSON files, naming the file when it is damaged so the user can repair or replace it.</summary>
internal static class JsonData
{
    public static T Read<T>(string path, string what) where T : class
    {
        var damaged = $"The {what} file is damaged and was left as it is: {path}";
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? throw new InvalidDataException(damaged); }
        catch (JsonException error) { throw new InvalidDataException(damaged, error); }
    }
}
