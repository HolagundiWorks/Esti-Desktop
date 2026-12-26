using System.Runtime.InteropServices;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Sign-in for a company that has users, locking, and the page that manages them.</summary>
public sealed partial class ProjectWindow
{
    private readonly TaskCompletionSource signedIn = new();
    private CompanyUser? signedInUser;
    private int failedSignIns;
    private const int IdleMinutes = 15;
    private DispatcherTimer? idleWatch;

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInput input);

    private static TimeSpan Idle()
    {
        var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        // Both counts wrap together, so their difference stays right.
        return GetLastInputInfo(ref input) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - input.Time)) : TimeSpan.Zero;
    }

    /// <summary>Locks a signed-in company that nobody has touched for a while.</summary>
    private void WatchForIdle()
    {
        if (idleWatch is not null) return;
        idleWatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        idleWatch.Tick += async (_, _) =>
        {
            // An open dialog is left to finish; the next tick locks.
            if (signedInUser is null || dialogOpen || Idle() < TimeSpan.FromMinutes(IdleMinutes)) return;
            idleWatch.Stop();
            try { await LockIdle(); }
            finally { idleWatch.Start(); }
        };
        idleWatch.Start();
    }

    // Unlike Lock, the page stays as it is behind the sign-in, so nothing typed is lost.
    private async Task LockIdle()
    {
        var current = signedInUser!;
        var unsaved = hasPendingEdit?.Invoke() == true;
        sorReference?.Close();
        takeoff?.Close();
        ShellRoot.Opacity = 0;
        CompanyUser? user = null;
        while (user is null || unsaved && user.Name != current.Name)
            user = await SignIn(company.Folder, "", unsaved
                ? $"Locked after {IdleMinutes} minutes. {current.Name} has changes that are not saved; only {current.Name} can unlock."
                : $"Locked after {IdleMinutes} minutes without use.");
        signedInUser = user;
        if (user.Name != current.Name || user.Role != current.Role)
        {
            officeClient = null;
            hasPendingEdit = null;
            ShowHome();
        }
        ShellRoot.Opacity = 1;
    }

    // Without sign-in whoever uses the PC may do everything.
    private UserRole LocalRole => signedInUser?.Role ?? UserRole.Administrator;

    private void RequireRole(UserRole least, string action)
    {
        if (LocalRole < least)
            throw new InvalidOperationException($"You are signed in as {LocalRole}. Only {least switch
            {
                UserRole.Estimator => "an estimator or above", UserRole.Manager => "a manager or above", _ => "an administrator"
            }} can {action}.");
    }

    private static readonly string[] RoleNames = ["Viewer", "Estimator", "Manager", "Administrator"];

    private void ShowShell(bool visible) =>
        ShellMenu.Visibility = Sidebar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>At startup: nothing of the company is shown until someone signs in.</summary>
    private void RequireSignInAtStart()
    {
        if (!new CompanyAccounts(company.Folder).Required)
        {
            signedIn.SetResult();
            return;
        }
        ShowShell(false);
        async void Loaded(object sender, RoutedEventArgs args)
        {
            ShellRoot.Loaded -= Loaded;
            await SignInOrExit();
            signedIn.TrySetResult();
        }
        ShellRoot.Loaded += Loaded;
    }

    private async Task SignInOrExit()
    {
        ShowShell(false);
        if (await SignIn(company.Folder, "Exit") is not { } user)
        {
            hasPendingEdit = null;
            Close();
            return;
        }
        signedInUser = user;
        WatchForIdle();
        // What the first page offers depends on who signed in.
        ShowHome();
        ShowShell(true);
    }

    /// <summary>Asks for a user of the company in <paramref name="folder"/>. Null when the person gives up.</summary>
    private async Task<CompanyUser?> SignIn(string folder, string giveUp, string? why = null)
    {
        var accounts = new CompanyAccounts(folder);
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related, MinWidth = 320 };
        panel.Children.Add(Label(why ?? folder));
        var name = new TextBox { Header = "User name" };
        var password = new PasswordBox { Header = "Password" };
        var message = Label("");
        panel.Children.Add(name);
        panel.Children.Add(password);
        panel.Children.Add(message);
        CompanyUser? user = null;
        var dialog = new ContentDialog
        {
            Title = "Sign in", Content = panel, PrimaryButtonText = "Sign in", CloseButtonText = giveUp,
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.Opened += (_, _) => name.Focus(FocusState.Programmatic);
        // With no way to give up, Escape must not close it either.
        if (giveUp.Length == 0) dialog.Closing += (_, args) => args.Cancel = args.Result == ContentDialogResult.None;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                // Repeated guesses are slowed down.
                if (failedSignIns >= 5)
                {
                    message.Text = "Too many attempts. Wait a few seconds.";
                    await Task.Delay(TimeSpan.FromSeconds(10));
                }
                var (typedName, typed) = (name.Text, password.Password);
                user = await Task.Run(() => accounts.SignIn(typedName, typed));
                if (user is null)
                {
                    failedSignIns++;
                    message.Text = "The user name or password is not correct.";
                    password.Password = "";
                    args.Cancel = true;
                }
                else
                {
                    failedSignIns = 0;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
            {
                message.Text = error.Message;
                args.Cancel = true;
            }
            finally { deferral.Complete(); }
        };
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary ? user : null;
    }

    private async void ChangeCompany(object sender, RoutedEventArgs args) => await Run(() => SwitchCompany(create: false));

    private async void LockCompany(object sender, RoutedEventArgs args) => await Run(Lock);

    /// <summary>The company, who is signed in and Lock, at the bottom of the side panel.</summary>
    private void UpdateAccountBar()
    {
        var name = "";
        var protectedCompany = false;
        try
        {
            name = OwnCompanyName();
            protectedCompany = new CompanyAccounts(company.Folder).Required;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or System.Data.Common.DbException)
        {
            App.Log.Error("company", error);
        }
        CompanyName.Text = name.Length > 0 ? name : Path.GetFileName(company.Folder.TrimEnd(Path.DirectorySeparatorChar));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(CompanyButton, $"Company {CompanyName.Text}. Open another company");
        UserName.Text = signedInUser is { } user ? $"{user.Name} · {user.Role}" : protectedCompany ? "Not signed in" : "Sign-in off";
        LockButton.Visibility = protectedCompany ? Visibility.Visible : Visibility.Collapsed;
        ShellMenu.Items.First(item => (string)item.Tag == "Administration").Visibility =
            CanAdminister ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task Lock()
    {
        if (!new CompanyAccounts(company.Folder).Required)
            throw new InvalidOperationException("Turn sign-in on first, under Administration, Users and sign-in.");
        if (!await CanLeave()) return;
        hasPendingEdit = null;
        sorReference?.Close();
        takeoff?.Close();
        signedInUser = null;
        officeClient = null;
        ShowHome();
        await SignInOrExit();
    }

    private void ShowUsers()
    {
        var accounts = new CompanyAccounts(company.Folder);
        var page = Show("users", "Users and sign-in");
        page.Children.Add(Label("Sign-in controls who can open this company. It does not encrypt the files: anyone who can read "
            + "the company folder can still read them, so also protect the Windows account and disk."));
        (TextBox Name, PasswordBox Password, PasswordBox Again) NewUser(StackPanel section)
        {
            var fields = FormFields(section);
            var name = AddText(fields, "User name", "");
            var password = new PasswordBox { Header = $"Password ({CompanyAccounts.MinimumPassword} characters or more)" };
            var again = new PasswordBox { Header = "Password again" };
            fields.Children.Add(password);
            fields.Children.Add(again);
            return (name, password, again);
        }
        static string Matching(PasswordBox password, PasswordBox again) => password.Password == again.Password
            ? password.Password : throw new ArgumentException("The two passwords differ.");

        if (!accounts.Required)
        {
            var first = WorkspaceSection("Turn sign-in on");
            var (name, password, again) = NewUser(first);
            first.Children.Add(Actions(Action("Create administrator", () =>
            {
                accounts.Add(name.Text, Matching(password, again), UserRole.Administrator);
                signedInUser = accounts.Users()[0];
                WatchForIdle();
                ShowUsers();
                ReportStatus("Sign-in is on. Keep the password safe: it cannot be read back.");
                return Task.CompletedTask;
            }, true)));
            page.Children.Add(first);
            return;
        }
        if (signedInUser is not { } current) return;

        var own = WorkspaceSection($"Signed in as {current.Name}, {current.Role}");
        var ownFields = FormFields(own);
        var changed = new PasswordBox { Header = "New password" };
        var changedAgain = new PasswordBox { Header = "New password again" };
        ownFields.Children.Add(changed);
        ownFields.Children.Add(changedAgain);
        own.Children.Add(Actions(Action("Change password", () =>
        {
            accounts.SetPassword(current.Name, Matching(changed, changedAgain));
            ShowUsers();
            ReportStatus("Password changed.");
            return Task.CompletedTask;
        }), Action("Lock now", Lock)));
        page.Children.Add(own);
        if (!current.Administrator) return;

        var others = WorkspaceSection("Users");
        var list = new ListView { ItemsSource = accounts.Users(), MaxHeight = 260 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, "Users");
        AsTable(list, Column<CompanyUser>("User name", 3, user => user.Name),
            Column<CompanyUser>("Role", 1, user => user.Role.ToString()));
        others.Children.Add(list);
        CompanyUser Selected() => list.SelectedItem as CompanyUser ?? throw new ArgumentException("Select a user.");
        var newRole = new ComboBox { Header = "Role for the selected user", ItemsSource = RoleNames, SelectedIndex = 1, MinWidth = 220 };
        others.Children.Add(newRole);
        others.Children.Add(Actions(Action("Change role", () =>
        {
            var user = Selected();
            if (user.Name == current.Name) throw new InvalidOperationException("Another administrator changes your role.");
            accounts.SetRole(user.Name, (UserRole)newRole.SelectedIndex);
            ShowUsers();
            ReportStatus($"{user.Name} is now {(UserRole)newRole.SelectedIndex}.");
            return Task.CompletedTask;
        }), Action("Remove user", () =>
        {
            var user = Selected();
            if (user.Name == current.Name) throw new InvalidOperationException("You cannot remove yourself.");
            accounts.Remove(user.Name);
            ShowUsers();
            ReportStatus($"{user.Name} removed.");
            return Task.CompletedTask;
        }), Action("Turn sign-in off", async () =>
        {
            if (await ShowDialogAsync(new ContentDialog
            {
                Title = "Turn sign-in off?", Content = "Every user is deleted, and the company opens without a password.",
                PrimaryButtonText = "Turn off", CloseButtonText = "Keep sign-in", DefaultButton = ContentDialogButton.Close
            }) != ContentDialogResult.Primary) return;
            accounts.TurnOff();
            signedInUser = null;
            ShowUsers();
            ReportStatus("Sign-in is off.");
        })));
        page.Children.Add(others);

        var add = WorkspaceSection("Add a user");
        var (newName, newPassword, newAgain) = NewUser(add);
        var role = new ComboBox { Header = "Role", ItemsSource = RoleNames, SelectedIndex = 1, MinWidth = 220 };
        add.Children.Add(role);
        add.Children.Add(Label("Viewer: reads only. Estimator: creates and edits projects. Manager: also approves, and changes the company "
            + "profile, clients and contractors. Administrator: also manages users."));
        add.Children.Add(Actions(Action("Add user", () =>
        {
            accounts.Add(newName.Text, Matching(newPassword, newAgain), (UserRole)role.SelectedIndex);
            ShowUsers();
            ReportStatus("User added. To reset a forgotten password, remove the user, add them again and set their project access again.");
            return Task.CompletedTask;
        }, true)));
        page.Children.Add(add);
    }
}
