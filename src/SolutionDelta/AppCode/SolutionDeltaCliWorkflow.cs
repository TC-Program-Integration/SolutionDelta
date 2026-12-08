using SolutionDelta.AppCode;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using XrmToolBox.Extensibility.Interfaces;

namespace SolutionDelta
{
    /// <summary>
    /// Shares Solution Delta git scanning, environment comparison, diff rendering, and selective push/publish with the XrmToolBox CLI.
    /// </summary>
    [PartNotDiscoverable]
    internal static class SolutionDeltaCliWorkflow
    {
        public static IReadOnlyList<CliCommandDescriptor> GetCommands()
        {
            return new[]
            {
                new CliCommandDescriptor
                {
                    Name = "scan",
                    Description = "Scan changed forms and views in a pac-unpacked git repository (reads Dataverse when connected).",
                    RequiresConnection = false,
                    Options = new[]
                    {
                        new CliOptionDescriptor { Name = "repo", ShortName = "r", Description = "Path to the git repository holding the unpacked solution", ValueName = "dir", DefaultValue = "." },
                        new CliOptionDescriptor { Name = "base", ShortName = "b", Description = "Base git revision (default HEAD)", ValueName = "ref", DefaultValue = "HEAD" },
                        new CliOptionDescriptor { Name = "offline", Description = "Inspect local git delta without querying Dataverse", IsFlag = true }
                    },
                    Examples = new[]
                    {
                        "xtb run solution-delta -- scan --repo C:\\repo --offline",
                        "xtb run solution-delta -c MyDevOrg -- scan --repo C:\\repo --base HEAD~1"
                    }
                },
                new CliCommandDescriptor
                {
                    Name = "diff",
                    Description = "Show formatted XML diffs between the connected Dataverse environment and local forms/views.",
                    RequiresConnection = true,
                    Options = new[]
                    {
                        new CliOptionDescriptor { Name = "repo", ShortName = "r", Description = "Path to the git repository", ValueName = "dir", DefaultValue = "." },
                        new CliOptionDescriptor { Name = "base", ShortName = "b", Description = "Base git revision (default HEAD)", ValueName = "ref", DefaultValue = "HEAD" }
                    },
                    Examples = new[] { "xtb run solution-delta -c MyDevOrg -- diff --repo C:\\repo" }
                },
                new CliCommandDescriptor
                {
                    Name = "push",
                    Description = "Review changed forms/views, confirm overwrites, push to dev/test, and publish touched tables.",
                    RequiresConnection = true,
                    Options = new[]
                    {
                        new CliOptionDescriptor { Name = "repo", ShortName = "r", Description = "Path to the git repository", ValueName = "dir", DefaultValue = "." },
                        new CliOptionDescriptor { Name = "base", ShortName = "b", Description = "Base git revision (default HEAD)", ValueName = "ref", DefaultValue = "HEAD" },
                        new CliOptionDescriptor { Name = "env-type", Description = "Classify environment when running non-interactively (dev|prod)", ValueName = "dev|prod" }
                    },
                    Examples = new[] { "xtb run solution-delta -c MyDevOrg -- push --repo C:\\repo" }
                }
            };
        }

        public static async Task<int> ExecuteAsync(CliExecutionContext context, CancellationToken ct)
        {
            var ui = context.Interaction;
            var cmd = string.IsNullOrWhiteSpace(context.Command) ? "scan" : context.Command.Trim().ToLowerInvariant();
            var settings = Settings.Load();
            var url = context.ConnectionDetail?.WebApplicationUrl ?? context.ConnectionDetail?.OriginalUrl;
            var defaultRepo = settings.GetFolder(url) ?? ".";
            var passedRepo = context.GetOption("repo", "folder", "r");
            var repo = !string.IsNullOrWhiteSpace(passedRepo)
                ? passedRepo
                : ui.PromptText("Repository folder containing pac-unpacked solution", defaultRepo, required: true);
            var passedBase = context.GetOption("base", "b");
            var baseRef = !string.IsNullOrWhiteSpace(passedBase)
                ? passedBase
                : settings.BaseRef;
            bool offline;
            try
            {
                offline = context.GetFlag("offline");
            }
            catch (ArgumentException ex)
            {
                if (context.IsJsonOutput) ui.WriteObject(new { Success = false, Error = ex.Message });
                else ui.WriteNotice(CliNoticeSeverity.Error, ex.Message);
                return 2;
            }

            switch (cmd)
            {
                case "scan":
                case "plan":
                    return RunScan(repo, baseRef, offline, context, ui, emitOutput: true, ct: ct) != null ? 0 : (ct.IsCancellationRequested ? 130 : 1);
                case "diff":
                case "compare":
                    if (!await context.EnsureConnectedAsync("Connect to Dataverse to compare forms and views.", ct))
                    {
                        EmitConnectionError(context, ui, "Connect to Dataverse to compare forms and views.");
                        return 4;
                    }
                    return RunDiff(repo, baseRef, context, ui, ct);
                case "push":
                case "apply":
                    if (!await context.EnsureConnectedAsync("Connect to Dataverse to push changed forms and views.", ct))
                    {
                        EmitConnectionError(context, ui, "Connect to Dataverse to push changed forms and views.");
                        return 4;
                    }
                    return RunPush(repo, baseRef, settings, context, ui, ct);
                default:
                    if (context.IsJsonOutput) ui.WriteObject(new { Success = false, Error = $"Unknown command '{cmd}'. Supported: scan, diff, push." });
                    else ui.WriteNotice(CliNoticeSeverity.Error, $"Unknown command '{cmd}'. Supported: scan, diff, push.");
                    return 2;
            }
        }

