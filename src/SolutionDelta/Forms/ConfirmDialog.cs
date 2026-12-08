using System.Drawing;
using System.Windows.Forms;
using SolutionDelta.UI.Guided;

namespace SolutionDelta.Forms
{
    /// <summary>A plain confirmation: one headline, a short list of what will happen, and two clearly named buttons</summary>
    internal static class ConfirmDialog
    {
        /// <summary>Shows the question and returns true when the user chose the first (confirming) button</summary>
        /// <param name="owner">The window it opens over</param>
        /// <param name="title">The window title</param>
        /// <param name="headline">The question or statement, in a sentence</param>
        /// <param name="facts">Short lines of what will happen, shown under the headline</param>
        /// <param name="yes">The label of the confirming button, named after the action</param>
        /// <param name="no">The label of the other button</param>
        /// <param name="yesIsDefault">True when Enter confirms; false when Enter cancels (for actions that write)</param>
        public static bool Show(IWin32Window owner, string title, string headline, string[] facts, string yes, string no, bool yesIsDefault = false)
        {
            var width = Look.Px(540);
            using (var form = new Form
            {
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowIcon = false,
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None,
                Font = Look.Body,
                BackColor = Look.Page
            })
            {
                var stack = new VStack { Dock = DockStyle.Top, Inset = new Padding(Look.Px(24), Look.Px(22), Look.Px(24), Look.Px(12)), Gap = Look.Px(12), BackColor = Look.Page };
                var heading = Ui.Heading(headline);
                stack.Controls.Add(heading);
                if (facts != null)
                {
                    foreach (var fact in facts)
                    {
                        stack.Controls.Add(Ui.Text(fact));
                    }
                }

                var yesButton = Ui.Primary(yes);
                var noButton = Ui.Secondary(no);
                var result = false;
                yesButton.Click += (s, e) =>
                {
                    result = true;
                    form.Close();
                };
                noButton.Click += (s, e) => form.Close();

                var footer = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = Look.Px(70),
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(Look.Px(24), Look.Px(12), Look.Px(14), 0),
                    BackColor = Look.Surface
                };
                yesButton.Margin = noButton.Margin = new Padding(Look.Px(10), 0, 0, 0);
                footer.Controls.Add(yesButton);
                footer.Controls.Add(noButton);
                form.Controls.Add(stack);
                form.Controls.Add(footer);
                form.ClientSize = new Size(width, stack.HeightFor(width) + footer.Height);
                form.CancelButton = noButton;
                form.AcceptButton = yesIsDefault ? yesButton : noButton;
                form.Shown += (s, e) => (yesIsDefault ? yesButton : noButton).Focus();
                Native.WatchTheme(form);
                form.ShowDialog(owner);
                return result;
            }
        }
    }
}
