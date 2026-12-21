using SolutionDelta.AppCode;
using SolutionDelta.Forms;
using SolutionDelta.UI.Guided;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using XrmToolBox.Extensibility;
using XrmTools.UI;

namespace SolutionDelta
{
    public partial class DeltaControl
    {
        // Step 0 controls
        private PageHost pageFolder;
        private TextBox txtFolder;
        private TextBox txtBase;
        private WrapLabel lblFolderState;

        // Step 1 controls
        private PageHost pageCheck;
        private WrapLabel lblCheckSummary;
        private Callout checkEnvCallout;
        private VStack envQuestionCard;
        private WrapLabel lblEnvQuestion;

        // Step 2 controls
        private Centered pageReview;
        private WrapLabel reviewHeadline;
        private WrapLabel reviewSubline;
        private StatTile tileReady;
        private StatTile tileConflict;
        private StatTile tileOther;
        private StatTile tileAll;
        private Callout reviewCallout;
        private TextBox txtSearch;
        private ComboBox cmbKind;
        private FlatButton btnTickReady;
        private FlatButton btnClearTicks;
        private FlatButton btnRescan;
        private XrmTools.UI.ModelListView lv;
        private int sortColumn = -1;
        private bool sortDescending;
        private Label lblReviewSummary;
        private FlatButton btnCompare;
        private FlatButton btnRowDetails;

        // Step 3 controls
        private PageHost pagePush;
        private VStack pushPreCard;
        private WrapLabel pushSummaryLabel;
        private Callout pushConflictCallout;
        private TextBox txtPushPreview;
        private VStack pushDoneCard;
        private WrapLabel pushDoneHeadline;
        private Callout pushResultCallout;
        private ActionRow pushDetailsRow;

        private void BuildFolderPage()
        {
            pageFolder = new PageHost();
            var col = pageFolder.Column;
            col.Controls.Add(Ui.Title("Push changed forms and views"));
            col.Controls.Add(Ui.Muted("Send edited forms and views from a pac-unpacked solution folder to a dev or test environment, without importing the whole solution."));

            var folderCard = new VStack
            {
                Card = true,
                Gap = Look.Px(10),
                Inset = new Padding(Look.Px(18)),
                BackColor = Look.Surface
            };
            folderCard.Controls.Add(Ui.Heading("1. Repository folder"));
            folderCard.Controls.Add(Ui.Muted("Pick the repository holding your pac-unpacked solution (containing Other\\Solution.xml). Remembered separately for each environment."));

            var pickerRow = new Panel { Height = Look.Px(38), BackColor = Look.Surface };
            var btnBrowse = Ui.Secondary("Choose folder...", ChooseFolder);
            btnBrowse.Name = "btnChooseFolder";
            txtFolder = new TextBox
            {
                Font = Look.Body,
                BackColor = Look.Surface,
                ForeColor = Look.Ink,
                Text = folder ?? string.Empty
            };
            Native.StyleInput(txtFolder);
            Cue.Set(txtFolder, "Select or paste the repository folder path...");
            txtFolder.Leave += (s, e) => ApplyTypedFolder();
            pickerRow.Controls.Add(txtFolder);
            pickerRow.Controls.Add(btnBrowse);
            pickerRow.Layout += (s, e) =>
            {
                btnBrowse.Location = new Point(pickerRow.Width - btnBrowse.Width, (pickerRow.Height - btnBrowse.Height) / 2);
                txtFolder.SetBounds(0, (pickerRow.Height - txtFolder.Height) / 2, Math.Max(Look.Px(120), btnBrowse.Left - Look.Px(10)), txtFolder.Height);
            };
            tips.SetToolTip(txtFolder, "Repository root or folder inside the pac-unpacked solution");
            tips.SetToolTip(btnBrowse, "Browse for the solution repository folder");
            folderCard.Controls.Add(pickerRow);

            lblFolderState = Ui.Muted(string.Empty);
            folderCard.Controls.Add(lblFolderState);
            col.Controls.Add(folderCard);

            var baseCard = new VStack
            {
                Card = true,
                Gap = Look.Px(8),
                Inset = new Padding(Look.Px(18)),
                BackColor = Look.Surface
            };
            baseCard.Controls.Add(Ui.Heading("2. Base git commit"));
            baseCard.Controls.Add(Ui.Muted("Files changed since this git revision (HEAD, tag, or commit) are listed. HEAD is the commit of your last pac solution sync."));
            txtBase = new TextBox
            {
                Font = Look.Body,
                BackColor = Look.Surface,
                ForeColor = Look.Ink,
                Text = settings.BaseRef,
                Height = Look.Px(30)
            };
            Native.StyleInput(txtBase);
            Cue.Set(txtBase, "HEAD (default: last commit)");
            txtBase.Leave += (s, e) => SaveBase();
            tips.SetToolTip(txtBase, "Git revision to compare against. Blank means HEAD.");
            baseCard.Controls.Add(txtBase);
            col.Controls.Add(baseCard);

            RegisterPage(StepFolder, pageFolder);
        }