        public static async Task<int> RunInteractiveAsync(CliExecutionContext context, CancellationToken ct)
        {
            var ui = context.Interaction;
            var settings = Settings.Load();
            var url = context.ConnectionDetail?.WebApplicationUrl ?? context.ConnectionDetail?.OriginalUrl;
            var passedRepo = context.GetOption("repo", "folder", "r");
            var repo = !string.IsNullOrWhiteSpace(passedRepo)
                ? passedRepo
                : ui.PromptText("Repository folder containing pac-unpacked solution", settings.GetFolder(url) ?? ".", required: true);
            var passedBase = context.GetOption("base", "b");
            var baseRef = !string.IsNullOrWhiteSpace(passedBase)
                ? passedBase
                : settings.BaseRef;

            while (!ct.IsCancellationRequested)
            {
                var connLabel = context.GetSafeEnvironmentName("(not connected)");
                var pick = ui.SelectOne(
                    $"=== Solution Delta (CLI Interactive Session) ===\nRepo: {repo} | Base: {baseRef}\nConnection: {connLabel}",
                    "Select action",
                    new[]
                    {
                        new CliChoice<string> { Label = "Scan git delta (and check Dataverse if connected)", Description = $"base {baseRef}", Value = "scan" },
                        new CliChoice<string> { Label = "View XML diffs vs Dataverse", Description = connLabel, Value = "diff" },
                        new CliChoice<string> { Label = "Select, push & publish changes interactively", Description = "Forms & views", Value = "push" },
                        new CliChoice<string> { Label = "Change repository folder or base commit", Description = $"{repo} ({baseRef})", Value = "repo" },
                        new CliChoice<string> { Label = "Connect / switch Dataverse environment", Description = connLabel, Value = "connect" }
                    });

                if (pick.IsCancelled) return 0;

                if (pick.Value == "repo")
                {
                    repo = ui.PromptText("Repository folder containing pac-unpacked solution", repo, required: true);
                    baseRef = ui.PromptText("Base git revision", baseRef, required: false);
                    if (string.IsNullOrWhiteSpace(baseRef)) baseRef = "HEAD";
                    continue;
                }

                if (pick.Value == "connect")
                {
                    await context.SwitchConnectionAsync(null, ct);
                    continue;
                }

                if (pick.Value == "scan")
                {
                    RunScan(repo, baseRef, offline: context.Service == null, context, ui, emitOutput: true, ct: ct);
                    continue;
                }

                if (!await context.EnsureConnectedAsync("Connect to Dataverse to inspect diffs or push changes.", ct))
                {
                    continue;
                }

                if (pick.Value == "diff")
                {
                    RunDiff(repo, baseRef, context, ui, ct);
                }
                else if (pick.Value == "push")
                {
                    RunPush(repo, baseRef, settings, context, ui, ct);
                }
            }

            return ct.IsCancellationRequested ? 130 : 0;
        }

        private static void EmitConnectionError(CliExecutionContext context, ICliInteraction ui, string message)
        {
            if (context.IsJsonOutput)
            {
                ui.WriteObject(new { Success = false, Connected = false, Error = message });
            }
        }

        private static ScanResult RunScan(
            string repo,
            string baseRef,
            bool offline,
            CliExecutionContext context,
            ICliInteraction ui,
            bool emitOutput,
            CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested) return null;

