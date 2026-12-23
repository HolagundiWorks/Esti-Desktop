using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Files sent between companies are signed with the company's own key. The receiver confirms a new signer's fingerprint once;
/// an unsigned file is taken only when the user says so, and stays marked.
/// </summary>
public sealed partial class ProjectWindow
{
    private const string UnsignedSource = "Unsigned file";

    private CompanyKey SigningKey() => CompanyKey.Load(company.Folder, OwnCompanyName());

    /// <summary>How the file is to be marked, or null when the user does not accept it.</summary>
    private async Task<string?> AcceptSigner(FileSigner? signer, string kind)
    {
        if (signer is null)
        {
            var unsigned = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = $"This {kind} is not signed",
                Content = Label("ESTI cannot tell who sent it or whether it was changed. Open it only if you know where it came from."),
                PrimaryButtonText = "Open unsigned", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
            return await ShowDialogAsync(unsigned) == ContentDialogResult.Primary ? UnsignedSource : null;
        }
        var source = $"Signed by {signer.Name} · {signer.Fingerprint()}";
        var trusted = new TrustedSigners(company.Folder);
        var trust = trusted.Check(signer);
        // The company's own files, such as a saved bid opened again, need no confirmation.
        if (trust == SignerTrust.Trusted || signer.PublicKey == SigningKey().Signer.PublicKey) return source;
        var content = new StackPanel { Spacing = WorkspaceSpacing.Related };
        content.Children.Add(Label(trust == SignerTrust.ChangedKey
            ? $"You have trusted {signer.Name} before, but with a different key. This happens when they change PC, "
                + "and also when someone else uses their name."
            : $"This is the first file from {signer.Name}."));
        content.Children.Add(Label(signer.Fingerprint()));
        content.Children.Add(Label("Ask them to read you the signing fingerprint on their Settings page. Trust it only if it is the same."));
        var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot,
            Title = trust == SignerTrust.ChangedKey ? "The sender's key has changed" : "Trust this sender?", Content = content,
            PrimaryButtonText = "Trust and open", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
        if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return null;
        trusted.Trust(signer);
        return source;
    }

    /// <summary>The fingerprint other companies confirm the first time they open a file from this one.</summary>
    private UIElement SigningSummary()
    {
        try { return SummaryRow("File signing fingerprint", SigningKey().Signer.Fingerprint()); }
        catch (InvalidOperationException error) { return SummaryRow("File signing fingerprint", error.Message); }
    }

    private async Task ExportBillFile(RaBill bill, IReadOnlyList<BillLine> lines)
    {
        var code = project!.Details.Number;
        var output = await PickSave(RunningBillFiles.Extension, "ESTI running bill",
            Coded($"RA bill {bill.Number} {bill.Contractor}{(bill.Final ? "" : " draft")}"));
        if (output is null) return;
        RunningBillFiles.Write(output, code, bill, lines, SigningKey());
        Exported(output);
    }

    private async Task OpenBillFile()
    {
        var input = await PickOpen(RunningBillFiles.Extension);
        if (input is null) return;
        var (file, signer) = RunningBillFiles.Read(input, project!.Details.Number);
        if (await AcceptSigner(signer, "running bill") is { } source) ShowReceivedBill(file, source);
    }

    /// <summary>A bill as its sender priced it. It is shown for checking and is not stored in the project.</summary>
    private void ShowReceivedBill(RunningBillFile file, string source)
    {
        var bill = file.Bill;
        var page = Show("received-bill", $"Received RA bill {bill.Number} · {bill.Contractor}",
            [.. ProjectBreadcrumbs(), new("RA bills", () => ShowBilling(bill.Contractor))], $"Received RA bill {bill.Number}");
        page.Children.Add(Label(source));
        page.Children.Add(Label($"Dated {FormatBillDate(bill.BillDate)} · agreement {bill.AgreementVersion} · "
            + (bill.Final ? $"final, certified by {bill.CertifiedBy}." : "draft.")
            + " Quantities and amounts are as the sender priced them. The bill is not saved in this project."));
        page.Children.Add(SectionHeading("Abstract"));
        page.Children.Add(BillAbstract(file.Lines));
        var lines = file.Lines.DistinctBy(line => line.SourceId).ToDictionary(line => line.SourceId);
        var sheets = bill.Items.Where(item => lines.ContainsKey(item.SourceId))
            .Select(item => BillPricing.Sheet(item, MeasurementBook.Reflow(lines[item.SourceId].Specification))).ToArray();
        if (sheets.Length == 0) return;
        var book = new MeasurementBook(new DraftEstimate(0, sheets), false, item => (lines[item.Id].Code, ""),
            _ => sheets.ToDictionary(item => item.Id, item => lines[item.Id] is var line
                ? new BookPrice(line.Unit, line.Rate, line.ThisAmount, line.Status) : default!),
            openDetails: null, quantityHeader: "This bill quantity", emptyIsZero: true);
        page.Children.Add(SectionHeading("Measurements"));
        page.Children.Add(book.View);
    }
}
