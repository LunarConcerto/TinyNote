using System.Windows.Documents;

namespace TinyNote;

// Draw behind the text, without inserting extra characters or affecting selection.
sealed class NoteRules : FrameworkElement
{
    readonly RichTextBox editor;
    readonly Pen pen = new(Ui.Paint("#30203C3A"), 1);
    public NoteRules(RichTextBox editor)
    {
        this.editor = editor;
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        Loaded += (_, _) => InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!editor.IsLoaded || ActualWidth < 24) return;
        var doc = editor.Document;
        double step = doc.LineHeight;
        double bottom = doc.PagePadding.Top - editor.VerticalOffset;
        void Rule(double y)
        {
            if (y > 0 && y < ActualHeight)
                dc.DrawLine(pen, new Point(10, Math.Floor(y) + .5), new Point(ActualWidth - 10, Math.Floor(y) + .5));
        }

        // Use actual line positions for wrapping and tall inline images. Only walk visible lines.
        if (doc.ContentStart.HasValidLayout)
        {
            var line = editor.GetPositionFromPoint(new Point(10, 0), true)?.GetLineStartPosition(0);
            while (line != null && bottom < ActualHeight)
            {
                var rect = line.GetCharacterRect(LogicalDirection.Forward);
                if (rect.IsEmpty) break;
                bottom = rect.Bottom + Math.Max(0, (step - rect.Height) / 2);
                Rule(bottom);
                var next = line.GetLineStartPosition(1, out int moved);
                if (moved != 1 || next == null || next.CompareTo(line) <= 0) break;
                line = next;
            }
        }
        if (bottom < 0) bottom %= step;
        for (double y = bottom + step; y < ActualHeight; y += step) Rule(y);
    }
}
