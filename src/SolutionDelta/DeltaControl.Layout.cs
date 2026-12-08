using McTools.Xrm.Connection;
using SolutionDelta.AppCode;
using SolutionDelta.Forms;
using SolutionDelta.UI.Guided;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using XrmTools.UI;

namespace SolutionDelta
{
    public partial class DeltaControl
    {
        private HeaderBar header;
        private StepperBar stepper;
        private FooterBar footer;
        private BusyBar busyBar;
        private NoticeStrip notice;
        private Panel pagesHost;
        private Control[] pages;
        private ContextMenuStrip moreMenu;

        private void BuildShell()
        {
            header = new HeaderBar();
            stepper = new StepperBar("Choose folder", "Check", "Review", "Push") { Name = "stepper" };
            stepper.StepClicked += idx =>
            {
                if (!busy && idx <= MaxReachableStep())
                {
                    GoTo(idx);
                }
            };
            header.Host(stepper);
            header.Help.Click += (s, e) => ShowHelp();
            header.More.Click += (s, e) => moreMenu.Show(header.More, new Point(0, header.More.Height));
            tips.SetToolTip(header.ThemeButton, "Switch visual theme (Light, Dark, Midnight, Forest, Sand)");
            tips.SetToolTip(header.Help, "What Solution Delta does and how to use it");
            tips.SetToolTip(header.More, "More actions and environment settings");

            notice = new NoticeStrip();
            notice.VisibleChanged += (s, e) => ArrangeDocking();

            busyBar = new BusyBar();
            busyBar.Stop.Click += (s, e) =>
            {
                cancelRequested = true;
                busyBar.Stop.Enabled = false;
                busyBar.Message = "Stopping after the current item...";
            };
            tips.SetToolTip(busyBar.Stop, "Stop after the current item finishes");

            footer = new FooterBar();
            footer.Back.Click += (s, e) =>
            {
                if (!busy && step > StepFolder)
                {
                    GoTo(step - 1);
                }
            };
            footer.Primary.Click += (s, e) => OnPrimary();

            pagesHost = new Panel { Name = "pagesHost", Dock = DockStyle.Fill, BackColor = Look.Page };
            pages = new Control[4];

            Controls.Add(pagesHost);
            Controls.Add(busyBar);
            Controls.Add(notice);
            Controls.Add(footer);
            Controls.Add(header);
        }

        private void BuildMoreMenu()
        {
            moreMenu = new ContextMenuStrip();
            var forgetItem = new ToolStripMenuItem("Forget environment answers...")
            {
                ToolTipText = "Ask again whether each remembered environment is development or test, at the next push. Folders and the base are kept."
            };
            forgetItem.Click += (s, e) => ForgetEnvironmentAnswers();

            var rescanItem = new ToolStripMenuItem("Scan again (F5)")
            {
                ToolTipText = "Re-scan your repository folder and refresh Dataverse state"
            };
            rescanItem.Click += (s, e) =>
            {
                if (!busy && folder != null)
                {
                    ExecuteMethod(Scan);
                }
            };

            moreMenu.Opening += (s, e) => rescanItem.Enabled = !busy && folder != null && Service != null;
            moreMenu.Items.Add(rescanItem);
            moreMenu.Items.Add(new ToolStripSeparator());
            moreMenu.Items.Add(forgetItem);
            moreMenu.Items.Add(new ToolStripSeparator());
            moreMenu.Items.Add(ThemeToggleButton.CreateThemeSubmenu());
            Native.StyleMenu(moreMenu);
        }

        private void RegisterPage(int index, Control page)
        {
            pages[index] = page;
            page.Visible = false;
            pagesHost.Controls.Add(page);
        }

        private void GoTo(int nextStep)
        {
            step = Math.Max(StepFolder, Math.Min(StepPush, nextStep));
            for (var i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null)
                {
                    pages[i].Visible = i == step;
                }
            }

            RefreshCurrentPage();
            if (pages[step] is PageHost host)
            {
                host.Fit();
            }

            ArrangeDocking();
        }

        private int MaxReachableStep()
        {
            if (scan != null && GetTickedPushables().Count > 0)
            {
                return StepPush;
            }

            if (scan != null)
            {
                return StepReview;
            }

            return string.IsNullOrWhiteSpace(folder) ? StepFolder : StepCheck;
        }

