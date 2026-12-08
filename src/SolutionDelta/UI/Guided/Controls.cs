using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using XrmTools.UI;

namespace SolutionDelta.UI.Guided
{
    internal enum ButtonKind
    {
        /// <summary>The one main action of a screen</summary>
        Primary,

        /// <summary>An ordinary action</summary>
        Secondary,

        /// <summary>A text-only action</summary>
        Quiet
    }

    /// <summary>A rounded button in the guided look: at least 40 px high, with antialiased rounded corners, visible focus ring, and a clear disabled state</summary>
    internal class FlatButton : Button, IThemeable
    {
        private ButtonKind kind;
        private bool hot;
        private bool pressed;

        public FlatButton(string text, ButtonKind kind, Action click = null)
        {
            this.kind = kind;
            Text = text;
            FlatStyle = FlatStyle.Flat;
            Font = Look.Strong;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Look.Px(12), Look.Px(2), Look.Px(12), Look.Px(2));
            MinimumSize = new Size(kind == ButtonKind.Quiet ? Look.Px(40) : Look.Px(96), Look.Px(40));
            Margin = new Padding(0, 0, Look.Px(10), 0);
            FlatAppearance.BorderSize = 0;
            EnabledChanged += (s, e) => Apply();
            Paint += (s, e) => PaintRounded(e);
            if (click != null)
            {
                Click += (s, e) => click();
            }

            Apply();
        }

        /// <summary>The weight of the button; changing it restyles it (a button that is the main action until its job is done)</summary>
        public ButtonKind Kind
        {
            get { return kind; }
            set
            {
                kind = value;
                Apply();
            }
        }

        public void ApplyTheme()
        {
            Apply();
        }

        private Color BehindColor()
        {
            for (var p = Parent; p != null; p = p.Parent)
            {
                if (p.BackColor != Color.Transparent && p.BackColor != Color.Empty)
                {
                    return p.BackColor;
                }
            }

            return Look.Page;
        }

        /// <summary>Sets the colours for the current state</summary>
        public void Apply()
        {
            var behind = BehindColor();
            var quietBorder = behind;
            if (!Enabled)
            {
                BackColor = kind == ButtonKind.Quiet ? behind : Look.Disabled;
                ForeColor = Look.DisabledInk;
                FlatAppearance.BorderColor = kind == ButtonKind.Quiet ? quietBorder : Look.Disabled;
                FlatAppearance.MouseOverBackColor = BackColor;
                FlatAppearance.MouseDownBackColor = BackColor;
                Cursor = Cursors.Default;
                Invalidate();
                return;
            }

            Cursor = Cursors.Hand;
            switch (kind)
            {
                case ButtonKind.Primary:
                    BackColor = Look.Accent;
                    ForeColor = Look.OnAccent;
                    FlatAppearance.BorderColor = Look.Accent;
                    FlatAppearance.MouseOverBackColor = Look.AccentHover;
                    FlatAppearance.MouseDownBackColor = Look.AccentPressed;
                    break;

                case ButtonKind.Secondary:
                    BackColor = Look.Surface;
                    ForeColor = Look.Ink;
                    FlatAppearance.BorderColor = Look.Muted;
                    FlatAppearance.MouseOverBackColor = Look.AccentWash;
                    FlatAppearance.MouseDownBackColor = Look.Line;
                    break;

                default:
                    BackColor = behind;
                    ForeColor = Look.Accent;
                    FlatAppearance.BorderColor = quietBorder;
                    FlatAppearance.MouseOverBackColor = Look.AccentWash;
                    FlatAppearance.MouseDownBackColor = Look.Line;
                    break;
            }

            Invalidate();
        }

