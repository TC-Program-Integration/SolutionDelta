using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using XrmTools.UI;

namespace SolutionDelta.UI.Guided
{
    /// <summary>A control that refreshes its colours when the active theme changes</summary>
    internal interface IThemeable
    {
        void ApplyTheme();
    }

    /// <summary>Small touches on standard controls: cohesive dark/light styling, owner-drawn list headers, and tree helpers</summary>
    internal static class Native
    {
        private const int TvmSetItemW = 0x113F;
        private const uint TvifState = 0x8;
        private const uint TvisStateImageMask = 0xF000;

        private static readonly LookToolStripRenderer MenuRenderer = new LookToolStripRenderer();

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TvItem
        {
            public uint Mask;
            public IntPtr HItem;
            public uint State;
            public uint StateMask;
            public IntPtr Text;
            public int TextMax;
            public int Image;
            public int SelectedImage;
            public int Children;
            public IntPtr Param;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref TvItem item);

        /// <summary>Gives a text box, drop-down or number box the colours of the current theme</summary>
        public static void StyleInput(Control c)
        {
            if (c == null || c.IsDisposed)
            {
                return;
            }

            if (c is TextBox text)
            {
                var useDisabledBack = !text.Enabled || (text.ReadOnly && !text.Multiline);
                text.BackColor = useDisabledBack ? Theme.Palette.Disabled : Look.Surface;
                text.ForeColor = text.Enabled ? Look.Ink : Theme.Palette.DisabledInk;
                text.BorderStyle = BorderStyle.FixedSingle;
                Theme.ApplyExplorerTheme(text, Theme.IsDark);
                return;
            }

            if (c is RichTextBox rtb)
            {
                rtb.BackColor = Look.Surface;
                rtb.ForeColor = Look.Ink;
                Theme.ApplyExplorerTheme(rtb, Theme.IsDark);
                return;
            }

            c.BackColor = Look.Surface;
            c.ForeColor = Look.Ink;
            if (c is ComboBox combo)
            {
                // The flat style honours BackColor and ForeColor on dark and tinted light themes
                combo.FlatStyle = Theme.IsDark || Theme.ResolvedKind == ThemeKind.Sand ? FlatStyle.Flat : FlatStyle.Standard;
            }
            else if (c is ListBox lb)
            {
                Theme.ApplyExplorerTheme(lb, Theme.IsDark);
            }
        }

        /// <summary>Applies themed header drawing, colours and scrollbars to a ListView</summary>
        public static void StyleList(ListView lv)
        {
            if (lv == null || lv.IsDisposed)
            {
                return;
            }

            lv.BackColor = Look.Surface;
            lv.ForeColor = Look.Ink;
            Theme.ApplyExplorerTheme(lv, Theme.IsDark);

            if (lv.View == View.Details && !Equals(lv.Tag, "styled-list"))
            {
                lv.Tag = "styled-list";
                lv.OwnerDraw = true;
                lv.DrawColumnHeader += (s, e) =>
                {
                    using (var back = new SolidBrush(Look.Page))
                    {
                        e.Graphics.FillRectangle(back, e.Bounds);
                    }

                    using (var pen = new Pen(Look.Line))
                    {
                        e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                        e.Graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 5);
                    }

                    var textRect = new Rectangle(e.Bounds.X + Look.Px(6), e.Bounds.Y, Math.Max(4, e.Bounds.Width - Look.Px(10)), e.Bounds.Height);
                    var align = e.Header.TextAlign == HorizontalAlignment.Right
                        ? TextFormatFlags.Right
                        : e.Header.TextAlign == HorizontalAlignment.Center
                            ? TextFormatFlags.HorizontalCenter
                            : TextFormatFlags.Left;
                    TextRenderer.DrawText(e.Graphics, e.Header.Text, Look.Strong, textRect, Look.Muted,
                        align | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                };
                lv.DrawItem += (s, e) => e.DrawDefault = true;
                lv.DrawSubItem += (s, e) => e.DrawDefault = true;
            }

            lv.Invalidate();
        }

        /// <summary>Styles a DataGridView cleanly for the current theme</summary>
        public static void StyleGrid(DataGridView grid)
        {
            if (grid == null || grid.IsDisposed)
            {
                return;
            }

            grid.BackgroundColor = Look.Surface;
            grid.GridColor = Look.Line;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Look.Page;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Look.Muted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Look.Page;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Look.Muted;
            grid.DefaultCellStyle.BackColor = Look.Surface;
            grid.DefaultCellStyle.ForeColor = Look.Ink;
            grid.DefaultCellStyle.SelectionBackColor = Look.AccentWash;
            grid.DefaultCellStyle.SelectionForeColor = Look.Ink;
            Theme.ApplyExplorerTheme(grid, Theme.IsDark);
            grid.Invalidate();
        }

        /// <summary>Styles a TreeView cleanly for the current theme</summary>
        public static void StyleTree(TreeView tree)
        {
            if (tree == null || tree.IsDisposed)
            {
                return;
            }

            tree.BackColor = Look.Surface;
            tree.ForeColor = Look.Ink;
            tree.LineColor = Look.Line;
            Theme.ApplyExplorerTheme(tree, Theme.IsDark);
            tree.Invalidate();
        }

