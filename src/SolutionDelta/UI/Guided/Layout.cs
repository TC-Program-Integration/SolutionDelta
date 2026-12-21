using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SolutionDelta.UI.Guided
{
    /// <summary>A control whose height depends on the width it is given (wrapped text, a stack)</summary>
    internal interface IFlow
    {
        int HeightFor(int width);
    }

    /// <summary>
    /// Whether a control has been asked to show, apart from whether its window is open yet. Control.Visible answers false for
    /// every child of a window that has not been shown, so a dialog measured before it opens would see nothing at all.
    /// </summary>
    internal static class Shown
    {
        private static readonly System.Reflection.MethodInfo GetState =
            typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(int) }, null);

        /// <summary>STATE_VISIBLE of Control: the flag set by Visible = true or false</summary>
        private const int StateVisible = 0x2;

        public static bool Own(Control c)
        {
            if (GetState == null)
            {
                return c.Visible;
            }

            return (bool)GetState.Invoke(c, new object[] { StateVisible });
        }
    }

    /// <summary>Text that wraps to the width it is given. Painted with GDI text so it matches the other controls</summary>
    internal class WrapLabel : Control, IFlow, IThemeable
    {
        private const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.Top;

        public WrapLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Color.Transparent;
            Font = Look.Body;
            ForeColor = Look.Ink;
        }

        public bool IsMuted { get; set; }

        public virtual void ApplyTheme()
        {
            measuredWidth = 0;
            ForeColor = IsMuted ? Look.Muted : Look.Ink;
            Invalidate();
        }

        private int measuredDpi;
        private int measuredWidth;
        private int measuredHeight;

        public int HeightFor(int width)
        {
            if (string.IsNullOrEmpty(Text))
            {
                return 0;
            }

            width = Math.Max(20, width);
            if (width != measuredWidth || DeviceDpi != measuredDpi)
            {
                measuredHeight = TextRenderer.MeasureText(Text, Font, new Size(width, int.MaxValue), Flags).Height;
                measuredDpi = DeviceDpi;
                measuredWidth = width;
            }
            return measuredHeight;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            measuredWidth = 0;
            base.OnTextChanged(e);
            Invalidate();
            Parent?.PerformLayout();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            measuredWidth = 0;
            base.OnFontChanged(e);
            Parent?.PerformLayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!string.IsNullOrEmpty(Text))
            {
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, Flags);
            }
        }
    }

    /// <summary>Stacks its visible children top to bottom at the full inner width, each at its own height. Optionally a bordered card</summary>
    internal class VStack : Panel, IFlow, IThemeable
    {
        private bool laying;

        public VStack()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Look.Page;
            ForeColor = Look.Ink;
        }

        public virtual void ApplyTheme()
        {
            if (Card)
            {
                BackColor = Look.Surface;
            }
            else if (BackColor != Color.Transparent)
            {
                BackColor = Parent != null && (Parent.BackColor == Look.Surface || (Parent is VStack vs && vs.Card)) ? Look.Surface : Look.Page;
            }

            ForeColor = Look.Ink;
            Invalidate();
        }

        /// <summary>Space between children</summary>
        public int Gap { get; set; } = Look.Px(8);

        /// <summary>Space inside the edges</summary>
        public Padding Inset { get; set; } = Padding.Empty;

        /// <summary>When true the stack's own height follows its content</summary>
        public bool AutoHeight { get; set; } = true;

        /// <summary>Draws a rounded surface with a hairline border</summary>
        public bool Card { get; set; }

        /// <summary>The colour behind a card's rounded corners</summary>
        public Func<Color> Behind { get; set; } = () => Look.Page;

        public int HeightFor(int width)
        {
            var inner = width - Inset.Horizontal;
            var h = Inset.Vertical;
            var count = 0;
            foreach (Control c in Controls)
            {
                if (!Shown.Own(c))
                {
                    continue;
                }

                h += (count++ > 0 ? Gap : 0) + ChildHeight(c, inner);
            }

            return h;
        }

        private static int ChildHeight(Control c, int width)
        {
            return c is IFlow f ? f.HeightFor(width) : c.Height;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (laying)
            {
                return;
            }

            laying = true;
            try
            {
                var inner = ClientSize.Width - Inset.Horizontal;
                var y = Inset.Top;
                var count = 0;
                foreach (Control c in Controls)
                {
                    if (!Shown.Own(c))
                    {
                        continue;
                    }

                    if (count++ > 0)
                    {
                        y += Gap;
                    }

                    var h = ChildHeight(c, inner);
                    c.SetBounds(Inset.Left, y, inner, h);
                    y += h;
                }

                if (AutoHeight)
                {
                    var total = y + Inset.Bottom;
                    if (Height != total)
                    {
                        Height = total;
                    }
                }
            }
            finally
            {
                laying = false;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!Card)
            {
                base.OnPaintBackground(e);
                return;
            }

            e.Graphics.Clear(Behind());
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Look.Round(r, Look.Px(12)))
            using (var fill = new SolidBrush(Look.Surface))
            using (var pen = new Pen(Look.Line))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    /// <summary>A scrolling page: one centred column with a maximum width, so lines stay short on wide windows</summary>
    internal class PageHost : Panel, IThemeable, XrmTools.UI.IDeferredPage
    {
        public bool DeferFit { get; set; }
        private bool fitting;

        public PageHost()
        {
            AutoScroll = true;
            DoubleBuffered = true;
            BackColor = Look.Page;
            Dock = DockStyle.Fill;
            Column = new VStack { Gap = Look.Px(14), BackColor = Look.Page };
            Controls.Add(Column);
            VisibleChanged += (s, e) => { if (Visible) Fit(); };
            Resize += (s, e) => Fit();
            Column.SizeChanged += (s, e) => Fit();
        }

        public virtual void ApplyTheme()
        {
            BackColor = Look.Page;
            ForeColor = Look.Ink;
            Column.BackColor = Look.Page;
            Column.ForeColor = Look.Ink;
            Invalidate();
        }

        public VStack Column { get; }

        /// <summary>The widest the column gets</summary>
        public int MaxWidth { get; set; } = Look.Px(780);

        /// <summary>Space around the column</summary>
        public int Gutter { get; set; } = Look.Px(24);

        /// <summary>Lays the column out for the current width; called when the content changes</summary>
        public void Fit()
        {
            if (DeferFit || fitting || !Shown.Own(this) || !IsHandleCreated && Width == 0)
            {
                return;
            }

            fitting = true;
            try
            {
                var margin = Gutter;
                var width = Math.Max(Look.Px(300), Math.Min(MaxWidth, ClientSize.Width - 2 * margin));
                var x = Math.Max(margin, (ClientSize.Width - width) / 2);
                var h = Column.HeightFor(width);
                Column.SetBounds(x, margin + AutoScrollPosition.Y, width, h);
                AutoScrollMinSize = new Size(0, h + 2 * margin);
            }
            finally
            {
                fitting = false;
            }
        }
    }

    /// <summary>Centres one child horizontally with a maximum width; the child fills the height</summary>
    internal class Centered : Panel, IThemeable
    {
        public Centered(Control child, int maxWidth)
        {
            Content = child;
            MaxWidth = maxWidth;
            BackColor = Look.Page;
            Dock = DockStyle.Fill;
            Controls.Add(child);
            Resize += (s, e) => Fit();
        }

        public virtual void ApplyTheme()
        {
            BackColor = Look.Page;
            ForeColor = Look.Ink;
            Invalidate();
        }

        public Control Content { get; }

        public int MaxWidth { get; set; }

        private void Fit()
        {
            var margin = Look.Px(32);
            var width = Math.Max(Look.Px(300), Math.Min(MaxWidth, ClientSize.Width - 2 * margin));
            var x = Math.Max(margin, (ClientSize.Width - width) / 2);
            Content.SetBounds(x, Look.Px(20), width, Math.Max(0, ClientSize.Height - Look.Px(20)));
        }
    }
}
