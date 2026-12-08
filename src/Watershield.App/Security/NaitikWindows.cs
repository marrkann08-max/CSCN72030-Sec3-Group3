using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using Watershield.App.History;
using Watershield.Core.History;
using Watershield.Core.Security;

namespace Watershield.App.Security;

public sealed class EasternTimestampConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is DateTimeOffset timestamp ? HistoryDisplay.FormatTimestamp(timestamp) : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class LoginWindow : Window
{
    public LoginWindow(AuthService auth)
    {
        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD · Sign in";
        Width = 460;
        Height = 480;
        FontSize = 16;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation =
            WindowStartupLocation.CenterScreen;

        var panel = new StackPanel
        {
            Margin = new Thickness(28)
        };

        panel.Children.Add(Watershield.App.Presentation.WindowAppearance.Heading("WATERSHIELD", 26));
        panel.Children.Add(new TextBlock { Text = "Sign in to winter operations", Foreground = Watershield.App.Presentation.WindowAppearance.Brush("#526B7C"), Margin = new Thickness(0, 0, 0, 20) });

        var username = new TextBox();
        var password = new PasswordBox();

        var status = new TextBlock
        {
            Text = "First start: choose the initial Administrator "
                + "username and a password of at least "
                + "12 characters.",
            TextWrapping = TextWrapping.Wrap
        };

        var submit = new Button
        {
            Content = "Sign in / first-time setup",
            Margin = new Thickness(0, 16, 0, 12),
            Padding = new Thickness(10),
            IsDefault = true
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Username"
        });
        panel.Children.Add(username);
        panel.Children.Add(new TextBlock
        {
            Text = "Password",
            Margin = new Thickness(0, 12, 0, 0)
        });
        panel.Children.Add(password);
        panel.Children.Add(submit);
        panel.Children.Add(status);
        Content = panel;

        submit.Click += async (_, _) =>
        {
            submit.IsEnabled = false;

            try
            {
                if (await auth.NeedsSetupAsync())
                    await auth.BootstrapAsync(
                        username.Text, password.Password);

                if (await auth.LoginAsync(
                    username.Text, password.Password))
                    DialogResult = true;
                else
                    status.Text =
                        "Username or password is incorrect.";
            }
            catch (Exception exception)
            {
                status.Text =
                    "Could not sign in. " + exception.Message;
            }
            finally
            {
                password.Clear();
                submit.IsEnabled = true;
            }
        };
    }
}

public sealed class AccountWindow : Window
{
    public AccountWindow(AuthService auth)
    {
        auth.Require(Permission.ManageUsers);

        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD · Manage users";
        Width = 440;
        Height = 620;
        FontSize = 16;

        var panel = new StackPanel
        {
            Margin = new Thickness(24)
        };

        var username = new TextBox();
        var password = new PasswordBox();

        var role = new ComboBox
        {
            ItemsSource = Enum.GetValues<UserRole>(),
            SelectedIndex = 0
        };

        var status = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap
        };

        var save = new Button
        {
            Content = "Create user",
            Padding = new Thickness(10),
            Margin = new Thickness(0, 16, 0, 12)
        };

        UIElement[] elements =
        [
            new TextBlock { Text = "Username" },
            username,
            new TextBlock
            {
                Text = "Password (12–256 characters)"
            },
            password,
            new TextBlock { Text = "Role" },
            role,
            save,
            status
        ];

        foreach (var element in elements)
            panel.Children.Add(element);

