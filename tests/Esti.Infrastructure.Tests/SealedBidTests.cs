using System.Text.Json;
using System.Text.Json.Nodes;
using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Bids encrypted for the issuing office, with synthetic companies and work.</summary>
public sealed class SealedBidTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("esti-sealed-test-").FullName;

    private string Company(string name) => Path.Combine(folder, name);
    private CompanyKey Key(string name) => CompanyKey.Load(Company(name), name);
    private string At(string name) => Path.Combine(folder, name);

    private static TenderPackage Tender()
    {
        var sheet = new DraftItem("s1", "Synthetic works", "", "Synthetic masonry", "volume", null, null,
            [new MeasurementRow("1", "Wall", false, "1", "2", "0.23", "3", "", "")]);
        return new TenderPackage("tender-1", "Synthetic House", "e1", "Civil", 1, "Office", "", "",
            [new TenderItem(sheet, "1.1", "Synthetic masonry", "m³", 1.38m)]);
    }

    /// <summary>The tender as a bidder receives it from the named office.</summary>
    private TenderPackage Issued(string office = "Office", bool signed = true)
    {
        var path = At($"{office}.estitender");
        TenderFiles.WriteTender(path, Tender(), signed ? Key(office) : null);
        return TenderFiles.ReadTender(path);
    }

    private static TenderBid Priced(TenderPackage tender) => TenderBid.Blank(tender) with
    {
        Bidder = "Synthetic Contractor", SubmittedAt = DateTimeOffset.UnixEpoch, Version = 1, Remarks = "Secret remark",
        Lines = TenderBid.Blank(tender).Lines.Select(line => line with { Rate = 4321.5m }).ToArray()
    };

    private string Submitted(string office = "Office")
    {
        var tender = Issued(office);
        var path = At("bid.estibid");
        TenderFiles.WriteBid(path, tender, Priced(tender), Key("Bidder"));
        return path;
    }

    private static string Content(string path) =>
        System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(
            (string)JsonNode.Parse(File.ReadAllBytes(path))!["Content"]!));

    private InvalidDataException Refused(string path, string company = "Office") =>
        Assert.Throws<InvalidDataException>(() => TenderFiles.ReadBid(path, Company(company), out _, out _));

    [Fact]
    public void The_issuing_office_reads_the_bid_and_the_file_shows_no_rates()
    {
        var path = Submitted();
        var (tender, bid) = TenderFiles.ReadBid(path, Company("Office"), out var signer, out var encrypted);
        Assert.True(encrypted);
        Assert.Equal("Bidder", signer!.Name);
        Assert.Equal((4321.5m, "Secret remark"), (bid.Lines[0].Rate!.Value, bid.Remarks));
        Assert.Equal("", tender.BidKey);
        bid.Validated(Tender());
        var content = Content(path);
        Assert.DoesNotContain("4321.5", content);
        Assert.DoesNotContain("Secret remark", content);
        Assert.DoesNotContain("Synthetic", content);
    }

    [Theory]
    [InlineData("Bidder")]
    [InlineData("Competitor")]
    [InlineData("Stranger")]
    public void No_one_else_opens_it(string company)
    {
        var path = Submitted();
        // A competitor has a key of their own, a stranger has none, and neither gets one by trying.
        if (company == "Competitor") Issued(company);
        Assert.Contains("encrypted for another key", Refused(path, company).Message);
        if (company != "Competitor") Assert.False(File.Exists(Path.Combine(Company(company), "bid-key.dat")));
        Assert.Throws<InvalidDataException>(() => TenderFiles.ReadBid(path));
    }

    [Fact]
    public void The_office_key_is_kept_for_later_tenders_and_stored_protected()
    {
        var first = Issued().BidKey;
        Assert.NotEqual("", first);
        Assert.Equal(first, Issued().BidKey);
        Assert.NotEqual(first, Key("Office").Signer.PublicKey);
        using var key = System.Security.Cryptography.ECDiffieHellman.Create();
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(
            () => key.ImportPkcs8PrivateKey(File.ReadAllBytes(Path.Combine(Company("Office"), "bid-key.dat")), out _));
    }

    [Fact]
    public void A_lost_or_replaced_key_is_explained_and_a_new_export_works_again()
    {
        var path = Submitted();
        var keyFile = Path.Combine(Company("Office"), "bid-key.dat");
        File.Delete(keyFile);
        Assert.Contains("export the tender again", Refused(path).Message);
        Assert.False(File.Exists(keyFile));
        var again = Submitted();
        Assert.Equal("Secret remark", TenderFiles.ReadBid(again, Company("Office"), out _, out _).Bid.Remarks);
        // A key file that another Windows user made cannot be opened, and is left alone.
        File.WriteAllBytes(keyFile, [1, 2, 3]);
        Assert.Contains("another Windows user or PC", Assert.Throws<InvalidOperationException>(
            () => TenderFiles.ReadBid(again, Company("Office"), out _, out _)).Message);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(keyFile));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-20)]
    [InlineData(10)]
    public void Changed_encrypted_content_is_refused_even_when_signed_again(int position)
    {
        var path = Submitted();
        var (content, _) = SignedFile.Read(path);
        content[position < 0 ? content.Length + position : position] ^= 1;
        SignedFile.Write(path, content, Key("Bidder"));
        Refused(path);
    }

    [Fact]
    public void A_cut_off_bid_is_refused()
    {
        var path = Submitted();
        var (content, _) = SignedFile.Read(path);
        foreach (var length in new[] { 8, 11, 50, content.Length - 1 })
        {
            SignedFile.Write(path, content[..length], Key("Bidder"));
            Refused(path);
        }
    }

    [Fact]
    public void Another_company_cannot_sign_a_bidders_encrypted_bid_as_its_own_or_strip_the_signature()
    {
        var path = Submitted();
        var (content, _) = SignedFile.Read(path);
        SignedFile.Write(path, content, Key("Competitor"));
        Assert.Contains("changed or damaged", Refused(path).Message);
        SignedFile.Write(path, content, null);
        Assert.Contains("not a readable", Refused(path).Message);
    }

    [Fact]
    public void A_changed_signed_file_is_refused_before_it_is_decrypted()
    {
        var path = Submitted();
        var envelope = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        envelope["Signer"] = "Someone else";
        File.WriteAllText(path, envelope.ToJsonString());
        Assert.Contains("changed or damaged", Refused(path).Message);
    }

    [Fact]
    public void An_unsigned_tender_carries_no_key_even_if_one_was_put_into_it()
    {
        Assert.Equal("", Issued(signed: false).BidKey);
        var path = At("forged.estitender");
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(
            new { Format = "esti-tender-1", Tender = Tender() with { BidKey = Issued().BidKey } }));
        Assert.Equal("", TenderFiles.ReadTender(path).BidKey);
    }

    [Fact]
    public void A_bid_on_a_tender_without_a_key_is_signed_and_reported_as_not_encrypted()
    {
        var tender = Issued(signed: false);
        var path = At("old.estibid");
        TenderFiles.WriteBid(path, tender, Priced(tender), Key("Bidder"));
        var (_, bid) = TenderFiles.ReadBid(path, Company("Office"), out var signer, out var encrypted);
        Assert.False(encrypted);
        Assert.Equal(("Bidder", "Secret remark"), (signer!.Name, bid.Remarks));
    }

    [Fact]
    public void An_encrypted_bid_must_be_signed_and_a_damaged_issuer_key_is_explained()
    {
        var tender = Issued();
        var path = At("refused.estibid");
        Assert.Throws<InvalidOperationException>(() => TenderFiles.WriteBid(path, tender, Priced(tender)));
        var damaged = tender with { BidKey = "AAAA" };
        Assert.Contains("damaged", Assert.Throws<InvalidDataException>(
            () => TenderFiles.WriteBid(path, damaged, Priced(damaged), Key("Bidder"))).Message);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void A_bidders_project_takes_the_issuers_new_key_and_keeps_the_bid()
    {
        var workbook = new SqliteProjectWorkbook();
        var path = At("bidder.esti");
        var first = Issued() with { FileSource = "Signed by Office" };
        var project = TenderProjects.Create(workbook, path, first, "Synthetic Contractor");
        var record = TenderProjects.Add(workbook, path, project.Id, first);
        workbook.SaveTender(path, project.Id, record with { Bids = [Priced(first)] });
        // A copy without a key, such as an unsigned one, does not remove the key held.
        Assert.Equal(first.BidKey, TenderProjects.Add(workbook, path, project.Id, first with { BidKey = "" }).Package.BidKey);
        File.Delete(Path.Combine(Company("Office"), "bid-key.dat"));
        var second = Issued() with { FileSource = "Signed by Office again" };
        var updated = TenderProjects.Add(workbook, path, project.Id, second);
        Assert.Equal((second.BidKey, second.FileSource), (updated.Package.BidKey, updated.Package.FileSource));
        Assert.Equal("Secret remark", Assert.Single(Assert.Single(workbook.ReadTenders(path, project.Id)).Bids).Remarks);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
