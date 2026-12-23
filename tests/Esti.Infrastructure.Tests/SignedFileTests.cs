using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Signed company files with synthetic companies and work.</summary>
public sealed class SignedFileTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("esti-signed-test-").FullName;

    private string Company(string name) => Path.Combine(folder, name);
    private CompanyKey Key(string name) => CompanyKey.Load(Company(name), name);
    private string File_(string name) => Path.Combine(folder, name);

    private static AdditionalWork Work() => new("w1", 1, "Synthetic Contractor", "2027-01-05", "Extra wall", "Instructed on site", "",
        [new AdditionalWorkLine("aw:1", "", "Synthetic wall", "m3", 2m, 100m)]) { Status = AdditionalWorkStatus.Submitted };

    private string Signed(string name = "Sender")
    {
        var path = File_("request.estiwork");
        AdditionalWorkFiles.Write(path, "P-1", Work(), Key(name));
        return path;
    }

    private static void Edit(string path, Action<JsonObject> change)
    {
        var envelope = JsonNode.Parse(System.IO.File.ReadAllText(path))!.AsObject();
        change(envelope);
        System.IO.File.WriteAllText(path, envelope.ToJsonString());
    }

    [Fact]
    public void A_signed_file_reads_back_with_its_signer_and_the_key_is_kept()
    {
        var path = Signed();
        Assert.Equal("Extra wall", AdditionalWorkFiles.Read(path, "P-1", out var signer).Subject);
        Assert.Equal("Sender", signer!.Name);
        // The same company signs with the same key after a restart.
        Assert.Equal(signer.Fingerprint(), Key("Sender").Signer.Fingerprint());
        Assert.NotEqual(signer.Fingerprint(), Key("Other").Signer.Fingerprint());
    }

    [Fact]
    public void The_private_key_is_not_stored_readable()
    {
        Key("Sender");
        var stored = System.IO.File.ReadAllBytes(Path.Combine(Company("Sender"), CompanyKey.FileName));
        using var key = ECDsa.Create();
        Assert.ThrowsAny<CryptographicException>(() => key.ImportPkcs8PrivateKey(stored, out _));
    }

    [Fact]
    public void A_key_that_cannot_be_opened_is_reported_and_left_alone()
    {
        var path = Path.Combine(Directory.CreateDirectory(Company("Moved")).FullName, CompanyKey.FileName);
        System.IO.File.WriteAllBytes(path, [1, 2, 3]);
        Assert.Throws<InvalidOperationException>(() => Key("Moved"));
        Assert.Equal([1, 2, 3], System.IO.File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("Content")]
    [InlineData("Signer")]
    [InlineData("PublicKey")]
    [InlineData("Signature")]
    public void A_changed_file_is_refused(string part)
    {
        var path = Signed();
        var other = Key("Other");
        Edit(path, envelope => envelope[part] = part switch
        {
            "Content" => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new
                { Format = "esti-additional-work-1", ProjectCode = "P-1", Work = Work() with { Subject = "Changed" } })),
            "Signer" => "Someone else",
            "PublicKey" => other.Signer.PublicKey,
            _ => "AAAA"
        });
        var error = Assert.Throws<InvalidDataException>(() => AdditionalWorkFiles.Read(path, "P-1"));
        Assert.Contains("changed or damaged", error.Message);
    }

    [Fact]
    public void A_signed_file_with_a_part_missing_or_unreadable_is_refused()
    {
        var path = Signed();
        Edit(path, envelope => envelope.Remove("Signature"));
        Assert.Throws<InvalidDataException>(() => AdditionalWorkFiles.Read(path, "P-1"));
        Edit(Signed(), envelope => envelope["Content"] = "not base 64");
        Assert.Throws<InvalidDataException>(() => AdditionalWorkFiles.Read(path, "P-1"));
        System.IO.File.WriteAllBytes(path, System.IO.File.ReadAllBytes(Signed())[..40]);
        Assert.Throws<InvalidDataException>(() => AdditionalWorkFiles.Read(path, "P-1"));
    }

    [Fact]
    public void An_unsigned_file_is_read_and_has_no_signer()
    {
        var path = File_("old.estiwork");
        // What earlier versions wrote: the content alone.
        System.IO.File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(
            new { Format = "esti-additional-work-1", ProjectCode = "P-1", Work = Work() }));
        Assert.Equal("Extra wall", AdditionalWorkFiles.Read(path, "P-1", out var signer).Subject);
        Assert.Null(signer);
    }

    [Fact]
    public void An_unknown_signer_is_asked_once_and_a_new_key_under_a_known_name_is_reported()
    {
        AdditionalWorkFiles.Read(Signed(), "P-1", out var signer);
        var trusted = new TrustedSigners(Company("Receiver"));
        Assert.Equal(SignerTrust.Unknown, trusted.Check(signer!));
        trusted.Trust(signer!);
        Assert.Equal(SignerTrust.Trusted, new TrustedSigners(Company("Receiver")).Check(signer!));
        var impostor = CompanyKey.Load(Company("Impostor"), "Sender").Signer;
        Assert.Equal(SignerTrust.ChangedKey, trusted.Check(impostor));
        Assert.Equal(SignerTrust.Unknown, trusted.Check(Key("Stranger").Signer));
    }

    [Fact]
    public void A_damaged_trust_list_is_reported_and_left_alone()
    {
        var path = Path.Combine(Directory.CreateDirectory(Company("Receiver")).FullName, TrustedSigners.FileName);
        System.IO.File.WriteAllText(path, "not json");
        Assert.Throws<InvalidDataException>(() => new TrustedSigners(Company("Receiver")).Trust(Key("Sender").Signer));
        Assert.Equal("not json", System.IO.File.ReadAllText(path));
    }

    [Fact]
    public void A_running_bill_carries_its_measurements_and_is_for_one_project()
    {
        var bill = new RaBill("b1", "Synthetic Contractor", "A", 1, "2027-01-31",
            [new BillItem("s1", "volume", [new MeasurementRow("1", "Wall", false, "1", "2", "0.23", "3", "", "")])]);
        var lines = new[] { new BillLine("s1", "1.1", "Synthetic masonry", "m3", 100m, 0, 1.38m, 0, 138m, "") };
        var path = File_("bill.estibill");
        RunningBillFiles.Write(path, "P-1", bill, lines, Key("Sender"));
        var (file, signer) = RunningBillFiles.Read(path, "p-1");
        Assert.Equal("Sender", signer!.Name);
        Assert.Equal(("Wall", 138m), (file.Bill.Items[0].Rows[0].Description, file.Lines[0].ThisAmount!.Value));
        Assert.Throws<InvalidDataException>(() => RunningBillFiles.Read(path, "P-2"));
        Assert.Throws<InvalidDataException>(() => TenderFiles.ReadTender(path));
    }

    [Fact]
    public void The_office_certificate_is_protected_and_an_old_unprotected_one_keeps_its_fingerprint()
    {
        var company = Company("Office");
        var path = Path.Combine(company, OfficeCertificate.FileName);
        using var made = OfficeCertificate.Load(company);
        var fingerprint = OfficeCertificate.Fingerprint(made);
        Assert.ThrowsAny<CryptographicException>(
            () => X509CertificateLoader.LoadPkcs12(System.IO.File.ReadAllBytes(path), null));
        using var again = OfficeCertificate.Load(company);
        Assert.Equal(fingerprint, OfficeCertificate.Fingerprint(again));


        // The file an earlier version wrote.
        var earlier = Company("Earlier");
        var old = Path.Combine(Directory.CreateDirectory(earlier).FullName, OfficeCertificate.UnprotectedFileName);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var written = new CertificateRequest("CN=Esti Admin", key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        System.IO.File.WriteAllBytes(old, written.Export(X509ContentType.Pkcs12));
        using var moved = OfficeCertificate.Load(earlier);
        Assert.Equal(OfficeCertificate.Fingerprint(written), OfficeCertificate.Fingerprint(moved));
        Assert.False(System.IO.File.Exists(old));
        Assert.True(System.IO.File.Exists(Path.Combine(earlier, OfficeCertificate.FileName)));
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}
