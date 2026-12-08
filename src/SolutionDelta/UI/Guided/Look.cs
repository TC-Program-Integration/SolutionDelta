using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using XrmTools.UI;

namespace SolutionDelta.UI.Guided
{
    /// <summary>Colours, fonts and sizes of the guided screens. Delegates to XrmTools.UI.Theme for all themes</summary>
    internal static class Look
    {
        private static float scale;

        /// <summary>The screen's scale against 96 dpi, read once</summary>
        public static float Scale
        {
            get
            {
                if (scale <= 0)
                {
                    using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    {
                        scale = Math.Max(1f, g.DpiX / 96f);
                    }
                }

                return scale;
            }
        }

        /// <summary>A pixel size scaled to the screen</summary>
        public static int Px(int pixels)
        {
            return (int)Math.Round(pixels * Scale);
        }

        public static readonly Font Body = new Font("Segoe UI", 10.5f);
        public static readonly Font Small = new Font("Segoe UI", 9.5f);
        public static readonly Font Strong = new Font("Segoe UI Semibold", 10.5f);
        public static readonly Font Heading = new Font("Segoe UI Semibold", 13f);
        public static readonly Font Bold = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI Semibold", 20f);
        public static readonly Font Big = new Font("Segoe UI Semibold", 26f);
        public static readonly Font Mono = new Font("Consolas", 10f);

        /// <summary>The window behind everything</summary>
        public static Color Page => Theme.Page;

        /// <summary>Raised areas, the table and inputs</summary>
        public static Color Surface => Theme.Surface;

        /// <summary>Hairlines and borders</summary>
        public static Color Line => Theme.Line;

        /// <summary>Main text</summary>
        public static Color Ink => Theme.Ink;

        /// <summary>Secondary text (at least 4.5:1 on Surface)</summary>
        public static Color Muted => Theme.Muted;

        /// <summary>The one accent colour: the primary action and the current step</summary>
        public static Color Accent => Theme.Accent;

        public static Color AccentHover => Theme.AccentHover;

        public static Color AccentPressed => Theme.AccentPressed;

        /// <summary>Text on the accent colour</summary>
        public static Color OnAccent => Theme.OnAccent;

        /// <summary>A light wash of the accent, for the selected tile</summary>
        public static Color AccentWash => Theme.AccentWash;

        /// <summary>The fill of a disabled button</summary>
        public static Color Disabled => Theme.Disabled;

        /// <summary>The text of a disabled button</summary>
        public static Color DisabledInk => Theme.DisabledInk;

        /// <summary>Warning or error foreground colour</summary>
        public static Color Danger => Theme.Danger;

        public static Color AddedInk => Theme.AddedInk;

        public static Color AddedBack => Theme.AddedBack;

        public static Color RemovedInk => Theme.RemovedInk;

        public static Color RemovedBack => Theme.RemovedBack;

        /// <summary>A rounded rectangle path</summary>
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var d = Math.Max(1, radius * 2);
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>The small icons, drawn as shapes in one stroke weight so they stay sharp at any scale</summary>
    internal static class Glyphs
    {
        /// <summary>The icon of a severity: check, warning, information or stop</summary>
        public static void Draw(Graphics g, Severity s, Rectangle r, Color color)
        {
            switch (s)
            {
                case Severity.Good: Check(g, r, color); break;
                case Severity.Warn: Warning(g, r, color); break;
                case Severity.Danger: Stop(g, r, color); break;
                default: Info(g, r, color); break;
            }
        }

        private static Pen PenOf(Color c, float width)
        {
            return new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        }

        public static void Check(Graphics g, Rectangle r, Color c)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = PenOf(c, 2.2f * Look.Scale))
            {
                g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                g.DrawLines(pen, new[]
                {
                    new PointF(r.X + r.Width * 0.28f, r.Y + r.Height * 0.52f),
                    new PointF(r.X + r.Width * 0.45f, r.Y + r.Height * 0.68f),
                    new PointF(r.X + r.Width * 0.74f, r.Y + r.Height * 0.34f)
                });
            }

            g.SmoothingMode = old;
        }

        public static void Warning(Graphics g, Rectangle r, Color c)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = PenOf(c, 2.2f * Look.Scale))
            using (var fill = new SolidBrush(c))
            {
                g.DrawPolygon(pen, new[]
                {
                    new PointF(r.X + r.Width / 2f, r.Y + 1.5f),
                    new PointF(r.Right - 1.5f, r.Bottom - 2.5f),
                    new PointF(r.X + 1.5f, r.Bottom - 2.5f)
                });
                g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height * 0.38f, r.X + r.Width / 2f, r.Y + r.Height * 0.62f);
                var dot = 2.6f * Look.Scale;
                g.FillEllipse(fill, r.X + r.Width / 2f - dot / 2, r.Y + r.Height * 0.74f - dot / 2, dot, dot);
            }

            g.SmoothingMode = old;
        }

        public static void Info(Graphics g, Rectangle r, Color c)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = PenOf(c, 2.2f * Look.Scale))
            using (var fill = new SolidBrush(c))
            {
                g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height * 0.46f, r.X + r.Width / 2f, r.Y + r.Height * 0.72f);
                var dot = 2.8f * Look.Scale;
                g.FillEllipse(fill, r.X + r.Width / 2f - dot / 2, r.Y + r.Height * 0.3f - dot / 2, dot, dot);
            }

            g.SmoothingMode = old;
        }

        public static void Stop(Graphics g, Rectangle r, Color c)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = PenOf(c, 2.2f * Look.Scale))
            {
                g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                g.DrawLine(pen, r.X + r.Width * 0.3f, r.Y + r.Height * 0.3f, r.X + r.Width * 0.7f, r.Y + r.Height * 0.7f);
            }

            g.SmoothingMode = old;
        }

        /// <summary>A chevron pointing right (closed) or down (open)</summary>
        public static void Chevron(Graphics g, Rectangle r, Color c, bool open)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = PenOf(c, 2f * Look.Scale))
            {
                var cx = r.X + r.Width / 2f;
                var cy = r.Y + r.Height / 2f;
                var s = r.Width * 0.22f;
                if (open)
                {
                    g.DrawLines(pen, new[] { new PointF(cx - s * 1.4f, cy - s * 0.7f), new PointF(cx, cy + s * 0.7f), new PointF(cx + s * 1.4f, cy - s * 0.7f) });
                }
                else
                {
                    g.DrawLines(pen, new[] { new PointF(cx - s * 0.7f, cy - s * 1.4f), new PointF(cx + s * 0.7f, cy), new PointF(cx - s * 0.7f, cy + s * 1.4f) });
                }
            }

            g.SmoothingMode = old;
        }

        /// <summary>Split-circle theme contrast emblem with accent dot</summary>
        public static void ThemeIcon(Graphics g, Rectangle r, Color ink, Color accent)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var circle = new RectangleF(r.X + 1f, r.Y + 1f, r.Width - 2f, r.Height - 2f);
            using (var fill = new SolidBrush(accent))
            using (var pen = new Pen(ink, 1.8f * Look.Scale))
            {
                g.FillPie(fill, circle.X, circle.Y, circle.Width, circle.Height, -90, 180);
                g.DrawEllipse(pen, circle);
            }

            g.SmoothingMode = old;
        }
    }
}
