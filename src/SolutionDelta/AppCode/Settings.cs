using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using XrmToolBox.Extensibility;

namespace SolutionDelta.AppCode
{
    /// <summary>
    /// Settings of the tool, saved on this computer by XrmToolBox. They hold no secrets: folders,
    /// environment addresses and the git base
    /// </summary>
    public class Settings
    {
        /// <summary>Git revision the folder is compared with: the commit of the last pac solution sync</summary>
        public string BaseRef { get; set; } = "HEAD";

        /// <summary>
        /// Answers to "is this a development or test environment?", one per environment address
        /// </summary>
        public List<EnvironmentType> EnvironmentTypes { get; set; } = new List<EnvironmentType>();

        /// <summary>Repository folder used for each environment, by environment address</summary>
        public List<EnvironmentFolder> Folders { get; set; } = new List<EnvironmentFolder>();

        /// <summary>
        /// For checks/tests only: optional file override so checks never read or mutate the user's XrmToolBox settings
        /// </summary>
        public static string FileOverride { get; set; }

        public static Settings Load()
        {
            try
            {
                Settings settings;
                if (FileOverride != null)
                {
                    if (!File.Exists(FileOverride)) return new Settings();
                    using (var stream = File.OpenRead(FileOverride))
                    {
                        settings = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(stream);
                    }
                }
                else
                {
                    SettingsManager.Instance.TryLoad(typeof(DeltaControl), out settings);
                }

                if (settings != null)
                {
                    settings.EnvironmentTypes = settings.EnvironmentTypes ?? new List<EnvironmentType>();
                    settings.Folders = settings.Folders ?? new List<EnvironmentFolder>();
                    if (string.IsNullOrWhiteSpace(settings.BaseRef)) settings.BaseRef = "HEAD";
                    return settings;
                }
            }
            catch (Exception)
            {
                // Unreadable settings: start again rather than failing to open
            }

            return new Settings();
        }

        public EnvironmentType GetEnvironmentType(string url)
        {
            var key = EnvironmentType.Normalize(url);
            return EnvironmentTypes.FirstOrDefault(t => EnvironmentType.Normalize(t.Url) == key);
        }

        public string GetFolder(string url)
        {
            var key = EnvironmentType.Normalize(url);
            return Folders.FirstOrDefault(f => EnvironmentType.Normalize(f.Url) == key)?.Folder;
        }

        public void Save()
        {
            if (FileOverride != null)
            {
                using (var stream = File.Create(FileOverride))
                {
                    new XmlSerializer(typeof(Settings)).Serialize(stream, this);
                }
                return;
            }

            SettingsManager.Instance.Save(typeof(DeltaControl), this);
        }

        public void SetEnvironmentType(string url, string name, bool isDevOrTest)
        {
            var key = EnvironmentType.Normalize(url);
            EnvironmentTypes.RemoveAll(t => EnvironmentType.Normalize(t.Url) == key);
            EnvironmentTypes.Add(new EnvironmentType { Url = key, Name = name, IsDevOrTest = isDevOrTest });
        }

        public void SetFolder(string url, string folder)
        {
            var key = EnvironmentType.Normalize(url);
            Folders.RemoveAll(f => EnvironmentType.Normalize(f.Url) == key);
            Folders.Add(new EnvironmentFolder { Url = key, Folder = folder });
        }
    }

    /// <summary>Whether an environment is a development or test one, as answered by the user</summary>
    public class EnvironmentType
    {
        public bool IsDevOrTest { get; set; }

        public string Name { get; set; }

        public string Url { get; set; }

        public static string Normalize(string url) => (url ?? string.Empty).Trim().TrimEnd('/').ToLowerInvariant();

        public override string ToString() => $"{Name} ({(IsDevOrTest ? "dev or test" : "production")})";
    }

    /// <summary>The repository folder chosen for one environment</summary>
    public class EnvironmentFolder
    {
        public string Folder { get; set; }

        public string Url { get; set; }
    }

    /// <summary>What the dev/test rule says about an environment before a push</summary>
    public enum EnvironmentDecision
    {
        Allowed,
        Refused,
        Ask,
        UnknownAddress
    }

    /// <summary>
    /// Pushes go only to development and test environments: production gets its changes through
    /// solutions. Same rule as Flows as Code and the Web Resources Manager
    /// </summary>
    public static class EnvironmentGuard
    {
        public static EnvironmentDecision Decide(Settings settings, string url, string environmentText)
        {
            if (string.IsNullOrWhiteSpace(url)) return EnvironmentDecision.UnknownAddress;

            var known = settings.GetEnvironmentType(url);
            if (known != null) return known.IsDevOrTest ? EnvironmentDecision.Allowed : EnvironmentDecision.Refused;

            return environmentText?.IndexOf("prod", StringComparison.OrdinalIgnoreCase) >= 0
                ? EnvironmentDecision.Refused
                : EnvironmentDecision.Ask;
        }
    }
}
