namespace TinyNote;

// Draw above the document without adding controls to its text or the board's artwork.
sealed class PictureFrame : FrameworkElement
{
    static readonly Pen outline = new(Ui.Paint("#1677F2"), 1.5);
    static readonly Pen preview = new(Ui.Paint("#287BFF"), 1.5) { DashStyle = DashStyles.Dash };
    Rect selected = Rect.Empty, hover = Rect.Empty, caret = Rect.Empty;
    ImageSource? ghost;

    public PictureFrame()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    public void Show(Rect selection, Rect highlight, ImageSource? moving, Rect insertion)
    {
        if (selected == selection && hover == highlight && ghost == moving && caret == insertion) return;
        selected = selection;
        hover = highlight;
        ghost = moving;
        caret = insertion;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!hover.IsEmpty) dc.DrawRectangle(null, preview, hover);
        if (selected.IsEmpty) return;
        if (ghost != null)
        {
            dc.PushOpacity(.62);
            dc.DrawImage(ghost, selected);
            dc.Pop();
        }
        dc.DrawRectangle(null, outline, selected);
        if (!caret.IsEmpty) dc.DrawLine(outline, caret.TopLeft, caret.BottomLeft);
        if (ghost != null) return;
        foreach (double x in new[] { selected.Left, selected.Left + selected.Width / 2, selected.Right })
            foreach (double y in new[] { selected.Top, selected.Top + selected.Height / 2, selected.Bottom })
                if (x == selected.Left || x == selected.Right || y == selected.Top || y == selected.Bottom)
                    dc.DrawRoundedRectangle(Brushes.White, outline, new Rect(x - 3, y - 3, 6, 6), 1.5, 1.5);
    }

    internal static (int X, int Y) Edge(Rect bounds, Point p)
    {
        static int Side(double value, double min, double max)
        {
            var tolerance = Math.Min(6, (max - min) / 3);
            return value <= min + tolerance ? -1 : value >= max - tolerance ? 1 : 0;
        }
        return (Side(p.X, bounds.Left, bounds.Right), Side(p.Y, bounds.Top, bounds.Bottom));
    }

    internal static Rect Resize(Rect start, int x, int y, Vector delta, bool proportional)
    {
        const double min = 12;
        var width = x == 0 ? start.Width : Math.Max(min, start.Width + x * delta.X);
        var height = y == 0 ? start.Height : Math.Max(min, start.Height + y * delta.Y);
        if (proportional)
        {
            // Project the pointer onto the original diagonal for a corner drag.
            var factor = (x * delta.X * start.Width + y * delta.Y * start.Height) /
                (x * x * start.Width * start.Width + y * y * start.Height * start.Height);
            var ratio = Math.Max(1 + factor, min / Math.Min(start.Width, start.Height));
            width = start.Width * ratio;
            height = start.Height * ratio;
        }
        return new Rect(start.X + (start.Width - width) * (1 - x) / 2,
            start.Y + (start.Height - height) * (1 - y) / 2, width, height);
    }
}
