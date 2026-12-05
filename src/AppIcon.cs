using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace G710Remap
{
    /// <summary>Draws the app/tray icon at runtime (orange key cap with a "G").</summary>
    internal static class AppIcon
    {
        private static Icon cached;

        public static Icon Get()
        {
            if (cached != null) return cached;
            try
            {
                using (var bmp = new Bitmap(32, 32))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        g.Clear(Color.Transparent);
                        using (var path = RoundedRect(new Rectangle(1, 1, 30, 30), 7))
                        using (var fill = new SolidBrush(Color.FromArgb(242, 123, 26)))
                        using (var edge = new Pen(Color.FromArgb(150, 70, 10), 1.5f))
                        {
                            g.FillPath(fill, path);
                            g.DrawPath(edge, path);
                        }
                        using (var font = new Font("Segoe UI", 21f, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        {
                            g.DrawString("G", font, Brushes.White, new RectangleF(0, 0, 32, 32), sf);
                        }
                    }
                    // Clone so the icon owns its data; the HICON from GetHicon is intentionally kept for app lifetime.
                    cached = (Icon)Icon.FromHandle(bmp.GetHicon()).Clone();
                }
            }
            catch
            {
                cached = SystemIcons.Application;
            }
            return cached;
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
