using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TinyNote;

sealed partial class StickerWindow
{
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    readonly ScaleTransform scale = new();
    double zoom, fromZoom, targetZoom;
    long zoomStart;
    bool animating, applyingZoom;
    Point screenPivot, paperPivot;
    Size zoomBounds;

    void SetScale(double value)
    {
        zoom = Math.Clamp(value, .5, 3);
        MinWidth = 220 * zoom;
        MinHeight = 140 * zoom;
        scale.ScaleX = scale.ScaleY = zoom;
        paper.RenderTransform = scale;
        ring.CornerRadius = new CornerRadius(AllowsTransparency ? 12 * zoom : 8);
    }

    // Only a manual resize changes the logical page. Rounding the native window
    // to whole pixels on every frame must not rewrap the document.
    void SizePaper(Size size)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        if (Math.Round(size.Width * dpi.DpiScaleX) == zoomBounds.Width &&
            Math.Round(size.Height * dpi.DpiScaleY) == zoomBounds.Height) return;
        zoomBounds = default;
        paper.Width = size.Width / zoom;
        paper.Height = size.Height / zoom;
    }

    void ZoomWheel(object sender, MouseWheelEventArgs e)
    {
        if (!IsActive || !IsMouseOver || moving || ContextMenu.IsOpen || Mouse.Captured != null) return;
        e.Handled = true;
        ZoomAt(e.GetPosition(this), e.Delta);
    }

    internal void ZoomAt(Point pivot, int delta)
    {
        var next = Math.Clamp(Math.Round((animating ? targetZoom : zoom) + delta / 1200d, 6), .5, 3);
        if (animating && next == targetZoom) return;
        var position = PointToScreen(pivot);
        if (!animating || position != screenPivot)
        {
            screenPivot = position;
            paperPivot = new Point(pivot.X / zoom, pivot.Y / zoom);
        }
        fromZoom = zoom;
        targetZoom = next;
        zoomStart = Stopwatch.GetTimestamp();
        if (animating) return;
        animating = true;
        if (!SystemParameters.ClientAreaAnimation || next == zoom) { FinishZoom(); return; }
        CompositionTarget.Rendering += ZoomFrame;
    }

    void ZoomFrame(object? sender, EventArgs e)
    {
        var t = Stopwatch.GetElapsedTime(zoomStart).TotalMilliseconds / 100;
        if (t >= 1) FinishZoom();
        else ApplyZoom(targetZoom + (fromZoom - targetZoom) * (1 - t) * (1 - t));
    }

    void FinishZoom()
    {
        if (!animating) return;
        CompositionTarget.Rendering -= ZoomFrame;
        animating = false;
        ApplyZoom(targetZoom);
    }

    void ApplyZoom(double next)
    {
        if (next == zoom) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        int x = (int)Math.Round(screenPivot.X - paperPivot.X * next * dpi.DpiScaleX);
        int y = (int)Math.Round(screenPivot.Y - paperPivot.Y * next * dpi.DpiScaleY);
        int width = (int)Math.Round(paper.Width * next * dpi.DpiScaleX);
        int height = (int)Math.Round(paper.Height * next * dpi.DpiScaleY);
        zoomBounds = new Size(width, height);
        applyingZoom = true;
        try
        {
            // Move all four edges together. Lower constraints before shrinking,
            // raise them after growing to avoid an intermediate native resize.
            var old = zoom;
            if (next < old) SetScale(next);
            const uint noZOrder = 4, noActivate = 16, noCopyBits = 256;
            if (!SetWindowPos(new WindowInteropHelper(this).Handle, 0, x, y, width, height,
                noZOrder | noActivate | noCopyBits))
            {
                SetScale(old);
                return;
            }
            if (next > old) SetScale(next);
        }
        finally { applyingZoom = false; }
        Schedule();
    }
}