        private void RefreshCurrentPage()
        {
            switch (step)
            {
                case StepFolder:
                    RefreshFolderPage();
                    break;
                case StepCheck:
                    RefreshCheckPage();
                    break;
                case StepReview:
                    RefreshReviewPage();
                    break;
                case StepPush:
                    RefreshPushPage();
                    break;
            }

            RefreshStepper();
            UpdateFooter();
        }

        private void RefreshStepper()
        {
            var max = MaxReachableStep();
            stepper.Set(step, new[] { true, max >= StepCheck, max >= StepReview, max >= StepPush });
        }

        private void UpdateFooter()
        {
            footer.Back.Visible = step > StepFolder;
            footer.Back.Enabled = !busy;
            footer.Back.Text = step == StepPush && pushDone ? "Back to review" : "Back";

            switch (step)
            {
                case StepFolder:
                    footer.Primary.Text = string.IsNullOrWhiteSpace(folder) ? "Choose folder..." : "Next";
                    footer.Primary.Enabled = !busy;
                    footer.Hint = string.IsNullOrWhiteSpace(folder)
                        ? "Pick the repository holding your pac-unpacked solution."
                        : "Continue to check changed files against Dataverse.";
                    tips.SetToolTip(footer.Primary, "Pick a solution folder or continue to the check step");
                    break;

                case StepCheck:
                    footer.Primary.Text = "Check for changes";
                    footer.Primary.Enabled = !busy && !string.IsNullOrWhiteSpace(folder) && Service != null;
                    footer.Hint = Service == null
                        ? "Connect to a Dataverse environment in XrmToolBox first."
                        : string.IsNullOrWhiteSpace(folder)
                            ? "Go back and choose a repository folder first."
                            : "Reads your git diff and Dataverse records. Nothing is modified yet.";
                    tips.SetToolTip(footer.Primary, "Scan changed forms and views and compare with Dataverse (F5)");
                    break;

                case StepReview:
                    var count = GetTickedPushables().Count;
                    var prodBlocked = IsProductionRefused();
                    footer.Primary.Text = "Next (" + count + ")";
                    footer.Primary.Enabled = !busy && count > 0 && !prodBlocked;
                    footer.Hint = prodBlocked
                        ? "Pushes are blocked on production environments. You can still compare rows."
                        : scan == null || scan.Components.Count == 0
                            ? "No changed components found since " + settings.BaseRef + "."
                            : count == 0
                                ? "Tick at least one Ready or Conflict row to continue."
                                : count + " component(s) ticked to push. Double-click any row to compare XML.";
                    tips.SetToolTip(footer.Primary, "Review summary and push the ticked components");
                    break;

                case StepPush:
                    if (pushDone)
                    {
                        footer.Primary.Text = "Scan again";
                        footer.Primary.Enabled = !busy && Service != null && !string.IsNullOrWhiteSpace(folder);
                        footer.Hint = "Run pac solution sync and commit after pushing, or scan again.";
                        tips.SetToolTip(footer.Primary, "Scan repository and Dataverse again");
                    }
                    else
                    {
                        var readyToPush = GetTickedPushables().Count;
                        footer.Primary.Text = "Push " + readyToPush + " component(s)";
                        footer.Primary.Enabled = !busy && readyToPush > 0 && !IsProductionRefused();
                        footer.Hint = IsProductionRefused()
                            ? "Pushes are blocked on production."
                            : "Updates forms/views and publishes affected tables.";
                        tips.SetToolTip(footer.Primary, "Write ticked changes to Dataverse and publish");
                    }
                    break;
            }

            footer.Primary.Apply();
            footer.Back.Apply();
            footer.PerformLayout();
        }

        private void OnPrimary()
        {
            if (busy)
            {
                return;
            }

            switch (step)
            {
                case StepFolder:
                    SaveBase();
                    if (string.IsNullOrWhiteSpace(folder))
                    {
                        ChooseFolder();
                        if (!string.IsNullOrWhiteSpace(folder))
                        {
                            GoTo(StepCheck);
                        }
                    }
                    else
                    {
                        GoTo(StepCheck);
                    }
                    break;

                case StepCheck:
                    ExecuteMethod(Scan);
                    break;

                case StepReview:
                    pushDone = false;
                    GoTo(StepPush);
                    break;

                case StepPush:
                    if (pushDone)
                    {
                        pushDone = false;
                        ExecuteMethod(Scan);
                    }
                    else
                    {
                        ExecuteMethod(PushTicked);
                    }
                    break;
            }
        }

