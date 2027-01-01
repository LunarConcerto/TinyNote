using System.Windows.Ink;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow
{
    InkCanvas board = null!;
    enum Tool { Pen, Line, Text, Image, Select, Erase }
    Tool tool;
    Point? anchor;
    Stroke? preview;
    void InitBoard()
    {
        board = new InkCanvas { Background = Brushes.Transparent, ClipToBounds = true, IsHitTestVisible = false };
        board.DefaultDrawingAttributes.Color = Color.FromRgb(30, 70, 85);
        board.DefaultDrawingAttributes.Width = board.DefaultDrawingAttributes.Height = 2.5;
        board.ContextMenu = ContextMenu;
        surface.Children.Add(board);
        if (note.Ink.Length > 0) board.Strokes = new StrokeCollection(new MemoryStream(note.Ink));
        foreach (var obj in note.Objects)
            if (obj.Image != null || !string.IsNullOrWhiteSpace(obj.Text)) AddObject(obj);
            else dirty = true;
        board.Strokes.StrokesChanged += (_, _) => Changed();
        board.SelectionMoved += (_, _) => Changed();
        board.SelectionResized += (_, _) =>
        {
            // InkCanvas writes a fixed height when a selection is resized.
            foreach (var box in board.GetSelectedElements().OfType<TextBox>())
                box.Height = double.NaN;
            Changed();
        };
        board.PreviewMouseLeftButtonDown += Begin;
        board.PreviewMouseMove += (_, e) =>
        {
            if (anchor is not { } origin || preview == null) return;
            var p = e.GetPosition(board);
            preview.StylusPoints = Points(origin, p);
        };
        board.PreviewMouseLeftButtonUp += (_, _) => EndLine();
        board.LostMouseCapture += (_, _) => EndLine();
        board.PreviewKeyUp += (_, e) => { if (editing && e.Key is Key.Delete or Key.X or Key.V) Changed(); };
        Choose(Tool.Pen);
    }
    void Choose(Tool mode)
    {
        ResetPictures();
        if (mode != Tool.Text) DiscardEmptyText();
        tool = mode;
        board.EditingMode = mode switch
        {
            Tool.Pen => InkCanvasEditingMode.Ink,
            Tool.Select => InkCanvasEditingMode.Select,
            Tool.Erase => InkCanvasEditingMode.EraseByStroke,
            _ => InkCanvasEditingMode.None
        };
    }
    static StylusPointCollection Points(Point a, Point b) => new(new Point[] { a, b });
    void EndLine()
    {
        if (anchor == null) return;
        anchor = null; preview = null;
        board.ReleaseMouseCapture();
        Changed();
    }
    void Begin(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(board);
        if (tool == Tool.Line)
        {
            e.Handled = true; board.CaptureMouse();
            anchor = point;
            preview = new Stroke(Points(point, point), board.DefaultDrawingAttributes.Clone());
            board.Strokes.Add(preview);
        }
        else if (tool == Tool.Text && e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
        {
            for (var v = e.OriginalSource as Visual; v != null; v = VisualTreeHelper.GetParent(v) as Visual)
                if (v is TextBox) return;
            e.Handled = true;
            var field = AddObject(new(point.X, point.Y, 145, 46, "", null));
            field.UpdateLayout();
            field.Focus();
        }
        else if (tool == Tool.Image)
        {
            e.Handled = true;
            PickImage(id => { AddObject(new(point.X, point.Y, 160, 120, "", id)); Changed(); });
        }
    }
    void DiscardEmptyText(DependencyObject? clicked = null)
    {
        foreach (var box in board.Children.OfType<TextBox>().Where(b => string.IsNullOrWhiteSpace(b.Text)).ToArray())
            if (clicked == null || (clicked != box && !box.IsAncestorOf(clicked)))
                board.Children.Remove(box);
    }

    internal FrameworkElement AddObject(BoardObject obj)
    {
        FrameworkElement element;
        if (obj.Image is Guid id)
        {
            var image = Store.Image(id);
            image.Width = obj.Width;
            image.Height = obj.Height;
            if (!obj.Sized) FitImage(image, obj.Width, obj.Height);
            image.Stretch = Stretch.Fill;
            element = image;
        }
        else
        {
            var box = Field(obj.Text);
            box.ContextMenu = ContextMenu;
            box.VerticalContentAlignment = VerticalAlignment.Top;
            box.MinHeight = 46;
            box.FontSize = 17; box.TextWrapping = TextWrapping.Wrap; box.AcceptsReturn = true;
            box.TextChanged += (_, _) => Changed();
            box.Width = obj.Width;
            box.LostKeyboardFocus += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(box.Text) && board.Children.Contains(box))
                    board.Children.Remove(box);
            };
            element = box;
        }
        InkCanvas.SetLeft(element, obj.X); InkCanvas.SetTop(element, obj.Y);
        board.Children.Add(element);
        return element;
    }
    void CaptureBoard()
    {
        using var data = new MemoryStream();
        board.Strokes.Save(data);
        note.Ink = board.Strokes.Count == 0 ? [] : data.ToArray();
        note.Objects = board.Children.Cast<FrameworkElement>()
            .Where(e => e is not TextBox box || !string.IsNullOrWhiteSpace(box.Text))
            .Select(e => new BoardObject(
            InkCanvas.GetLeft(e), InkCanvas.GetTop(e), e.Width, e is TextBox ? e.MinHeight : e.Height,
            (e as TextBox)?.Text ?? "", e.Tag as Guid?, e is Image)).ToList();
    }
}
