using System.Windows.Automation;

namespace TinyNote;

sealed class GroupNameDialog : Window
{
    readonly TextBox input = new();
    public string GroupName => input.Text.Trim();

    public GroupNameDialog(WindowManager manager)
    {
        Title = Tr("group.new");
        Width = 382;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Background = Ui.Paint("#1E2024");
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 14;
        Resources = new ResourceDictionary { Source = new Uri("/TinyNote;component/SettingsStyles.xaml", UriKind.Relative) };
        SourceInitialized += (_, _) => Backdrop.DarkTitle(this);

        var panel = new StackPanel();
        Content = new Border { Background = Background, Padding = new Thickness(22), Child = panel };
        panel.Children.Add(new TextBlock { Text = Tr("group.name"), FontSize = 16, Margin = new Thickness(0, 0, 0, 12) });
        AutomationProperties.SetName(input, Tr("group.name"));
        panel.Children.Add(input);
        var hint = new TextBlock { Margin = new Thickness(0, 9, 0, 20), TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(hint);
        var buttons = Ui.Row();
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var cancel = new Button { Content = Tr("group.cancel"), IsCancel = true, Margin = new Thickness(0, 0, 10, 0) };
        var confirm = new Button { Content = Tr("group.create"), IsDefault = true, Background = Ui.Paint("#347EF2") };
        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);
        panel.Children.Add(buttons);
        void Validate()
        {
            var error = manager.ValidateGroupName(GroupName);
            confirm.IsEnabled = error == null;
            bool showError = input.Text.Length > 0 && error != null;
            hint.Foreground = Ui.Paint(showError ? "#FFBE88" : "#B7BCC7");
            hint.Text = showError ? error : Tr("group.help");
        }
        input.TextChanged += (_, _) => Validate();
        confirm.Click += (_, _) => { Validate(); if (confirm.IsEnabled) DialogResult = true; };
        Loaded += (_, _) => input.Focus();
        Validate();
    }
}