        private void BuildCheckPage()
        {
            pageCheck = new PageHost();
            var col = pageCheck.Column;
            col.Controls.Add(Ui.Title("Check what changed in the environment"));
            col.Controls.Add(Ui.Muted("Scan your local git diff and compare matching forms and views with Dataverse. Scanning is read-only."));

            var summaryCard = new VStack
            {
                Card = true,
                Gap = Look.Px(8),
                Inset = new Padding(Look.Px(18)),
                BackColor = Look.Surface
            };
            summaryCard.Controls.Add(Ui.Heading("What will be checked"));
            lblCheckSummary = Ui.Text(string.Empty);
            summaryCard.Controls.Add(lblCheckSummary);
            col.Controls.Add(summaryCard);

            checkEnvCallout = new Callout();
            col.Controls.Add(checkEnvCallout);

            envQuestionCard = new VStack
            {
                Card = true,
                Gap = Look.Px(10),
                Inset = new Padding(Look.Px(18)),
                BackColor = Look.Surface,
                Visible = false
            };
            envQuestionCard.Controls.Add(Ui.Heading("Confirm environment type"));
            lblEnvQuestion = Ui.Text(string.Empty);
            envQuestionCard.Controls.Add(lblEnvQuestion);
            var btnDevTest = Ui.Secondary("Development or test", () => RecordEnvironmentAnswer(true));
            var btnProd = Ui.Secondary("Production (block pushes)", () => RecordEnvironmentAnswer(false));
            tips.SetToolTip(btnDevTest, "Allow pushing forms and views directly to this environment");
            tips.SetToolTip(btnProd, "Block direct pushes to this environment (solutions only)");
            envQuestionCard.Controls.Add(Ui.Buttons(btnDevTest, btnProd));
            col.Controls.Add(envQuestionCard);

            RegisterPage(StepCheck, pageCheck);
        }

        private void BuildReviewPage()
        {
            var reviewBody = new Panel { BackColor = Look.Page };

            var reviewTop = new VStack
            {
                Dock = DockStyle.Top,
                Gap = Look.Px(10),
                Inset = new Padding(0, 0, 0, Look.Px(10)),
                BackColor = Look.Page
            };

            reviewHeadline = Ui.Title(string.Empty);
            reviewSubline = Ui.Muted(string.Empty);
            reviewTop.Controls.Add(reviewHeadline);
            reviewTop.Controls.Add(reviewSubline);

            tileReady = new StatTile();
            tileConflict = new StatTile();
            tileOther = new StatTile();
            tileAll = new StatTile();
            tileReady.Click += (s, e) => ToggleBucket(FilterBucket.Ready);
            tileConflict.Click += (s, e) => ToggleBucket(FilterBucket.Conflict);
            tileOther.Click += (s, e) => ToggleBucket(FilterBucket.Other);
            tileAll.Click += (s, e) => ToggleBucket(FilterBucket.All);
            tips.SetToolTip(tileReady, "Filter to components ready to push");
            tips.SetToolTip(tileConflict, "Filter to components that also changed on the organization");
            tips.SetToolTip(tileOther, "Filter to up-to-date, managed, new, or unsupported items");
            tips.SetToolTip(tileAll, "Show all changed items");

            var tiles = new TileRow();
            tiles.Controls.AddRange(new Control[] { tileReady, tileConflict, tileOther, tileAll });
            reviewTop.Controls.Add(tiles);

            reviewCallout = new Callout { Visible = false };
            reviewTop.Controls.Add(reviewCallout);

            var reviewBar = new Panel { Dock = DockStyle.Top, Height = Look.Px(46), BackColor = Look.Page };
            txtSearch = new TextBox { Width = Look.Px(220), Font = Look.Body, BackColor = Look.Surface, ForeColor = Look.Ink };
            Native.StyleInput(txtSearch);
            Cue.Set(txtSearch, "Filter by name, table, state...");
            var searchUpdate = new XrmTools.UI.DebouncedAction(this, FillList);
            txtSearch.TextChanged += (s, e) => searchUpdate.Schedule(txtSearch.Text.Length == 0);
            tips.SetToolTip(txtSearch, "Filter rows by component name, table, state, or note");

            cmbKind = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = Look.Px(120),
                Font = Look.Body,
                BackColor = Look.Surface,
                ForeColor = Look.Ink
            };
            Native.StyleInput(cmbKind);
            cmbKind.Items.AddRange(new object[] { "All types", "Forms", "Views", "Other" });
            cmbKind.SelectedIndex = 0;
            cmbKind.SelectedIndexChanged += (s, e) => FillList();
            tips.SetToolTip(cmbKind, "Filter by component type");

