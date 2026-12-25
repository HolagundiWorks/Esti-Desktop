using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Company records on a PC connected to an office server: the profile, clients, contractors and rate lists follow the
/// server once the user chooses to, and are changed there.
/// </summary>
public sealed partial class ProjectWindow
{
    private DispatcherTimer? recordsWatch;

    /// <summary>Asks the connected server for changed records every two minutes.</summary>
    private void WatchRecords()
    {
        recordsWatch = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        recordsWatch.Tick += async (_, _) => { if (!busy) await RefreshRecords(); };
        recordsWatch.Start();
        Closed += (_, _) => recordsWatch.Stop();
    }

    /// <summary>Brings in changed records when this company follows the connected server. A failure leaves them as they are.</summary>
    private async Task RefreshRecords()
    {
        try
        {
            if (officeClient is { } client && OfficeRecords.Link(company.Folder) is { } link && link.Fingerprint == client.Fingerprint)
                await ReceiveRecords(client, link.Version);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        {
            App.Log.Error("office records", error);
            ReportStatus($"Company records were not updated. {error.Message}");
        }
    }

    private async Task ReceiveRecords(OfficeClient client, string held)
    {
        var folder = company.Folder;
        if (await client.Records(held) is not { } content || company.Folder != folder) return;
        var different = OfficeRecords.Apply(folder, content, client.Fingerprint, client.Address);
        UpdateAccountBar();
        ReportStatus("Company records updated from the office server." + (different.Count == 0 ? ""
            : $" Rate version {string.Join(", ", different)} on this PC differs from the server's and was kept."));
    }

    private StackPanel RecordsSection(OfficeClient client)
    {
        var section = WorkspaceSection("Company records");
        var link = OfficeRecords.Link(company.Folder);
        if (link?.Fingerprint == client.Fingerprint)
        {
            section.Children.Add(Label("The company profile, clients, contractors, rate lists, mapped items, saved mapper groups and chains on this PC come from this server. "
                + "They update while you are connected."));
            section.Children.Add(SummaryRow("Last change received", link.Received.ToString("dd-MM-yyyy HH:mm")));
            section.Children.Add(Actions(Action("Keep own records", async () =>
            {
                RequireRole(UserRole.Manager, "change company records");
                if (await ShowDialogAsync(new ContentDialog
                    {
                        Title = "Stop using the server's records?",
                        Content = Label("The records received stay on this PC and no longer update."),
                        PrimaryButtonText = "Stop", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                    }) != ContentDialogResult.Primary) return;
                // Numbers the server gave are marked as used, so a new record here does not repeat one.
                var profile = office.Read();
                foreach (var item in profile.Clients.Where(item => item.Number.Length > 0))
                    RecordCommittedNumber(NumberedEntity.Client, item.Number, item.Id);
                foreach (var item in profile.Contractors.Where(item => item.Number.Length > 0))
                    RecordCommittedNumber(NumberedEntity.Contractor, item.Number, item.Id);
                OfficeRecords.Unlink(company.Folder);
                await ShowServerProjects();
                ReportStatus("This PC keeps its own company records now.");
            })));
            return section;
        }
        if (File.Exists(Path.Combine(company.Folder, OfficeCertificate.FileName)))
        {
            section.Children.Add(Label("This company is shared from this PC, so it already holds the original records."));
            return section;
        }
        section.Children.Add(Label(link is null ? "This PC keeps its own company profile, clients, contractors, rate lists and mapped items."
            : $"This PC takes its company records from another server, {link.Server}."));
        section.Children.Add(Actions(Action("Use the server's records", async () =>
        {
            RequireRole(UserRole.Manager, "change company records");
            if (await ShowDialogAsync(new ContentDialog
                {
                    Title = "Use the server's company records?",
                    Content = Label("The company profile, clients, contractors, contractor rate lists, mapped items, saved mapper groups and chains on this PC are replaced by the server's. "
                        + $"What is here now is copied to {OfficeRecords.KeptFolder} in the company folder first. Projects are not changed."),
                    PrimaryButtonText = "Use the server's", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                }) != ContentDialogResult.Primary) return;
            await ReceiveRecords(client, "");
            var message = Status.Text;
            await ShowServerProjects();
            ReportStatus(message);
        })));
        return section;
    }

    /// <summary>The company profile, clients and contractors are changed by a manager or above.</summary>
    private bool CanEditRecords => LocalRole >= UserRole.Manager;

    /// <summary>Refuses a change to records that the next update from the server would undo.</summary>
    private void RequireOwnRecords()
    {
        RequireRole(UserRole.Manager, "change company records");
        if (OfficeRecords.Link(company.Folder) is { } link)
            throw new InvalidOperationException($"These records come from the office server {link.Server}. Change them on that PC.");
    }

    /// <summary>Refuses a change to mapped items, mapper groups or link chains that the next update from the server would undo.</summary>
    private void RequireOwnLibraries()
    {
        if (OfficeRecords.Link(company.Folder) is { Libraries: true } link)
            throw new InvalidOperationException($"Mapped items, saved groups and chains come from the office server {link.Server}. Change them on that PC.");
    }

    /// <summary>The server to publish rates on, or null when this company keeps its own.</summary>
    private OfficeClient? RequireRecordsServer()
    {
        if (OfficeRecords.Link(company.Folder) is not { } link) return null;
        return officeClient is { } client && client.Fingerprint == link.Fingerprint ? client : throw new InvalidOperationException(
            "Rate lists are published on the office server. Connect under File, Office server, then try again.");
    }

    private async Task<int> PublishRates(OfficeContact contact, string note, IReadOnlyList<ContractorRateLine> lines, int seen)
    {
        if (RequireRecordsServer() is not { } client) return contractorRates.Publish(contact.Id, note, lines, seen).Number;
        var number = await client.PublishRates(contact.Id, new(note, [.. lines], seen));
        await RefreshRecords();
        return number;
    }
}
