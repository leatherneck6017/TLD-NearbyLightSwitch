using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Il2Cpp;
using MelonLoader.Utils;

namespace NearbyLightSwitch
{
    /// <summary>
    /// Per-scene lights-on state for the current game.
    ///
    /// SaveGameSlots.SaveDataToSlot / TryLoadDataFromSlot is not used. In the
    /// 1.0.1 log, SaveDataToSlot reported a successful 13-character write to
    /// the 'autosave' SlotData, then TryLoadDataFromSlot('autosave') returned
    /// nothing a few seconds later. That API writes into the in-memory slot
    /// buffer passed to SaveGlobalData, while the load looks up a named slot
    /// dictionary and/or uses an unreliable Il2Cpp generic instantiation for
    /// string, so it is not a dependable store.
    ///
    /// State is kept in memory for the current game and written to a small JSON
    /// file under Mods/NearbyLightSwitch/ named <baseSaveName>-<id>.json
    /// (for example sandbox5-12345.json), using GetBaseNameForSave and
    /// SaveGameSystem.m_CurrentGameId. If the base name is missing, the file is
    /// game-<id>.json. The same id is shared by a sandbox slot and its autosave.
    /// Files are removed when that game is deleted.
    /// </summary>
    internal static class SwitchSaveData
    {
        private const string FolderName = "NearbyLightSwitch";

