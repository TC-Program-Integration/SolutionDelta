# Solution Delta

An XrmToolBox plugin that pushes the **forms and views** you changed in a pac-unpacked solution
folder (`pac solution clone` / `pac solution sync`) to a development or test environment, without
exporting and importing the solution. It complements Web Resources Manager (for web resources)
and Flows as Code (for cloud flows). Version 0.5.3.

**Documentation**: [Solution Delta documentation](https://tc-program-integration.github.io/docs/tools/plugins/solution-delta/)

Why: a full import of a large solution can take hours and turn cloud flows off.
Pushing one changed form or view takes seconds.

Clone with the shared kit: `git clone --recurse-submodules https://github.com/TC-Program-Integration/SolutionDelta.git`
(or run `git submodule update --init` after a plain clone). The kit lives in `external/XrmTools.UI`.

## What's new
- **0.5.3**: embedded 80×80 plugin icon (`assets/icon.png`), added Tool Library `.nuspec` metadata (`owners`, `iconUrl`, `summary`, `releaseNotes`, `copyright`), and enabled automated NuGet.org Trusted Publishing.
- **0.5.2**: set plugin author to Mohammed Elhasnaoui; includes the `xtb run solution-delta` CLI workflow (`scan`/`plan` with `--offline`, `diff`/`compare`, `push`/`apply`, interactive session, and `--json` output; requires the `TC-Program-Integration/XrmToolBox` fork CLI host).
- **0.5.1**: antialiased rounded corners and focus rings on all buttons (`FlatButton` and `XrmTools.UI` v1.4.1).
- **0.5.0**: header theme toggle and **More > Theme** submenu with 5 explicit themes (**Light**, **Dark**, **Midnight**, **Forest**, **Sand**) plus **Follow Windows**, and dark-mode styling across dialogs, menus, and lists.
- **0.4.0**: guided 4-step UI (**Choose folder → Check → Review → Push**).
- **0.3.0**: unified header and compact banners (later evolved into the 0.4.0 guided UI).

## How to work
A 4-step guided flow walks through the work (**Choose folder → Check → Review → Push**), with the **Theme** toggle, environment chip, **Help** (`F1`), and **More** (`Reload from repo and org`, `Forget environment answers...`, `Theme`) at the top and **Back** / primary action at the bottom.
1. `pac solution sync`, then commit. That commit is the **base**.
2. Edit forms (`src/Entities/<table>/FormXml/<type>/{id}.xml`) and views
   (`src/Entities/<table>/SavedQueries/{id}.xml`).
3. In XrmToolBox: **Choose folder...** (or type/paste a path; remembered per environment) and set the **Base git commit**
   (`HEAD` by default), then click **Next** → **Check for changes** (`F5`).
4. In **Review**, click the summary tiles (*Ready to push*, *Changed on org*, *Other / skipped*, *All changed*) or filter by text/type. Double-click any row (or click **Compare with org...**; non-comparable rows open **Row details...**) to inspect differences.
5. Tick the rows and click **Next (N)** → **Push N component(s)**: review the confirmation dialog, then each record is updated and its tables are published once.
6. `pac solution sync` and commit again: the new base.

## Guided UI
- Four-step guided workspace (`UI/Guided/`): header stepper (`Choose folder`, `Check`, `Review`, `Push`), **Theme** toggle button (5 themes + **Follow Windows**), environment badge chip, **Help** (`F1`), **More** (re-scan, forget environment answers, theme), footer **Back** / primary button, non-modal notices (`NoticeStrip`), and a live progress bar (`BusyBar` with **Stop** during Push).
- On **Check**, an inline question confirms whether the connected environment is dev/test or production (remembered per URL; production blocks pushes while still allowing read-only comparisons).
- On **Review**, clickable `StatTile` summary cards, type/text filters, manual conflict ticking, XML compare, row details, and header-sortable columns that fit the window stay on one clear screen.
- On **Push**, a pre-push confirmation summary warns about any org conflicts (`ConfirmDialog`), and the post-push view links to the component-by-component log (`DetailsDialog`).

## CLI workflow
Run `xtb run solution-delta` using the `TC-Program-Integration/XrmToolBox` fork CLI host (omit the subcommand to run `scan` by default, or use the interactive CLI menu):
- `scan` (alias `plan`, `--repo`/`-r`, `--base`/`-b`, `--offline`): scan changed forms and views in a `pac`-unpacked git repo (queries Dataverse when connected unless `--offline` is passed).
- `diff` (alias `compare`, `--repo`/`-r`, `--base`/`-b`): show formatted XML diffs between Dataverse and local forms/views.
- `push` (alias `apply`, `--repo`/`-r`, `--base`/`-b`, `--env-type dev|prod`): confirm overwrites, push changed forms and views to dev/test, and publish touched tables.

Supports `--json` output and `--non-interactive` fail-closed environment protection (exit code `5` if production or unclassified without `--env-type`).

## What it does
- **Lists changes** with `git -c core.quotepath=off diff --name-status --no-renames <base> -- <solution folder>` (base: `HEAD` by
  default, or any revision: a `last-sync` tag, a commit), ignoring `*_managed.xml` and `*.links.json`. The solution folder is found up to 3 levels deep by its
  `Other/Solution.xml`.
- **Forms**: pushes the `<form>` element of the file into `systemform.formxml`.
  **Views**: pushes `fetchxml` and `layoutxml` into `savedquery`.
- **States**: *Ready to push*, *Changed on the organization too* (the organization no longer holds
  the base version: not ticked, compare first), *Already on the organization*, *Nothing to push*
  (pac-only details changed), *Not on the organization* (new components come with an import),
  *Managed*, *Use another tool* (web resources, flows), *Can't be read* (`Invalid`), *Not supported*.
- **Before each push** the record is read again; one changed since the scan is skipped.
- **Publishes** only the tables of what was pushed (`PublishXmlRequest`), once per push.
- **Development and test only**: asked once per environment address, production refused, and
  environments labelled PROD in XrmToolBox refused without asking (same rule as Flows as Code and
  the Web Resources Manager). Never creates or deletes anything; managed records are never changed.

## Comparing with the organization
Observed on live Dataverse environments and handled automatically:
- Dataverse stores `object` (the table type code) on a view's `<grid>` and `savedqueryid` on its
  `<fetch>`; pac leaves both out. Comparisons ignore them, and a push puts them back from the
  organization's version: Dataverse refuses a `layoutxml` without `object` ("The required
  attribute 'object' is missing"), which an import adds but a direct update doesn't.
- Dataverse returns `formxml` with labels in the **reader's language only**; pac writes every
  language. Comparisons keep only the label languages both sides hold. A change to labels of
  another language (French for an English reader) is found against the base instead. The pushed
  `formxml` is your file's, with every language.

## Not supported yet
Table and column metadata (`Entity.xml`), option sets, business rules and business process flows,
model-driven app and site map changes, canvas apps, new components and deletions: maker portal or a
solution import. Next step: column and table labels and descriptions with
`UpdateAttributeRequest` / `UpdateEntityRequest`.

## Install

- **XrmToolBox Tool Library / NuGet**: install `TCProgramIntegration.SolutionDelta` once published to NuGet / the XrmToolBox Tool Library.
- **GitHub Releases**: download `SolutionDelta-v*.zip` from [Releases](https://github.com/TC-Program-Integration/SolutionDelta/releases), extract `SolutionDelta.dll` into `%AppData%\MscrmTools\XrmToolBox\Plugins`, run `Unblock-File` on it if downloaded via browser, and restart XrmToolBox.
- **Compatibility**: the plugin GUI runs on **standard upstream XrmToolBox** as well as the `TC-Program-Integration/XrmToolBox` fork. Headless and interactive CLI commands (`xtb run solution-delta`) require the `TC-Program-Integration/XrmToolBox` fork CLI host (`XrmToolBox.Cli.exe`).

## Build
Building requires `XrmToolBox.Extensibility.dll` from the `TC-Program-Integration/XrmToolBox` fork (resolved from `external\XrmToolBox\...`, a sibling `XrmToolBox` repo next to `XrmTools` (`..\..\..\..\XrmToolBox\...` from `src\SolutionDelta`), or `-p:XrmToolBoxExtensibilityDll=<path>`).
`dotnet build -c Release` (.NET SDK; the .NET Framework 4.8 reference assemblies come from NuGet).
Copy `src/SolutionDelta/bin/Release/net48/SolutionDelta.dll` to
`%AppData%\MscrmTools\XrmToolBox\Plugins` and restart XrmToolBox. A plain `dotnet build` (Debug)
copies it there for you (override with `-p:DeployToXrmToolBox=false`). One DLL, no dependency besides what XrmToolBox ships (CLI usage requires the fork CLI host).

## Code
| Part | File |
| --- | --- |
| Plugin entry point & CLI metadata | `src/SolutionDelta/SolutionDeltaPlugin.cs` |
| Guided screen, 4-step workflow, scan and push | `src/SolutionDelta/DeltaControl*.cs`, `src/SolutionDelta/UI/Guided/`, `src/SolutionDelta/Forms/` |
| Shared UI kit (`CompareForm`/`LineDiff`, `EnvironmentPrompt`, `ListViewHelpers`, `Theme`/`Severity`) | `external/XrmTools.UI` (submodule) or sibling `XrmTools.UI`, compiled in through `SolutionDelta.csproj` |
| Changed files to components, base versions | `src/SolutionDelta/AppCode/ChangeScanner.cs`, `src/SolutionDelta/AppCode/Git.cs` |
| Reading and comparing form and view XML | `src/SolutionDelta/AppCode/ComponentXml.cs` |
| Reading the organization, push, publish | `src/SolutionDelta/AppCode/ComponentService.cs` |
| CLI workflow (`scan`, `diff`, `push`, interactive session) | `src/SolutionDelta/AppCode/SolutionDeltaCliWorkflow.cs` |
| Model and states | `src/SolutionDelta/AppCode/DeltaComponent.cs` |
| Settings, dev/test rule | `src/SolutionDelta/AppCode/Settings.cs` |
| Help text | `src/SolutionDelta/AppCode/HelpContent.cs` |
| From Flows as Code | `src/SolutionDelta/AppCode/PathSafety.cs` |

The shared kit is found at `external\XrmTools.UI` (a submodule or copy) or, if that is missing, at the sibling `XrmTools.UI` folder. Set `XrmToolsUIDir` on the command line to use another copy.

## Checks
`dotnet run --project tools/checks/DeltaChecks.csproj -c Release` (requires the fork `XrmToolBox.Extensibility.dll`) runs 85 checks on Windows: reading and comparing the XML
(including the two differences above and DTD refusal), classifying changed paths, a real git
repository in a temporary folder (with a space in its name), the states against a fake Dataverse
service, push and publish, changes made after the scan, the dev/test rule, CLI workflow checks (`scan`, `diff`, `push`), guided 4-step UI & 5-theme switching checks, and plugin logo checks.

`DeltaChecks.exe --compare form|view <organization xml> <pac file>` compares real data, for example
the output of `pac org fetch`. Verified against live Dataverse environments so exported forms
and views compare cleanly against pac-unpacked files.

## License

Licensed under the [MIT License](LICENSE).