        private void ArrangeDocking()
        {
            foreach (var control in new Control[] { pagesHost, busyBar, notice, footer, header })
            {
                Controls.SetChildIndex(control, Controls.Count - 1);
            }
        }

        private void SetBusy(bool running, string message = null, int? percent = null)
        {
            busy = running;
            cancelRequested = false;
            busyBar.Stop.Enabled = running;
            busyBar.Stop.Visible = running && step == StepPush;
            busyBar.Message = message ?? string.Empty;
            busyBar.SetProgress(running ? (percent ?? -1) : (int?)null);
            UpdateFooter();
            RefreshStepper();
            ArrangeDocking();
        }

        private bool IsProductionRefused()
        {
            return ConnectionDetail != null
                && EnvironmentGuard.Decide(settings, ConnectionDetail.WebApplicationUrl, ConnectionDetail.EnvironmentText) == EnvironmentDecision.Refused;
        }

        private void UpdateEnvironmentChip()
        {
            var name = ConnectedName;
            if (name == null)
            {
                header.Chip.Set("Not connected", Severity.Info);
                header.PerformLayout();
                return;
            }

            switch (EnvironmentGuard.Decide(settings, ConnectionDetail.WebApplicationUrl, ConnectionDetail.EnvironmentText))
            {
                case EnvironmentDecision.Allowed:
                    header.Chip.Set(name + ": dev/test", Severity.Good);
                    break;
                case EnvironmentDecision.Refused:
                    header.Chip.Set(name + ": production, pushes blocked", Severity.Danger);
                    break;
                default:
                    header.Chip.Set(name + ": type not confirmed", Severity.Warn);
                    break;
            }

            header.PerformLayout();
        }

        private bool ConfirmEnvironment(ConnectionDetail detail)
        {
            var name = detail?.ConnectionName ?? detail?.OrganizationFriendlyName ?? "this environment";
            var url = detail?.WebApplicationUrl;
            switch (EnvironmentGuard.Decide(settings, url, detail?.EnvironmentText))
            {
                case EnvironmentDecision.Allowed:
                    return true;
                case EnvironmentDecision.UnknownAddress:
                    EnvironmentPrompt.ShowUnknownAddress(this, name, "Push");
                    return false;
                case EnvironmentDecision.Refused:
                    ShowProductionRefusal(name);
                    return false;
            }

            var answer = EnvironmentPrompt.Ask(this, name, url, "Push",
                "Forms and views are pushed directly only to development and test environments. Production gets its changes through solutions.");
            if (answer == EnvironmentAnswer.Cancel)
            {
                return false;
            }

            settings.SetEnvironmentType(url, name, answer == EnvironmentAnswer.DevOrTest);
            settings.Save();
            UpdateEnvironmentChip();
            RefreshCurrentPage();

            if (answer == EnvironmentAnswer.Production)
            {
                ShowProductionRefusal(name);
                return false;
            }

            return true;
        }

        private void ForgetEnvironmentAnswers()
        {
            var remembered = settings.EnvironmentTypes.Select(t => t.ToString()).ToList();
            if (!EnvironmentPrompt.ConfirmForget(this, remembered))
            {
                return;
            }

            settings.EnvironmentTypes.Clear();
            settings.Save();
            UpdateEnvironmentChip();
            RefreshCurrentPage();
        }

        private void ShowError(string what, Exception error)
        {
            LogError($"{what}: {error}");
            notice.ShowError(what, error);
            ArrangeDocking();
        }

        private void ShowHelp()
        {
            DetailsDialog.Show(this, "Solution Delta - Help", HelpContent.Text);
        }

        private void ShowProductionRefusal(string name)
        {
            EnvironmentPrompt.ShowRefusal(this, name, $"{name} is not a development or test environment: nothing is pushed. Production gets its changes through solutions.");
        }
    }
}