        private static readonly Regex s_additiveSuffix = new Regex(@"_(sandbox|dlc\d+|wildlife|vfx)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, bool> s_lightsByScene = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static uint s_boundGameId;

        internal static int SceneCount
        {
            get { return s_lightsByScene.Count; }
        }

        internal static void ClearMemory()
        {
            s_lightsByScene.Clear();
            s_boundGameId = 0;
        }

        internal static void RecordCurrentScene()
        {
            if (!HouseLightsBridge.Available)
                return;

            string raw = GameManager.m_ActiveScene;
            if (StateRestore.IsIgnoredScene(raw))
            {
                NearbyLightSwitchMod.DebugLog("Record skipped: ignored scene '" + raw + "'.");
                return;
            }

            string key = NormalizeScene(raw);
            if (string.IsNullOrEmpty(key))
            {
                NearbyLightSwitchMod.DebugLog("Record skipped: m_ActiveScene is empty.");
                return;
            }

            bool lightsOn = HouseLightsBridge.GetLightsOn();
            s_lightsByScene[key] = lightsOn;
            BindToCurrentGame();
            NearbyLightSwitchMod.DebugLog("Recorded '" + key + "' (raw='" + raw + "') = " + (lightsOn ? "on" : "off") + ".");
            WriteCurrentGameFile("record");
        }

        internal static bool TryGetState(string scene, out bool lightsOn)
        {
            string key = NormalizeScene(scene);
            if (string.IsNullOrEmpty(key))
            {
                lightsOn = false;
                return false;
            }

            return s_lightsByScene.TryGetValue(key, out lightsOn);
        }

        /// <summary>
        /// Strips additive suffixes such as _SANDBOX, _DLC01, _WILDLIFE, or _VFX
        /// so those scenes share one saved state with the main scene.
        /// </summary>
        internal static string NormalizeScene(string scene)
        {
            if (string.IsNullOrEmpty(scene))
                return null;
            string key = scene.Trim();
            key = s_additiveSuffix.Replace(key, "");
            if (key.Length == 0)
                return null;
            return key.ToLowerInvariant();
        }

        internal static void OnGameSaved(SlotData slot)
        {
            BindToCurrentGame(slot);
            WriteCurrentGameFile("save");
        }

        /// <summary>
        /// Called from RestoreGlobalData. Never clears in-memory state. Autosave
        /// and sandboxN are the same game; if memory is empty, try the file for
        /// the current game id.
        /// </summary>
        internal static void OnGameRestored(string slotName)
        {
            SaveIdentity identity = GetIdentity(slotName, null);
            NearbyLightSwitchMod.DebugLog("RestoreGlobalData('" + slotName + "'): " + identity.Describe() +
                ", in-memory=" + s_lightsByScene.Count + " scene(s), boundId=" + s_boundGameId + ".");

            if (identity.GameId != 0 && s_boundGameId != 0 && identity.GameId != s_boundGameId)
            {
                NearbyLightSwitchMod.DebugLog("Game id changed " + s_boundGameId + " -> " + identity.GameId + "; loading that game's file.");
                s_lightsByScene.Clear();
                s_boundGameId = identity.GameId;
                ReadGameFile(identity, "restore-new-game");
                return;
            }

            if (s_boundGameId == 0 && identity.GameId != 0)
                s_boundGameId = identity.GameId;

            if (s_lightsByScene.Count == 0)
                ReadGameFile(identity, "restore");
            else
                NearbyLightSwitchMod.DebugLog("Keeping in-memory switch state (" + s_lightsByScene.Count + " scenes) for " + identity.Describe() + ".");
        }

        internal static void OnSaveInfoChanged(uint saveId, string savename)
        {
            SaveIdentity identity = GetIdentity(savename, null);
            if (saveId != 0)
                identity.GameId = saveId;

            NearbyLightSwitchMod.DebugLog("SetCurrentSaveInfo: " + identity.Describe() + ".");

            if (identity.GameId == 0)
                return;

            if (s_boundGameId != 0 && identity.GameId != s_boundGameId)
            {
                NearbyLightSwitchMod.DebugLog("Game id changed " + s_boundGameId + " -> " + identity.GameId + "; loading that game's file.");
                s_lightsByScene.Clear();
                s_boundGameId = identity.GameId;
                ReadGameFile(identity, "save-info");
                return;
            }

            if (s_boundGameId == 0)
            {
                s_boundGameId = identity.GameId;
                if (s_lightsByScene.Count == 0)
                    ReadGameFile(identity, "save-info");
            }
        }

        internal static void OnReturnedToMenu()
        {
            if (s_lightsByScene.Count == 0 && s_boundGameId == 0)
                return;
            NearbyLightSwitchMod.DebugLog("Returned to the main menu; clearing in-memory switch state (saved files are kept).");
            ClearMemory();
        }

        internal static void OnNewGameStarted()
        {
            NearbyLightSwitchMod.DebugLog("New game started; clearing in-memory switch state.");
            ClearMemory();
        }

        internal static void OnGameDeleted(uint gameId)
        {
            if (gameId == 0)
                return;
            DeleteFilesForGameId(gameId);
            if (s_boundGameId == gameId)
                ClearMemory();
        }

        internal static void OnSaveDeleted(string slotName)
        {
            if (string.IsNullOrEmpty(slotName) || IsTransientSlotName(slotName))
            {
                NearbyLightSwitchMod.DebugLog("DeleteSaveFiles('" + slotName + "') ignored (transient or empty slot).");
                return;
            }

            SaveIdentity identity = GetIdentity(slotName, null);
            if (identity.GameId != 0)
                OnGameDeleted(identity.GameId);
        }

        private static void BindToCurrentGame(SlotData slot = null)
        {
            SaveIdentity identity = GetIdentity(null, slot);
            if (identity.GameId != 0)
                s_boundGameId = identity.GameId;
        }

        private static void WriteCurrentGameFile(string reason)
        {
            SaveIdentity identity = GetIdentity(null, null);
            if (s_boundGameId != 0)
                identity.GameId = s_boundGameId;
            if (identity.GameId == 0)
            {
                NearbyLightSwitchMod.DebugLog("Skip file write (" + reason + "): no game id yet. " + identity.Describe() + ".");
                return;
            }

            string path = FilePathForIdentity(identity);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string json = ToJson();
                File.WriteAllText(path, json, Encoding.UTF8);
                TryDeleteIfDifferent(LegacyFilePath(identity.GameId), path);
                NearbyLightSwitchMod.DebugLog("Saved " + s_lightsByScene.Count + " scene state(s) for " + identity.Describe() +
                    " (" + reason + ", " + json.Length + " chars, " + path + ").");
            }
            catch (Exception ex)
            {
                if (NearbyLightSwitchMod.Log != null)
                    NearbyLightSwitchMod.Log.Warning("Could not write switch-state file: " + ex.Message);
            }
        }

