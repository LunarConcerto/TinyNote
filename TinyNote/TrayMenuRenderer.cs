using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Color = System.Drawing.Color;
using Pen = System.Drawing.Pen;

namespace TinyNote;

// NotifyIcon uses WinForms, so draw its two popup levels with the same colors as the WPF menus.
sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
{
    static readonly Color Paper = Color.FromArgb(252, 253, 252);
    static readonly Color Line = Color.FromArgb(214, 227, 223);
    static readonly Color Ink = Color.FromArgb(35, 59, 56);
    static readonly Color Active = Color.FromArgb(6, 93, 80);
    static int Scale(ToolStrip? menu, int px) => (int)Math.Round(px * (menu?.DeviceDpi ?? 96) / 96d);

    public static void Apply(ToolStripDropDownMenu menu)
    {
        if (System.Windows.Forms.SystemInformation.HighContrast) return;
        menu.Renderer = new TrayMenuRenderer();
        menu.Font = new Font("Microsoft YaHei UI", 10f);
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = false;
        menu.Padding = new Padding(Scale(menu, 5));
        foreach (ToolStripItem item in menu.Items)
        {
            if (item is ToolStripMenuItem entry)
            {
                Pad(entry, menu);
                if (entry.HasDropDownItems && entry.DropDown is ToolStripDropDownMenu child) Apply(child);
            }
        }
    }

    public static void Pad(ToolStripMenuItem item, ToolStrip menu)
    {
        if (!SystemInformation.HighContrast)
            // WinForms includes horizontal item padding in the submenu's launch position.
            item.Padding = item.HasDropDownItems
                ? new Padding(0, Scale(menu, 6), 0, Scale(menu, 6))
                : new Padding(Scale(menu, 14), Scale(menu, 6), Scale(menu, 32), Scale(menu, 6));
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Paper);
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Line);
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected) return;
        var size = new System.Drawing.Size(Scale(e.ToolStrip, 7), Scale(e.ToolStrip, 7));
        using var brush = new SolidBrush(Color.FromArgb(225, 242, 235));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillRoundedRectangle(brush, new Rectangle(1, 0, e.Item.Width - 2, e.Item.Height), size);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var bounds = new Rectangle(Scale(e.ToolStrip, 14), 0, e.Item.Width - Scale(e.ToolStrip, 34), e.Item.Height);
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, !e.Item.Enabled ? Color.Gray : e.Item.Selected ? Active : Ink,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        if (e.Item is ToolStripMenuItem { Checked: true })
        {
            int x = e.Item.Width - Scale(e.ToolStrip, 22), y = e.Item.Height / 2;
            using var pen = new Pen(Active, Scale(e.ToolStrip, 2));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new System.Drawing.Point[] {
                new(x, y), new(x + Scale(e.ToolStrip, 4), y + Scale(e.ToolStrip, 4)),
                new(x + Scale(e.ToolStrip, 11), y - Scale(e.ToolStrip, 4)) });
        }
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Active;
        base.OnRenderArrow(e);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Line);
        int pad = Scale(e.ToolStrip, 9);
        e.Graphics.DrawLine(pen, pad, e.Item.Height / 2, e.Item.Width - pad, e.Item.Height / 2);
    }
}
