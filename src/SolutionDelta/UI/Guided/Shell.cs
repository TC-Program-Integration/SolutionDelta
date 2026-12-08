using System;
using System.Drawing;
using System.Windows.Forms;
using XrmTools.UI;

namespace SolutionDelta.UI.Guided
{
    /// <summary>Compact theme picker button in the top bar; opens a palette menu with Light, Dark, Midnight, Forest, Sand, and Follow Windows</summary>
    internal class ThemeToggleButton : Control, IThemeable
    {
        private bool hot;
        private readonly ContextMenuStrip menu = new ContextMenuStrip { ShowImageMargin = true };
        private readonly ToolTip tip = new ToolTip();

        public ThemeToggleButton()
        {
            Name = "btnTheme";
            AccessibleName = "Theme";
            Size = new Size(Look.Px(34), Look.Px(32));
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.StandardClick, true);
            PopulateMenu();
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            var p = Theme.Palette;
            tip.SetToolTip(this, "Switch theme (" + p.Name + "): Light, Dark, Midnight, Forest, Sand");
            Native.StyleMenu(menu);
            Invalidate();
        }

        /// <summary>Creates theme menu items suitable for both the header toggle and More menus</summary>
        public static ToolStripMenuItem CreateThemeSubmenu()
        {
            var parent = new ToolStripMenuItem("Theme")
            {
                ToolTipText = "Choose a visual theme across all XrmTools windows"
            };
            FillThemeItems(parent.DropDownItems);
            parent.DropDownOpening += (s, e) => RefreshChecks(parent.DropDownItems);
            RefreshChecks(parent.DropDownItems);
            return parent;
        }

        private static void FillThemeItems(ToolStripItemCollection items)
        {
            items.Clear();
            foreach (var kind in Theme.ExplicitThemes)
            {
                var k = kind;
                var pal = Theme.ForKind(k);
                var item = new ToolStripMenuItem(pal.Name, SwatchFor(pal), (s, e) => Theme.SetTheme(k))
                {
                    Tag = k,
                    ToolTipText = "Switch to the " + pal.Name + " theme"
                };
                items.Add(item);
            }

            items.Add(new ToolStripSeparator());
            items.Add(new ToolStripMenuItem(Theme.DisplayName(ThemeKind.System), null, (s, e) => Theme.SetTheme(ThemeKind.System))
            {
                Tag = ThemeKind.System,
                ToolTipText = "Match the Windows light or dark setting"
            });
        }

