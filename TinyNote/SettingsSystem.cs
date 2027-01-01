using System.Diagnostics;
using System.Windows.Automation;

namespace TinyNote;

internal sealed partial class SettingsWindow
{
    StackPanel SystemPage(StartupShortcut startup)
    {
        var page = new StackPanel();
        var enabled = new CheckBox();
        AutomationProperties.SetName(enabled, Tr("system.launch"));
        var behavior = new ComboBox
        {
            Width = 205,
            ItemsSource = new[] { Tr("system.restore"), Tr("system.tray") }
        };
        AutomationProperties.SetName(behavior, Tr("system.mode"));
        var status = Label("", 13, "#FFBD87");
        status.Margin = new Thickness(0, 12, 0, 0);
        var mode = StartupMode.Off;
        bool refreshing = false;
        void Refresh(string? error = null)
        {
            refreshing = true;
            try
            {
                mode = startup.Read();
                enabled.IsEnabled = mode != StartupMode.Conflict;
                enabled.IsChecked = mode is StartupMode.Restore or StartupMode.TrayOnly;
                behavior.SelectedIndex = mode == StartupMode.TrayOnly ? 1 : 0;
                behavior.IsEnabled = enabled.IsChecked == true;
                status.Text = error ?? mode switch
                {
                    StartupMode.OtherCopy => Tr("system.other"),
                    StartupMode.Conflict => Tr("system.conflict"),
                    _ => ""
                };
            }
            catch (Exception ex) when (IsStartupError(ex))
            {
                enabled.IsEnabled = behavior.IsEnabled = false;
                status.Text = Tr("system.error", ex.Message);
            }
            finally
            {
                refreshing = false;
                status.Visibility = status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        void Apply(StartupMode next)
        {
            var replace = mode == StartupMode.OtherCopy;
            if (replace && MessageBox.Show(this, Tr("system.replace"), "TinyNote", MessageBoxButton.YesNo,
                    MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                Refresh();
                return;
            }
            try { startup.Set(next, replace); Refresh(); }
            catch (Exception ex) when (IsStartupError(ex)) { Refresh(Tr("system.error", ex.Message)); }
        }

        enabled.Click += (_, _) => Apply(enabled.IsChecked == true ? StartupMode.Restore : StartupMode.Off);
        behavior.SelectionChanged += (_, _) =>
        {
            if (!refreshing && behavior.IsEnabled)
                Apply(behavior.SelectedIndex == 1 ? StartupMode.TrayOnly : StartupMode.Restore);
        };
        void OpenSettings()
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception ex) { Refresh(ex.Message); }
        }
        page.Children.Add(Label(Tr("system.help"), 13, "#B7BCC7"));
        page.Children.Add(Section(Tr("system.startup")));
        page.Children.Add(Card(Setting(Tr("system.launch"), enabled, Tr("system.user")),
            Setting(Tr("system.mode"), behavior, Tr("system.modeHelp"), true)));
        page.Children.Add(status);
        page.Children.Add(Section("Windows"));
        page.Children.Add(Card(Setting(Tr("system.apps"), ActionButton(Tr("system.open"), OpenSettings), Tr("system.check"))));
        var tip = Label(Tr("system.portable"), 12, "#ABB0BC");
        tip.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(tip);
        page.IsVisibleChanged += (_, _) => { if (page.IsVisible) Refresh(); };
        Activated += (_, _) => { if (page.IsVisible) Refresh(); };
        return page;
    }

    static bool IsStartupError(Exception error) => error is IOException or UnauthorizedAccessException
        or System.Runtime.InteropServices.COMException or System.Security.SecurityException
        or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException;
}
