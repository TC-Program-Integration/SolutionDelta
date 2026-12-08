using System;
using System.Drawing;
using System.Windows.Forms;

namespace SolutionDelta.UI.Guided
{
    /// <summary>A line with a title and a sentence on the left and one button on the right. Used for "choose a file" style actions</summary>
    internal class ActionRow : Panel, IFlow, IThemeable
    {
        private readonly WrapLabel title;
        private readonly WrapLabel description;

        public ActionRow(string titleText, string descriptionText, string buttonText, Action click)
        {
            title = Ui.Strong(titleText);
            description = Ui.Muted(descriptionText);
            Button = Ui.Secondary(buttonText, click);
            Button.Margin = Padding.Empty;
            Controls.AddRange(new Control[] { title, description, Button });
            Button.SizeChanged += (s, e) => PerformLayout();
        }

        public void ApplyTheme()
        {
            title.ApplyTheme();
            description.ApplyTheme();
            Button.Apply();
            BackColor = Parent != null ? Parent.BackColor : Look.Surface;
            Invalidate();
        }

        public FlatButton Button { get; }

        /// <summary>The bold line</summary>
        public WrapLabel TitleLabel => title;

        /// <summary>The muted line under it</summary>
        public string Description
        {
            get { return description.Text; }
            set { description.Text = value; }
        }

        /// <summary>Draws a hairline under the row</summary>
        public bool Divider { get; set; } = true;

        /// <summary>Space above and below the text</summary>
        public int Pad { get; set; } = Look.Px(12);

        public int HeightFor(int width)
        {
            var textWidth = Math.Max(Look.Px(120), width - Button.Width - Look.Px(24));
            var dh = description.HeightFor(textWidth);
            return Math.Max(Button.Height, title.HeightFor(textWidth) + (dh > 0 ? Look.Px(2) + dh : 0)) + 2 * Pad;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            var textWidth = Math.Max(Look.Px(120), Width - Button.Width - Look.Px(24));
            var th = title.HeightFor(textWidth);
            var dh = description.HeightFor(textWidth);
            var block = th + (dh > 0 ? Look.Px(2) + dh : 0);
            var top = Math.Max(0, (Height - block) / 2);
            title.SetBounds(0, top, textWidth, th);
            description.SetBounds(0, top + th + Look.Px(2), textWidth, dh);
            Button.Location = new Point(Width - Button.Width, (Height - Button.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!Divider)
            {
                return;
            }

            using (var pen = new Pen(Look.Line))
            {
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
        }
    }
}
