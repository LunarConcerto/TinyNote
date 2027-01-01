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
        // Keep the paper independent of glyph metrics and transient text layout.
        double step = editor.Document.LineHeight;
        if (!double.IsFinite(step) || step <= 0) return;
        double first = editor.Document.PagePadding.Top + step - editor.VerticalOffset;
        if (first <= 0) first = first % step + step;
        for (double y = first; y < ActualHeight; y += step)
        {
            double line = Math.Floor(y) + .5;
            dc.DrawLine(pen, new Point(10, line), new Point(ActualWidth - 10, line));
        }
    }
}