            btnTickReady = Ui.Quiet("Tick ready", () => SetReadyTicks(true));
            btnClearTicks = Ui.Quiet("Clear ticks", () => SetReadyTicks(false));
            btnRescan = Ui.Secondary("Scan again", () => ExecuteMethod(Scan));
            tips.SetToolTip(btnTickReady, "Tick all components in the Ready to push state");
            tips.SetToolTip(btnClearTicks, "Untick all rows");
            tips.SetToolTip(btnRescan, "Re-run git diff and refresh Dataverse records (F5)");

            reviewBar.Controls.AddRange(new Control[] { txtSearch, cmbKind, btnTickReady, btnClearTicks, btnRescan });
            reviewBar.Layout += (s, e) =>
            {
                var midY = reviewBar.Height / 2;
                txtSearch.Location = new Point(0, midY - txtSearch.Height / 2);
                cmbKind.Location = new Point(txtSearch.Right + Look.Px(8), midY - cmbKind.Height / 2);
                btnRescan.Location = new Point(reviewBar.Width - btnRescan.Width, midY - btnRescan.Height / 2);
                btnClearTicks.Location = new Point(btnRescan.Left - Look.Px(6) - btnClearTicks.Width, midY - btnClearTicks.Height / 2);
                btnTickReady.Location = new Point(btnClearTicks.Left - Look.Px(4) - btnTickReady.Width, midY - btnTickReady.Height / 2);
            };

            lv = new XrmTools.UI.ModelListView
            {
                Name = "list",
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                HideSelection = false,
                BorderStyle = BorderStyle.None,
                ShowItemToolTips = true,
                BackColor = Look.Surface,
                ForeColor = Look.Ink,
                Font = Look.Body
            };
            ListViewHelpers.FitColumns(lv,
                new ColumnSpec("Component", 220, 3),
                new ColumnSpec("Type", 80, 0),
                new ColumnSpec("Table", 140, 1),
                new ColumnSpec("State", 160, 1),
                new ColumnSpec("Note", 200, 3));
            ListViewHelpers.EnableDoubleBuffer(lv);
            lv.ColumnClick += (s, e) =>
            {
                sortDescending = sortColumn == e.Column && !sortDescending;
                sortColumn = e.Column;
                for (var i = 0; i < lv.Columns.Count; i++)
                {
                    var title = lv.Columns[i].Text.TrimEnd(' ', '▲', '▼');
                    lv.Columns[i].Text = i != sortColumn ? title : title + (sortDescending ? " ▼" : " ▲");
                }
                FillList();
            };
            lv.DoubleClick += (s, e) => InspectOrCompareSelected();
            lv.SelectedIndexChanged += (s, e) => { if (!filling) UpdateReviewSelectionActions(); };
            lv.ItemCheck += (s, e) =>
            {
                if (!filling && e.NewValue == CheckState.Checked && !((DeltaComponent)lv.Items[e.Index].Tag).CanPush)
                {
                    e.NewValue = CheckState.Unchecked;
                }
            };
            lv.ItemChecked += (s, e) =>
            {
                if (filling)
                {
                    return;
                }

                var comp = (DeltaComponent)e.Item.Tag;
                if (comp != null && comp.CanPush)
                {
                    if (e.Item.Checked)
                    {
                        tickedSet.Add(comp);
                    }
                    else
                    {
                        tickedSet.Remove(comp);
                    }
                }

                UpdateReviewSelectionActions();
                UpdateFooter();
                RefreshStepper();
            };

            var tableCard = new Panel { Dock = DockStyle.Fill, BackColor = Look.Line, Padding = new Padding(1) };
            tableCard.Controls.Add(lv);

            var reviewBottom = new Panel { Dock = DockStyle.Bottom, Height = Look.Px(46), BackColor = Look.Page };
            lblReviewSummary = new Label
            {
                AutoEllipsis = true,
                UseMnemonic = false,
                Tag = "muted",
                Font = Look.Body,
                ForeColor = Look.Muted,
                TextAlign = ContentAlignment.MiddleLeft
            };
            btnCompare = Ui.Secondary("Compare with org...", () => Compare(Selected));
            btnRowDetails = Ui.Quiet("Row details...", () => ShowRowDetails(Selected));
            tips.SetToolTip(btnCompare, "Compare the selected component XML with Dataverse (double-click a row)");
            tips.SetToolTip(btnRowDetails, "See the full state note and file path for the selected row");
            reviewBottom.Controls.AddRange(new Control[] { lblReviewSummary, btnRowDetails, btnCompare });
            reviewBottom.Layout += (s, e) =>
            {
                var midY = reviewBottom.Height / 2;
                btnCompare.Location = new Point(reviewBottom.Width - btnCompare.Width, midY - btnCompare.Height / 2);
                btnRowDetails.Location = new Point(btnCompare.Left - Look.Px(6) - btnRowDetails.Width, midY - btnRowDetails.Height / 2);
                lblReviewSummary.SetBounds(0, 0, Math.Max(0, btnRowDetails.Left - Look.Px(10)), reviewBottom.Height);
            };

