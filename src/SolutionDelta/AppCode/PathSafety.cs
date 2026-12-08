using System;
using System.IO;

namespace SolutionDelta.AppCode
{
    /// <summary>
    /// Keeps paths built from component paths of a repo inside the folder they
    /// belong to: a path like "../../x.xml", committed by anyone with access to the repo,
    /// must not make the tool read or write files elsewhere on the disk
    /// </summary>
    public static class PathSafety
    {
        /// <summary>The full path of relativePath under root, or null when it would end up outside root</summary>
        public static string CombineInside(string root, string relativePath)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(relativePath)) return null;

            try
            {
                var relative = relativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                if (Path.IsPathRooted(relative)) return null;

                var full = Path.GetFullPath(Path.Combine(root, relative));
                return IsInside(full, root) ? full : null;
            }
            catch (Exception)
            {
                // Invalid characters
                return null;
            }
        }

        /// <summary>True when path is root itself or a file or folder under it</summary>
        public static bool IsInside(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;

            try
            {
                var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var folder = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return full.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
