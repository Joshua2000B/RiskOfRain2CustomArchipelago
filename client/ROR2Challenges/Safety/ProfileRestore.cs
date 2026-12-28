using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RoR2;
using UnityEngine;
using Zio;
using Path = System.IO.Path;

namespace ROR2Challenges.Safety
{
    /// <summary>
    /// Recovery for a deleted profile, from one of <see cref="ProfileBackup"/>'s copies (or any .xml).
    ///
    /// The game lists profiles through Steam's remote storage, which only knows files it wrote itself,
    /// so a profile copied into the UserProfiles folder by hand never shows up. This command writes it
    /// through the game's own cloud storage instead. It only ever adds a profile that doesn't exist;
    /// it never overwrites or changes one. The game must be restarted to list it.
    /// </summary>
    internal static class ProfileRestore
    {
        private static readonly Regex ProfileFileName = new Regex(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\.xml$", RegexOptions.IgnoreCase);

        [ConCommand(commandName = "ap_restore_profile", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges: restore a deleted profile from a backup (never overwrites). ap_restore_profile <profile file name, or quoted path to .xml> confirm")]
        private static void CCRestore(ConCommandArgs args)
        {
            if (args.Count != 2 || args.GetArgString(1) != "confirm")
            {
                Debug.Log("[AP] Usage: ap_restore_profile <profile file name> confirm   e.g. ap_restore_profile 01234567-89ab-cdef-0123-456789abcdef confirm\n" +
                          "      (takes the newest backup of that file; a full path also works, in double quotes)");
                return;
            }
            var source = FindSource(args.GetArgString(0));
            if (source == null) return;
            var name = Path.GetFileName(source);
            var text = File.ReadAllText(source);
            if (!text.Contains("<UserProfile"))
            {
                Debug.Log($"[AP] Restore: {name} doesn't look like a profile file.");
                return;
            }

            var storage = RoR2Application.cloudStorage;
            var target = new UPath("/UserProfiles/" + name);
            try
            {
                if (storage.FileExists(target))
                {
                    Debug.Log($"[AP] Restore: a profile {name} already exists; nothing was changed.");
                    return;
                }
                storage.WriteAllText(target, text);
            }
            catch (Exception e)
            {
                Debug.Log($"[AP] Restore failed: {e.Message}");
                Log.Error(e);
                return;
            }
            var profileName = Regex.Match(text, "<name>([^<]*)</name>").Groups[1].Value;
            Debug.Log($"[AP] Restored profile \"{profileName}\" ({name}). Restart the game to see it in the profile list.");
            Log.Info($"Restored profile {name} from {source}.");
        }

        /// <summary>A path to an existing .xml, or the newest backup of a profile file name ("&lt;guid&gt;" or "&lt;guid&gt;.xml").</summary>
        private static string FindSource(string arg)
        {
            var path = arg.Replace('/', Path.DirectorySeparatorChar);
            if (File.Exists(path))
            {
                if (ProfileFileName.IsMatch(Path.GetFileName(path))) return path;
                Debug.Log($"[AP] Restore: {path} is not a profile file (expected <guid>.xml).");
                return null;
            }
            var name = arg.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? arg : arg + ".xml";
            if (!ProfileFileName.IsMatch(name))
            {
                Debug.Log($"[AP] Restore: {arg} is neither an existing file nor a profile file name.");
                return null;
            }
            var newest = Directory.Exists(ProfileBackup.BackupRoot)
                ? Directory.GetDirectories(ProfileBackup.BackupRoot)
                    .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal)
                    .SelectMany(d => Directory.GetFiles(d, name, SearchOption.AllDirectories))
                    .FirstOrDefault()
                : null;
            if (newest == null) Debug.Log($"[AP] Restore: no backup of {name} in {ProfileBackup.BackupRoot}.");
            else Debug.Log($"[AP] Restore: using {newest}");
            return newest;
        }
    }
}
