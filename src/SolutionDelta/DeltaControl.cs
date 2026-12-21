using McTools.Xrm.Connection;
using Microsoft.Xrm.Sdk;
using SolutionDelta.AppCode;
using SolutionDelta.UI.Guided;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using XrmToolBox.Extensibility;

namespace SolutionDelta
{
    /// <summary>
    /// Main screen: the forms and views changed in the repository since the base commit, their state
    /// on the organization, and the guided 4-step push flow
    /// </summary>
    public partial class DeltaControl : PluginControlBase
    {
        private const int StepFolder = 0;
        private const int StepCheck = 1;
        private const int StepReview = 2;
        private const int StepPush = 3;

        private readonly Settings settings = Settings.Load();
        private readonly HashSet<DeltaComponent> tickedSet = new HashSet<DeltaComponent>();
        private readonly List<string> pushLines = new List<string>();
        private readonly ToolTip tips = new ToolTip { AutoPopDelay = 12000, InitialDelay = 450 };

        private string folder;
        private ScanResult scan;
        private int step;
        private bool busy;
        private bool filling;
        private bool cancelRequested;
        private bool pushDone;
        private bool pushPublishFailed;
        private int pushedCount;
        private int pushAttemptedCount;
        private FilterBucket reviewFilter = FilterBucket.All;

        private enum FilterBucket
        {
            All,
            Ready,
            Conflict,
            Other
        }

        public DeltaControl()
        {
            BackColor = Look.Page;
            ForeColor = Look.Ink;
            Font = Look.Body;
            MinimumSize = new Size(Look.Px(760), Look.Px(480));

            BuildShell();
            BuildFolderPage();
            BuildCheckPage();
            BuildReviewPage();
            BuildPushPage();
            BuildMoreMenu();

            ArrangeDocking();
            GoTo(StepFolder);
            Native.WatchTheme(this, RefreshAfterThemeChange);

            Load += (s, e) =>
            {
                UpdateEnvironmentChip();
                RefreshCurrentPage();
                ArrangeDocking();
            };
        }

        /// <summary>Components shown in the list, for the checks</summary>
        public IReadOnlyList<DeltaComponent> Components => scan?.Components ?? new List<DeltaComponent>();

        private DeltaComponent Selected => lv.SelectedIndices.Count == 1 ? (DeltaComponent)lv.Items[lv.SelectedIndices[0]].Tag : null;

        /// <summary>Name of the connected environment, or null when not connected</summary>
        private string ConnectedName => ConnectionDetail == null
            ? null
            : ConnectionDetail.ConnectionName ?? ConnectionDetail.OrganizationFriendlyName ?? "this environment";

        /// <summary>
        /// A new connection: use the folder chosen for this environment and forget the last scan
        /// </summary>
        public override void UpdateConnection(IOrganizationService newService, ConnectionDetail detail, string actionName, object parameter)
        {
            base.UpdateConnection(newService, detail, actionName, parameter);

            scan = null;
            pushDone = false;
            pushLines.Clear();
            tickedSet.Clear();
            reviewFilter = FilterBucket.All;

            var saved = settings.GetFolder(detail?.WebApplicationUrl);
            folder = !string.IsNullOrEmpty(saved) && Directory.Exists(saved) ? saved : folder;
            if (txtFolder != null && folder != null)
            {
                txtFolder.Text = folder;
            }

            FillList();
            UpdateEnvironmentChip();
            if (step > StepCheck)
            {
                GoTo(StepCheck);
            }
            else
            {
                RefreshCurrentPage();
            }
        }

        /// <summary>Shows a scan made against a fake service, for the checks</summary>
        public void ShowForTests(ScanResult result)
        {
            scan = result;
            if (!string.IsNullOrWhiteSpace(result?.RepoRoot))
            {
                folder = result.RepoRoot;
                if (txtFolder != null)
                {
                    txtFolder.Text = folder;
                }
            }

            pushDone = false;
            pushLines.Clear();
            reviewFilter = FilterBucket.All;
            SeedDefaultTicks();
            FillList();
            GoTo(StepReview);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5 && !busy && folder != null && Service != null)
            {
                ExecuteMethod(Scan);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RefreshAfterThemeChange()
        {
            Native.StyleMenu(moreMenu);
            RecolorList();
            if (lv != null)
            {
                lv.Invalidate();
            }

            if (pages != null && step >= 0 && step < pages.Length && pages[step] is PageHost currentHost)
            {
                currentHost.Fit();
            }

            Invalidate(true);
        }

        private void SeedDefaultTicks()
        {
            tickedSet.Clear();
            foreach (var c in Components)
            {
                if (c.State == DeltaState.Ready)
                {
                    tickedSet.Add(c);
                }
            }
        }

        private List<DeltaComponent> GetTickedPushables()
        {
            return Components
                .Where(c => c.CanPush && tickedSet.Contains(c))
                .OrderBy(c => c.TableFolder ?? "~")
                .ThenBy(c => c.Kind)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