            reviewBody.Controls.Add(tableCard);
            reviewBody.Controls.Add(reviewBar);
            reviewBody.Controls.Add(reviewTop);
            reviewBody.Controls.Add(reviewBottom);
            foreach (var c in new Control[] { tableCard, reviewBar, reviewTop, reviewBottom })
            {
                reviewBody.Controls.SetChildIndex(c, reviewBody.Controls.Count - 1);
            }

            pageReview = new Centered(reviewBody, Look.Px(1060));
            RegisterPage(StepReview, pageReview);
        }

        private void BuildPushPage()
        {
            pagePush = new PageHost();
            var col = pagePush.Column;

            pushPreCard = new VStack
            {
                Card = true,
                Gap = Look.Px(10),
                Inset = new Padding(Look.Px(18)),
                BackColor = Look.Surface
            };
            pushPreCard.Controls.Add(Ui.Title("Ready to push"));
            pushSummaryLabel = Ui.Text(string.Empty);
            pushPreCard.Controls.Add(pushSummaryLabel);
            pushConflictCallout = new Callout { Tone = Severity.Warn, Visible = false };
            pushPreCard.Controls.Add(pushConflictCallout);
            txtPushPreview = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Look.Mono,
                BackColor = Look.Page,
                ForeColor = Look.Ink,
                BorderStyle = BorderStyle.FixedSingle,
                Height = Look.Px(180)
            };
            pushPreCard.Controls.Add(txtPushPreview);
            pushPreCard.Controls.Add(Ui.Muted("Safety: before updating each record, Solution Delta reads it again from Dataverse and skips it if someone changed it after your scan. Affected tables are published once at the end."));
            col.Controls.Add(pushPreCard);

            pushDoneCard = new VStack
            {
                Card = true,
                Gap = Look.Px(10),
                Inset = new Padding(Look.Px(18)),
                BackColor = Look.Surface,
                Visible = false
            };
            pushDoneHeadline = Ui.Title(string.Empty);
            pushDoneCard.Controls.Add(pushDoneHeadline);
            pushResultCallout = new Callout();
            pushDoneCard.Controls.Add(pushResultCallout);
            pushDetailsRow = new ActionRow("Detailed push log", "See every pushed component and publish result.", "View log...", () => DetailsDialog.Show(this, "Push results", string.Join(Environment.NewLine, pushLines)))
            {
                Divider = false
            };
            pushDoneCard.Controls.Add(pushDetailsRow);
            pushDoneCard.Controls.Add(Ui.Muted("Next step: run pac solution sync and commit so your git base matches Dataverse before making more changes."));
            col.Controls.Add(pushDoneCard);