            ScanResult scan;
            try
            {
                ui.ReportProgress("Scanning git delta...", 20);
                scan = new ChangeScanner(new ProcessGit()).Scan(repo, baseRef);
            }
            catch (Exception error)
            {
                if (context.IsJsonOutput) ui.WriteObject(new { Success = false, Error = error.Message });
                else ui.WriteNotice(CliNoticeSeverity.Error, error.Message);
                return null;
            }

            if (ct.IsCancellationRequested) return null;

            if (!offline && context.Service != null && scan.Components.Count > 0)
            {
                try
                {
                    ui.ReportProgress("Reading forms and views from Dataverse...", 60);
                    new ComponentService(context.Service).ReadOrganization(scan.Components);
                }
                catch (Exception error)
                {
                    if (context.IsJsonOutput) ui.WriteObject(new { Success = false, Error = error.Message });
                    else ui.WriteNotice(CliNoticeSeverity.Error, "Failed to read components from Dataverse: " + error.Message);
                    return null;
                }
            }

            if (emitOutput)
            {
                if (context.IsJsonOutput)
                {
                    ui.WriteObject(new
                    {
                        Success = true,
                        scan.RepoRoot,
                        scan.SolutionFolder,
                        scan.BaseRef,
                        Online = !offline && context.Service != null,
                        Count = scan.Components.Count,
                        Components = scan.Components.Select(c => new
                        {
                            c.Id,
                            Kind = c.KindText,
                            c.Name,
                            Table = c.LogicalTable ?? c.TableFolder,
                            State = c.State.ToString(),
                            c.StateText,
                            c.CanPush,
                            c.RelativePath,
                            c.Note
                        })
                    });
                }
                else if (scan.Components.Count == 0)
                {
                    ui.WriteNotice(CliNoticeSeverity.Info, $"No changes found under '{scan.SolutionFolder}' since '{scan.BaseRef}'.");
                }
                else
                {
                    ui.WriteTable(
                        new[] { "Kind", "Name", "Table", "State", "Notes" },
                        scan.Components.Select(c => new[]
                        {
                            c.KindText,
                            c.Name ?? c.RelativePath,
                            c.LogicalTable ?? c.TableFolder ?? "-",
                            c.StateText,
                            c.Note ?? string.Empty
                        }));
                }
            }

            return scan;
        }

        private static int RunDiff(string repo, string baseRef, CliExecutionContext context, ICliInteraction ui, CancellationToken ct)
        {
            var scan = RunScan(repo, baseRef, offline: false, context, ui, emitOutput: false, ct: ct);
            if (scan == null) return ct.IsCancellationRequested ? 130 : 1;

            var diffable = scan.Components
                .Where(c => c.LocalParts != null && c.OrganizationParts != null && (c.CanPush || c.State == DeltaState.Managed))
                .ToList();
            if (diffable.Count == 0)
            {
                if (context.IsJsonOutput)
                {
                    ui.WriteObject(new { scan.RepoRoot, scan.SolutionFolder, scan.BaseRef, Diffs = Array.Empty<object>() });
                }
                else
                {
                    ui.WriteNotice(CliNoticeSeverity.Info, "No forms or views have differences ready to compare.");
                }
                return 0;
            }

            if (context.IsJsonOutput)
            {
                var items = new List<object>();
                foreach (var c in diffable)
                {
                    foreach (var part in c.LocalParts)
                    {
                        c.OrganizationParts.TryGetValue(part.Key, out var orgXml);
                        ComponentXml.FormatPair(orgXml, part.Value, out var formattedOrg, out var formattedLocal);
                        string formattedBase = null;
                        if (c.BaseParts != null && c.BaseParts.TryGetValue(part.Key, out var baseXml) && !string.IsNullOrEmpty(baseXml))
                        {
                            ComponentXml.FormatPair(baseXml, orgXml, out formattedBase, out _);
                        }
                        items.Add(new
                        {
                            c.Id,
                            Kind = c.KindText,
                            c.Name,
                            State = c.State.ToString(),
                            c.CanPush,
                            Part = part.Key,
                            EnvironmentXml = formattedOrg,
                            LocalXml = formattedLocal,
                            BaseXml = formattedBase
                        });
                    }
                }
                ui.WriteObject(new { scan.RepoRoot, scan.SolutionFolder, scan.BaseRef, Diffs = items });
                return 0;
            }

            foreach (var c in diffable)
            {
                var stateTag = c.State == DeltaState.Managed ? " [Managed - read only]" : c.State == DeltaState.ChangedOnOrganization ? " [CONFLICT: changed on organization]" : string.Empty;
                foreach (var part in c.LocalParts)
                {
                    c.OrganizationParts.TryGetValue(part.Key, out var orgXml);
                    ComponentXml.FormatPair(orgXml, part.Value, out var formattedOrg, out var formattedLocal);
                    if (c.State == DeltaState.ChangedOnOrganization && c.BaseParts != null && c.BaseParts.TryGetValue(part.Key, out var baseXml) && !string.IsNullOrEmpty(baseXml))
                    {
                        ComponentXml.FormatPair(baseXml, orgXml, out var formattedBase, out _);
                        ui.WriteDiff($"{c.KindText}: {c.Name} [{part.Key}] base -> organization", formattedBase, formattedOrg, "base", "environment");
                    }
                    ui.WriteDiff($"{c.KindText}: {c.Name} [{part.Key}]{stateTag}", formattedOrg, formattedLocal, "environment", "local");
                }
            }

            return 0;
        }

