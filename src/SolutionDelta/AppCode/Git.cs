using System;
using System.Diagnostics;
using System.Text;

namespace SolutionDelta.AppCode
{
    /// <summary>Runs git commands; faked in the checks</summary>
    public interface IGit
    {
        /// <summary>
        /// Runs git in a folder and returns its output. Throws GitException when git fails
        /// </summary>
        string Run(string folder, params string[] args);
    }

    public class GitException : Exception
    {
        public GitException(string message) : base(message)
        {
        }
    }

    /// <summary>Runs the git found on the PATH</summary>
    public class ProcessGit : IGit
    {
        private const int TimeoutMilliseconds = 60000;

        public string Run(string folder, params string[] args)
        {
            var info = new ProcessStartInfo("git")
            {
                Arguments = string.Join(" ", Array.ConvertAll(args, Quote)),
                WorkingDirectory = folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Exception error)
            {
                throw new GitException("git could not be started (is it installed and on the PATH?): " + error.Message);
            }

            using (process)
            {
                // Read both streams at once so neither fills up and blocks git
                var errorTask = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(TimeoutMilliseconds))
                {
                    try { process.Kill(); } catch (Exception) { /* already gone */ }
                    throw new GitException($"git {args[0]} did not finish within {TimeoutMilliseconds / 1000} seconds.");
                }

                if (process.ExitCode != 0)
                {
                    throw new GitException($"git {args[0]} failed: {errorTask.Result.Trim()}");
                }

                return output;
            }
        }

        /// <summary>Quotes an argument for the Windows command line</summary>
        private static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;

            // Backslashes are doubled only before a quote (or the closing quote), as CommandLineToArgvW reads them
            var quoted = new StringBuilder("\"");
            var backslashes = 0;
            foreach (var c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }

                quoted.Append('\\', c == '"' ? backslashes * 2 + 1 : backslashes);
                backslashes = 0;
                quoted.Append(c);
            }

            quoted.Append('\\', backslashes * 2).Append('"');
            return quoted.ToString();
        }
    }
}