        private void PaintRounded(PaintEventArgs e)
        {
            var behind = BehindColor();
            if (Width < 4 || Height < 4)
            {
                return;
            }

            using (var buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, ClientRectangle))
            {
                var g = buffer.Graphics;
                g.Clear(behind);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                var radius = Math.Min(Look.Px(8), Math.Max(3, Math.Min(Width, Height) / 3));

                Color fill;
                Color border;
                Color fore;
                if (!Enabled)
                {
                    fill = kind == ButtonKind.Quiet ? behind : Look.Disabled;
                    border = fill;
                    fore = Look.DisabledInk;
                }
                else if (kind == ButtonKind.Primary)
                {
                    fill = pressed ? Look.AccentPressed : hot ? Look.AccentHover : Look.Accent;
                    border = Focused ? Look.Ink : fill;
                    fore = Look.OnAccent;
                }
                else if (kind == ButtonKind.Secondary)
                {
                    fill = pressed ? Look.Line : hot ? Look.AccentWash : Look.Surface;
                    border = Focused || hot ? Look.Accent : Look.Muted;
                    fore = Look.Ink;
                }
                else
                {
                    fill = pressed ? Look.Line : hot ? Look.AccentWash : behind;
                    border = Focused || hot ? Look.Accent : behind;
                    fore = Look.Accent;
                }

                using (var path = Look.Round(rect, radius))
                using (var brush = new SolidBrush(fill))
                using (var pen = new Pen(border, Focused && Enabled ? 1.5f : 1f))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }

                if (Focused && Enabled && rect.Width > 8 && rect.Height > 8)
                {
                    var focusRect = Rectangle.Inflate(rect, -Look.Px(3), -Look.Px(3));
                    using (var focusPath = Look.Round(focusRect, Math.Max(2, radius - Look.Px(2))))
                    using (var focusPen = new Pen(kind == ButtonKind.Primary ? Look.OnAccent : Look.Accent, 1f) { DashStyle = DashStyle.Dot })
                    {
                        g.DrawPath(focusPen, focusPath);
                    }
                }