        private static void ReadGameFile(SaveIdentity identity, string reason)
        {
            if (identity.GameId == 0)
            {
                NearbyLightSwitchMod.DebugLog("Skip file read (" + reason + "): no game id. " + identity.Describe() + ".");
                return;
            }

            string path = ResolveExistingFile(identity);
            if (path == null)
            {
                NearbyLightSwitchMod.DebugLog("No switch-state file for " + identity.Describe() + " (" + reason + ").");
                return;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                s_lightsByScene.Clear();
                FromJson(json);
                s_boundGameId = identity.GameId;
                NearbyLightSwitchMod.DebugLog("Loaded " + s_lightsByScene.Count + " scene state(s) for " + identity.Describe() +
                    " (" + reason + ", " + path + ").");
            }
            catch (Exception ex)
            {
                if (NearbyLightSwitchMod.Log != null)
                    NearbyLightSwitchMod.Log.Warning("Could not read switch-state file: " + ex.Message);
            }
        }

        private static SaveIdentity GetIdentity(string slotName, SlotData slot)
        {
            SaveIdentity identity = new SaveIdentity();
            try
            {
                identity.GameId = SaveGameSystem.m_CurrentGameId;
                identity.CurrentName = SaveGameSystem.GetCurrentSaveName();
                if (string.IsNullOrEmpty(identity.CurrentName))
                    identity.CurrentName = SaveGameSystem.m_CurrentSaveName;
            }
            catch
            {
            }

            if (slot != null)
            {
                try
                {
                    if (slot.m_GameId != 0)
                        identity.GameId = slot.m_GameId;
                    if (!string.IsNullOrEmpty(slot.m_BaseName))
                        identity.BaseName = slot.m_BaseName;
                    if (!string.IsNullOrEmpty(slot.m_Filename))
                        identity.SlotName = slot.m_Filename;
                    else if (!string.IsNullOrEmpty(slot.m_InternalName))
                        identity.SlotName = slot.m_InternalName;
                }
                catch
                {
                }
            }

            if (string.IsNullOrEmpty(identity.SlotName))
                identity.SlotName = slotName;

            string nameForLookup = identity.SlotName;
            if (string.IsNullOrEmpty(nameForLookup))
                nameForLookup = identity.CurrentName;

            if (!string.IsNullOrEmpty(nameForLookup))
            {
                try
                {
                    if (identity.GameId == 0)
                        identity.GameId = SaveGameSlots.GetSaveSlotId(nameForLookup);
                    if (string.IsNullOrEmpty(identity.BaseName))
                        identity.BaseName = SaveGameSlots.GetBaseNameForSave(nameForLookup);
                }
                catch
                {
                }
            }

            return identity;
        }

        private static bool IsTransientSlotName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return true;
            string lower = name.ToLowerInvariant();
            if (lower == "autosave")
                return true;
            try
            {
                if (!string.IsNullOrEmpty(SaveGameSlots.AUTOSAVE_SLOT_NAME) &&
                    string.Equals(name, SaveGameSlots.AUTOSAVE_SLOT_NAME, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.IsNullOrEmpty(SaveGameSlots.AUTOSAVE_SLOT_PREFIX) &&
                    lower.StartsWith(SaveGameSlots.AUTOSAVE_SLOT_PREFIX.ToLowerInvariant()))
                    return true;
                if (!string.IsNullOrEmpty(SaveGameSlots.CHECKPOINT_SLOT_PREFIX) &&
                    lower.StartsWith(SaveGameSlots.CHECKPOINT_SLOT_PREFIX.ToLowerInvariant()))
                    return true;
            }
            catch
            {
            }

            return false;
        }

        private static string SavesDirectory()
        {
            string mods = null;
            try
            {
                mods = MelonEnvironment.ModsDirectory;
            }
            catch
            {
            }

            if (string.IsNullOrEmpty(mods))
            {
                try
                {
                    mods = Path.Combine(MelonEnvironment.GameRootDirectory, "Mods");
                }
                catch
                {
                    mods = "Mods";
                }
            }

            return Path.Combine(mods, FolderName);
        }

        private static string LegacyFilePath(uint gameId)
        {
            return Path.Combine(SavesDirectory(), "game-" + gameId + ".json");
        }

        private static string FilePathForIdentity(SaveIdentity identity)
        {
            return Path.Combine(SavesDirectory(), FileNameForIdentity(identity));
        }

        private static string FileNameForIdentity(SaveIdentity identity)
        {
            string baseName = SanitizeFileName(identity.BaseName);
            if (string.IsNullOrEmpty(baseName))
                return "game-" + identity.GameId + ".json";
            return baseName + "-" + identity.GameId + ".json";
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool bad = c == '/' || c == '\\' || c == ':';
                if (!bad)
                {
                    for (int j = 0; j < invalid.Length; j++)
                    {
                        if (c == invalid[j])
                        {
                            bad = true;
                            break;
                        }
                    }
                }
                sb.Append(bad ? '_' : c);
            }