        private static void RefreshChecks(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                if (item is ToolStripMenuItem mi && mi.Tag is ThemeKind k)
                {
                    mi.Checked = Theme.Current == k || (Theme.Current == ThemeKind.System && k == Theme.ResolvedKind && Theme.DarkOverride == null && k != ThemeKind.System);
                    if (Theme.Current == ThemeKind.System && k == ThemeKind.System)
                    {
                        mi.Checked = true;
                    }
                    else if (Theme.Current == ThemeKind.System)
                    {
                        mi.Checked = false;
                    }
                    else
                    {
                        mi.Checked = Theme.Current == k;
                    }
                }
            }
        }

        private static Image SwatchFor(ThemePalette p)
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                using (var back = new SolidBrush(p.Page))
                using (var acc = new SolidBrush(p.Accent))
                using (var border = new Pen(p.Line))
                {
                    g.FillRectangle(back, 1, 1, 13, 13);
                    g.FillRectangle(acc, 8, 2, 6, 12);
                    g.DrawRectangle(border, 1, 1, 13, 13);
                }
            }

            return bmp;
        }

        private void PopulateMenu()
        {
            FillThemeItems(menu.Items);
            menu.Opening += (s, e) =>
            {
                RefreshChecks(menu.Items);
                Native.StyleMenu(menu);
            };
        }

        private void ShowPicker()
        {
            RefreshChecks(menu.Items);
            Native.StyleMenu(menu);
            menu.Show(this, new Point(0, Height));
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            ShowPicker();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Look.Surface);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = Look.Round(rect, Look.Px(8)))
            using (var fill = new SolidBrush(hot ? Look.AccentWash : Look.Page))
            using (var pen = new Pen(Focused ? Look.Accent : Look.Line, Focused ? 1.8f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var iconSize = Look.Px(18);
            var iconRect = new Rectangle((Width - iconSize) / 2, (Height - iconSize) / 2, iconSize, iconSize);
            Glyphs.ThemeIcon(g, iconRect, Look.Ink, Look.Accent);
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

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                ShowPicker();
                e.Handled = true;
            }
        }
    }

    /// <summary>The top strip: what the tool does, where changes would go, Theme, Help and More</summary>
    internal class HeaderBar : Panel, IThemeable
    {
        public HeaderBar()
        {
            Name = "header";
            Dock = DockStyle.Top;
            Height = Look.Px(52);
            BackColor = Look.Surface;
            ThemeButton = new ThemeToggleButton();
            Chip = new EnvChip { Name = "envChip" };
            Help = Ui.Quiet("Help");
            More = Ui.Quiet("More");
            Help.Margin = More.Margin = Padding.Empty;
            Controls.AddRange(new Control[] { ThemeButton, Chip, Help, More });
            DoubleBuffered = true;
        }

        public ThemeToggleButton ThemeButton { get; }

        public EnvChip Chip { get; }

        /// <summary>The steps, shown on the left of the same strip so the header and the steps share one row</summary>
        public StepperBar Stepper { get; private set; }

        /// <summary>Puts the steps in this strip</summary>
        public void Host(StepperBar stepper)
        {
            Stepper = stepper;
            stepper.Border = false;
            stepper.Dock = DockStyle.None;
            Controls.Add(stepper);
            PerformLayout();
        }

        public FlatButton Help { get; }

        public FlatButton More { get; }

        public void ApplyTheme()
        {
            BackColor = Look.Surface;
            ForeColor = Look.Ink;
            ThemeButton.ApplyTheme();
            Help.Apply();
            More.Apply();
            Chip.Invalidate();
            Stepper?.Invalidate();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (More == null || Chip == null || ThemeButton == null)
            {
                return;
            }

            var edge = Look.Px(16);
            More.Location = new Point(Width - edge - More.Width, (Height - More.Height) / 2);
            Help.Location = new Point(More.Left - Look.Px(4) - Help.Width, (Height - Help.Height) / 2);
            Chip.Location = new Point(Help.Left - Look.Px(10) - Chip.Width, (Height - Chip.Height) / 2);
            ThemeButton.Location = new Point(Chip.Left - Look.Px(8) - ThemeButton.Width, (Height - ThemeButton.Height) / 2);
            if (Stepper != null)
            {
                Stepper.SetBounds(0, 0, Math.Max(Look.Px(200), ThemeButton.Left - Look.Px(8)), Height - 1);
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            PerformLayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Look.Line))
            {
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
        }
    }

    /// <summary>The bottom strip: Back on the left, one primary action on the right, and a hint between them that says why it is disabled</summary>
    internal class FooterBar : Panel, IThemeable
    {
        private readonly Label hint = new Label { AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Font = Look.Body, ForeColor = Look.Muted, Tag = "muted" };

        public FooterBar()
        {
            Name = "footer";
            Dock = DockStyle.Bottom;
            Height = Look.Px(60);
            BackColor = Look.Surface;
            DoubleBuffered = true;
            Back = Ui.Secondary("Back");
            Back.Name = "btnBack";
            Primary = Ui.Primary("Next");
            Primary.Name = "btnPrimary";
            Primary.MinimumSize = new Size(Look.Px(170), Look.Px(42));
            Primary.Margin = Back.Margin = Padding.Empty;
            Primary.SizeChanged += (s, e) => PerformLayout();
            Back.SizeChanged += (s, e) => PerformLayout();
            Controls.AddRange(new Control[] { Back, hint, Primary });
        }

        public FlatButton Back { get; }

        public FlatButton Primary { get; }

        /// <summary>The sentence between the buttons</summary>
        public string Hint
        {
            get { return hint.Text; }
            set { hint.Text = value ?? string.Empty; }
        }

        public void ApplyTheme()
        {
            BackColor = Look.Surface;
            ForeColor = Look.Ink;
            hint.ForeColor = Look.Muted;
            hint.BackColor = Look.Surface;
            Back.Apply();
            Primary.Apply();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (Primary == null || Back == null)
            {
                return;
            }

            var edge = Look.Px(24);
            Primary.Location = new Point(Width - edge - Primary.Width, (Height - Primary.Height) / 2);
            Back.Location = new Point(edge, (Height - Back.Height) / 2);
            var left = Back.Visible ? Back.Right + Look.Px(16) : edge;
            hint.SetBounds(left, 1, Math.Max(0, Primary.Left - left - Look.Px(16)), Height - 1);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            PerformLayout();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Look.Line))
            {
                e.Graphics.DrawLine(pen, 0, 0, Width, 0);
            }
        }
    }

    /// <summary>Shown above the footer while something runs: what it is doing, how far along it is, and Stop</summary>
    internal class BusyBar : Panel, IThemeable
    {
        private readonly Label text = new Label { AutoEllipsis = true, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Font = Look.Strong, ForeColor = Look.Ink };
        private readonly ProgressBar bar = new ProgressBar { Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30 };

        public BusyBar()
        {
            Name = "busy";
            Dock = DockStyle.Bottom;
            Height = Look.Px(64);
            Visible = false;
            BackColor = Look.AccentWash;
            Stop = Ui.Secondary("Stop");
            Stop.Name = "btnStop";
            Stop.Margin = Padding.Empty;
            Controls.AddRange(new Control[] { text, bar, Stop });
        }

        public FlatButton Stop { get; }

        /// <summary>The words shown beside the bar</summary>
        public string Message
        {
            get { return text.Text; }
            set { text.Text = value ?? string.Empty; }
        }

        public void ApplyTheme()
        {
            BackColor = Look.AccentWash;
            ForeColor = Look.Ink;
            text.ForeColor = Look.Ink;
            text.BackColor = Look.AccentWash;
            Stop.Apply();
            Invalidate();
        }

        /// <summary>Null hides the bar; -1 shows an unknown amount; 0 to 100 shows a percentage</summary>
        public void SetProgress(int? percent)
        {
            if (percent == null)
            {
                Visible = false;
                return;
            }

            Visible = true;
            if (percent.Value < 0)
            {
                bar.Style = ProgressBarStyle.Marquee;
            }
            else
            {
                bar.Style = ProgressBarStyle.Continuous;
                bar.Value = Math.Max(0, Math.Min(100, percent.Value));
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (Stop == null)
            {
                return;
            }

            var edge = Look.Px(24);
            Stop.Location = new Point(Width - edge - Stop.Width, (Height - Stop.Height) / 2);
            var textWidth = Math.Max(Look.Px(200), Width / 3);
            text.SetBounds(edge, 0, textWidth, Height);
            var left = edge + textWidth + Look.Px(12);
            bar.SetBounds(left, (Height - Look.Px(14)) / 2, Math.Max(Look.Px(80), Stop.Left - left - Look.Px(16)), Look.Px(14));
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            PerformLayout();
        }
    }

    /// <summary>The message strip under the steps: a problem or a note, with a Dismiss action. Replaces pop-ups</summary>
    internal class NoticeStrip : Panel, IThemeable
    {
        private readonly Callout callout = new Callout();

        public NoticeStrip()
        {
            Name = "notice";
            Dock = DockStyle.Top;
            Visible = false;
            BackColor = Look.Page;
            callout.ActionText = "Dismiss";
            callout.ActionClick += (s, e) => Dismiss();
            Controls.Add(callout);
        }

        public void ApplyTheme()
        {
            BackColor = Look.Page;
            ForeColor = Look.Ink;
            callout.Invalidate();
            Invalidate();
        }

        /// <summary>The text being shown, or empty</summary>
        public string CurrentText => Visible ? callout.Text : string.Empty;

        /// <summary>Shows a message in the colour and icon of its severity</summary>
        public void Show(Severity severity, string text)
        {
            callout.Tone = severity;
            callout.Text = text;
            Visible = true;
            Fit();
        }

        /// <summary>Shows what went wrong in plain words, without the technical trace (that goes to the log)</summary>
        public void ShowError(string doing, Exception error)
        {
            Show(Severity.Danger, "Something went wrong while " + doing + ". " + error.Message + " Nothing was lost; you can try again.");
        }

        public void Dismiss()
        {
            Visible = false;
        }

        private void Fit()
        {
            var margin = Look.Px(24);
            var width = Math.Max(Look.Px(200), Width - 2 * margin);
            var h = callout.HeightFor(width);
            callout.SetBounds(margin, Look.Px(10), width, h);
            Height = h + Look.Px(20);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Visible && callout.Width != Math.Max(Look.Px(200), Width - 2 * Look.Px(24)))
            {
                Fit();
            }
        }
    }
}
