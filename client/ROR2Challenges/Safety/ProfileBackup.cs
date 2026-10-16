using System;
using System.Collections.Generic;
using System.IO;
using Path = System.IO.Path;
using System.Linq;
using System.Text;
using BepInEx;
using RoR2;
using UnityEngine;

namespace ROR2Challenges.Safety
{
    /// <summary>
    /// Makes a timestamped copy of every RoR2 user profile on each startup, before the game loads
    /// any of them. Read-only with respect to the profiles themselves: this class only ever reads
    /// profile files and only ever writes or deletes inside its own backup folder.
    /// </summary>
    internal static class ProfileBackup
    {
        internal const int KeepCount = 30;
        private const string RoR2SteamAppId = "632360";
        private const string TimestampFormat = "yyyy-MM-dd_HH-mm-ss";

        internal static string BackupRoot => Path.Combine(Paths.ConfigPath, "ROR2Challenges", "profile_backups");
        internal static string CurrentBackupDir { get; private set; }

        /// <summary>True only when a backup of every profile was written this session.</summary>
        internal static bool Succeeded { get; private set; }

        private static readonly HashSet<string> BackedUpProfileFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly StringBuilder Manifest = new StringBuilder();

        /// <summary>Phase 1, called from the plugin's Awake: copy profile files straight from disk.</summary>
        internal static void BackupFromDisk()
        {
            try
            {
                CurrentBackupDir = CreateUniqueBackupDir();
                Manifest.AppendLine($"ROR2Challenges profile backup, {DateTime.Now:O}");

                var sources = FindProfileDirectories().ToList();
                foreach (var (label, dir) in sources)
                {
                    var destination = Path.Combine(CurrentBackupDir, label);
                    Directory.CreateDirectory(destination);
                    foreach (var file in Directory.GetFiles(dir))
                    {
                        File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: false);
                        BackedUpProfileFiles.Add(Path.GetFileNameWithoutExtension(file));
                        Manifest.AppendLine($"{label}/{Path.GetFileName(file)}  <=  {file}");
                    }
                }

                BackupGameSettings();
                WriteManifest();
                Prune();

                if (BackedUpProfileFiles.Count == 0)
                {
                    Log.Error("Profile backup found no profile files on disk. The mod stays disabled this session. " +
                              $"Searched: {string.Join("; ", CandidateSteamRoots())}");
                    return;
                }

                Succeeded = true;
                Log.Info($"Backed up {BackedUpProfileFiles.Count} profile file(s) from {sources.Count} location(s) to {CurrentBackupDir}");
            }
            catch (Exception e)
            {
                Succeeded = false;
                Log.Error($"Profile backup failed; the mod stays disabled this session. {e}");
            }
        }