            string result = sb.ToString().Trim().Trim('.');
            if (string.IsNullOrEmpty(result))
                return null;
            return result;
        }

        /// <summary>
        /// Prefer &lt;base&gt;-&lt;id&gt;.json. If only the older game-&lt;id&gt;.json
        /// exists, move it to the new name and return that path.
        /// </summary>
        private static string ResolveExistingFile(SaveIdentity identity)
        {
            string path = FilePathForIdentity(identity);
            if (File.Exists(path))
                return path;

            string legacy = LegacyFilePath(identity.GameId);
            if (!File.Exists(legacy))
                return null;

            if (string.Equals(path, legacy, StringComparison.OrdinalIgnoreCase))
                return legacy;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(legacy, path);
                NearbyLightSwitchMod.DebugLog("Migrated switch-state file from " + Path.GetFileName(legacy) + " to " + Path.GetFileName(path) + ".");
                return path;
            }
            catch (Exception ex)
            {
                NearbyLightSwitchMod.DebugLog("Could not migrate " + legacy + " to " + path + ": " + ex.Message + "; reading the old file.");
                return legacy;
            }
        }

        private static void DeleteFilesForGameId(uint gameId)
        {
            TryDeleteFile(LegacyFilePath(gameId));

            string dir = SavesDirectory();
            if (!Directory.Exists(dir))
                return;

            string suffix = "-" + gameId + ".json";
            string[] files;
            try
            {
                files = Directory.GetFiles(dir, "*" + suffix);
            }
            catch
            {
                return;
            }

            for (int i = 0; i < files.Length; i++)
                TryDeleteFile(files[i]);
        }

        private static void TryDeleteIfDifferent(string path, string keepPath)
        {
            if (string.IsNullOrEmpty(path) || string.Equals(path, keepPath, StringComparison.OrdinalIgnoreCase))
                return;
            TryDeleteFile(path);
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return;
            try
            {
                File.Delete(path);
                NearbyLightSwitchMod.DebugLog("Deleted switch-state file " + path + ".");
            }
            catch (Exception ex)
            {
                if (NearbyLightSwitchMod.Log != null)
                    NearbyLightSwitchMod.Log.Warning("Could not delete switch-state file " + path + ": " + ex.Message);
            }
        }

        private static string ToJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, bool> pair in s_lightsByScene)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Key.IndexOf('"') >= 0)
                    continue;
                if (!first)
                    sb.Append(',');
                first = false;
                sb.Append('"');
                sb.Append(pair.Key);
                sb.Append("\":");
                sb.Append(pair.Value ? "true" : "false");
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static void FromJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return;

            // Accept either {"campoffice":true} or the older campoffice=1 line format.
            if (json.IndexOf('{') >= 0)
            {
                int i = 0;
                while (i < json.Length)
                {
                    int keyStart = json.IndexOf('"', i);
                    if (keyStart < 0)
                        break;
                    int keyEnd = json.IndexOf('"', keyStart + 1);
                    if (keyEnd < 0)
                        break;
                    string key = NormalizeScene(json.Substring(keyStart + 1, keyEnd - keyStart - 1));
                    int colon = json.IndexOf(':', keyEnd + 1);
                    if (colon < 0)
                        break;
                    int next = colon + 1;
                    while (next < json.Length && char.IsWhiteSpace(json[next]))
                        next++;
                    bool value = next + 4 <= json.Length && string.Compare(json, next, "true", 0, 4, StringComparison.OrdinalIgnoreCase) == 0;
                    if (!string.IsNullOrEmpty(key))
                        s_lightsByScene[key] = value;
                    i = keyEnd + 1;
                }
                return;
            }

            string[] lines = json.Split(new char[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;
                string scene = NormalizeScene(line.Substring(0, eq));
                if (string.IsNullOrEmpty(scene))
                    continue;
                string value = line.Substring(eq + 1).Trim();
                s_lightsByScene[scene] = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
        }

        private struct SaveIdentity
        {
            public uint GameId;
            public string CurrentName;
            public string BaseName;
            public string SlotName;

            public string Describe()
            {
                return "id=" + GameId + " name='" + CurrentName + "' base='" + BaseName + "' slot='" + SlotName + "'";
            }
        }
    }
}
