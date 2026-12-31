using System.Windows.Ink;
using System.Windows.Input.StylusPlugIns;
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
        surface.Children.Add(board);
        if (note.Ink.Length > 0) board.Strokes = new StrokeCollection(new MemoryStream(note.Ink));
        foreach (var obj in note.Objects) AddObject(obj);
        board.Strokes.StrokesChanged += (_, _) => Changed();
        board.SelectionMoved += (_, _) => Changed();
        board.SelectionResized += (_, _) => Changed();
        board.PreviewMouseLeftButtonDown += Begin;
        board.PreviewMouseMove += (_, e) =>
        {
            if (anchor is not { } origin || preview == null) return;
            var p = e.GetPosition(board);
            preview.StylusPoints = Points(origin, p);
        };
        board.PreviewMouseLeftButtonUp += (_, _) => EndLine();
        board.LostMouseCapture += (_, _) => EndLine();
        board.PreviewKeyUp += (_, _) => Changed();
        foreach (var (name, mode) in new[]{("画笔",Tool.Pen),("直线",Tool.Line),("文字",Tool.Text),
            ("图片",Tool.Image),("选择",Tool.Select),("橡皮",Tool.Erase)})
        {
            var button = Button(name, () => Choose(mode));
            button.Tag = mode;
            tools.Children.Add(button);
        }
        Choose(Tool.Pen);
    }
    void Choose(Tool mode)
    {
        tool = mode;
        board.EditingMode = mode switch
        {
            Tool.Pen => InkCanvasEditingMode.Ink,
            Tool.Select => InkCanvasEditingMode.Select,
            Tool.Erase => InkCanvasEditingMode.EraseByStroke,
            _ => InkCanvasEditingMode.None
        };
        foreach (Button b in tools.Children) b.Background = (Tool)b.Tag == mode ? Paint("#339ABAB4") : Brushes.Transparent;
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
            field.Focus(); Changed();
        }
        else if (tool == Tool.Image)
        {
            e.Handled = true;
            PickImage(id => { AddObject(new(point.X, point.Y, 160, 120, "", id)); Changed(); });
        }
    }
    FrameworkElement AddObject(BoardObject obj)
    {
        FrameworkElement element;
        if (obj.Image is Guid id) element = Store.Image(id);
        else
        {
            var box = Field(obj.Text);
            box.FontSize = 17; box.TextWrapping = TextWrapping.Wrap; box.AcceptsReturn = true;
            box.TextChanged += (_, _) => Changed();
            element = box;
        }
        element.Width = obj.Width; element.Height = obj.Height;
        InkCanvas.SetLeft(element, obj.X); InkCanvas.SetTop(element, obj.Y);
        board.Children.Add(element);
        return element;
    }
    void CaptureBoard()
    {
        using var data = new MemoryStream();
        board.Strokes.Save(data);
        note.Ink = data.ToArray();
        note.Objects = board.Children.Cast<FrameworkElement>().Select(e => new BoardObject(
            InkCanvas.GetLeft(e), InkCanvas.GetTop(e), e.Width, e.Height, (e as TextBox)?.Text ?? "", e.Tag as Guid?)).ToList();
    }
}
