using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The tender file sent to bidders (.estitender) and the bid file they return (.estibid). The bid carries its tender,
/// so a bidder can reopen a saved bid on its own.</summary>
public static class TenderFiles
{
    public const string TenderExtension = ".estitender";
    public const string BidExtension = ".estibid";
    public const long MaximumBytes = 16 * 1024 * 1024;

    private sealed record TenderFile(string Format, TenderPackage Tender);
    private sealed record BidFile(string Format, TenderPackage Tender, TenderBid Bid);

    public static void WriteTender(string path, TenderPackage tender) => Write(path, new TenderFile("esti-tender-1", tender));
    public static void WriteBid(string path, TenderPackage tender, TenderBid bid) => Write(path, new BidFile("esti-bid-1", tender, bid));

    public static TenderPackage ReadTender(string path)
    {
        var file = Read<TenderFile>(path);
        return file.Format == "esti-tender-1" ? Checked(file.Tender) : throw new InvalidDataException("This is not an ESTI tender file.");
    }

    public static (TenderPackage Tender, TenderBid Bid) ReadBid(string path)
    {
        var file = Read<BidFile>(path);
        if (file.Format != "esti-bid-1" || file.Bid?.Lines is null) throw new InvalidDataException("This is not an ESTI bid file.");
        return (Checked(file.Tender), file.Bid);
    }

    private static TenderPackage Checked(TenderPackage? tender) =>
        tender?.Items is { Count: > 0 and <= TenderBid.MaximumLines } items && !string.IsNullOrWhiteSpace(tender.TenderId)
        && items.All(item => item?.Sheet?.Rows is not null && item.Unit is not null && item.Specification is not null)
        && items.Select(item => item.Sheet.Id).Distinct().Count() == items.Count
            ? tender : throw new InvalidDataException("The tender in this file is damaged.");

    private static T Read<T>(string path) where T : class
    {
        if (new FileInfo(path).Length > MaximumBytes) throw new InvalidDataException("The file exceeds 16 MiB.");
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path)) ?? throw new InvalidDataException("The file is empty.");
        }
        catch (JsonException error) { throw new InvalidDataException("The file is not a readable ESTI tender or bid.", error); }
    }

    private static void Write<T>(string path, T value)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(value));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
