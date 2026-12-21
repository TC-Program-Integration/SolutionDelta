// Checks of Solution Delta against a fake Dataverse service and a real git repository in a
// temporary folder. Run with: dotnet run --project tools/checks (Windows, git on the PATH)
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using SolutionDelta;
using SolutionDelta.AppCode;
using SolutionDelta.UI.Guided;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

/// <summary>systemform and savedquery records in memory, with a log of updates and requests</summary>
class FakeService : IOrganizationService
{
    public Dictionary<Guid, Entity> Records = new Dictionary<Guid, Entity>();
    public List<string> Log = new List<string>();
    public Action<Entity> BeforeRead = e => { };

    public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) { throw new NotSupportedException(); }

    public void Update(Entity entity)
    {
        // Like live Dataverse: a layoutxml without grid/@object is refused
        if (entity.Contains("layoutxml") && !((string)entity["layoutxml"]).Contains(" object=\""))
        {
            throw new InvalidOperationException("Invalid layout xml found.  System.Xml.Schema.XmlSchemaValidationException: The required attribute 'object' is missing.");
        }

        Log.Add("update " + entity.LogicalName + " " + string.Join(",", entity.Attributes.Keys.OrderBy(k => k)));
        foreach (var a in entity.Attributes) Records[entity.Id][a.Key] = a.Value;
    }

    public EntityCollection RetrieveMultiple(QueryBase query)
    {
        var qe = (QueryExpression)query;
        var condition = qe.Criteria.Conditions.Single();
        var ids = condition.Values.Cast<Guid>().ToList();
        var result = new EntityCollection();
        foreach (var r in Records.Values.Where(r => r.LogicalName == qe.EntityName && ids.Contains(r.Id)))
        {
            BeforeRead(r);
            var e = new Entity(r.LogicalName, r.Id);
            foreach (var a in r.Attributes.Where(a => qe.ColumnSet.Columns.Contains(a.Key))) e[a.Key] = a.Value;
            result.Entities.Add(e);
        }
        return result;
    }

    public OrganizationResponse Execute(OrganizationRequest request)
    {
        Log.Add("execute " + request.RequestName + " " + (request as PublishXmlRequest)?.ParameterXml);
        return new OrganizationResponse();
    }

    public Guid Create(Entity entity) { throw new NotSupportedException(); }
    public void Delete(string entityName, Guid id) { throw new NotSupportedException(); }
    public void Associate(string a, Guid b, Relationship c, EntityReferenceCollection d) { }
    public void Disassociate(string a, Guid b, Relationship c, EntityReferenceCollection d) { }

    public Guid AddForm(Guid id, string formxml, bool managed = false, string table = "contoso_findings")
    {
        var e = new Entity("systemform", id) { ["formid"] = id, ["name"] = "Main form", ["formxml"] = formxml, ["objecttypecode"] = table, ["ismanaged"] = managed };
        Records[id] = e;
        return id;
    }

    public Guid AddView(Guid id, string fetchxml, string layoutxml, string table = "contoso_findings")
    {
        var e = new Entity("savedquery", id) { ["savedqueryid"] = id, ["name"] = "Active Findings", ["fetchxml"] = fetchxml, ["layoutxml"] = layoutxml, ["returnedtypecode"] = table, ["ismanaged"] = false };
        Records[id] = e;
        return id;
    }
}

/// <summary>git answers given in advance, for the classification checks</summary>
class FakeGit : IGit
{
    public Func<string[], string> Answer = args => "";
    public string Run(string folder, params string[] args) { return Answer(args); }
}

static class DeltaChecks
{
    static int failures;

    static readonly Guid FormId = new Guid("03e425d7-15a8-41f4-b062-2109b37a79bf");
    static readonly Guid ViewId = new Guid("1e2017cf-a08a-4f8c-bfd3-76b4ac18f63a");

    const string FormInner = "<form headerdensity=\"HighWithControls\" shownavigationbar=\"false\"><tabs><tab name=\"general\" verticallayout=\"true\"><labels><label description=\"General\" languagecode=\"1033\" /></labels></tab></tabs></form>";
    const string FetchInner = "<fetch version=\"1.0\" mapping=\"logical\"><entity name=\"contoso_findings\"><attribute name=\"contoso_name\" /></entity></fetch>";
    const string LayoutInner = "<grid name=\"resultset\" jump=\"contoso_name\" select=\"1\" icon=\"1\" preview=\"1\"><row name=\"result\" id=\"contoso_findingsid\"><cell name=\"contoso_name\" width=\"300\" /></row></grid>";

    static string FormFile(string inner, string version = "1.0") =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<forms xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\n  <systemform>\n    <formid>{" + FormId + "}</formid>\n    <IntroducedVersion>" + version + "</IntroducedVersion>\n    " + inner + "\n  </systemform>\n</forms>\n";