                if (!string.IsNullOrEmpty(Text))
                {
                    var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
                    if (!UseMnemonic)
                    {
                        flags |= TextFormatFlags.NoPrefix;
                    }

                    TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore, flags);
                }

                buffer.Render(e.Graphics);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hot = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = false;
            pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            pressed = false;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs kevent)
        {
            base.OnKeyDown(kevent);
            if (kevent.KeyCode == Keys.Space)
            {
                pressed = true;
                Invalidate();
            }
        }

        protected override void OnKeyUp(KeyEventArgs kevent)
        {
            base.OnKeyUp(kevent);
            if (kevent.KeyCode == Keys.Space)
            {
                pressed = false;
                Invalidate();
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnParentBackColorChanged(EventArgs e)
        {
            base.OnParentBackColorChanged(e);
            Apply();
        }
    }

    /// <summary>A tinted message with an icon and, optionally, one action. The word and the icon carry the meaning, not the colour alone</summary>
    internal class Callout : Control, IFlow, IThemeable
    {
        private Severity tone;
        private string actionText = string.Empty;
        private Rectangle actionBounds;

        public Callout(Severity tone = Severity.Info)
        {
            this.tone = tone;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = false;
            Font = Look.Body;
        }

        public event EventHandler ActionClick;

        public Severity Tone
        {
            get { return tone; }
            set
            {
                tone = value;
                Invalidate();
            }
        }

        /// <summary>The label of the action under the text; empty for none</summary>
        public string ActionText
        {
            get { return actionText; }
            set
            {
                actionText = value ?? string.Empty;
                TabStop = actionText.Length > 0;
                Parent?.PerformLayout();
                Invalidate();
            }
        }

        private int Pad => Look.Px(14);

        private int IconSize => Look.Px(22);

        private int TextLeft => Pad + IconSize + Look.Px(12);

        private int ActionHeight => TextRenderer.MeasureText("Ag", Look.Strong).Height;

        public int HeightFor(int width)
        {
            if (string.IsNullOrEmpty(Text))
            {
                return 0;
            }

            var textWidth = Math.Max(Look.Px(80), width - TextLeft - Pad);
            var text = TextRenderer.MeasureText(Text, Font, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Height;
            var action = actionText.Length > 0 ? Look.Px(8) + ActionHeight : 0;
            return Math.Max(IconSize, text + action) + 2 * Look.Px(12);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            AccessibleName = Text;
            Parent?.PerformLayout();
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Look.Page);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Look.Round(new Rectangle(0, 0, Width - 1, Height - 1), Look.Px(10)))
            using (var fill = new SolidBrush(Theme.Back(tone)))
            {
                g.FillPath(fill, path);
            }

            var fore = Theme.Fore(tone);
            Glyphs.Draw(g, tone, new Rectangle(Pad, Look.Px(12), IconSize, IconSize), fore);
            var textWidth = Math.Max(Look.Px(80), Width - TextLeft - Pad);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.Top;
            var textHeight = TextRenderer.MeasureText(Text, Font, new Size(textWidth, int.MaxValue), flags).Height;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(TextLeft, Look.Px(12), textWidth, textHeight), fore, flags);
            actionBounds = Rectangle.Empty;
            if (actionText.Length > 0)
            {
                var size = TextRenderer.MeasureText(actionText, Look.Strong);
                actionBounds = new Rectangle(TextLeft, Look.Px(12) + textHeight + Look.Px(8), size.Width, size.Height);
                using (var underlined = new Font(Look.Strong, FontStyle.Underline | FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, actionText, underlined, actionBounds.Location, fore, TextFormatFlags.NoPadding);
                }

                if (Focused)
                {
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(actionBounds, 3, 2), fore, Theme.Back(tone));
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = actionBounds.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (actionBounds.Contains(e.Location))
            {
                ActionClick?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (actionText.Length > 0 && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
            {
                ActionClick?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        public void ApplyTheme()
        {
            Invalidate();
        }
    }

    /// <summary>A number with a label, that selects the list it counts. Keyboard focusable</summary>
    internal class StatTile : Control, IThemeable
    {
        private bool selected;
        private bool hot;

        public StatTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Height = Look.Px(76);
            Font = Look.Body;
        }

        public int Value { get; set; }

        public string Caption { get; set; } = string.Empty;

        public Severity Tone { get; set; } = Severity.Info;

        public bool Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                Invalidate();
            }
        }

        /// <summary>Selects the tile as a click does</summary>
        public void PerformClick()
        {
            OnClick(EventArgs.Empty);
        }

        public void Set(int value, string caption, Severity tone)
        {
            Value = value;
            Caption = caption;
            Tone = tone;
            AccessibleName = value.ToString("N0") + " " + caption;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Look.Page);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = Look.Round(rect, Look.Px(12)))
            using (var fill = new SolidBrush(selected ? Look.AccentWash : hot ? Look.AccentWash : Look.Surface))
            using (var pen = new Pen(selected ? Look.Accent : Look.Line, selected ? 2.5f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var pad = Look.Px(14);
            TextRenderer.DrawText(g, Value.ToString("N0"), Look.Big, new Point(pad - 2, Look.Px(8)), Look.Ink, TextFormatFlags.NoPadding);
            var size = Look.Px(18);
            Glyphs.Draw(g, Tone, new Rectangle(Width - pad - size, pad, size, size), Theme.Fore(Tone));
            var caption = new Rectangle(pad, Height - Look.Px(32), Width - 2 * pad, Look.Px(24));
            TextRenderer.DrawText(g, Caption, Look.Strong, caption, Look.Ink, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
            if (Focused)
            {
                ControlPaint.DrawFocusRectangle(g, new Rectangle(4, 4, Width - 8, Height - 8), Look.Ink, selected ? Look.AccentWash : Look.Surface);
            }
        }

        public void ApplyTheme()
        {
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hot = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }
    }

    /// <summary>Lays its tiles out side by side with equal widths</summary>
    internal class TileRow : Panel
    {
        public TileRow()
        {
            Height = Look.Px(76);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            var visible = 0;
            foreach (Control c in Controls)
            {
                if (Shown.Own(c))
                {
                    visible++;
                }
            }

            if (visible == 0)
            {
                return;
            }

            var gap = Look.Px(12);
            var width = (ClientSize.Width - gap * (visible - 1)) / visible;
            var x = 0;
            foreach (Control c in Controls)
            {
                if (!Shown.Own(c))
                {
                    continue;
                }

                c.SetBounds(x, 0, width, Height);
                x += width + gap;
            }
        }
    }

    /// <summary>The four steps across the top: done (check), current (ring) and next. Done steps can be clicked to go back</summary>
    internal class StepperBar : Control, IThemeable
    {
        private readonly string[] names;
        private int current;
        private bool[] enabled;

        public StepperBar(params string[] names)
        {
            this.names = names;
            enabled = new bool[names.Length];
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Look.Px(52);
            Font = Look.Body;
            AccessibleName = "Steps";
        }

        /// <summary>Raised with the index of a step the user clicked</summary>
        public event Action<int> StepClicked;

        public int Current => current;

        /// <summary>Draws a hairline under the bar; off when it sits inside the header, which draws its own</summary>
        public bool Border { get; set; } = true;

        /// <summary>Sets the current step and which steps may be opened</summary>
        public void Set(int currentStep, bool[] enabledSteps)
        {
            current = currentStep;
            enabled = enabledSteps;
            Invalidate();
        }

        private Rectangle Cell(int i)
        {
            var w = ClientSize.Width / names.Length;
            return new Rectangle(i * w, 0, w, Height);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Look.Surface);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Border)
            {
                using (var line = new Pen(Look.Line))
                {
                    g.DrawLine(line, 0, Height - 1, Width, Height - 1);
                }
            }

            var d = Look.Px(26);
            for (var i = 0; i < names.Length; i++)
            {
                var cell = Cell(i);
                var done = i < current;
                var isCurrent = i == current;
                var usable = enabled != null && i < enabled.Length && enabled[i];
                var circle = new Rectangle(cell.X + Look.Px(12), (Height - d) / 2, d, d);

                // The connector to the next step
                if (i < names.Length - 1)
                {
                    var label = TextRenderer.MeasureText(names[i], isCurrent ? Look.Strong : Look.Body);
                    var from = circle.Right + Look.Px(10) + label.Width + Look.Px(14);
                    var to = Cell(i + 1).X + Look.Px(12) - Look.Px(10);
                    if (to > from)
                    {
                        using (var pen = new Pen(done ? Look.Accent : Look.Line, 2f))
                        {
                            g.DrawLine(pen, from, Height / 2, to, Height / 2);
                        }
                    }
                }

                if (done)
                {
                    using (var fill = new SolidBrush(Look.Accent))
                    {
                        g.FillEllipse(fill, circle);
                    }

                    using (var pen = new Pen(Look.OnAccent, 2.4f * Look.Scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        g.DrawLines(pen, new[]
                        {
                            new PointF(circle.X + d * 0.3f, circle.Y + d * 0.52f),
                            new PointF(circle.X + d * 0.45f, circle.Y + d * 0.67f),
                            new PointF(circle.X + d * 0.72f, circle.Y + d * 0.35f)
                        });
                    }
                }
                else
                {
                    var ring = isCurrent ? Look.Accent : (usable ? Look.Muted : Look.Line);
                    using (var pen = new Pen(ring, isCurrent ? 2.6f : 1.6f))
                    {
                        g.DrawEllipse(pen, circle.X + 1, circle.Y + 1, d - 2, d - 2);
                    }

                    TextRenderer.DrawText(g, (i + 1).ToString(), Look.Strong, circle, isCurrent ? Look.Accent : (usable ? Look.Muted : Look.DisabledInk),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                var textRect = new Rectangle(circle.Right + Look.Px(10), 0, Math.Max(10, cell.Right - circle.Right - Look.Px(14)), Height);
                var ink = isCurrent || done ? Look.Ink : (usable ? Look.Muted : Look.DisabledInk);
                TextRenderer.DrawText(g, names[i], isCurrent ? Look.Strong : Look.Body, textRect, ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }

        private int HitStep(Point p)
        {
            for (var i = 0; i < names.Length; i++)
            {
                if (Cell(i).Contains(p))
                {
                    return i;
                }
            }

            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var i = HitStep(e.Location);
            Cursor = i >= 0 && i != current && enabled != null && i < enabled.Length && enabled[i] ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var i = HitStep(e.Location);
            if (i >= 0 && i != current && enabled != null && i < enabled.Length && enabled[i])
            {
                StepClicked?.Invoke(i);
            }
        }

        public void ApplyTheme()
        {
            Invalidate();
        }
    }

    /// <summary>A small rounded label at the top right that says where the changes would go and whether that is safe</summary>
    internal class EnvChip : Control, IThemeable
    {
        private Severity tone = Severity.Info;

        public EnvChip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            TabStop = false;
            Font = Look.Strong;
            Height = Look.Px(32);
            Set("Not connected", Severity.Info);
        }

        public Severity Tone => tone;

        public void ApplyTheme()
        {
            Invalidate();
        }

        /// <summary>Shows the text with the colours and icon of a severity, and sizes the chip to fit</summary>
        public void Set(string text, Severity severity)
        {
            tone = severity;
            Text = text;
            AccessibleName = text;
            var size = TextRenderer.MeasureText(text, Font, new Size(Look.Px(520), Height), TextFormatFlags.NoPadding);
            Width = Math.Min(Look.Px(260), size.Width + Look.Px(48));
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Look.Surface);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var neutral = tone == Severity.Info;
            var back = neutral ? Look.Page : Theme.Back(tone);
            var fore = neutral ? Look.Muted : Theme.Fore(tone);
            using (var path = Look.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
            using (var fill = new SolidBrush(back))
            using (var pen = new Pen(neutral ? Look.Line : back))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var icon = Look.Px(16);
            Glyphs.Draw(g, tone, new Rectangle(Look.Px(10), (Height - icon) / 2, icon, icon), fore);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Look.Px(10) + icon + Look.Px(8), 0, Width - icon - Look.Px(26), Height), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Two or three choices side by side, one selected, for switching how a list is shown</summary>
    internal class SegmentedToggle : Control, IThemeable
    {
        private readonly string[] options;
        private int selected;

        public SegmentedToggle(params string[] options)
        {
            this.options = options;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
            Font = Look.Strong;
            Height = Look.Px(36);
            var w = 0;
            foreach (var o in options)
            {
                w += TextRenderer.MeasureText(o, Font).Width + Look.Px(32);
            }

            Width = w;
            AccessibleName = "View";
        }

        public event EventHandler SelectedChanged;

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (selected == value)
                {
                    return;
                }

                selected = value;
                Invalidate();
                SelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private Rectangle Segment(int i)
        {
            var w = Width / options.Length;
            return new Rectangle(i * w, 0, i == options.Length - 1 ? Width - i * w : w, Height);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Look.Page);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = Look.Round(new Rectangle(0, 0, Width - 1, Height - 1), Look.Px(8)))
            using (var fill = new SolidBrush(Look.Surface))
            using (var pen = new Pen(Look.Line))
            {
                g.FillPath(fill, track);
                g.DrawPath(pen, track);
            }

            for (var i = 0; i < options.Length; i++)
            {
                var seg = Segment(i);
                if (i == selected)
                {
                    using (var path = Look.Round(Rectangle.Inflate(seg, -3, -3), Look.Px(6)))
                    using (var fill = new SolidBrush(Look.Accent))
                    {
                        g.FillPath(fill, path);
                    }
                }

                TextRenderer.DrawText(g, options[i], Font, seg, i == selected ? Look.OnAccent : Look.Ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            if (Focused)
            {
                ControlPaint.DrawFocusRectangle(g, new Rectangle(3, 3, Width - 6, Height - 6), Look.Ink, Look.Surface);
            }
        }

        public void ApplyTheme()
        {
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Focus();
            for (var i = 0; i < options.Length; i++)
            {
                if (Segment(i).Contains(e.Location))
                {
                    SelectedIndex = i;
                }
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left && selected > 0)
            {
                SelectedIndex = selected - 1;
            }
            else if (e.KeyCode == Keys.Right && selected < options.Length - 1)
            {
                SelectedIndex = selected + 1;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }
    }

    /// <summary>A heading you click to show or hide the content under it</summary>
    internal class Expander : VStack
    {
        private readonly ExpanderHeader header;

        public Expander(string title)
        {
            Gap = Look.Px(4);
            header = new ExpanderHeader { Text = title };
            Body = new VStack { Gap = Look.Px(10), Visible = false, Inset = new Padding(Look.Px(4), Look.Px(4), 0, Look.Px(4)) };
            header.Click += (s, e) => Expanded = !Expanded;
            Controls.Add(header);
            Controls.Add(Body);
        }

        public override void ApplyTheme()
        {
            base.ApplyTheme();
            header.Invalidate();
        }

        public VStack Body { get; }

        public string Title
        {
            get { return header.Text; }
            set { header.Text = value; }
        }

        public bool Expanded
        {
            get { return Body.Visible; }
            set
            {
                Body.Visible = value;
                header.Open = value;
                PerformLayout();
            }
        }

        private class ExpanderHeader : Control
        {
            private bool open;

            public ExpanderHeader()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.StandardClick, true);
                TabStop = true;
                Cursor = Cursors.Hand;
                Height = Look.Px(34);
                Font = Look.Strong;
            }

            public bool Open
            {
                get { return open; }
                set
                {
                    open = value;
                    Invalidate();
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent?.BackColor ?? Look.Page);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var size = Look.Px(20);
                Glyphs.Chevron(e.Graphics, new Rectangle(0, (Height - size) / 2, size, size), Look.Accent, open);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(size + Look.Px(6), 0, Width - size, Height), Look.Accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (Focused)
                {
                    ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(0, 2, Width - 1, Height - 4), Look.Ink, Parent?.BackColor ?? Look.Page);
                }
            }

            protected override bool IsInputKey(Keys keyData)
            {
                return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    OnClick(EventArgs.Empty);
                    e.Handled = true;
                }
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Invalidate();
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Invalidate();
            }
        }
    }

    /// <summary>Short factories so the pages read like the screen they build</summary>
    internal static class Ui
    {
        public static WrapLabel Title(string text) => new WrapLabel { Text = text, Font = Look.Title };

        public static WrapLabel Heading(string text) => new WrapLabel { Text = text, Font = Look.Heading };

        public static WrapLabel Text(string text) => new WrapLabel { Text = text };

        public static WrapLabel Strong(string text) => new WrapLabel { Text = text, Font = Look.Strong };

        public static WrapLabel Muted(string text) => new WrapLabel { Text = text, ForeColor = Look.Muted, Font = Look.Body, IsMuted = true };

        public static FlatButton Primary(string text, Action click = null) => new FlatButton(text, ButtonKind.Primary, click);

        public static FlatButton Secondary(string text, Action click = null) => new FlatButton(text, ButtonKind.Secondary, click);

        public static FlatButton Quiet(string text, Action click = null) => new FlatButton(text, ButtonKind.Quiet, click);

        /// <summary>A row of buttons that keeps its height</summary>
        public static FlowLayoutPanel Buttons(params Control[] buttons)
        {
            var row = new FlowLayoutPanel { Height = Look.Px(44), WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, BackColor = Color.Transparent };
            row.Controls.AddRange(buttons);
            return row;
        }

        /// <summary>A hairline across the width</summary>
        public static Panel Divider() => new Panel { Height = 1, BackColor = Look.Line, Tag = "divider" };

        /// <summary>Empty vertical space</summary>
        public static Panel Space(int pixels) => new Panel { Height = Look.Px(pixels) };
    }
}