        private static int RunPush(string repo, string baseRef, Settings settings, CliExecutionContext context, ICliInteraction ui, CancellationToken ct)
        {
            var url = context.ConnectionDetail?.WebApplicationUrl ?? context.ConnectionDetail?.OriginalUrl;
            var envName = context.GetSafeEnvironmentName();

            var decision = EnvironmentGuard.Decide(settings, url, context.ConnectionDetail?.EnvironmentText);
            if (decision == EnvironmentDecision.Refused || decision == EnvironmentDecision.UnknownAddress)
            {
                var reason = $"Push blocked for '{envName}': production or unknown environment.";
                if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Blocked = true, Reason = reason });
                else ui.WriteNotice(CliNoticeSeverity.Error, reason);
                return 5;
            }

            if (decision == EnvironmentDecision.Ask)
            {
                var envTypeArg = context.GetOption("env-type");
                bool? explicitIsDev = null;
                if (!string.IsNullOrWhiteSpace(envTypeArg))
                {
                    if (string.Equals(envTypeArg, "dev", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(envTypeArg, "test", StringComparison.OrdinalIgnoreCase))
                    {
                        explicitIsDev = true;
                    }
                    else if (string.Equals(envTypeArg, "prod", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(envTypeArg, "production", StringComparison.OrdinalIgnoreCase))
                    {
                        explicitIsDev = false;
                    }
                    else
                    {
                        var err = $"Invalid --env-type '{envTypeArg}'. Use 'dev' or 'prod'.";
                        if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Error = err });
                        else ui.WriteNotice(CliNoticeSeverity.Error, err);
                        return 2;
                    }
                }

                bool isDev;
                if (explicitIsDev.HasValue)
                {
                    isDev = explicitIsDev.Value;
                }
                else if (ui.NonInteractive)
                {
                    var reason = $"Environment '{envName}' is not classified yet. Re-run interactively or pass --env-type dev.";
                    if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Blocked = true, Reason = reason });
                    else ui.WriteNotice(CliNoticeSeverity.Error, reason);
                    return 5;
                }
                else
                {
                    var envPick = ui.SelectOne(
                        "Confirm environment type",
                        $"Is '{envName}' a development/test environment?",
                        new[]
                        {
                            new CliChoice<bool> { Label = "Development or Test (allow pushing forms and views)", Value = true },
                            new CliChoice<bool> { Label = "Production (block direct pushes)", Value = false }
                        });
                    if (envPick.IsCancelled)
                    {
                        if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Cancelled = true });
                        return 130;
                    }
                    isDev = envPick.Value;
                }

                settings.SetEnvironmentType(url, envName, isDev);
                try { settings.Save(); } catch (Exception ex) { if (!context.IsJsonOutput) ui.WriteNotice(CliNoticeSeverity.Warning, "Could not save settings: " + ex.Message); }

                if (!isDev)
                {
                    var reason = "Push cancelled: production environment.";
                    if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Blocked = true, Reason = reason });
                    else ui.WriteNotice(CliNoticeSeverity.Warning, reason);
                    return 5;
                }
            }

            var scan = RunScan(repo, baseRef, offline: false, context, ui, emitOutput: false, ct: ct);
            if (scan == null) return ct.IsCancellationRequested ? 130 : 1;

            var pushable = scan.Components.Where(c => c.CanPush).ToList();
            if (pushable.Count == 0)
            {
                if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Message = "No forms or views are ready to push." });
                else ui.WriteNotice(CliNoticeSeverity.Info, "No forms or views are ready to push.");
                return 0;
            }

            var choices = scan.Components.Select(c => new CliChoice<DeltaComponent>
            {
                Label = $"{c.KindText}: {c.Name ?? c.RelativePath}",
                Description = c.StateText + (string.IsNullOrWhiteSpace(c.Note) ? string.Empty : " - " + c.Note),
                Value = c,
                IsSelected = c.State == DeltaState.Ready,
                Disabled = !c.CanPush,
                DisabledReason = c.Note
            }).ToList();

            var selection = ui.SelectMany("Select components to push", "Toggle items", choices);
            if (selection.IsCancelled || selection.Values.Count == 0)
            {
                if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Cancelled = selection.IsCancelled, Selected = 0 });
                else ui.WriteNotice(CliNoticeSeverity.Info, "No components selected.");
                return selection.IsCancelled ? 130 : 0;
            }

            var selected = selection.Values.ToList();
            var conflicts = selected.Where(c => c.State == DeltaState.ChangedOnOrganization).ToList();
            if (conflicts.Count > 0)
            {
                if (!ui.ConfirmWithText(
                    "Overwrite changes on environment?",
                    "One or more selected components also changed on Dataverse since base. Type the environment name to overwrite:",
                    envName,
                    conflicts.Select(c => $"{c.KindText}: {c.Name} ({c.TableFolder})")))
                {
                    if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Cancelled = true, Reason = "Push cancelled." });
                    else ui.WriteNotice(CliNoticeSeverity.Warning, "Push cancelled.");
                    return 130;
                }
            }
            else if (!ui.ConfirmList(
                "Confirm Push",
                $"Push {selected.Count} component(s) to {envName} and publish affected tables:",
                selected.Select(c => $"{c.KindText}: {c.Name} ({c.LogicalTable ?? c.TableFolder})")))
            {
                if (context.IsJsonOutput) ui.WriteObject(new { Pushed = 0, Failed = 0, Cancelled = true });
                return 130;
            }

            var service = new ComponentService(context.Service);
            var outcomes = new List<Tuple<DeltaComponent, string, bool>>();
            var pushedTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var i = 0; i < selected.Count; i++)
            {
                if (ct.IsCancellationRequested) break;
                var item = selected[i];
                var percent = (int)Math.Round(((i + 1) * 80.0) / selected.Count);
                ui.ReportProgress($"Pushing {item.Name}...", percent);
                var message = service.Push(item);
                if (item.Pushed && !string.IsNullOrWhiteSpace(item.LogicalTable))
                {
                    pushedTables.Add(item.LogicalTable);
                }
                outcomes.Add(Tuple.Create(item, message, item.Pushed));
            }

            string publishError = null;
            if (pushedTables.Count > 0)
            {
                try
                {
                    ui.ReportProgress($"Publishing {pushedTables.Count} table(s)...", 90);
                    service.Publish(pushedTables);
                }
                catch (Exception error)
                {
                    publishError = error.Message;
                }
            }

            if (!string.IsNullOrWhiteSpace(repo))
            {
                try
                {
                    settings.SetFolder(url, scan.RepoRoot);
                    settings.BaseRef = scan.BaseRef;
                    settings.Save();
                }
                catch (Exception ex)
                {
                    if (!context.IsJsonOutput) ui.WriteNotice(CliNoticeSeverity.Warning, "Could not save settings: " + ex.Message);
                }
            }

            var failed = outcomes.Count(o => !o.Item3) + (publishError != null ? 1 : 0);
            if (context.IsJsonOutput)
            {
                ui.WriteObject(new
                {
                    Pushed = outcomes.Count(o => o.Item3),
                    Failed = failed,
                    Cancelled = ct.IsCancellationRequested,
                    PublishedTables = pushedTables.OrderBy(t => t).ToArray(),
                    PublishError = publishError,
                    Results = outcomes.Select(o => new
                    {
                        o.Item1.Id,
                        Kind = o.Item1.KindText,
                        o.Item1.Name,
                        Pushed = o.Item3,
                        Message = o.Item2
                    })
                });
            }
            else
            {
                ui.WriteTable(
                    new[] { "Outcome", "Kind", "Name", "Message" },
                    outcomes.Select(o => new[] { o.Item3 ? "PUSHED" : "FAILED", o.Item1.KindText, o.Item1.Name ?? o.Item1.RelativePath, o.Item2 }));
                if (publishError != null)
                {
                    ui.WriteNotice(CliNoticeSeverity.Error, "Publish failed: " + publishError);
                }
                else if (pushedTables.Count > 0)
                {
                    ui.WriteNotice(CliNoticeSeverity.Success, "Published tables: " + string.Join(", ", pushedTables.OrderBy(t => t)));
                }
            }

            return ct.IsCancellationRequested ? 130 : (failed > 0 ? 1 : 0);
        }
    }
}