    static string ViewFile(string fetch, string layout) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<savedqueries xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\n  <savedquery>\n    <savedqueryid>{" + ViewId + "}</savedqueryid>\n    <layoutxml>\n      " + layout + "\n    </layoutxml>\n    <fetchxml>\n      " + fetch + "\n    </fetchxml>\n  </savedquery>\n</savedqueries>\n";

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
        if (!ok) failures++;
    }

    [STAThread]
    static int Main(string[] args)
    {
        // --compare <kind> <organization xml file> <pac file>: compares real data, e.g. from pac org fetch
        if (args.Length == 4 && args[0] == "--compare")
        {
            var kind = (ComponentKind)Enum.Parse(typeof(ComponentKind), args[1], true);
            var local = ComponentXml.ReadParts(kind, File.ReadAllText(args[3]));
            var organization = File.ReadAllText(args[2]);
            foreach (var part in local)
            {
                var start = organization.IndexOf("<" + (part.Key == "formxml" ? "form" : part.Key == "fetchxml" ? "fetch" : "grid") + " ", StringComparison.Ordinal);
                var name = part.Key == "formxml" ? "form" : part.Key == "fetchxml" ? "fetch" : "grid";
                var end = organization.IndexOf("</" + name + ">", start < 0 ? 0 : start, StringComparison.Ordinal);
                var value = start < 0 || end < 0 ? null : organization.Substring(start, end - start + name.Length + 3);
                Console.WriteLine(part.Key + ": " + (ComponentXml.AreSame(value, part.Value) ? "same" : "DIFFERENT"));
            }
            return 0;
        }

        XmlChecks();
        ClassifyChecks();
        GitChecks();
        ServiceChecks();
        GuardChecks();
        CliChecks();
        UiChecks();
        LogoChecks();
        Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
        return failures == 0 ? 0 : 1;
    }

    static void XmlChecks()
    {
        var parts = ComponentXml.ReadParts(ComponentKind.Form, FormFile(FormInner));
        Check(parts.Count == 1 && ComponentXml.AreSame(parts["formxml"], FormInner), "form file gives its <form> as formxml");
        Check(ComponentXml.ReadId(ComponentKind.Form, FormFile(FormInner)) == FormId, "form id read from the file");

        var view = ComponentXml.ReadParts(ComponentKind.View, ViewFile(FetchInner, LayoutInner));
        Check(view.Count == 2 && ComponentXml.AreSame(view["fetchxml"], FetchInner) && ComponentXml.AreSame(view["layoutxml"], LayoutInner), "view file gives fetchxml and layoutxml");
        Check(ComponentXml.ReadId(ComponentKind.View, ViewFile(FetchInner, LayoutInner)) == ViewId, "view id read from the file");

        var reordered = "<form shownavigationbar=\"false\" headerdensity=\"HighWithControls\">\n  <tabs>\n    <tab verticallayout=\"true\" name=\"general\">\n      <labels><label languagecode=\"1033\" description=\"General\"/></labels>\n    </tab>\n  </tabs>\n</form>";
        Check(ComponentXml.AreSame(FormInner, reordered), "indentation and attribute order don't count");
        Check(!ComponentXml.AreSame(FormInner, FormInner.Replace("General", "Général")), "a changed label counts");
        Check(!ComponentXml.AreSame(LayoutInner, LayoutInner.Replace("300", "250")), "a changed column width counts");
        Check(ComponentXml.Format(FormInner).Contains("\n  <tabs>"), "format indents");

        // What live Dataverse returns for a view: pac leaves out grid/@object and fetch/@savedqueryid
        Check(ComponentXml.AreSame(LayoutInner.Replace("preview=\"1\"", "preview=\"1\" object=\"11298\""), LayoutInner), "grid object type code is ignored");
        Check(ComponentXml.AreSame(FetchInner.Replace("mapping=\"logical\"", "mapping=\"logical\" savedqueryid=\"" + ViewId + "\""), FetchInner), "fetch savedqueryid is ignored");
        Check(!ComponentXml.AreSame("<cell name=\"a\" object=\"1\" />", "<cell name=\"a\" />"), "object is ignored on grid only");

        // The organization returns formxml labels in the user's language; pac writes every language
        var bilingual = FormInner.Replace("<label description=\"General\" languagecode=\"1033\" />", "<label description=\"General\" languagecode=\"1033\" /><label description=\"Général\" languagecode=\"1036\" />");
        Check(ComponentXml.AreSame(FormInner, bilingual), "labels in a language only one side has are ignored");
        Check(!ComponentXml.AreSame(bilingual, bilingual.Replace("Général", "Généralités")), "a French label change counts when both sides have French");
        ComponentXml.FormatPair(FormInner, bilingual, out var left, out var right);
        Check(left == right, "the diff of both sides shows no French-only noise");

        var threw = false;
        try { ComponentXml.ReadParts(ComponentKind.Form, "<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///c:/windows/win.ini\">]><forms><systemform><form>&e;</form></systemform></forms>"); }
        catch (InvalidDataException) { threw = true; }
        Check(threw, "a DTD in a file is refused");

        threw = false;
        try { ComponentXml.ReadParts(ComponentKind.Form, ViewFile(FetchInner, LayoutInner)); }
        catch (InvalidDataException) { threw = true; }
        Check(threw, "a view file read as a form is refused");
    }

    static void ClassifyChecks()
    {
        var scanner = new ChangeScanner(new FakeGit());
        var root = Path.GetTempPath();
        Check(scanner.Classify(root, "src", "M", "src/Entities/contoso_Findings/FormXml/main/{" + FormId + "}_managed.xml", "HEAD") == null, "managed copy of a form is not listed");
        Check(scanner.Classify(root, "src", "M", "src/Workflows/flows.links.json", "HEAD") == null, "links file is not listed");
        Check(scanner.Classify(root, "src", "M", "other/readme.md", "HEAD") == null, "files outside the solution folder are not listed");

        var wr = scanner.Classify(root, "src", "M", "src/WebResources/cr161_DeviceRequestFormScript.js", "HEAD");
        Check(wr.Kind == ComponentKind.WebResource && wr.State == DeltaState.OtherTool, "web resource sent to the Web Resources Manager");
        var flow = scanner.Classify(root, "src", "M", "src/Workflows/QTGAccepted6-204BBE04-165E-F111-A826-7CED8DA69BEA.json", "HEAD");
        Check(flow.Kind == ComponentKind.Flow && flow.State == DeltaState.OtherTool, "cloud flow sent to Flows as Code");
        var entity = scanner.Classify(root, "src", "M", "src/Entities/contoso_Table2/Entity.xml", "HEAD");
        Check(entity.Kind == ComponentKind.Other && entity.State == DeltaState.Unsupported, "table metadata is not supported yet");
        var deleted = scanner.Classify(root, "src", "D", "src/Entities/contoso_Findings/SavedQueries/{" + ViewId + "}.xml", "HEAD");
        Check(deleted.Kind == ComponentKind.View && deleted.State == DeltaState.Unsupported && deleted.Note.Contains("never deletes"), "deleted view is never deleted on the organization");
        var outside = scanner.Classify(root, "src", "M", "src/Entities/x/FormXml/main/{" + FormId + "}.xml", "HEAD");
        Check(outside.Kind == ComponentKind.Form && outside.Id == FormId && outside.TableFolder == "x", "form path gives its id and table");
    }

    static void GitChecks()
    {
        // A real repository in a folder whose name has a space, like a pac-unpacked solution
        var repo = Path.Combine(Path.GetTempPath(), "SolutionDelta checks " + Guid.NewGuid().ToString("N").Substring(0, 8));
        var git = new ProcessGit();
        try
        {
            Directory.CreateDirectory(Path.Combine(repo, "src", "Other"));
            var formPath = Path.Combine(repo, "src", "Entities", "contoso_Findings", "FormXml", "main", "{" + FormId + "}.xml");
            var viewPath = Path.Combine(repo, "src", "Entities", "contoso_Findings", "SavedQueries", "{" + ViewId + "}.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(formPath));
            Directory.CreateDirectory(Path.GetDirectoryName(viewPath));
            File.WriteAllText(Path.Combine(repo, "src", "Other", "Solution.xml"), "<ImportExportXml />");
            File.WriteAllText(formPath, FormFile(FormInner));
            File.WriteAllText(viewPath, ViewFile(FetchInner, LayoutInner));
            git.Run(repo, "init", "-q");
            git.Run(repo, "-c", "user.name=checks", "-c", "user.email=checks@example.invalid", "add", "-A");
            git.Run(repo, "-c", "user.name=checks", "-c", "user.email=checks@example.invalid", "commit", "-q", "-m", "sync");

            var scanner = new ChangeScanner(git);
            var none = scanner.Scan(Path.Combine(repo, "src"), "HEAD");
            Check(none.SolutionFolder == "src" && none.Components.Count == 0, "clean repository: solution folder found, nothing listed");

            File.WriteAllText(formPath, FormFile(FormInner.Replace("General", "Général")));
            File.WriteAllText(viewPath, ViewFile(FetchInner, LayoutInner).Replace("<IntroducedVersion>", "<IntroducedVersion>"));
            var one = scanner.Scan(repo, "HEAD");
            var form = one.Components.SingleOrDefault();
            Check(form != null && form.Kind == ComponentKind.Form && form.State == DeltaState.Ready && form.BaseParts != null
                  && form.LocalParts["formxml"].Contains("Général"), "changed form found with its base and local XML (UTF-8 kept)");

            File.WriteAllText(formPath, FormFile(FormInner, "1.1"));
            var meta = scanner.Scan(repo, "HEAD").Components.Single();
            Check(meta.State == DeltaState.NothingToPush, "only IntroducedVersion changed: nothing to push");

            var badBase = false;
            try { scanner.Scan(repo, "no-such-branch"); } catch (GitException) { badBase = true; }
            Check(badBase, "unknown base is reported");

            var dash = false;
            try { scanner.Scan(repo, "--output=x"); } catch (GitException) { dash = true; }
            Check(dash, "a base starting with '-' is refused (no git options from the box)");
        }
        catch (Exception error)
        {
            Check(false, "git checks ran: " + error.Message);
        }
        finally
        {
            try
            {
                foreach (var f in Directory.GetFiles(repo, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(repo, true);
            }
            catch (Exception) { }
        }
    }

    static DeltaComponent Form(string local, string baseXml)
    {
        return new DeltaComponent
        {
            Kind = ComponentKind.Form, Id = Guid.NewGuid(), Name = "form", State = DeltaState.Ready,
            LocalParts = new Dictionary<string, string> { ["formxml"] = local },
            BaseParts = baseXml == null ? null : new Dictionary<string, string> { ["formxml"] = baseXml }
        };
    }

    static void ServiceChecks()
    {
        var changed = FormInner.Replace("General", "Général");
        var theirs = FormInner.Replace("General", "Autre");

        var fake = new FakeService();
        var ready = Form(changed, FormInner); fake.AddForm(ready.Id, FormInner);
        var same = Form(changed, FormInner); fake.AddForm(same.Id, changed);
        var conflict = Form(changed, FormInner); fake.AddForm(conflict.Id, theirs);
        var managed = Form(changed, FormInner); fake.AddForm(managed.Id, FormInner, managed: true);
        var missing = Form(changed, FormInner);
        var noBase = Form(changed, null); fake.AddForm(noBase.Id, FormInner);
        var view = new DeltaComponent
        {
            Kind = ComponentKind.View, Id = ViewId, Name = "view", State = DeltaState.Ready,
            LocalParts = new Dictionary<string, string> { ["fetchxml"] = FetchInner, ["layoutxml"] = LayoutInner.Replace("300", "250") },
            BaseParts = new Dictionary<string, string> { ["fetchxml"] = FetchInner, ["layoutxml"] = LayoutInner }
        };
        // As stored by Dataverse: with the attributes pac leaves out
        fake.AddView(ViewId, FetchInner.Replace("mapping=\"logical\"", "mapping=\"logical\" savedqueryid=\"" + ViewId + "\""), LayoutInner.Replace("preview=\"1\"", "preview=\"1\" object=\"11298\""));
        var other = new DeltaComponent { Kind = ComponentKind.Flow, State = DeltaState.OtherTool };

        // Only the French label changed: the organization (English only) looks the same, the base doesn't
        var bilingual = FormInner.Replace("<label description=\"General\" languagecode=\"1033\" />", "<label description=\"General\" languagecode=\"1033\" /><label description=\"Général\" languagecode=\"1036\" />");
        var french = Form(bilingual.Replace("Général", "Généralités"), bilingual); fake.AddForm(french.Id, FormInner);
        var bilingualSame = Form(bilingual, null); fake.AddForm(bilingualSame.Id, FormInner);

        var all = new[] { ready, same, conflict, managed, missing, noBase, view, other, french, bilingualSame };
        var service = new ComponentService(fake);
        service.ReadOrganization(all);
        Check(ready.State == DeltaState.Ready && ready.LogicalTable == "contoso_findings" && ready.Name == "Main form", "organization still at the base: ready, name and table read");
        Check(same.State == DeltaState.Same, "organization already has the change: same");
        Check(conflict.State == DeltaState.ChangedOnOrganization, "organization changed since the base: flagged");
        Check(managed.State == DeltaState.Managed, "managed form: not pushable");
        Check(missing.State == DeltaState.NotOnOrganization, "missing form: not on the organization");
        Check(noBase.State == DeltaState.Ready && noBase.Note.Contains("compare first"), "no base: ready with a warning");
        Check(view.State == DeltaState.Ready && view.LogicalTable == "contoso_findings", "changed view: ready");
        Check(other.State == DeltaState.OtherTool, "other components are left alone");
        Check(french.State == DeltaState.Ready && french.Note.Contains("another language"), "French-only label change: ready");
        Check(bilingualSame.State == DeltaState.Same, "bilingual file against an English-only organization: same");

        fake.Log.Clear();
        var message = service.Push(ready);
        Check(message.EndsWith("pushed.") && ready.Pushed && fake.Log.Single() == "update systemform formxml" && ComponentXml.AreSame((string)fake.Records[ready.Id]["formxml"], changed), "push writes only formxml: " + message);
        fake.Log.Clear();
        service.Push(view);
        Check(fake.Log.Single() == "update savedquery fetchxml,layoutxml", "view push writes fetchxml and layoutxml");
        var pushedLayout = (string)fake.Records[ViewId]["layoutxml"];
        var pushedFetch = (string)fake.Records[ViewId]["fetchxml"];
        Check(pushedLayout.Contains("object=\"11298\"") && pushedLayout.Contains("width=\"250\""), "view push puts grid/@object back and keeps the new width");
        Check(pushedFetch.Contains("savedqueryid=\"" + ViewId + "\""), "view push puts fetch/@savedqueryid back");
        Check(ComponentXml.RestoreOrganizationAttributes(LayoutInner, null) == LayoutInner, "nothing to restore from: XML left as is");
        Check(ComponentXml.RestoreOrganizationAttributes(FormInner, FormInner) == FormInner, "forms are left as is");

        fake.Log.Clear();
        Check(service.Push(managed).Contains("not pushed") && fake.Log.Count == 0, "managed form is never written");

        var late = Form(changed, FormInner); fake.AddForm(late.Id, FormInner);
        service.ReadOrganization(new[] { late });
        fake.Records[late.Id]["formxml"] = theirs;
        fake.Log.Clear();
        var lateMessage = service.Push(late);
        Check(lateMessage.Contains("changed on the organization since") && fake.Log.Count == 0 && !late.Pushed, "change made after the scan: skipped");

        Check(service.Push(conflict).EndsWith("pushed."), "a flagged conflict is pushed only when ticked on purpose");

        var xml = ComponentService.BuildPublishXml(new[] { "contoso_Findings", "contoso_findings", "account", " ", null });
        Check(xml == "<importexportxml><entities><entity>account</entity><entity>contoso_findings</entity></entities></importexportxml>", "publish xml: tables once each, lower case: " + xml);
        Check(ComponentService.BuildPublishXml(new string[0]) == null, "nothing to publish: no request");
        fake.Log.Clear();
        service.Publish(new[] { "contoso_findings" });
        Check(fake.Log.Single().StartsWith("execute PublishXml <importexportxml>"), "publish sends one PublishXml request");
    }

    static void GuardChecks()
    {
        var settings = new Settings();
        Check(EnvironmentGuard.Decide(settings, null, null) == EnvironmentDecision.UnknownAddress, "no address: refused with a message");
        Check(EnvironmentGuard.Decide(settings, "https://contoso-dev.crm3.dynamics.com/", null) == EnvironmentDecision.Ask, "unknown environment: asked");
        Check(EnvironmentGuard.Decide(settings, "https://x.crm3.dynamics.com", "PROD") == EnvironmentDecision.Refused, "labelled PROD: refused without asking");
        settings.SetEnvironmentType("https://contoso-dev.crm3.dynamics.com", "dev", true);
        settings.SetEnvironmentType("https://prod.crm3.dynamics.com/", "prod", false);
        Check(EnvironmentGuard.Decide(settings, "https://CONTOSO-DEV.crm3.dynamics.com/", null) == EnvironmentDecision.Allowed, "answered dev: allowed (address normalized)");
        Check(EnvironmentGuard.Decide(settings, "https://prod.crm3.dynamics.com", null) == EnvironmentDecision.Refused, "answered production: refused");
    }

    /// <summary>The plugin's logos, read from its ExportMetadata: both decode to PNG images of the family sizes</summary>
    static void LogoChecks()
    {
        var metadata = new Dictionary<string, object>();
        foreach (var attribute in typeof(SolutionDeltaPlugin).GetCustomAttributes(false))
        {
            if (attribute.GetType().Name != "ExportMetadataAttribute") continue;
            var name = (string)attribute.GetType().GetProperty("Name").GetValue(attribute, null);
            metadata[name] = attribute.GetType().GetProperty("Value").GetValue(attribute, null);
        }

        LogoSizeCheck(metadata, "SmallImageBase64", 32);
        LogoSizeCheck(metadata, "BigImageBase64", 80);
    }

    static void LogoSizeCheck(Dictionary<string, object> metadata, string key, int size)
    {
        var text = metadata.ContainsKey(key) ? metadata[key] as string : null;
        if (string.IsNullOrEmpty(text))
        {
            Check(false, key + " is set");
            return;
        }

        try
        {
            var bytes = Convert.FromBase64String(text);
            using (var stream = new MemoryStream(bytes))
            using (var image = System.Drawing.Image.FromStream(stream))
            {
                Check(image.Width == size && image.Height == size, key + " decodes to a " + size + "x" + size + " image (" + image.Width + "x" + image.Height + ")");
            }
        }
        catch (Exception error)
        {
            Check(false, key + " decodes to an image: " + error.Message);
        }
    }

    static IEnumerable<T> FindAll<T>(Control root) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            if (child is T match) yield return match;
            foreach (var nested in FindAll<T>(child)) yield return nested;
        }
    }

    static bool ShownInParent(Control child)
    {
        for (var c = child; c != null; c = c.Parent)
        {
            if (!c.Visible) return false;
        }
        return true;
    }

    static void UiChecks()
    {
        try
        {
            using (var control = new DeltaControl())
            using (var host = new Form { Width = 1200, Height = 700 })
            {
                control.Dock = DockStyle.Fill;
                host.Controls.Add(control);
                host.Show();
                Application.DoEvents();

                var header = FindAll<HeaderBar>(control).Single();
                var stepper = FindAll<StepperBar>(control).Single();
                var footer = FindAll<FooterBar>(control).Single();
                Check(stepper.Current == 0, "starts on step 0 (Choose folder)");
                Check(!footer.Back.Visible, "Back button hidden on step 0");
                Check(footer.Primary.Visible, "Primary button visible on step 0");

                var result = new ScanResult { BaseRef = "HEAD", RepoRoot = "C:\\repo", SolutionFolder = "src" };
                result.Components.Add(new DeltaComponent { Kind = ComponentKind.Form, Name = "Ready one", State = DeltaState.Ready, LocalParts = new Dictionary<string, string>(), OrganizationParts = new Dictionary<string, string>() });
                result.Components.Add(new DeltaComponent { Kind = ComponentKind.Form, Name = "Conflict", State = DeltaState.ChangedOnOrganization });
                result.Components.Add(new DeltaComponent { Kind = ComponentKind.Flow, Name = "Flow", State = DeltaState.OtherTool });
                var large = new ScanResult { RepoRoot = result.RepoRoot, SolutionFolder = "src", BaseRef = "HEAD" };
                for (var i = 0; i < 25000; i++)
                    large.Components.Add(new DeltaComponent { Kind = ComponentKind.Form, Name = "Test " + i, State = DeltaState.Ready });
                control.ShowForTests(large);
                Application.DoEvents();
                var largeList = FindAll<ListView>(control).Single(l => l.Name == "list");
                Check(largeList.VirtualMode && largeList.Items.Count == 25000 && largeList.Items[24999].Checked,
                    "large scan retrieves the last checked virtual component");
                control.ShowForTests(result);
                Application.DoEvents();

                Check(stepper.Current == 2, "ShowForTests moves to step 2 (Review)");
                Check(footer.Back.Visible, "Back button shown on Review step");

                var list = FindAll<ListView>(control).Single(l => l.Name == "list");
                Check(ShownInParent(list), "component list visible on Review step");
                Check(list.Items.Count == 3, "three rows shown");
                var ticked = list.CheckedItems.Cast<ListViewItem>().Select(i => i.Text).ToList();
                Check(ticked.SequenceEqual(new[] { "Ready one" }), "only ready rows are ticked: " + string.Join(",", ticked));
                var flowRow = list.Items.Cast<ListViewItem>().Single(i => i.Text == "Flow");
                flowRow.Checked = true;
                Check(!flowRow.Checked, "a row that can't be pushed can't be ticked");
                var conflictRow = list.Items.Cast<ListViewItem>().Single(i => i.Text == "Conflict");
                conflictRow.Checked = true;
                Check(conflictRow.Checked, "a conflict can be ticked on purpose");

                var tiles = FindAll<StatTile>(control).ToList();
                Check(tiles.Count == 4, "four summary StatTiles shown on Review");
                tiles[1].PerformClick();
                Application.DoEvents();
                Check(list.Items.Count == 1 && list.Items[0].Text == "Conflict", "clicking Changed on org tile filters to conflict row");
                Check(list.Items[0].Checked, "manual tick is preserved when filtering");
                tiles[3].PerformClick();
                Application.DoEvents();
                Check(list.Items.Count == 3, "clicking All changed tile restores all rows");
                host.Close();
            }

            // At 1000 px the guided header and footer controls must stay side by side without overlapping or clipping.
            using (var narrow = new DeltaControl())
            using (var host = new Form { Width = 1000, Height = 700 })
            {
                narrow.Dock = DockStyle.Fill;
                host.Controls.Add(narrow);
                host.Show();
                host.PerformLayout();
                narrow.PerformLayout();
                Application.DoEvents();

                var header = FindAll<HeaderBar>(narrow).Single();
                var stepper = FindAll<StepperBar>(narrow).Single();
                var footer = FindAll<FooterBar>(narrow).Single();
                Check(stepper.Right <= header.Chip.Left, "stepper fits before env chip at 1000 px");
                Check(header.ThemeButton != null && header.ThemeButton.Visible && header.ThemeButton.Right <= header.Chip.Left, "theme toggle fits before env chip at 1000 px");
                Check(header.Chip.Right <= header.Help.Left, "env chip fits before Help button at 1000 px");
                Check(header.Help.Right <= header.More.Left && header.More.Right <= header.ClientSize.Width, "header buttons fit inside 1000 px width");
                Check(footer.Primary.Right <= footer.ClientSize.Width, "footer primary button fits inside 1000 px width");

                XrmTools.UI.Theme.KeepInMemory = true;
                try
                {
                    foreach (var kind in XrmTools.UI.Theme.ExplicitThemes)
                    {
                        XrmTools.UI.Theme.SetTheme(kind, save: false);
                        Application.DoEvents();
                        var expected = XrmTools.UI.Theme.ForKind(kind);
                        Check(narrow.BackColor.ToArgb() == expected.Page.ToArgb(), "theme " + kind + " updates SolutionDelta Page background");
                    }
                }
                finally
                {
                    XrmTools.UI.Theme.SetTheme(XrmTools.UI.ThemeKind.System, save: false);
                }
                host.Close();
            }
        }
        catch (Exception error)
        {
            Check(false, "screen checks ran: " + error);
        }
    }

    sealed class TestDeltaCliInteraction : XrmToolBox.Extensibility.Interfaces.ICliInteraction
    {
        public bool NonInteractive { get; set; }
        public bool AutoConfirm { get; set; }
        public bool IsInputRedirected { get; set; }
        public XrmToolBox.Extensibility.Interfaces.CliOutputFormat OutputFormat { get; set; } = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Table;
        public TextReader Input { get; set; } = new StringReader(string.Empty);
        public TextWriter Output { get; set; } = new StringWriter();
        public TextWriter Error { get; set; } = new StringWriter();
        public List<string> DiffTitles { get; } = new List<string>();
        public void WriteNotice(XrmToolBox.Extensibility.Interfaces.CliNoticeSeverity severity, string message) => Output.WriteLine($"{severity}:{message}");
        public void WritePanel(string title, string content) { }
        public void WriteTable(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows) { }
        public void WriteDiff(string title, string oldText, string newText, string oldLabel = "environment", string newLabel = "local") => DiffTitles.Add(title);
        public void WriteObject(object jsonPayload, IEnumerable<KeyValuePair<string, string>> tableFields = null)
            => Output.WriteLine(Newtonsoft.Json.JsonConvert.SerializeObject(jsonPayload));
        public void ReportProgress(string message, int? percent = null) { }
        public string PromptText(string prompt, string defaultValue = null, bool required = false) => defaultValue;
        public string PromptSecret(string prompt) => null;
        public bool Confirm(string title, string message, IEnumerable<string> details = null, string confirmLabel = null, string cancelLabel = null, bool defaultValue = false) => AutoConfirm;
        public bool ConfirmWithText(string title, string message, string expectedText, IEnumerable<string> details = null, string warning = null) => false;
        public bool ConfirmList(string title, string message, IEnumerable<string> items, string warning = null, string confirmLabel = null) => AutoConfirm;
        public XrmToolBox.Extensibility.Interfaces.CliSelection<T> SelectOne<T>(string title, string prompt, IReadOnlyList<XrmToolBox.Extensibility.Interfaces.CliChoice<T>> choices, int? defaultIndex = null)
        {
            if (NonInteractive && !defaultIndex.HasValue) throw new InvalidOperationException("Prompted unexpectedly in non-interactive mode.");
            var idx = defaultIndex ?? 0;
            return new XrmToolBox.Extensibility.Interfaces.CliSelection<T> { SelectedIndex = idx, Value = choices[idx].Value };
        }
        public XrmToolBox.Extensibility.Interfaces.CliMultiSelection<T> SelectMany<T>(string title, string prompt, IReadOnlyList<XrmToolBox.Extensibility.Interfaces.CliChoice<T>> choices)
            => new XrmToolBox.Extensibility.Interfaces.CliMultiSelection<T> { SelectedIndices = Enumerable.Range(0, choices.Count).Where(i => !choices[i].Disabled && choices[i].IsSelected).ToList(), Values = choices.Where(c => !c.Disabled && c.IsSelected).Select(c => c.Value).ToList() };
    }

    static void CliChecks()
    {
        var settingsPath = Path.Combine(Path.GetTempPath(), "sd-cli-settings-" + Guid.NewGuid().ToString("N") + ".xml");
        var repo = Path.Combine(Path.GetTempPath(), "SolutionDelta cli " + Guid.NewGuid().ToString("N").Substring(0, 8));
        var git = new ProcessGit();
        Settings.FileOverride = settingsPath;
        try
        {
            Directory.CreateDirectory(Path.Combine(repo, "src", "Other"));
            var formPath = Path.Combine(repo, "src", "Entities", "contoso_Findings", "FormXml", "main", "{" + FormId + "}.xml");
            var managedId = Guid.NewGuid();
            var managedPath = Path.Combine(repo, "src", "Entities", "contoso_Findings", "FormXml", "main", "{" + managedId + "}.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(formPath));
            File.WriteAllText(Path.Combine(repo, "src", "Other", "Solution.xml"), "<ImportExportXml />");
            File.WriteAllText(formPath, FormFile(FormInner));
            File.WriteAllText(managedPath, FormFile(FormInner).Replace("{" + FormId + "}", "{" + managedId + "}"));
            git.Run(repo, "init", "-q");
            git.Run(repo, "-c", "user.name=checks", "-c", "user.email=checks@example.invalid", "add", "-A");
            git.Run(repo, "-c", "user.name=checks", "-c", "user.email=checks@example.invalid", "commit", "-q", "-m", "sync");
            File.WriteAllText(formPath, FormFile(FormInner.Replace("General", "LocalChange")));
            File.WriteAllText(managedPath, FormFile(FormInner.Replace("General", "ManagedLocal")).Replace("{" + FormId + "}", "{" + managedId + "}"));

            var fake = new FakeService();
            fake.AddForm(FormId, FormInner.Replace("General", "OrgConflict"));
            fake.AddForm(managedId, FormInner, managed: true);

            // 1. --offline=false runs online scan via -r and -b short flags; --offline=bad exits 2
            var scanUi = new TestDeltaCliInteraction { NonInteractive = true, OutputFormat = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Json };
            var detail = new McTools.Xrm.Connection.ConnectionDetail(true)
            {
                ConnectionName = "   ",
                OrganizationFriendlyName = "DeltaDevOrg",
                WebApplicationUrl = "https://deltadev.crm3.dynamics.com"
            };
            var scanCode = SolutionDeltaCliWorkflow.ExecuteAsync(new XrmToolBox.Extensibility.Interfaces.CliExecutionContext
            {
                Command = "scan",
                Service = fake,
                ConnectionDetail = detail,
                JsonOutput = true,
                NonInteractive = true,
                OutputFormat = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Json,
                Options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["r"] = repo, ["b"] = "HEAD", ["offline"] = "false" },
                Interaction = scanUi
            }, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
            var scanJson = Newtonsoft.Json.Linq.JObject.Parse(((StringWriter)scanUi.Output).ToString());
            Check(scanCode == 0 && (scanJson["Online"] != null && (bool)scanJson["Online"]) && (scanJson["Count"] != null && (int)scanJson["Count"] == 2),
                "CLI scan respects --offline=false, -r, -b and queries Dataverse");

            // 2. diff includes Managed components and BaseXml for 3-way conflicts
            var diffUi = new TestDeltaCliInteraction { NonInteractive = true, OutputFormat = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Json };
            var diffCode = SolutionDeltaCliWorkflow.ExecuteAsync(new XrmToolBox.Extensibility.Interfaces.CliExecutionContext
            {
                Command = "diff",
                Service = fake,
                ConnectionDetail = detail,
                JsonOutput = true,
                NonInteractive = true,
                OutputFormat = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Json,
                Options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["r"] = repo },
                Interaction = diffUi
            }, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
            var diffJson = Newtonsoft.Json.Linq.JObject.Parse(((StringWriter)diffUi.Output).ToString());
            var diffs = diffJson["Diffs"].ToObject<Newtonsoft.Json.Linq.JArray>();
            Check(diffCode == 0 && diffs.Any(d => d["State"]?.ToString() == "Managed") && diffs.Any(d => d["State"]?.ToString() == "ChangedOnOrganization" && d["BaseXml"] != null),
                "CLI diff includes Managed components and BaseXml on conflicts");

            // 3. push --non-interactive fails closed (exit 5) on unknown environment
            var blkUi = new TestDeltaCliInteraction { NonInteractive = true, AutoConfirm = true, OutputFormat = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Json };
            var blkCode = SolutionDeltaCliWorkflow.ExecuteAsync(new XrmToolBox.Extensibility.Interfaces.CliExecutionContext
            {
                Command = "push",
                Service = fake,
                ConnectionDetail = detail,
                JsonOutput = true,
                NonInteractive = true,
                AutoConfirm = true,
                OutputFormat = XrmToolBox.Extensibility.Interfaces.CliOutputFormat.Json,
                Options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["r"] = repo },
                Interaction = blkUi
            }, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
            Check(blkCode == 5, "CLI push --non-interactive refuses unclassified env cleanly (exit 5)");
        }
        finally
        {
            Settings.FileOverride = null;
            try { if (File.Exists(settingsPath)) File.Delete(settingsPath); } catch { }
            try
            {
                foreach (var f in Directory.GetFiles(repo, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(repo, true);
            }
            catch { }
        }
    }
}