        var tabs = new TabControl { Margin = new Thickness(12) };
        tabs.Items.Add(new TabItem { Header = "Create account", Content = panel });
        var edit = new StackPanel { Margin = new Thickness(16) };
        var existingName = new TextBox();
        var editRole = new ComboBox { ItemsSource = Enum.GetValues<UserRole>(), SelectedIndex = 0 };
        var enabled = new CheckBox { Content = "Account enabled", IsChecked = true, Margin = new Thickness(0, 12, 0, 12) };
        var editStatus = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var load = new Button { Content = "Load account", Padding = new Thickness(10), Margin = new Thickness(0, 10, 0, 12) };
        var update = new Button { Content = "Review account changes…", IsEnabled = false, Padding = new Thickness(10), Margin = new Thickness(0, 12, 0, 12) };
        string? loadedName = null;
        existingName.TextChanged += (_, _) => { loadedName = null; update.IsEnabled = false; };
        load.Click += (_, _) =>
        {
            try
            {
                var account = auth.FindAccount(existingName.Text);
                if (account is null) { editStatus.Text = "Account not found."; return; }
                loadedName = account.Value.Username; editRole.SelectedItem = account.Value.Role; enabled.IsChecked = account.Value.Enabled;
                update.IsEnabled = true; editStatus.Text = "Restrictions apply at the next permission check. Sign out and in to refresh available screens.";
            }
            catch (Exception error) { editStatus.Text = error.Message; }
        };
        update.Click += async (_, _) =>
        {
            if (loadedName is null) return;
            if (MessageBox.Show(this, $"Change {loadedName} to {editRole.SelectedItem}; enabled: {enabled.IsChecked == true}?",
                "Confirm account changes", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            update.IsEnabled = false;
            try { await auth.UpdateAccountAsync(loadedName, (UserRole)editRole.SelectedItem, enabled.IsChecked == true); editStatus.Text = "Account updated and audited."; }
            catch (Exception error) { editStatus.Text = error.Message; }
            finally { update.IsEnabled = loadedName is not null && auth.Can(auth.Current?.Username ?? "", Permission.ManageUsers); }
        };
        foreach (var element in new UIElement[] { new TextBlock { Text = "Existing username" }, existingName, load,
            new TextBlock { Text = "Role" }, editRole, enabled, update, editStatus }) edit.Children.Add(element);
        tabs.Items.Add(new TabItem { Header = "Update account", Content = edit });
        var accountLayout = new DockPanel { Margin = new Thickness(20) };
        var accountHeading = Watershield.App.Presentation.WindowAppearance.Heading("Manage users", 26);
        DockPanel.SetDock(accountHeading, Dock.Top); accountLayout.Children.Add(accountHeading);
        accountLayout.Children.Add(tabs); Content = accountLayout;

        save.Click += async (_, _) =>
        {
            save.IsEnabled = false;

            try
            {
                await auth.CreateUserAsync(
                    username.Text,
                    password.Password,
                    (UserRole)role.SelectedItem);

                status.Text = "User created.";
                username.Clear();
            }
            catch (Exception exception)
            {
                status.Text = exception.Message;
            }
            finally
            {
                password.Clear();
                save.IsEnabled = true;
            }
        };
    }
}

public sealed class HistoryWindow : Window
{
    public HistoryWindow(HistoryService service)
    {
        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD · History";
        Width = 1200;
        Height = 720;
        FontSize = 16;

        var root = new DockPanel
        {
            Margin = new Thickness(20)
        };

        var title = Watershield.App.Presentation.WindowAppearance.Heading("Event history", 26);
        DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);
        var filters = new WrapPanel();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };

        var from = new TextBox
        {
            Text = DateTimeOffset.UtcNow.Date.ToString(
                "yyyy-MM-dd'T'HH:mm:ss'Z'"),
            Width = 220
        };

        var to = new TextBox
        {
            Text = DateTimeOffset.UtcNow.ToString("O"),
            Width = 280
        };

        var source = new TextBox { Width = 150 };

        var severity = new ComboBox
        {
            ItemsSource = new[]
            {
                "All", "Info", "Warning", "High", "Critical"
            },
            SelectedIndex = 0,
            Width = 120
        };

        var type = new ComboBox
        {
            ItemsSource = new[]
            {
                "All", "Telemetry", "Risk", "Alarm",
                "Command", "Decision", "DecisionResult", "Service", "Device", "Audit"
            },
            SelectedIndex = 0,
            Width = 120
        };

