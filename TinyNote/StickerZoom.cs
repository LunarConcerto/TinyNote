using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TinyNote;

sealed partial class StickerWindow
{
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    readonly ScaleTransform scale = new();
    double zoom, targetZoom;
    DispatcherOperation? pendingZoom;
    bool applyingZoom;
    Point screenPivot, paperPivot;
    Size zoomBounds;

    void SetScale(double value)
    {
        paper.RenderTransform = scale;
        ScaleContent(Math.Clamp(value, .5, 3));
        SetMinimumSize();
    }

    void SetMinimumSize()
    {
        MinWidth = 220 * zoom;
        MinHeight = 140 * zoom;
    }

    void ScaleContent(double value)
    {
        zoom = value;
        scale.ScaleX = scale.ScaleY = zoom;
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
        var next = Math.Clamp(Math.Round((pendingZoom != null ? targetZoom : zoom) + delta / 1200d, 6), .5, 3);
        var position = PointToScreen(pivot);
        if (pendingZoom == null || position != screenPivot)
        {
            screenPivot = position;
            paperPivot = new Point(pivot.X / zoom, pivot.Y / zoom);
        }
        targetZoom = next;
        // Coalesce input before layout. Never resize the HWND inside WPF's rendering callback.
        pendingZoom ??= Dispatcher.InvokeAsync(FinishZoom, DispatcherPriority.Render);
    }

    void FinishZoom()
    {
        if (pendingZoom == null) return;
        if (pendingZoom.Status == DispatcherOperationStatus.Pending) pendingZoom.Abort();
        pendingZoom = null;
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
            // WM_SIZE can synchronously render the new bounds. Always prepare
            // the matching content first, even when enlarging the window.
            var old = zoom;
            ScaleContent(next);
            if (next < old) SetMinimumSize();
            const uint noZOrder = 4, noActivate = 16, noCopyBits = 256;
            if (!SetWindowPos(new WindowInteropHelper(this).Handle, 0, x, y, width, height,
                noZOrder | noActivate | noCopyBits))
            {
                SetScale(old);
                return;
            }
            if (next > old) SetMinimumSize();
            UpdateLayout();
        }
        finally { applyingZoom = false; }
        Schedule();
    }
}
