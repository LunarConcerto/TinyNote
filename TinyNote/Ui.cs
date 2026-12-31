namespace TinyNote;

static class Ui
{
    public static SolidColorBrush Paint(string color) => new((Color)ColorConverter.ConvertFromString(color));
    public static Button Button(string label, Action action, string? tip = null)
    {
        var b = new Button { Content = label, ToolTip = tip };
        b.Click += (_, _) => action();
        return b;
    }
    public static TextBox Field(string text = "") => new()
    {
        Text = text,
        Padding = new Thickness(5),
        BorderThickness = new Thickness(0),
        Background = Brushes.Transparent,
        VerticalContentAlignment = VerticalAlignment.Center
    };
    public static TextBlock Text(string text, double size = 14) => new()
    {
        Text = text,
        FontSize = size,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(5, 4, 5, 4)
    };
    public static StackPanel Row() => new() { Orientation = Orientation.Horizontal };
}