        void Field(string label, Control input)
        {
            var box = new StackPanel
            {
                Margin = new Thickness(0, 0, 12, 12)
            };

            box.Children.Add(new TextBlock { Text = label });
            box.Children.Add(input);
            filters.Children.Add(box);
        }

        Field("From UTC", from);
        Field("To UTC", to);
        Field("Exact source (optional)", source);
        Field("Severity", severity);
        Field("Type", type);

        var grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = false,
            CanUserAddRows = false
        };

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Time (Eastern)",
            Binding = new Binding(nameof(EventRecord.TimestampUtc)) { Converter = new EasternTimestampConverter() }
        });
        foreach (string column in new[] { "Source", "Type", "Severity", "User", "Message", "Payload" })
            grid.Columns.Add(new DataGridTextColumn { Header = column, Binding = new Binding(column) });

        var status = new TextBlock
        {
            Margin = new Thickness(0, 12, 0, 12),
            TextWrapping = TextWrapping.Wrap
        };

        var model = new HistoryViewModel(service);

        DataContext = model;
        grid.ItemsSource = model.Rows;

        status.SetBinding(
            TextBlock.TextProperty,
            new Binding(nameof(model.Message)));

        var search = new Button { Content = "Search" };
        var previous = new Button { Content = "Previous" };
        var next = new Button { Content = "Next" };

        var export = new Button
        {
            Content = "Export filtered CSV"
        };

        foreach (var button in new[]
                 {
                     search, previous, next, export
                 })
        {
            button.Padding = new Thickness(12, 8, 12, 8);
            button.Margin = new Thickness(0, 0, 10, 0);
            actions.Children.Add(button);
        }

        DockPanel.SetDock(filters, Dock.Top);
        var prototype = new TextBlock
        {
            Text = "Simulated data - prototype · Display: Eastern time; filters and CSV: UTC",
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(prototype, Dock.Top);
        root.Children.Add(prototype);
        root.Children.Add(filters);
        DockPanel.SetDock(actions, Dock.Top);
        root.Children.Add(actions);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(status);
        root.Children.Add(grid);
        Content = root;

        async Task Load(int direction)
        {
            actions.IsEnabled = false;

            try
            {
                if (direction == 0)
                {
                    var filter = new HistoryFilter(
                        DateTimeOffset.Parse(
                            from.Text,
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal),
                        DateTimeOffset.Parse(
                            to.Text,
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal),
                        string.IsNullOrWhiteSpace(source.Text)
                            ? null : source.Text.Trim(),
                        severity.SelectedIndex == 0
                            ? null : (string)severity.SelectedItem,
                        type.SelectedIndex == 0
                            ? null : (string)type.SelectedItem);

                    await model.SearchAsync(filter);
                }
                else
                {
                    await model.MoveAsync(direction);
                }

                previous.IsEnabled = model.HasPrevious;
                next.IsEnabled = model.HasNext;
            }
            catch (Exception exception)
            {
                model.ReportError(
                    "Could not load history. "
                    + exception.Message);
            }
            finally
            {
                actions.IsEnabled = true;
            }
        }

        search.Click += async (_, _) => await Load(0);
        previous.Click += async (_, _) => await Load(-1);
        next.Click += async (_, _) => await Load(1);

        export.Click += async (_, _) =>
        {
            var dialog = new SaveFileDialog
            {
                Filter = "CSV files|*.csv",
                FileName = "watershield-history.csv"
            };

            if (dialog.ShowDialog(this) != true)
                return;

            actions.IsEnabled = false;

            try
            {
                await model.ExportAsync(dialog.FileName);
            }
            catch (Exception exception)
            {
                model.ReportError(
                    "Export failed. " + exception.Message);
            }
            finally
            {
                actions.IsEnabled = true;
            }
        };
    }
}