        /// <summary>
        /// Phase 2, called after the game has loaded its profiles: any loaded profile that phase 1 missed
        /// (for example because it lives somewhere we did not search) is copied through the game's own file
        /// system. If that is impossible the mod is disabled.
        /// </summary>
        internal static void VerifyLoadedProfiles(SaveSystem saveSystem)
        {
            if (!Succeeded || saveSystem == null) return;
            try
            {
                foreach (var profile in saveSystem.loadedUserProfiles.Values)
                {
                    if (profile == null || BackedUpProfileFiles.Contains(profile.fileName)) continue;

                    var destinationDir = Path.Combine(CurrentBackupDir, "via_game_filesystem");
                    Directory.CreateDirectory(destinationDir);
                    var destination = Path.Combine(destinationDir, profile.fileName + ".xml");
                    using (var input = profile.fileSystem.OpenFile(profile.filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var output = File.Create(destination))
                    {
                        input.CopyTo(output);
                    }
                    BackedUpProfileFiles.Add(profile.fileName);
                    Manifest.AppendLine($"via_game_filesystem/{profile.fileName}.xml  <=  {profile.filePath}");
                    Log.Warning($"Profile file {profile.fileName} was not found on disk at startup; backed it up through the game's file system.");
                }
                WriteManifest();
                Log.Info($"Verified backups for all {saveSystem.loadedUserProfiles.Count} loaded profile(s).");
            }
            catch (Exception e)
            {
                Succeeded = false;
                Log.Error($"Could not back up every loaded profile; the mod is now disabled this session. {e}");
            }
        }

        private static string CreateUniqueBackupDir()
        {
            var stamp = DateTime.Now.ToString(TimestampFormat);
            var dir = Path.Combine(BackupRoot, stamp);
            for (var i = 2; Directory.Exists(dir); i++)
                dir = Path.Combine(BackupRoot, $"{stamp}_{i}");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void WriteManifest() =>
            File.WriteAllText(Path.Combine(CurrentBackupDir, "manifest.txt"), Manifest.ToString());

        /// <summary>Deletes the oldest of our own timestamped backup folders beyond <see cref="KeepCount"/>.</summary>
        private static void Prune()
        {
            var ours = Directory.GetDirectories(BackupRoot)
                .Where(d => IsOurBackupFolderName(Path.GetFileName(d)))
                .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal)
                .Skip(KeepCount)
                .ToList();
            foreach (var dir in ours)
            {
                try
                {
                    Directory.Delete(dir, recursive: true);
                }
                catch (Exception e)
                {
                    Log.Warning($"Could not delete old backup {dir}: {e.Message}");
                }
            }
        }

        private static bool IsOurBackupFolderName(string name)
        {
            var stamp = name.Length > TimestampFormat.Length ? name.Substring(0, TimestampFormat.Length) : name;
            return DateTime.TryParseExact(stamp, TimestampFormat, null, System.Globalization.DateTimeStyles.None, out _)
                   && File.Exists(Path.Combine(BackupRoot, name, "manifest.txt"));
        }

        /// <summary>Every folder that may hold RoR2 profiles, labelled for the backup layout.</summary>
        private static IEnumerable<(string label, string dir)> FindProfileDirectories()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var root in CandidateSteamRoots())
            {
                var userdata = Path.Combine(root, "userdata");
                if (!Directory.Exists(userdata)) continue;
                foreach (var userDir in Directory.GetDirectories(userdata))
                {
                    var profiles = Path.Combine(userDir, RoR2SteamAppId, "remote", "UserProfiles");
                    if (Directory.Exists(profiles) && seen.Add(Path.GetFullPath(profiles)))
                        yield return ($"steam_{Path.GetFileName(userDir)}", profiles);
                }
            }

            // Non-cloud fallback location the game uses before Steam storage is available.
            var local = Path.Combine(Application.dataPath, "UserProfiles");
            if (Directory.Exists(local) && seen.Add(Path.GetFullPath(local)))
                yield return ("game_data_folder", local);
        }

        /// <summary>The game's settings file next to the game data (it also keeps a copy beside the profiles).</summary>
        private static void BackupGameSettings()
        {
            var settings = Path.Combine(Application.dataPath, "Config", "config.cfg");
            if (!File.Exists(settings)) return;
            var destination = Path.Combine(CurrentBackupDir, "game_settings");
            Directory.CreateDirectory(destination);
            File.Copy(settings, Path.Combine(destination, "config.cfg"));
            Manifest.AppendLine($"game_settings/config.cfg  <=  {settings}");
        }

        private static IEnumerable<string> CandidateSteamRoots()
        {
            var roots = new List<string>();
            var fromRegistry = ReadSteamPathFromRegistry();
            if (!string.IsNullOrEmpty(fromRegistry)) roots.Add(fromRegistry);
            roots.Add(@"C:\Program Files (x86)\Steam");
            roots.Add(@"C:\Program Files\Steam");
            return roots.Select(r => r.Replace('/', Path.DirectorySeparatorChar)).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>HKCU\Software\Valve\Steam\SteamPath, read by reflection so we need no extra reference.</summary>
        private static string ReadSteamPathFromRegistry()
        {
            try
            {
                var registry = Type.GetType("Microsoft.Win32.Registry, mscorlib");
                var getValue = registry?.GetMethod("GetValue", new[] { typeof(string), typeof(string), typeof(object) });
                return getValue?.Invoke(null, new object[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null }) as string;
            }
            catch (Exception e)
            {
                Log.Debug($"Could not read Steam path from registry: {e.Message}");
                return null;
            }
        }
    }
}