        /// <summary>Styles a ContextMenuStrip or ToolStrip cleanly across light and dark themes</summary>
        public static void StyleMenu(ToolStrip menu)
        {
            if (menu == null || menu.IsDisposed)
            {
                return;
            }

            var barBack = menu is ContextMenuStrip ? Look.Surface : Look.Page;
            menu.Renderer = MenuRenderer;
            menu.BackColor = barBack;
            menu.ForeColor = Look.Ink;
            menu.Font = Look.Body;
            ApplyMenuItems(menu.Items, barBack);
            menu.Invalidate();
        }

        private static void ApplyMenuItems(ToolStripItemCollection items, Color itemBack)
        {
            foreach (ToolStripItem item in items)
            {
                item.ForeColor = Look.Ink;
                item.BackColor = itemBack;
                if (item is ToolStripControlHost host && host.Control != null)
                {
                    StyleInput(host.Control);
                }

                if (item is ToolStripDropDownItem drop && drop.HasDropDownItems)
                {
                    drop.DropDown.BackColor = Look.Surface;
                    drop.DropDown.ForeColor = Look.Ink;
                    ApplyMenuItems(drop.DropDownItems, Look.Surface);
                }
            }
        }

        /// <summary>Takes the tick box off a node that is not a person (a heading, a manager who is not being changed)</summary>
        public static void HideCheckBox(TreeView tree, TreeNode node)
        {
            if (!tree.IsHandleCreated || node.Handle == IntPtr.Zero)
            {
                return;
            }

            var item = new TvItem { Mask = TvifState, HItem = node.Handle, State = 0, StateMask = TvisStateImageMask };
            SendMessage(tree.Handle, TvmSetItemW, IntPtr.Zero, ref item);
        }

        /// <summary>Recursively refreshes theme colours on a control tree (both custom Guided controls and standard WinForms controls)</summary>
        public static void ApplyTheme(Control root)
        {
            if (root == null || root.IsDisposed)
            {
                return;
            }

            (root as IThemeable)?.ApplyTheme();

            if (root is Form form)
            {
                form.BackColor = Look.Page;
                form.ForeColor = Look.Ink;
                Theme.ApplyTitleBar(form);
            }
            else if (root is UserControl)
            {
                root.BackColor = Look.Page;
                root.ForeColor = Look.Ink;
            }

            if (root.ContextMenuStrip != null)
            {
                StyleMenu(root.ContextMenuStrip);
            }

            foreach (Control child in root.Controls)
            {
                ApplyChildTheme(root, child);
            }
        }

        /// <summary>Applies theme now and keeps the control tree updated when Theme.Changed fires</summary>
        public static void WatchTheme(Control root, Action onThemeChanged = null)
        {
            if (root == null)
            {
                return;
            }

            Theme.LoadSaved();
            ApplyTheme(root);
            EventHandler handler = (s, e) =>
            {
                if (root.IsDisposed)
                {
                    return;
                }

                ApplyTheme(root);
                if (onThemeChanged != null)
                {
                    onThemeChanged();
                }
            };

            Theme.Changed += handler;
            if (root is Form f)
            {
                f.HandleCreated += (s, e) => Theme.ApplyTitleBar(f);
            }

            root.Disposed += (s, e) => Theme.Changed -= handler;
        }

