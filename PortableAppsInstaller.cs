using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Brave_Updater
{
    internal sealed class PortableAppsDeploymentOptions
    {
        public string SourceDir;
        public string TargetName = "BravePortable";
        public string AppsDir;
        public string AnchorFile;
        public PortableAppsSettings Settings;
        public bool Backup;
        public bool DryRun;
        public bool WriteMetadata = true;
    }

    internal sealed class PortableAppsDeploymentResult
    {
        public bool Success;
        public bool NotFound;
        public bool InvalidArguments;
        public string Error;
        public string SourceDir;
        public PortableAppsLocation Location;
        public string TargetDir;
        public string MetadataReport;
        public string Report;
        public readonly List<string> Copied = new List<string>();
        public readonly List<string> Skipped = new List<string>();
        public readonly List<string> Warnings = new List<string>();
    }

    internal static class PortableAppsInstaller
    {
        private static readonly string[] PayloadFiles =
        {
            "Portable Brave Updater.exe",
            "Portable Brave Updater.exe.config",
            "README.md",
            "LICENSE",
            "THIRD-PARTY-NOTICES.txt",
            "update_and_close.bat",
            "update_and_run_brave.bat",
            "SmallLogo.png"
        };

        public static PortableAppsDeploymentResult Install(PortableAppsDeploymentOptions options, Action<string> log)
        {
            var result = new PortableAppsDeploymentResult();
            try
            {
                if (options == null)
                {
                    throw new ArgumentNullException("options");
                }

                string source = Path.GetFullPath(options.SourceDir ?? ".");
                result.SourceDir = source;
                string targetName = (options.TargetName ?? "BravePortable").Trim();
                if (!IsValidFolderName(targetName))
                {
                    result.InvalidArguments = true;
                    result.Error = "Invalid PortableApps target folder name: " + targetName;
                    return result;
                }

                PortableAppsLocation location;
                string locationError;
                location = PortableAppsLocator.Detect(options.AppsDir, options.AnchorFile, out locationError);
                if (location == null)
                {
                    result.NotFound = true;
                    result.Error = locationError;
                    return result;
                }

                result.Location = location;
                result.TargetDir = Path.GetFullPath(Path.Combine(location.AppsDir, targetName));

                if (!Directory.Exists(source))
                {
                    result.Error = "Source folder does not exist: " + source;
                    return result;
                }

                string sourceFull = TrimEnd(source);
                string targetFull = result.TargetDir;
                bool inPlace = string.Equals(sourceFull, targetFull, StringComparison.OrdinalIgnoreCase);

                if (!inPlace)
                {
                    if (IsSubPath(targetFull, sourceFull))
                    {
                        result.Error = "Target folder is inside the source folder: " + targetFull;
                        return result;
                    }

                    if (IsSubPath(sourceFull, targetFull))
                    {
                        result.Error = "Source folder is inside the target folder: " + sourceFull;
                        return result;
                    }
                }

                PortableAppsSettings effectiveSettings = ResolveSettings(options, sourceFull, targetFull);
                List<CopyItem> files = null;

                if (inPlace)
                {
                    result.Warnings.Add("Source and target are the same folder; no files were copied.");
                    Log(log, "Source and target are the same folder; skipping copy.");
                }
                else
                {
                    string collectionError;
                    files = CollectFiles(sourceFull, effectiveSettings, result.Warnings, out collectionError);
                    if (!string.IsNullOrEmpty(collectionError))
                    {
                        result.Error = collectionError;
                        return result;
                    }

                    if (IsTargetUpdaterRunning(targetFull))
                    {
                        result.Error = "The updater in the target folder is running. Close it before deploying: "
                            + Path.Combine(targetFull, "Portable Brave Updater.exe");
                        return result;
                    }

                    if (!options.DryRun)
                    {
                        CheckFreeSpace(files, targetFull, result.Warnings);
                        foreach (CopyItem item in files)
                        {
                            string destination = Path.Combine(targetFull, item.RelativePath);
                            if (File.Exists(destination) && IsFileLocked(destination))
                            {
                                result.Error = "Target file is locked or read-only: " + destination;
                                return result;
                            }
                        }
                    }

                    foreach (CopyItem item in files)
                    {
                        string destination = Path.Combine(targetFull, item.RelativePath);
                        if (options.DryRun)
                        {
                            result.Copied.Add(destination);
                            Log(log, "Would copy: " + item.RelativePath);
                            continue;
                        }

                        if (File.Exists(destination) && FilesEqual(item.SourcePath, destination))
                        {
                            result.Skipped.Add(destination);
                            Log(log, "Unchanged: " + item.RelativePath);
                            continue;
                        }

                        CopyFileAtomic(item.SourcePath, destination);
                        result.Copied.Add(destination);
                        Log(log, "Copied: " + item.RelativePath);
                    }
                }

                if (options.DryRun)
                {
                    result.Success = true;
                    result.Report = BuildReport(result, options, true);
                    return result;
                }

                if (options.WriteMetadata)
                {
                    string metadataReport;
                    PortableAppsIntegration.Write(targetFull, effectiveSettings, options.Backup, out metadataReport);
                    result.MetadataReport = metadataReport;
                    Log(log, "PortableApps metadata written under " + Path.Combine(targetFull, "App", "AppInfo"));
                }

                result.Success = true;
                result.Report = BuildReport(result, options, false);
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
        }

        public static int RunCli(CommandLineOptions options)
        {
            try
            {
                if (!string.IsNullOrEmpty(options.LogPath))
                {
                    string fullPath = Path.GetFullPath(options.LogPath);
                    string directory = Path.GetDirectoryName(fullPath);
                    if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    {
                        Console.Error.WriteLine("Error: Log directory does not exist: " + directory);
                        return 2;
                    }
                }

                Action<string> log = CreateLog(options);
                var deployment = new PortableAppsDeploymentOptions
                {
                    SourceDir = AppDomain.CurrentDomain.BaseDirectory,
                    TargetName = options.PortableAppsTarget,
                    AppsDir = options.PortableAppsDir,
                    AnchorFile = options.PortableAppsStartExe,
                    DryRun = options.DryRun,
                    Backup = options.PortableAppsBackup
                };

                PortableAppsDeploymentResult result = Install(deployment, log);
                if (!result.Success)
                {
                    WriteLogLine(options, "ERROR: " + result.Error);
                    Console.Error.WriteLine("Error: " + result.Error);
                    if (result.InvalidArguments)
                    {
                        return 2;
                    }

                    return result.NotFound ? 8 : 1;
                }

                WriteLogLine(options, result.Report);
                if (!options.Quiet)
                {
                    Console.WriteLine(result.Report);
                }

                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Error: " + ex.Message);
                return 1;
            }
        }

        private static Action<string> CreateLog(CommandLineOptions options)
        {
            return delegate(string message)
            {
                WriteLogLine(options, "INFO: " + message);
                if (!options.Quiet)
                {
                    Console.WriteLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] INFO: " + message);
                }
            };
        }

        private static void WriteLogLine(CommandLineOptions options, string message)
        {
            if (string.IsNullOrEmpty(options.LogPath))
            {
                return;
            }

            try
            {
                string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message;
                File.AppendAllText(Path.GetFullPath(options.LogPath), line + Environment.NewLine);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    + "] ERROR: Could not write log file: " + ex.Message);
            }
        }

        private static PortableAppsSettings ResolveSettings(
            PortableAppsDeploymentOptions options,
            string source,
            string target)
        {
            if (options.Settings != null)
            {
                return options.Settings;
            }

            string targetIni = Path.Combine(target, "PortableBraveUpdater.ini");
            if (File.Exists(targetIni))
            {
                return PortableAppsSettings.Load(target);
            }

            string sourceIni = Path.Combine(source, "PortableBraveUpdater.ini");
            if (File.Exists(sourceIni))
            {
                return PortableAppsSettings.Load(source);
            }

            return new PortableAppsSettings();
        }

        private static List<CopyItem> CollectFiles(
            string source,
            PortableAppsSettings settings,
            List<string> warnings,
            out string error)
        {
            error = null;
            var items = new List<CopyItem>();

            foreach (string relative in PayloadFiles)
            {
                string path = Path.Combine(source, relative);
                if (File.Exists(path))
                {
                    items.Add(CreateItem(source, path));
                }
                else if (string.Equals(relative, "Portable Brave Updater.exe", StringComparison.OrdinalIgnoreCase))
                {
                    error = "Required file not found: " + path;
                    return items;
                }
            }

            string binDirectory = Path.Combine(source, "Bin");
            if (!Directory.Exists(binDirectory))
            {
                error = "Required folder not found: " + binDirectory;
                return items;
            }

            string sevenZip = Path.Combine(binDirectory, "7zr.exe");
            if (!File.Exists(sevenZip))
            {
                error = "Required file not found: " + sevenZip;
                return items;
            }

            items.Add(CreateItem(source, sevenZip));

            string launcherDirectory = Path.Combine(binDirectory, "Launcher");
            if (Directory.Exists(launcherDirectory))
            {
                foreach (string launcher in Directory.GetFiles(launcherDirectory, "*.exe"))
                {
                    items.Add(CreateItem(source, launcher));
                }
            }
            else if (settings == null || settings.IncludeLauncher)
            {
                warnings.Add("Bin\\Launcher is missing; the generated appinfo expects a Brave launcher.");
            }

            return items;
        }

        private static CopyItem CreateItem(string source, string path)
        {
            return new CopyItem
            {
                SourcePath = Path.GetFullPath(path),
                RelativePath = GetRelativePath(source, path),
                Length = new FileInfo(path).Length
            };
        }

        private static string GetRelativePath(string root, string path)
        {
            string rootFull = TrimEnd(Path.GetFullPath(root));
            string pathFull = Path.GetFullPath(path);
            string prefix = rootFull + Path.DirectorySeparatorChar;
            if (pathFull.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return pathFull.Substring(prefix.Length);
            }

            return Path.GetFileName(pathFull);
        }

        private static string TrimEnd(string path)
        {
            return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static bool IsSubPath(string path, string root)
        {
            string pathFull = TrimEnd(Path.GetFullPath(path));
            string rootFull = TrimEnd(Path.GetFullPath(root));
            return pathFull.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsValidFolderName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)
                || string.Equals(name, ".", StringComparison.Ordinal)
                || string.Equals(name, "..", StringComparison.Ordinal)
                || Path.IsPathRooted(name))
            {
                return false;
            }

            if (name.IndexOf('\\') >= 0 || name.IndexOf('/') >= 0)
            {
                return false;
            }

            if (name.EndsWith(" ", StringComparison.Ordinal) || name.EndsWith(".", StringComparison.Ordinal))
            {
                return false;
            }

            string baseName = name.Split('.')[0].ToUpperInvariant();
            string[] reserved = new string[]
            {
                "CON", "PRN", "AUX", "NUL",
                "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
            };
            if (Array.IndexOf(reserved, baseName) >= 0)
            {
                return false;
            }

            return name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        private static bool IsTargetUpdaterRunning(string targetDirectory)
        {
            string targetExe = Path.Combine(targetDirectory, "Portable Brave Updater.exe");
            if (!File.Exists(targetExe))
            {
                return false;
            }

            foreach (Process process in Process.GetProcessesByName("Portable Brave Updater"))
            {
                try
                {
                    string processPath = process.MainModule.FileName;
                    if (string.Equals(Path.GetFullPath(processPath), Path.GetFullPath(targetExe), StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch
                {
                }
                finally
                {
                    process.Dispose();
                }
            }

            return false;
        }

        private static bool IsFileLocked(string path)
        {
            try
            {
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                }

                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
            catch (IOException)
            {
                return true;
            }
        }

        private static bool FilesEqual(string left, string right)
        {
            try
            {
                var leftInfo = new FileInfo(left);
                var rightInfo = new FileInfo(right);
                if (leftInfo.Length != rightInfo.Length)
                {
                    return false;
                }

                if (leftInfo.LastWriteTimeUtc == rightInfo.LastWriteTimeUtc)
                {
                    return true;
                }

                return string.Equals(ComputeSha256(left), ComputeSha256(right), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                var builder = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash)
                {
                    builder.Append(value.ToString("X2"));
                }

                return builder.ToString();
            }
        }

        private static void CopyFileAtomic(string source, string target)
        {
            string directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporary = target + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, temporary, true);
                if (!File.Exists(target))
                {
                    File.Move(temporary, target);
                }
                else
                {
                    try
                    {
                        File.Replace(temporary, target, null);
                    }
                    catch (IOException)
                    {
                        File.Copy(temporary, target, true);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(temporary, target, true);
                    }
                }
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    try
                    {
                        File.Delete(temporary);
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static void CheckFreeSpace(List<CopyItem> files, string targetDirectory, List<string> warnings)
        {
            try
            {
                long required = 0;
                foreach (CopyItem item in files)
                {
                    required += item.Length;
                }

                string root = Path.GetPathRoot(Path.GetFullPath(targetDirectory));
                if (string.IsNullOrEmpty(root))
                {
                    return;
                }

                var drive = new DriveInfo(root);
                if (drive.IsReady && drive.AvailableFreeSpace < required)
                {
                    warnings.Add("Not enough free space on " + root + ": required " + required
                        + " bytes, available " + drive.AvailableFreeSpace + " bytes.");
                }
            }
            catch
            {
            }
        }

        private static string BuildReport(
            PortableAppsDeploymentResult result,
            PortableAppsDeploymentOptions options,
            bool dryRun)
        {
            var lines = new List<string>();
            lines.Add(dryRun ? "PortableApps deployment plan:" : "PortableApps deployment complete:");
            lines.Add("Detected: " + result.Location.AppsDir + " (" + result.Location.DetectedBy + ")");
            lines.Add("Target: " + result.TargetDir);

            if (dryRun)
            {
                lines.Add("No changes were made (--dry-run).");
            }

            lines.Add("Copied: " + result.Copied.Count);
            foreach (string file in result.Copied)
            {
                lines.Add("  " + file);
            }

            if (result.Skipped.Count > 0)
            {
                lines.Add("Unchanged: " + result.Skipped.Count);
            }

            if (!string.IsNullOrEmpty(result.MetadataReport))
            {
                lines.Add(string.Empty);
                lines.Add(result.MetadataReport);
            }

            if (result.Warnings.Count > 0)
            {
                lines.Add(string.Empty);
                lines.Add("Warnings:");
                foreach (string warning in result.Warnings)
                {
                    lines.Add("  " + warning);
                }
            }

            lines.Add(string.Empty);
            lines.Add("Next: In the PortableApps Platform run Apps > Refresh App Icons, or restart the Platform.");
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        private static void Log(Action<string> log, string message)
        {
            if (log != null)
            {
                log(message);
            }
        }

        private sealed class CopyItem
        {
            public string SourcePath;
            public string RelativePath;
            public long Length;
        }
    }
}
