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

    // How a file arrived is this company's own note and does not travel on.
    /// <summary>A signed tender carries its issuer's public key, for which bids are encrypted.</summary>
    public static void WriteTender(string path, TenderPackage tender, CompanyKey? signer = null) =>
        Write(path, new TenderFile("esti-tender-1", tender with
        {
            FileSource = "", BidKey = signer is null ? "" : BidSealing.PublicKey(signer.Folder)
        }), signer);

    /// <summary>A bid on a tender that carries its issuer's key is signed and encrypted for that issuer.</summary>
    public static void WriteBid(string path, TenderPackage tender, TenderBid bid, CompanyKey? signer = null)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(
            new BidFile("esti-bid-1", tender with { FileSource = "" }, bid with { FileSource = "" }));
        if (tender.BidKey.Length > 0)
        {
            if (signer is null) throw new InvalidOperationException("This bid is encrypted for the issuer, so it must be signed.");
            content = BidSealing.Seal(content, tender.BidKey, signer.Signer);
            if (content.Length > MaximumBytes) throw new InvalidDataException("The bid exceeds 16 MiB.");
        }
        SignedFile.Write(path, content, signer);
    }

    public static TenderPackage ReadTender(string path) => ReadTender(path, out _);

    /// <summary>Reads a tender; <paramref name="signer"/> is null for an unsigned file.</summary>
    public static TenderPackage ReadTender(string path, out FileSigner? signer)
    {
        (var content, signer) = SignedFile.Read(path);
        var file = Read<TenderFile>(content);
        if (file.Format != "esti-tender-1") throw new InvalidDataException("This is not an ESTI tender file.");
        var tender = Checked(file.Tender);
        // Anyone could have put a key into an unsigned tender, so bids are never encrypted for one.
        return tender with { BidKey = signer is null ? "" : tender.BidKey ?? "" };
    }

    public static (TenderPackage Tender, TenderBid Bid) ReadBid(string path) => ReadBid(path, out _);

    /// <summary>Reads an unencrypted bid; <paramref name="signer"/> is null for an unsigned file.</summary>
    public static (TenderPackage Tender, TenderBid Bid) ReadBid(string path, out FileSigner? signer) =>
        ReadBid(path, null, out signer, out _);

    /// <summary>
    /// Reads a bid with this company's key. <paramref name="encrypted"/> is false for a bid anyone holding the file could read.
    /// </summary>
    public static (TenderPackage Tender, TenderBid Bid) ReadBid(string path, string? companyFolder, out FileSigner? signer,
        out bool encrypted)
    {
        (var content, signer) = SignedFile.Read(path);
        encrypted = BidSealing.IsSealed(content);
        if (encrypted)
        {
            if (companyFolder is null) throw new InvalidDataException("This bid is encrypted for the office that issued the tender.");
            // Encrypted content is not JSON, so it is only ever read out of a signed file.
            content = BidSealing.Unseal(content, companyFolder, signer!);
        }
        var file = Read<BidFile>(content);
        if (file.Format != "esti-bid-1" || file.Bid?.Lines is null) throw new InvalidDataException("This is not an ESTI bid file.");
        // Only a tender file says who bids are encrypted for, never the copy inside a bid.
        return (Checked(file.Tender) with { BidKey = "" }, file.Bid);
    }

    private static TenderPackage Checked(TenderPackage? tender) =>
        tender?.Items is { Count: > 0 and <= TenderBid.MaximumLines } items && !string.IsNullOrWhiteSpace(tender.TenderId)
        && items.All(item => item?.Sheet?.Rows is not null && item.Unit is not null && item.Specification is not null)
        && items.Select(item => item.Sheet.Id).Distinct().Count() == items.Count
            ? tender : throw new InvalidDataException("The tender in this file is damaged.");

    private static T Read<T>(byte[] content) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(content) ?? throw new InvalidDataException("The file is empty.");
        }
        catch (JsonException error) { throw new InvalidDataException("The file is not a readable ESTI tender or bid.", error); }
    }

    private static void Write<T>(string path, T value, CompanyKey? signer) =>
        SignedFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(value), signer);
}