            RegisterPage(StepPush, pagePush);
        }

        private void RefreshFolderPage()
        {
            if (txtFolder != null && folder != null && txtFolder.Text != folder)
            {
                txtFolder.Text = folder;
            }

            if (string.IsNullOrWhiteSpace(folder))
            {
                lblFolderState.Text = ConnectedName == null
                    ? "No folder chosen yet."
                    : "No folder chosen for " + ConnectedName + " yet.";
            }
            else if (scan != null && string.Equals(scan.RepoRoot, folder, StringComparison.OrdinalIgnoreCase))
            {
                lblFolderState.Text = "Repository: " + scan.RepoRoot + " (solution folder: " + scan.SolutionFolder + ")";
            }
            else
            {
                lblFolderState.Text = Directory.Exists(folder)
                    ? "Selected folder: " + folder
                    : "Folder not found on disk: " + folder;
            }

            pageFolder.Fit();
        }

        private void RefreshCheckPage()
        {
            lblCheckSummary.Text =
                "Repository: " + (folder ?? "not chosen yet") + Environment.NewLine
                + "Git base commit: " + settings.BaseRef + Environment.NewLine
                + "Target environment: " + (ConnectedName ?? "not connected");

            envQuestionCard.Visible = false;
            if (ConnectionDetail == null)
            {
                checkEnvCallout.Tone = Severity.Info;
                checkEnvCallout.Text = "Not connected to Dataverse yet. Choose a connection at the top of XrmToolBox to scan.";
            }
            else
            {
                var decision = EnvironmentGuard.Decide(settings, ConnectionDetail.WebApplicationUrl, ConnectionDetail.EnvironmentText);
                switch (decision)
                {
                    case EnvironmentDecision.Allowed:
                        checkEnvCallout.Tone = Severity.Good;
                        checkEnvCallout.Text = ConnectedName + " is confirmed as development or test. Direct pushes are allowed.";
                        break;
                    case EnvironmentDecision.Refused:
                        checkEnvCallout.Tone = Severity.Danger;
                        checkEnvCallout.Text = ConnectedName + " is a production environment. You can still scan and compare XML, but pushing is blocked.";
                        break;
                    case EnvironmentDecision.UnknownAddress:
                        checkEnvCallout.Tone = Severity.Warn;
                        checkEnvCallout.Text = ConnectedName + " has no environment address on record; pushes will be blocked until confirmed.";
                        break;
                    default:
                        checkEnvCallout.Tone = Severity.Warn;
                        checkEnvCallout.Text = "Before pushing to " + ConnectedName + ", confirm whether it is a development/test environment or production.";
                        lblEnvQuestion.Text = "Is " + ConnectedName + " a development or test environment?";
                        envQuestionCard.Visible = true;
                        break;
                }
            }

            pageCheck.Fit();
        }

        private void RefreshReviewPage()
        {
            var all = Components.ToList();
            var ready = all.Count(c => c.State == DeltaState.Ready);
            var conflicts = all.Count(c => c.State == DeltaState.ChangedOnOrganization);
            var other = all.Count - ready - conflicts;

            if (scan == null)
            {
                reviewHeadline.Text = "No scan run yet";
                reviewSubline.Text = "Go back to Check to scan your repository against Dataverse.";
            }
            else if (all.Count == 0)
            {
                reviewHeadline.Text = "No forms or views changed since " + scan.BaseRef;
                reviewSubline.Text = scan.SolutionFolder + " in " + scan.RepoRoot;
            }
            else
            {
                reviewHeadline.Text = ready > 0
                    ? ready + (ready == 1 ? " component is ready to push" : " components are ready to push")
                    : conflicts > 0
                        ? conflicts + (conflicts == 1 ? " component changed on the organization too" : " components changed on the organization too")
                        : all.Count + " changed file(s) found — nothing ready to push";
                reviewSubline.Text = "Repository " + scan.RepoRoot + " · solution folder " + scan.SolutionFolder + " · base " + scan.BaseRef;
            }

            tileReady.Set(ready, "Ready to push", Severity.Good);
            tileConflict.Set(conflicts, "Changed on org", Severity.Warn);
            tileOther.Set(other, "Other / skipped", Severity.Info);
            tileAll.Set(all.Count, "All changed", Severity.Info);

            tileReady.Selected = reviewFilter == FilterBucket.Ready;
            tileConflict.Selected = reviewFilter == FilterBucket.Conflict;
            tileOther.Selected = reviewFilter == FilterBucket.Other;
            tileAll.Selected = reviewFilter == FilterBucket.All;

            if (IsProductionRefused())
            {
                reviewCallout.Tone = Severity.Danger;
                reviewCallout.Text = ConnectedName + " is a production environment: pushes are blocked. Double-click any row to compare XML.";
                reviewCallout.Visible = true;
            }
            else if (conflicts > 0)
            {
                reviewCallout.Tone = Severity.Warn;
                reviewCallout.Text = conflicts + " item(s) changed on " + (ConnectedName ?? "the organization") + " since " + scan?.BaseRef + ". They are unticked by default so you don't overwrite someone else's work without comparing first.";
                reviewCallout.Visible = true;
            }
            else
            {
                reviewCallout.Visible = false;
            }

            UpdateReviewSelectionActions();
        }

        private void RefreshPushPage()
        {
            pushPreCard.Visible = !pushDone;
            pushDoneCard.Visible = pushDone;

            if (!pushDone)
            {
                var ticked = GetTickedPushables();
                var forms = ticked.Count(c => c.Kind == ComponentKind.Form);
                var views = ticked.Count(c => c.Kind == ComponentKind.View);
                var tables = ticked.Select(c => c.LogicalTable ?? c.TableFolder).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
                var conflicts = ticked.Count(c => c.State == DeltaState.ChangedOnOrganization);

                pushSummaryLabel.Text =
                    "Target environment: " + (ConnectedName ?? "not connected") + Environment.NewLine
                    + "Selected: " + ticked.Count + " component(s) (" + forms + " form(s), " + views + " view(s))" + Environment.NewLine
                    + "Tables to publish: " + (tables.Count == 0 ? "none" : string.Join(", ", tables));

                if (conflicts > 0)
                {
                    pushConflictCallout.Visible = true;
                    pushConflictCallout.Text = conflicts + " of the ticked components also changed on " + (ConnectedName ?? "the organization") + " since " + scan?.BaseRef + ": pushing overwrites those changes.";
                }
                else
                {
                    pushConflictCallout.Visible = false;
                }

                txtPushPreview.Text = string.Join(Environment.NewLine, ticked.Select(c =>
                    "[" + c.KindText + "] " + c.Name + " (" + (c.LogicalTable ?? c.TableFolder) + ")"
                    + (c.State == DeltaState.ChangedOnOrganization ? "  [overwrites org change]" : string.Empty)));
            }
            else
            {
                pushDoneHeadline.Text = pushAttemptedCount == 0
                    ? "Nothing was pushed"
                    : pushedCount + " of " + pushAttemptedCount + " component(s) pushed";
                pushResultCallout.Tone = pushedCount < pushAttemptedCount || pushPublishFailed ? Severity.Warn : Severity.Good;
                var published = pushLines.FirstOrDefault(l => l.StartsWith("Published: ", StringComparison.Ordinal));
                pushResultCallout.Text = pushedCount + " of " + pushAttemptedCount + " component(s) pushed."
                    + (pushPublishFailed ? " Publishing failed: publish manually from the maker portal (see the log)." : published != null ? " " + published : string.Empty);
                pushDetailsRow.Description = pushLines.LastOrDefault() ?? "No log lines recorded.";
            }

            pagePush.Fit();
        }

        private void RecordEnvironmentAnswer(bool isDevOrTest)
        {
            if (ConnectionDetail?.WebApplicationUrl == null)
            {
                return;
            }

            var name = ConnectedName ?? "this environment";
            settings.SetEnvironmentType(ConnectionDetail.WebApplicationUrl, name, isDevOrTest);
            settings.Save();
            UpdateEnvironmentChip();
            RefreshCurrentPage();
        }

        private void ApplyTypedFolder()
        {
            var typed = (txtFolder.Text ?? string.Empty).Trim();
            if (string.Equals(typed, folder ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            folder = string.IsNullOrWhiteSpace(typed) ? null : typed;
            if (folder != null && ConnectionDetail?.WebApplicationUrl != null)
            {
                settings.SetFolder(ConnectionDetail.WebApplicationUrl, folder);
                settings.Save();
            }

            scan = null;
            tickedSet.Clear();
            FillList();
            RefreshCurrentPage();
        }

        private void ChooseFolder()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Repository holding the pac-unpacked solution", SelectedPath = folder ?? string.Empty })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                folder = dialog.SelectedPath;
                txtFolder.Text = folder;
                if (ConnectionDetail?.WebApplicationUrl != null)
                {
                    settings.SetFolder(ConnectionDetail.WebApplicationUrl, folder);
                    settings.Save();
                }

                scan = null;
                pushDone = false;
                tickedSet.Clear();
                FillList();
                RefreshCurrentPage();
            }
        }

        private void SaveBase()
        {
            var value = string.IsNullOrWhiteSpace(txtBase.Text) ? "HEAD" : txtBase.Text.Trim();
            txtBase.Text = value;
            if (value == settings.BaseRef)
            {
                return;
            }

            settings.BaseRef = value;
            settings.Save();
            if (step == StepCheck)
            {
                RefreshCheckPage();
            }
        }

        private void ToggleBucket(FilterBucket bucket)
        {
            reviewFilter = reviewFilter == bucket && bucket != FilterBucket.All ? FilterBucket.All : bucket;
            FillList();
            RefreshReviewPage();
        }

        private void SetReadyTicks(bool tickAllReady)
        {
            if (tickAllReady)
            {
                foreach (var c in Components)
                {
                    if (c.State == DeltaState.Ready)
                    {
                        tickedSet.Add(c);
                    }
                }
            }
            else
            {
                tickedSet.Clear();
            }

            FillList();
            UpdateReviewSelectionActions();
            UpdateFooter();
            RefreshStepper();
        }

        private static string Cell(DeltaComponent c, int column)
        {
            switch (column)
            {
                case 0: return c.Name ?? c.RelativePath;
                case 1: return c.KindText;
                case 2: return c.LogicalTable ?? c.TableFolder ?? string.Empty;
                case 3: return c.StateText;
                default: return c.Note ?? string.Empty;
            }
        }

        private ListViewItem ComponentRow(DeltaComponent component, XrmTools.UI.RowUpdate update = null)
        {
            var cells = new[] { Cell(component, 0), Cell(component, 1), Cell(component, 2), Cell(component, 3), Cell(component, 4) };
            var item = update == null ? new ListViewItem(cells) { Tag = component } : update.Row(component, null, cells);
            item.ToolTipText = component.RelativePath;
            item.Checked = component.CanPush && tickedSet.Contains(component);
            item.ForeColor = ComponentColor(component);
            return item;
        }

        private static System.Drawing.Color ComponentColor(DeltaComponent component)
        {
            switch (component.State)
            {
                case DeltaState.Ready: return Theme.RowReady;
                case DeltaState.ChangedOnOrganization:
                case DeltaState.Invalid: return Theme.RowConflict;
                default: return !component.CanPush ? Theme.RowMuted : Look.Ink;
            }
        }

        private void FillList()
        {
            if (lv == null)
            {
                return;
            }

            var query = (txtSearch?.Text ?? string.Empty).Trim();
            var kindIdx = cmbKind?.SelectedIndex ?? 0;

            var filtered = Components.Where(c =>
            {
                switch (reviewFilter)
                {
                    case FilterBucket.Ready:
                        if (c.State != DeltaState.Ready) return false;
                        break;
                    case FilterBucket.Conflict:
                        if (c.State != DeltaState.ChangedOnOrganization) return false;
                        break;
                    case FilterBucket.Other:
                        if (c.State == DeltaState.Ready || c.State == DeltaState.ChangedOnOrganization) return false;
                        break;
                }

                switch (kindIdx)
                {
                    case 1:
                        if (c.Kind != ComponentKind.Form) return false;
                        break;
                    case 2:
                        if (c.Kind != ComponentKind.View) return false;
                        break;
                    case 3:
                        if (c.Kind == ComponentKind.Form || c.Kind == ComponentKind.View) return false;
                        break;
                }

                if (query.Length > 0)
                {
                    var match = (c.Name?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                        || (c.LogicalTable?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                        || (c.TableFolder?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                        || (c.StateText?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                        || (c.Note?.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
                    if (!match) return false;
                }

                return true;
            })
            .OrderBy(c => c.CanPush ? 0 : 1)
            .ThenBy(c => c.TableFolder ?? "~")
            .ThenBy(c => c.Kind)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

            if (sortColumn >= 0)
            {
                var comparer = Comparer<string>.Create((a, b) => ListViewHelpers.CompareValues(a, b));
                filtered = (sortDescending ? filtered.OrderByDescending(c => Cell(c, sortColumn), comparer)
                    : filtered.OrderBy(c => Cell(c, sortColumn), comparer)).ToList();
            }

            filling = true;
            try
            {
                _ = lv.Handle;
                var selected = Selected;
                var top = lv.TopItem?.Tag as DeltaComponent;
                if (Components.Count >= XrmTools.UI.ModelListView.Threshold)
                {
                    lv.SetRows(filtered.Count, i => ComponentRow(filtered[i]), i => Cell(filtered[i], 0));
                    var index = selected == null ? -1 : filtered.IndexOf(selected);
                    if (index >= 0) lv.SelectedIndices.Add(index);
                    var first = top == null ? -1 : filtered.IndexOf(top);
                    if (first >= 0) lv.TopItem = lv.Items[first];
                }
                else
                {
                    lv.UseNativeRows();
                    using (var update = new XrmTools.UI.RowUpdate(lv, value => value))
                        foreach (var component in filtered) ComponentRow(component, update);
                }
            }
            finally { filling = false; }
            UpdateReviewSelectionActions();
        }

        private void RecolorList()
        {
            if (lv == null) return;
            if (lv.VirtualMode)
            {
                lv.ResetCache();
                return;
            }
            foreach (ListViewItem item in lv.Items)
                if (item.Tag is DeltaComponent component) item.ForeColor = ComponentColor(component);
        }

        private void UpdateReviewSelectionActions()
        {
            if (lblReviewSummary == null)
            {
                return;
            }

            var ticked = GetTickedPushables();
            var overwrite = ticked.Count(c => c.State == DeltaState.ChangedOnOrganization);
            lblReviewSummary.Text = ticked.Count == 0
                ? "Tick ready rows above to push, or double-click any row to inspect or compare."
                : overwrite > 0
                    ? ticked.Count + " ticked (" + overwrite + " overwrite org changes). Double-click a row to compare XML."
                    : ticked.Count + " ticked for push. Double-click a row to compare XML.";

            btnCompare.Enabled = Selected?.LocalParts != null && Selected.OrganizationParts != null;
            btnCompare.Apply();
            btnRowDetails.Enabled = Selected != null;
            btnRowDetails.Apply();
        }

        private void InspectOrCompareSelected()
        {
            if (Selected == null)
            {
                return;
            }

            if (Selected.LocalParts != null && Selected.OrganizationParts != null)
            {
                Compare(Selected);
            }
            else
            {
                ShowRowDetails(Selected);
            }
        }

        private void ShowRowDetails(DeltaComponent component)
        {
            if (component == null)
            {
                return;
            }

            var text =
                "Component: " + component.Name + Environment.NewLine
                + "Type: " + component.KindText + Environment.NewLine
                + "Table: " + (component.LogicalTable ?? component.TableFolder ?? "(none)") + Environment.NewLine
                + "State: " + component.StateText + Environment.NewLine
                + "Path: " + component.RelativePath + Environment.NewLine
                + Environment.NewLine
                + (component.Note ?? string.Empty);

            DetailsDialog.Show(this, component.Name ?? "Component details", text);
        }

        private void Compare(DeltaComponent component)
        {
            if (component?.LocalParts == null || component.OrganizationParts == null)
            {
                return;
            }

            var comparisons = new List<Comparison>();
            foreach (var column in component.LocalParts.Keys)
            {
                component.OrganizationParts.TryGetValue(column, out var organization);
                comparisons.Add(new Comparison(column, "- organization   + your file", organization, component.LocalParts[column]));
            }

            if (component.State == DeltaState.ChangedOnOrganization && component.BaseParts != null)
            {
                foreach (var column in component.BaseParts.Keys)
                {
                    component.OrganizationParts.TryGetValue(column, out var organization);
                    comparisons.Add(new Comparison(column + " (their change)", $"- base ({scan?.BaseRef})   + organization now", component.BaseParts[column], organization));
                }
            }

            var options = new CompareOptions
            {
                AreSame = (a, b) => ComponentXml.AreSame(a, b),
                SameText = "No differences (only indentation, line endings or the order of attributes may differ).",
                Format = ComponentXml.FormatPair
            };

            using (var form = new CompareForm(component.Name, comparisons, options))
            {
                form.ShowDialog(this);
            }
        }

        private void Scan()
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                ChooseFolder();
                if (string.IsNullOrWhiteSpace(folder))
                {
                    return;
                }
            }

            SaveBase();
            var repo = folder;
            var baseRef = settings.BaseRef;
            notice.Dismiss();
            SetBusy(true, "Reading local git changes and Dataverse records...");

            WorkAsync(new WorkAsyncInfo
            {
                Message = "Reading the changes and the organization...",
                Work = (w, e) =>
                {
                    var result = new ChangeScanner(new ProcessGit()).Scan(repo, baseRef);
                    new ComponentService(Service).ReadOrganization(result.Components);
                    e.Result = result;
                },
                PostWorkCallBack = e =>
                {
                    SetBusy(false);
                    if (e.Error != null)
                    {
                        ShowError("scanning changes", e.Error);
                        return;
                    }

                    scan = (ScanResult)e.Result;
                    pushDone = false;
                    reviewFilter = FilterBucket.All;
                    SeedDefaultTicks();
                    FillList();
                    GoTo(StepReview);
                }
            });
        }

        private void PushTicked()
        {
            var ticked = GetTickedPushables();
            if (ticked.Count == 0)
            {
                return;
            }

            if (!ConfirmEnvironment(ConnectionDetail))
            {
                return;
            }

            var overwrite = ticked.Count(c => c.State == DeltaState.ChangedOnOrganization);
            var facts = new List<string>
            {
                "Target: " + (ConnectionDetail?.ConnectionName ?? "connected environment"),
                "Components: " + ticked.Count + " item(s) across " + ticked.Select(c => c.LogicalTable ?? c.TableFolder).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).Count() + " table(s)"
            };
            if (overwrite > 0)
            {
                facts.Add("Warning: " + overwrite + " component(s) changed on the organization since " + scan?.BaseRef + " and will overwrite those changes.");
            }

            if (!ConfirmDialog.Show(this, "Push", $"Push {ticked.Count} component(s) to {ConnectedName}?", facts.ToArray(), $"Push {ticked.Count} component(s)", "Cancel"))
            {
                return;
            }

            notice.Dismiss();
            pushLines.Clear();
            pushAttemptedCount = ticked.Count;
            pushedCount = 0;
            pushPublishFailed = false;
            SetBusy(true, $"Pushing {ticked.Count} component(s)...", 0);

            WorkAsync(new WorkAsyncInfo
            {
                Message = $"Pushing {ticked.Count} component(s)...",
                Work = (w, e) =>
                {
                    var service = new ComponentService(Service);
                    var lines = new List<string>();
                    for (var i = 0; i < ticked.Count; i++)
                    {
                        if (cancelRequested)
                        {
                            lines.Add("Stopped before pushing remaining component(s).");
                            break;
                        }

                        var component = ticked[i];
                        var pct = (int)Math.Round(100.0 * i / Math.Max(1, ticked.Count));
                        w.ReportProgress(pct, $"Pushing {component.Name}...");
                        lines.Add(service.Push(component));
                    }

                    var tables = ticked.Where(c => c.Pushed).Select(c => c.LogicalTable).ToList();
                    if (tables.Count > 0)
                    {
                        w.ReportProgress(95, "Publishing affected tables...");
                        try
                        {
                            service.Publish(tables);
                            lines.Add($"Published: {string.Join(", ", tables.Distinct())}.");
                        }
                        catch (Exception error)
                        {
                            lines.Add($"Pushed, but publishing failed (publish from the maker portal): {error.Message}");
                        }
                    }

                    e.Result = lines;
                },
                ProgressChanged = e =>
                {
                    busyBar.Message = e.UserState as string ?? string.Empty;
                    busyBar.SetProgress(e.ProgressPercentage);
                },
                PostWorkCallBack = e =>
                {
                    SetBusy(false);
                    foreach (var pushedItem in ticked.Where(c => c.Pushed))
                    {
                        tickedSet.Remove(pushedItem);
                    }

                    FillList();
                    if (e.Error != null)
                    {
                        ShowError("pushing components", e.Error);
                        return;
                    }

                    var lines = (List<string>)e.Result;
                    pushLines.AddRange(lines);
                    pushedCount = ticked.Count(c => c.Pushed);
                    pushPublishFailed = lines.Any(l => l.StartsWith("Pushed, but publishing failed", StringComparison.Ordinal));
                    pushDone = true;
                    GoTo(StepPush);
                }
            });
        }
    }
}
