using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Brave_Updater
{
    internal sealed class PackageRepairResult
    {
        public bool Success;
        public bool NetworkError;
        public string Error;
    }

    internal static class PackageRepair
    {
        internal static string ReleaseBaseUrl = Form1.RepositoryUrl;
        internal static string VersionUrl = Form1.RawMasterUrl;

        private static readonly string[] PayloadFiles =
        {
            "README.md",
            "LICENSE",
            "THIRD-PARTY-NOTICES.txt",
            "update_and_close.bat",
            "update_and_run_brave.bat"
        };

        public static PackageRepairResult Ensure(string applicationPath, string preferredVersion, Action<string> log)
        {
            var result = new PackageRepairResult();
            var candidates = new List<string>();

            AddCandidate(candidates, preferredVersion);
            AddCandidate(candidates, GetLatestVersion(log));

            if (candidates.Count == 0)
            {
                result.Error = "No package version could be determined.";
                return result;
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "PortableBraveUpdater-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                foreach (string version in candidates)
                {
                    string archiveName = "Portable.Brave.Updater.v" + version + ".zip";
                    string archivePath = Path.Combine(tempDir, archiveName);
                    string sumsPath = Path.Combine(tempDir, "SHA256SUMS-" + version + ".txt");
                    string releaseUrl = ReleaseBaseUrl + "/releases/download/v" + version + "/";

                    try
                    {
                        Log(log, "Downloading " + archiveName + " ...");
                        Download(releaseUrl + archiveName, archivePath);
                        Download(releaseUrl + "SHA256SUMS.txt", sumsPath);
                    }
                    catch (WebException ex)
                    {
                        if (IsNotFound(ex))
                        {
                            Log(log, "Release v" + version + " not found; trying another version.");
                            continue;
                        }

                        result.NetworkError = true;
                        result.Error = "Download failed: " + ex.Message;
                        return result;
                    }

                    string expectedHash = ReadExpectedHash(sumsPath, archiveName);
                    if (string.IsNullOrEmpty(expectedHash))
                    {
                        result.Error = "SHA256SUMS.txt does not contain " + archiveName + ".";
                        return result;
                    }

                    string actualHash = ComputeSha256(archivePath);
                    if (!string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
                    {
                        result.Error = "SHA256 mismatch for " + archiveName + ".";
                        return result;
                    }

                    string extractPath = Path.Combine(tempDir, "extract-" + version);
                    Directory.CreateDirectory(extractPath);
                    ZipFile.ExtractToDirectory(archivePath, extractPath);

                    CopyPayload(extractPath, applicationPath, log);
                    Log(log, "Runtime package repaired with version " + version + ".");
                    result.Success = true;
                    return result;
                }

                result.Error = "No downloadable package found for version(s) " + string.Join(", ", candidates.ToArray()) + ".";
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
            finally
            {
                try
                {
                    Directory.Delete(tempDir, true);
                }
                catch
                {
                }
            }
        }

        private static void AddCandidate(List<string> candidates, string version)
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                return;
            }

            version = version.Trim();
            if (!candidates.Contains(version))
            {
                candidates.Add(version);
            }
        }

        private static string GetLatestVersion(Action<string> log)
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                using (var client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] = "PortableBraveUpdater";
                    return client.DownloadString(VersionUrl + "/Version.txt").Trim();
                }
            }
            catch (Exception ex)
            {
                Log(log, "Could not read the latest version: " + ex.Message);
                return null;
            }
        }

        private static void Download(string url, string path)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "PortableBraveUpdater";
                client.DownloadFile(url, path);
            }
        }

        private static bool IsNotFound(WebException ex)
        {
            var response = ex.Response as HttpWebResponse;
            return response != null && response.StatusCode == HttpStatusCode.NotFound;
        }

        private static string ReadExpectedHash(string sumsPath, string fileName)
        {
            foreach (string line in File.ReadAllLines(sumsPath))
            {
                string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && string.Equals(parts[1], fileName, StringComparison.OrdinalIgnoreCase))
                {
                    return parts[0];
                }
            }

            return null;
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

        private static void CopyPayload(string extractPath, string applicationPath, Action<string> log)
        {
            string sourceBin = Path.Combine(extractPath, "Bin");
            if (Directory.Exists(sourceBin))
            {
                CopyDirectory(sourceBin, Path.Combine(applicationPath, "Bin"));
                Log(log, "Restored Bin\\.");
            }

            foreach (string file in PayloadFiles)
            {
                string source = Path.Combine(extractPath, file);
                if (File.Exists(source))
                {
                    File.Copy(source, Path.Combine(applicationPath, file), true);
                }
            }

            string config = Path.Combine(extractPath, "Portable Brave Updater.exe.config");
            if (File.Exists(config))
            {
                try
                {
                    File.Copy(config, Path.Combine(applicationPath, "Portable Brave Updater.exe.config"), true);
                }
                catch (IOException)
                {
                }
            }
        }

        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);

            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            }

            foreach (string directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)));
            }
        }

        private static void Log(Action<string> log, string message)
        {
            if (log != null)
            {
                log(message);
            }
        }
    }
}
