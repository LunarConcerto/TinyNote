using System.Windows.Controls.Primitives;

namespace TinyNote;

static class ResizeHandles
{
    public static void Attach(Window window, Grid root)
    {
        void Add(int x, int y, Cursor cursor)
        {
            var handle = new Thumb
            {
                Style = (Style)window.FindResource("ResizeHandle"),
                Cursor = cursor,
                HorizontalAlignment = x < 0 ? HorizontalAlignment.Left : x > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
                VerticalAlignment = y < 0 ? VerticalAlignment.Top : y > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Stretch
            };
            if (x != 0) handle.Width = 7;
            if (y != 0) handle.Height = 7;
            Rect initial = default;
            Point origin = default;
            DpiScale dpi = default;
            handle.DragStarted += (_, _) =>
            {
                initial = new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
                origin = window.PointToScreen(Mouse.GetPosition(window));
                dpi = VisualTreeHelper.GetDpi(window);
            };
            handle.DragDelta += (_, _) =>
            {
                // Use a fixed screen origin so dragging the top or left edge never moves the opposite edge.
                var delta = window.PointToScreen(Mouse.GetPosition(window)) - origin;
                var bounds = Resize(initial, x, y, delta.X / dpi.DpiScaleX, delta.Y / dpi.DpiScaleY,
                    window.MinWidth, window.MinHeight);
                if (x < 0) window.Left = bounds.Left;
                if (y < 0) window.Top = bounds.Top;
                if (x != 0) window.Width = bounds.Width;
                if (y != 0) window.Height = bounds.Height;
            };
            root.Children.Add(handle);
        }

        Add(-1, 0, Cursors.SizeWE);
        Add(1, 0, Cursors.SizeWE);
        Add(0, -1, Cursors.SizeNS);
        Add(0, 1, Cursors.SizeNS);
        Add(-1, -1, Cursors.SizeNWSE);
        Add(1, 1, Cursors.SizeNWSE);
        Add(-1, 1, Cursors.SizeNESW);
        Add(1, -1, Cursors.SizeNESW);
    }

    internal static Rect Resize(Rect start, int x, int y, double dx, double dy, double minWidth, double minHeight)
    {
        double width = Math.Max(minWidth, start.Width + dx * x);
        double height = Math.Max(minHeight, start.Height + dy * y);
        return new Rect(x < 0 ? start.Right - width : start.Left,
            y < 0 ? start.Bottom - height : start.Top, width, height);
    }
}