        private static void ApplyChildTheme(Control root, Control c)
        {
            if (c == null || c.IsDisposed)
            {
                return;
            }

            if (c.ContextMenuStrip != null)
            {
                StyleMenu(c.ContextMenuStrip);
            }

            if (c is IThemeable themeable)
            {
                themeable.ApplyTheme();
                ApplyTheme(c);
                return;
            }

            if (c is ListView lv)
            {
                StyleList(lv);
                return;
            }

            if (c is DataGridView grid)
            {
                StyleGrid(grid);
                return;
            }

            if (c is TreeView tree)
            {
                StyleTree(tree);
                return;
            }

            if (c is TabControl tabs)
            {
                Theme.StyleTabs(tabs);
                ApplyTheme(tabs);
                return;
            }

            if (c is SplitContainer split)
            {
                split.BackColor = Look.Line;
                split.Panel1.BackColor = Look.Surface;
                split.Panel1.ForeColor = Look.Ink;
                split.Panel2.BackColor = Look.Surface;
                split.Panel2.ForeColor = Look.Ink;
                ApplyTheme(split.Panel1);
                ApplyTheme(split.Panel2);
                return;
            }

            if (c is ToolStrip strip)
            {
                StyleMenu(strip);
                return;
            }

            if (c is TextBox || c is RichTextBox || c is ComboBox || c is NumericUpDown || c is ListBox)
            {
                StyleInput(c);
                return;
            }

            if (c is CheckBox || c is RadioButton)
            {
                c.ForeColor = c.Enabled ? Look.Ink : Look.DisabledInk;
                c.Invalidate();
                return;
            }

            if (c is Button btn && !(c is FlatButton))
            {
                var isAccept = root.FindForm()?.AcceptButton == btn;
                Theme.StyleButton(btn, isAccept);
                return;
            }

            if (c is LinkLabel link)
            {
                link.LinkColor = Look.Accent;
                link.ActiveLinkColor = Look.AccentHover;
                link.VisitedLinkColor = Look.Accent;
                link.DisabledLinkColor = Look.DisabledInk;
                link.ForeColor = Look.Ink;
                link.Invalidate();
                return;
            }

            if (c is Label lbl)
            {
                if (Equals(lbl.Tag, "muted"))
                {
                    lbl.ForeColor = Look.Muted;
                }
                else if (!Equals(lbl.Tag, "keep-fore"))
                {
                    lbl.ForeColor = Look.Ink;
                }

                lbl.Invalidate();
                return;
            }

            if (c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel)
            {
                if (Equals(c.Tag, "divider") || (c.Height == 1 && c.Controls.Count == 0))
                {
                    c.Tag = "divider";
                    c.BackColor = Look.Line;
                }
                else if (Equals(c.Tag, "frame") || (c.Padding.All == 1 && c.Controls.Count == 1))
                {
                    c.Tag = "frame";
                    c.BackColor = Look.Line;
                }
                else if (Equals(c.Tag, "surface"))
                {
                    c.BackColor = Look.Surface;
                    c.ForeColor = Look.Ink;
                }
                else if (Equals(c.Tag, "page"))
                {
                    c.BackColor = Look.Page;
                    c.ForeColor = Look.Ink;
                }
                else if (c.BackColor != Color.Transparent && !(c.Tag is string st && st.StartsWith("severity-", StringComparison.Ordinal)))
                {
                    var isDialogFooter = c.Dock == DockStyle.Bottom && c.Parent is Form;
                    var parentSurface = c.Parent != null && c.Parent.BackColor == Look.Surface;
                    c.BackColor = isDialogFooter || parentSurface ? Look.Surface : Look.Page;
                    c.ForeColor = Look.Ink;
                }

                ApplyTheme(c);
                c.Invalidate();
                return;
            }

            if (c is GroupBox gb)
            {
                gb.ForeColor = Look.Ink;
                gb.BackColor = root.BackColor;
                ApplyTheme(gb);
                gb.Invalidate();
                return;
            }

            if (c is PropertyGrid pg)
            {
                pg.BackColor = Look.Page;
                pg.ForeColor = Look.Ink;
                pg.ViewBackColor = Look.Surface;
                pg.ViewForeColor = Look.Ink;
                pg.CategoryForeColor = Look.Accent;
                pg.CategorySplitterColor = Look.Line;
                pg.LineColor = Look.Line;
                pg.HelpBackColor = Look.Page;
                pg.HelpForeColor = Look.Muted;
                pg.CommandsBackColor = Look.Surface;
                pg.CommandsForeColor = Look.Ink;
                pg.Invalidate();
                return;
            }

            if (c.HasChildren)
            {
                ApplyTheme(c);
            }
        }

        private sealed class LookColorTable : ProfessionalColorTable
        {
            public override Color MenuBorder => Look.Line;
            public override Color MenuItemBorder => Look.Accent;
            public override Color MenuItemSelected => Look.AccentWash;
            public override Color MenuItemSelectedGradientBegin => Look.AccentWash;
            public override Color MenuItemSelectedGradientEnd => Look.AccentWash;
            public override Color MenuItemPressedGradientBegin => Look.Surface;
            public override Color MenuItemPressedGradientEnd => Look.Surface;
            public override Color MenuStripGradientBegin => Look.Surface;
            public override Color MenuStripGradientEnd => Look.Surface;
            public override Color ToolStripDropDownBackground => Look.Surface;
            public override Color ImageMarginGradientBegin => Look.Surface;
            public override Color ImageMarginGradientMiddle => Look.Surface;
            public override Color ImageMarginGradientEnd => Look.Surface;
            public override Color SeparatorDark => Look.Line;
            public override Color SeparatorLight => Look.Line;
            public override Color CheckBackground => Look.AccentWash;
            public override Color CheckSelectedBackground => Look.AccentWash;
            public override Color CheckPressedBackground => Look.AccentWash;
            public override Color ToolStripBorder => Look.Line;
        }

        private sealed class LookToolStripRenderer : ToolStripProfessionalRenderer
        {
            public LookToolStripRenderer()
                : base(new LookColorTable())
            {
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Look.Ink : Look.DisabledInk;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = e.Item.Enabled ? Look.Ink : Look.DisabledInk;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                using (var pen = new Pen(Look.Accent, 2f))
                {
                    var r = e.ImageRectangle;
                    e.Graphics.DrawLines(pen, new[]
                    {
                        new Point(r.Left + 3, r.Top + r.Height / 2),
                        new Point(r.Left + r.Width / 2 - 1, r.Bottom - 4),
                        new Point(r.Right - 3, r.Top + 4)
                    });
                }
            }
        }
    }
}
