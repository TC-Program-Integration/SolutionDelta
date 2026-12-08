using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SolutionDelta.AppCode
{
    /// <summary>What a scan of the repository found</summary>
    public class ScanResult
    {
        public string BaseRef { get; set; }

        public List<DeltaComponent> Components { get; } = new List<DeltaComponent>();

        /// <summary>Full path of the repository root</summary>
        public string RepoRoot { get; set; }

        /// <summary>Solution folder relative to the repository (the folder holding Other/Solution.xml), like "src"</summary>
        public string SolutionFolder { get; set; }
    }

    /// <summary>
    /// Lists the files of a pac-unpacked solution folder that changed since a git commit (the last
    /// pac solution sync, committed), and turns each one into a component
    /// </summary>
    public class ChangeScanner
    {
        private const string Guid36 = "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}";
        private static readonly Regex FormPath = new Regex($"^Entities/(?<table>[^/]+)/FormXml/[^/]+/\\{{(?<id>{Guid36})\\}}\\.xml$", RegexOptions.IgnoreCase);
        private static readonly Regex ViewPath = new Regex($"^Entities/(?<table>[^/]+)/SavedQueries/\\{{(?<id>{Guid36})\\}}\\.xml$", RegexOptions.IgnoreCase);
        private readonly IGit git;

        public ChangeScanner(IGit git)
        {
            this.git = git;
        }

        /// <summary>
        /// Scans the repository holding folder. baseRef is any git revision (HEAD by default):
        /// files changed in the working tree or in commits after it are listed
        /// </summary>
        public ScanResult Scan(string folder, string baseRef)
        {
            baseRef = string.IsNullOrWhiteSpace(baseRef) ? "HEAD" : baseRef.Trim();
            if (baseRef.StartsWith("-", StringComparison.Ordinal)) throw new GitException("The base can't start with '-'.");

            var root = Path.GetFullPath(git.Run(folder, "rev-parse", "--show-toplevel").Trim());
            var solutionFolder = FindSolutionFolder(root)
                                 ?? throw new InvalidDataException($"No pac-unpacked solution (a folder with Other\\Solution.xml) was found in {root}.");

            // Make sure the base exists, for a clear message
            git.Run(root, "rev-parse", "--verify", "--quiet", baseRef + "^{commit}");

            var result = new ScanResult { RepoRoot = root, SolutionFolder = solutionFolder, BaseRef = baseRef };
            var changes = git.Run(root, "-c", "core.quotepath=off", "diff", "--name-status", "--no-renames", baseRef, "--", solutionFolder);
            foreach (var line in changes.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var tab = line.IndexOf('\t');
                if (tab < 1) continue;

                var status = line.Substring(0, tab).Trim();
                var path = line.Substring(tab + 1).Trim();
                var component = Classify(root, solutionFolder, status, path, baseRef);
                if (component != null) result.Components.Add(component);
            }

            return result;
        }

        /// <summary>
        /// The component of one changed file, or null for files that are not shown (the managed copy
        /// of a form, links files of the other tools)
        /// </summary>
        public DeltaComponent Classify(string root, string solutionFolder, string status, string path, string baseRef)
        {
            var prefix = solutionFolder.TrimEnd('/') + "/";
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;

            var inSolution = path.Substring(prefix.Length);
            if (inSolution.EndsWith("_managed.xml", StringComparison.OrdinalIgnoreCase)) return null;
            if (inSolution.EndsWith(".links.json", StringComparison.OrdinalIgnoreCase)) return null;

            var component = new DeltaComponent { RelativePath = path, Kind = ComponentKind.Other, State = DeltaState.Unsupported };
            var form = FormPath.Match(inSolution);
            var view = ViewPath.Match(inSolution);
            if (form.Success || view.Success)
            {
                var match = form.Success ? form : view;
                component.Kind = form.Success ? ComponentKind.Form : ComponentKind.View;
                component.Id = Guid.Parse(match.Groups["id"].Value);
                component.TableFolder = match.Groups["table"].Value;
                component.Name = Path.GetFileName(path);
                ReadFiles(component, root, status, baseRef);
                return component;
            }

            component.Name = inSolution;
            if (inSolution.StartsWith("WebResources/", StringComparison.OrdinalIgnoreCase))
            {
                component.Kind = ComponentKind.WebResource;
                component.State = DeltaState.OtherTool;
                component.Note = "Push it with the Web Resources Manager (webresources.links.xml).";
            }
            else if (inSolution.StartsWith("Workflows/", StringComparison.OrdinalIgnoreCase) && inSolution.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                component.Kind = ComponentKind.Flow;
                component.State = DeltaState.OtherTool;
                component.Note = "Push it with Flows as Code (flows.links.json).";
            }
            else
            {
                component.Note = "Not supported yet: change it in the maker portal, or import the solution.";
            }

            return component;
        }

        /// <summary>
        /// The folder holding Other/Solution.xml, relative to root with forward slashes, searched
        /// three levels deep at most
        /// </summary>
        public static string FindSolutionFolder(string root)
        {
            var queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(root, 0));
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (File.Exists(Path.Combine(current.Key, "Other", "Solution.xml")))
                {
                    if (string.Equals(current.Key, root, StringComparison.OrdinalIgnoreCase)) return ".";
                    return current.Key.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace(Path.DirectorySeparatorChar, '/');
                }

                if (current.Value >= 3) continue;
                foreach (var child in SafeDirectories(current.Key).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    var name = Path.GetFileName(child);
                    if (name.StartsWith(".", StringComparison.Ordinal) || name == "bin" || name == "obj" || name == "node_modules") continue;
                    queue.Enqueue(new KeyValuePair<string, int>(child, current.Value + 1));
                }
            }

            return null;
        }

        private static IEnumerable<string> SafeDirectories(string folder)
        {
            try
            {
                return Directory.GetDirectories(folder);
            }
            catch (Exception)
            {
                return Enumerable.Empty<string>();
            }
        }

        private void ReadFiles(DeltaComponent component, string root, string status, string baseRef)
        {
            if (status.StartsWith("D", StringComparison.Ordinal))
            {
                component.State = DeltaState.Unsupported;
                component.Note = "Deleted from the folder: this tool never deletes; delete it in the maker portal.";
                return;
            }

            var full = PathSafety.CombineInside(root, component.RelativePath);
            if (full == null || !File.Exists(full))
            {
                component.State = DeltaState.Invalid;
                component.Note = "The file can't be found.";
                return;
            }

            try
            {
                var text = File.ReadAllText(full);
                component.LocalParts = ComponentXml.ReadParts(component.Kind, text);
                var id = ComponentXml.ReadId(component.Kind, text);
                if (id != Guid.Empty && id != component.Id)
                {
                    component.State = DeltaState.Invalid;
                    component.Note = $"The file name says {component.Id} but the file holds {id}.";
                    return;
                }
            }
            catch (Exception error) when (error is InvalidDataException || error is IOException)
            {
                component.State = DeltaState.Invalid;
                component.Note = error.Message;
                return;
            }

            if (!status.StartsWith("A", StringComparison.Ordinal))
            {
                try
                {
                    component.BaseParts = ComponentXml.ReadParts(component.Kind, git.Run(root, "show", baseRef + ":" + component.RelativePath));
                }
                catch (Exception error) when (error is InvalidDataException || error is GitException)
                {
                    // The base version can't be read: no conflict detection for this one
                    component.BaseParts = null;
                }
            }

            if (component.BaseParts != null && ComponentXml.AreSame(component.BaseParts, component.LocalParts))
            {
                component.State = DeltaState.NothingToPush;
                component.Note = "Only details outside the form or view XML changed (pac writes those).";
                return;
            }

            // The organization decides between Ready, Same, ChangedOnOrganization, Managed and NotOnOrganization
            component.State = DeltaState.Ready;
        }
    }
}
