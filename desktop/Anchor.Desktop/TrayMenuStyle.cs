using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Anchor.Desktop;

/// <summary>
/// Applies the tray ContextMenuStrip dark theme. Pin-dock WPF menus are unchanged.
/// </summary>
internal static class TrayMenuStyle
{
    private static readonly Color Surface = FromRgb(TrayMenuTheme.SurfaceRgb);
    private static readonly Color Border = FromRgb(TrayMenuTheme.BorderRgb);
    private static readonly Color Text = FromRgb(TrayMenuTheme.TextRgb);
    private static readonly Color Muted = FromRgb(TrayMenuTheme.MutedRgb);
    private static readonly Color Hover = FromRgb(TrayMenuTheme.HoverRgb);
    private static readonly Color CheckMark = FromRgb(TrayMenuTheme.CheckMarkRgb);
    private static readonly Color Separator = FromRgb(TrayMenuTheme.SeparatorRgb);

    public static void ApplyDarkTheme(ContextMenuStrip menu)
    {
        menu.BackColor = Surface;
        menu.ForeColor = Text;
        menu.ShowImageMargin = true;
        menu.ShowCheckMargin = true;
        menu.Renderer = new TrayDarkMenuRenderer();
        menu.ItemAdded += (_, e) =>
        {
            if (e.Item != null)
                StyleItem(e.Item);
        };
        foreach (ToolStripItem item in menu.Items)
            StyleItem(item);
    }

    private static void StyleItem(ToolStripItem item)
    {
        item.BackColor = Surface;
        item.ForeColor = item.Enabled ? Text : Muted;
        if (item is ToolStripMenuItem menuItem)
        {
            foreach (ToolStripItem child in menuItem.DropDownItems)
                StyleItem(child);
        }
    }

    private static Color FromRgb((byte R, byte G, byte B) rgb)
        => Color.FromArgb(rgb.R, rgb.G, rgb.B);

    private sealed class TrayDarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Surface;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Border;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color MenuItemPressedGradientMiddle => Hover;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color SeparatorDark => Separator;
        public override Color SeparatorLight => Surface;
        public override Color CheckBackground => Hover;
        public override Color CheckSelectedBackground => Hover;
        public override Color CheckPressedBackground => Hover;
        public override Color ToolStripBorder => Border;
        public override Color RaftingContainerGradientBegin => Surface;
        public override Color RaftingContainerGradientEnd => Surface;
    }

    private sealed class TrayDarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public TrayDarkMenuRenderer() : base(new TrayDarkColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Surface);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var bounds = e.AffectedBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            bounds.Width -= 1;
            bounds.Height -= 1;
            using var pen = new Pen(Border);
            e.Graphics.DrawRectangle(pen, bounds);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(Surface);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(Point.Empty, e.Item.Size);
            var fill = e.Item.Selected && e.Item.Enabled ? Hover : Surface;
            using var brush = new SolidBrush(fill);
            e.Graphics.FillRectangle(brush, rect);
            if (e.Item.Selected && e.Item.Enabled)
            {
                var border = rect;
                border.Width -= 1;
                border.Height -= 1;
                using var pen = new Pen(Border);
                e.Graphics.DrawRectangle(pen, border);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Separator);
            if (e.Vertical)
            {
                var x = e.Item.Width / 2;
                e.Graphics.DrawLine(pen, x, 4, x, e.Item.Height - 4);
            }
            else
            {
                var y = Math.Max(1, e.Item.Height / 2);
                e.Graphics.DrawLine(pen, 8, y, Math.Max(8, e.Item.Width - 8), y);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var box = e.ImageRectangle;
            if (box.Width <= 0 || box.Height <= 0) return;

            var g = e.Graphics;
            var previous = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (var fill = new SolidBrush(Hover))
                    g.FillRectangle(fill, box);
                using (var outline = new Pen(Muted))
                {
                    var frame = box;
                    frame.Width -= 1;
                    frame.Height -= 1;
                    g.DrawRectangle(outline, frame);
                }

                using var pen = new Pen(CheckMark, 1.8f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                var left = box.Left + 3;
                var midX = box.Left + box.Width / 2 - 1;
                var right = box.Right - 3;
                var midY = box.Top + box.Height / 2 + 1;
                var bottom = box.Bottom - 4;
                var top = box.Top + 4;
                g.DrawLines(pen, new[]
                {
                    new Point(left, midY),
                    new Point(midX, bottom),
                    new Point(right, top)
                });
            }
            finally
            {
                g.SmoothingMode = previous;
            }
        }
    }
}
