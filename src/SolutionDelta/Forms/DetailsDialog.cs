using System.Drawing;
using System.Windows.Forms;
using SolutionDelta.UI.Guided;

namespace SolutionDelta.Forms
{
    /// <summary>The technical details of one person (ids, current and planned manager), for the IT contact. Kept out of the main screen</summary>
    internal static class DetailsDialog
    {
        public static void Show(IWin32Window owner, string title, string text)
        {
            using (var form = new Form
            {
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                ShowIcon = false,
                ShowInTaskbar = false,
                Size = new Size(Look.Px(720), Look.Px(520)),
                MinimumSize = new Size(Look.Px(480), Look.Px(300)),
                AutoScaleMode = AutoScaleMode.None,
                Font = Look.Body,
                BackColor = Look.Page
            })
            {
                var box = new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Font = Look.Mono,
                    Dock = DockStyle.Fill,
                    Text = text,
                    BorderStyle = BorderStyle.None
                };
                Native.StyleInput(box);
                box.BorderStyle = BorderStyle.None;
                var close = Ui.Primary("Close");
                close.DialogResult = DialogResult.OK;
                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Look.Px(66), FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(Look.Px(20), Look.Px(10), Look.Px(14), 0), BackColor = Look.Surface };
                close.Margin = Padding.Empty;
                footer.Controls.Add(close);
                var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Look.Px(16)), BackColor = Look.Surface };
                pad.Controls.Add(box);
                form.Controls.Add(pad);
                form.Controls.Add(footer);
                form.AcceptButton = close;
                form.CancelButton = close;
                Native.WatchTheme(form);
                form.ShowDialog(owner);
            }
        }
    }
}
