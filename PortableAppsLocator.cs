using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Brave_Updater
{
    internal sealed class PortableAppsLocation
    {
        public string Root;
        public string AppsDir;
        public string PlatformExe;
        public string DetectedBy;

        public override string ToString()
        {
            return AppsDir;
        }
    }

    internal static class PortableAppsLocator
    {
        private const string AppsFolderName = "PortableApps";
        private const string PlatformFolderName = "PortableApps.com";
        private const string PlatformExeName = "PortableAppsPlatform.exe";

        public static PortableAppsLocation Detect(string appsDirOrRoot, string anchorFile, out string error)
        {
            error = null;

            if (!string.IsNullOrWhiteSpace(appsDirOrRoot))
            {
                PortableAppsLocation direct;
                string reason;
                if (TryFromAnchor(appsDirOrRoot, out direct, out reason))
                {
                    direct.DetectedBy = "explicit path";
                    return direct;
                }

                error = "Invalid PortableApps path: " + reason;
                return null;
            }

            if (!string.IsNullOrWhiteSpace(anchorFile))
            {
                PortableAppsLocation direct;
                string reason;
                if (TryFromAnchor(anchorFile, out direct, out reason))
                {
                    direct.DetectedBy = "selected start file";
                    return direct;
                }

                error = "Invalid PortableApps start file: " + reason;
                return null;
            }

            string runningError;
            List<PortableAppsLocation> running = FindRunning(out runningError);
            if (running.Count == 1)
            {
                return running[0];
            }

            if (running.Count > 1)
            {
                error = "Multiple PortableApps installations are running: " + JoinLocations(running)
                    + ". Select Start.exe or pass --portableapps-dir.";
                return null;
            }

            PortableAppsLocation fallback;
            string fallbackReason;
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile)
                && TryFromAnchor(Path.Combine(userProfile, AppsFolderName), out fallback, out fallbackReason))
            {
                fallback.DetectedBy = "user profile";
                return fallback;
            }

            string currentDirectory = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(currentDirectory)
                && TryFromAnchor(currentDirectory, out fallback, out fallbackReason))
            {
                fallback.DetectedBy = "current folder";
                return fallback;
            }

            error = string.IsNullOrEmpty(runningError)
                ? "PortableApps platform is not running. Start it, or select Start.exe."
                : runningError;
            return null;
        }

        public static List<PortableAppsLocation> FindRunning(out string error)
        {
            error = null;
            var results = new List<PortableAppsLocation>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var accessErrors = new List<string>();

            foreach (string processName in new string[] { "PortableAppsPlatform", "Start" })
            {
                Process[] processes;
                try
                {
                    processes = Process.GetProcessesByName(processName);
                }
                catch (Exception ex)
                {
                    accessErrors.Add(processName + ": " + ex.Message);
                    continue;
                }

                foreach (Process process in processes)
                {
                    try
                    {
                        string path = null;
                        try
                        {
                            path = process.MainModule.FileName;
                        }
                        catch (Exception ex)
                        {
                            accessErrors.Add(process.ProcessName + " (" + process.Id + "): " + ex.Message);
                        }

                        if (string.IsNullOrEmpty(path) || !File.Exists(path))
                        {
                            continue;
                        }

                        PortableAppsLocation location;
                        string reason;
                        if (TryFromAnchor(path, out location, out reason))
                        {
                            if (seen.Add(location.AppsDir))
                            {
                                location.DetectedBy = "running " + process.ProcessName + ".exe";
                                results.Add(location);
                            }
                        }
                        else if (string.Equals(processName, "PortableAppsPlatform", StringComparison.OrdinalIgnoreCase))
                        {
                            accessErrors.Add(path + ": " + reason);
                        }
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }

            if (results.Count == 0 && accessErrors.Count > 0)
            {
                error = "PortableApps is running, but its installation could not be read: "
                    + string.Join("; ", accessErrors.ToArray());
            }

            return results;
        }

        public static bool TryFromAnchor(string path, out PortableAppsLocation location, out string error)
        {
            location = null;
            error = null;

            if (string.IsNullOrWhiteSpace(path))
            {
                error = "Path is empty.";
                return false;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            string directory = null;
            string fileName = null;
            if (Directory.Exists(fullPath))
            {
                directory = fullPath;
            }
            else if (File.Exists(fullPath))
            {
                directory = Path.GetDirectoryName(fullPath);
                fileName = Path.GetFileName(fullPath);
            }

            if (string.IsNullOrEmpty(directory))
            {
                error = "Path does not exist: " + fullPath;
                return false;
            }

            if (string.Equals(fileName, "Start.exe", StringComparison.OrdinalIgnoreCase)
                && !LooksLikePortableAppsStart(fullPath))
            {
                error = "The selected Start.exe does not carry PortableApps.com version information.";
                return false;
            }

            string lastError = null;
            string current = directory;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(current); i++)
            {
                if (string.Equals(Path.GetFileName(current), PlatformFolderName, StringComparison.OrdinalIgnoreCase))
                {
                    string appsDir = Path.GetDirectoryName(current);
                    if (TryValidate(appsDir, out location, out lastError))
                    {
                        return true;
                    }
                }

                if (string.Equals(Path.GetFileName(current), AppsFolderName, StringComparison.OrdinalIgnoreCase))
                {
                    if (TryValidate(current, out location, out lastError))
                    {
                        return true;
                    }
                }

                string childApps = Path.Combine(current, AppsFolderName);
                if (TryValidate(childApps, out location, out lastError))
                {
                    return true;
                }

                DirectoryInfo parent = Directory.GetParent(current);
                if (parent == null)
                {
                    break;
                }

                current = parent.FullName;
            }

            error = string.IsNullOrEmpty(lastError)
                ? "No PortableApps platform found at or above " + directory + "."
                : lastError;
            return false;
        }

        private static bool TryValidate(string appsDir, out PortableAppsLocation location, out string error)
        {
            location = null;
            error = null;

            if (string.IsNullOrEmpty(appsDir))
            {
                return false;
            }

            string platformExe = Path.Combine(appsDir, PlatformFolderName, PlatformExeName);
            if (!File.Exists(platformExe))
            {
                error = PlatformExeName + " not found under " + appsDir + ".";
                return false;
            }

            string appsFull = Path.GetFullPath(appsDir);
            location = new PortableAppsLocation
            {
                AppsDir = appsFull,
                PlatformExe = Path.GetFullPath(platformExe),
                Root = Path.GetFullPath(Path.GetDirectoryName(appsFull))
            };
            return true;
        }

        private static bool LooksLikePortableAppsStart(string path)
        {
            try
            {
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                return ContainsPortableApps(info.CompanyName)
                    || ContainsPortableApps(info.ProductName)
                    || ContainsPortableApps(info.FileDescription);
            }
            catch
            {
                return false;
            }
        }

        private static bool ContainsPortableApps(string value)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf("PortableApps.com", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string JoinLocations(List<PortableAppsLocation> locations)
        {
            var parts = new List<string>();
            foreach (PortableAppsLocation location in locations)
            {
                parts.Add(location.AppsDir);
            }

            return string.Join(", ", parts.ToArray());
        }
    }
}
