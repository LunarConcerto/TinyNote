using System.Windows.Documents;

namespace TinyNote;

sealed partial class StickerWindow
{
    readonly PictureFrame pictureFrame = new();
    Image? selectedPicture, hoveredPicture;
    record PictureDrag(Point Origin, Rect Bounds, int X, int Y);
    PictureDrag? pictureDrag;
    Rect ghostBounds = Rect.Empty;
    TextPointer? dropPosition;
    bool PictureMode => editing && (note.Kind == Kind.Note || note.Kind == Kind.Board && tool == Tool.Image);

    static void FitImage(Image image, double width, double height)
    {
        if (image.Source is { Width: > 0, Height: > 0 } source)
        {
            var factor = Math.Min(width / source.Width, height / source.Height);
            width = source.Width * factor;
            height = source.Height * factor;
        }
        image.Width = width;
        image.Height = height;
    }

    void InitPictures()
    {
        surface.Children.Add(pictureFrame);
        PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (!PictureMode) return;
            var p = e.GetPosition(surface);
            if (!BeginPictureDrag(p)) return;
            e.Handled = true;
            if (!surface.CaptureMouse()) EndPictureDrag(false);
        };
        PreviewMouseMove += (_, e) =>
        {
            if (!PictureMode) return;
            var p = e.GetPosition(surface);
            if (pictureDrag != null)
            {
                e.Handled = true;
                if (e.LeftButton != MouseButtonState.Pressed) EndPictureDrag(false);
                else DragPicture(p, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
            }
            else if (e.LeftButton == MouseButtonState.Released) HoverPicture(p);
        };
        PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (pictureDrag == null) return;
            e.Handled = true;
            EndPictureDrag(true);
        };
        surface.LostMouseCapture += (_, _) => EndPictureDrag(false);
        surface.MouseLeave += (_, _) => { hoveredPicture = null; UpdatePictures(); };
        surface.LayoutUpdated += (_, _) =>
        {
            if (pictureDrag == null && (selectedPicture != null || hoveredPicture != null)) UpdatePictures();
        };
        AddHandler(Mouse.QueryCursorEvent, new QueryCursorEventHandler((_, e) =>
        {
            if (!PictureMode) return;
            var p = e.GetPosition(surface);
            var target = pictureDrag != null ? selectedPicture : PictureAt(p);
            if (target == null) return;
            var edge = pictureDrag is { } drag ? (drag.X, drag.Y) :
                target == selectedPicture ? PictureFrame.Edge(PictureBounds(target), p) : (0, 0);
            e.Cursor = edge switch
            {
                (0, 0) => Cursors.SizeAll,
                (0, _) => Cursors.SizeNS,
                (_, 0) => Cursors.SizeWE,
                var (x, y) => x == y ? Cursors.SizeNWSE : Cursors.SizeNESW
            };
            e.Handled = true;
        }), true);
    }

    Rect PictureBounds(Image? image) => image != null && surface.IsAncestorOf(image)
        ? new Rect(image.TranslatePoint(new Point(), surface), image.RenderSize) : Rect.Empty;

    Image? PictureAt(Point p)
    {
        if (!new Rect(surface.RenderSize).Contains(p)) return null;
        var selection = PictureBounds(selectedPicture);
        if (!selection.IsEmpty)
        {
            selection.Inflate(5, 5);
            if (selection.Contains(p)) return selectedPicture;
        }
        // InkCanvas draws its selection adorner over all children, even in image mode.
        // Walk through the adorners to the topmost image under the pointer.
        Visual content = note.Kind == Kind.Note ? editor : board;
        Image? found = null;
        VisualTreeHelper.HitTest(content, null, hit =>
        {
            if (hit.VisualHit is not Image { Tag: Guid } image) return HitTestResultBehavior.Continue;
            found = image;
            return HitTestResultBehavior.Stop;
        }, new PointHitTestParameters(p));
        return found;
    }

    internal void HoverPicture(Point p)
    {
        hoveredPicture = PictureMode ? PictureAt(p) : null;
        UpdatePictures();
    }

    void UpdatePictures()
    {
        var selected = PictureBounds(selectedPicture);
        if (selected.IsEmpty) selectedPicture = null;
        var hover = PictureBounds(hoveredPicture);
        if (hover.IsEmpty) hoveredPicture = null;
        var caret = dropPosition is { HasValidLayout: true } pointer
            ? pointer.GetCharacterRect(LogicalDirection.Forward) : Rect.Empty;
        pictureFrame.Show(ghostBounds.IsEmpty ? selected : ghostBounds,
            hoveredPicture == selectedPicture ? Rect.Empty : hover,
            ghostBounds.IsEmpty ? null : selectedPicture?.Source, caret);
    }

    internal bool BeginPictureDrag(Point p)
    {
        if (!PictureMode) return false;
        var image = PictureAt(p);
        if (image == null)
        {
            ResetPictures();
            return false;
        }
        var bounds = PictureBounds(image);
        var (x, y) = selectedPicture == image ? PictureFrame.Edge(bounds, p) : (0, 0);
        Keyboard.Focus(surface);
        selectedPicture = image;
        hoveredPicture = null;
        pictureDrag = new(p, bounds, x, y);
        UpdatePictures();
        return true;
    }

    internal void DragPicture(Point p, bool proportional)
    {
        if (selectedPicture is not { } image || pictureDrag is not { } drag) return;
        var delta = p - drag.Origin;
        var rect = drag.Bounds;
        if (drag.X == 0 && drag.Y == 0)
        {
            if (note.Kind == Kind.Note)
            {
                if (delta.Length < SystemParameters.MinimumHorizontalDragDistance)
                {
                    ghostBounds = Rect.Empty;
                    dropPosition = null;
                    UpdatePictures();
                    return;
                }
                rect.Offset(delta);
                ghostBounds = rect;
                dropPosition = new Rect(surface.RenderSize).Contains(p) && !drag.Bounds.Contains(p)
                    ? editor.GetPositionFromPoint(p, true)?.GetInsertionPosition(LogicalDirection.Forward) : null;
                UpdatePictures();
                return;
            }
            rect.Offset(delta);
        }
        else
        {
            rect = PictureFrame.Resize(rect, drag.X, drag.Y, delta, proportional);
            image.Width = rect.Width;
            image.Height = rect.Height;
        }
        if (note.Kind == Kind.Board)
        {
            static double Limit(double start, double space) => Math.Clamp(start, Math.Min(0, space), Math.Max(0, space));
            InkCanvas.SetLeft(image, Limit(rect.X, board.ActualWidth - rect.Width));
            InkCanvas.SetTop(image, Limit(rect.Y, board.ActualHeight - rect.Height));
        }
        surface.UpdateLayout();
        UpdatePictures();
        Changed();
    }

    internal void EndPictureDrag(bool commit)
    {
        if (pictureDrag == null) return;
        pictureDrag = null;
        if (surface.IsMouseCaptured) surface.ReleaseMouseCapture();
        ghostBounds = Rect.Empty;
        if (commit && dropPosition != null && selectedPicture is { Tag: Guid id } image &&
            image.Parent is InlineUIContainer source && source.SiblingInlines != null &&
            (dropPosition.CompareTo(source.ElementStart) < 0 || dropPosition.CompareTo(source.ElementEnd) > 0))
        {
            using (editor.DeclareChangeBlock())
            {
                var copy = NoteImage(id, image.Width, image.Height);
                new InlineUIContainer(copy, dropPosition);
                source.SiblingInlines?.Remove(source);
                selectedPicture = copy;
            }
            editor.UpdateLayout();
            Changed();
        }
        dropPosition = null;
        UpdatePictures();
    }

    void ResetPictures()
    {
        EndPictureDrag(false);
        selectedPicture = hoveredPicture = null;
        pictureFrame.Show(Rect.Empty, Rect.Empty, null, Rect.Empty);
    }

    void DeletePicture()
    {
        var image = selectedPicture!;
        ResetPictures();
        if (note.Kind == Kind.Board) board.Children.Remove(image);
        else if (image.Parent is InlineUIContainer inline) inline.SiblingInlines?.Remove(inline);
        Changed();
    }
}
