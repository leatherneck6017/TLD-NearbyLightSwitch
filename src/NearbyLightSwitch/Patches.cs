using HarmonyLib;
using Il2Cpp;

namespace NearbyLightSwitch
{
    internal static class Patches
    {
        /// <summary>
        /// Applied at runtime to HouseLights.Init (internal). Init clears the
        /// switch list and forces lightsOn = false. Restore waits for GetSwitches.
        /// </summary>
        internal static void InitPostfix()
        {
            SwitchPaddles.Clear();
            NearbyLightSwitchMod.DebugLog("HouseLights.Init() ran (lightsOn forced false, switch list cleared). scene='" + GameManager.m_ActiveScene + "'.");
        }

        /// <summary>
        /// Applied at runtime to HouseLights.GetSwitches (internal). This runs
        /// in the same InstantiatePlayerObject prefix, immediately after Init()
        /// and after the replacement switches have been created. That is the
        /// right moment to restore the saved state and set the paddles.
        /// </summary>
        internal static void GetSwitchesPostfix()
        {
            StateRestore.RestoreForCurrentScene("GetSwitches");
        }

        /// <summary>
        /// Applied at runtime to HouseLights.ToggleLightsState (internal).
        /// Records the per-scene state whether the toggle came from a click,
        /// the thl command, or our keybind, and asks for a paddle sync on the
        /// next update (after House Lights has flipped the clicked paddle).
        /// </summary>
        internal static void ToggleLightsStatePostfix()
        {
            SwitchSaveData.RecordCurrentScene();
            NearbyLightSwitchMod.RequestPaddleSync();
        }

        [HarmonyPatch(typeof(SaveGameSystem), "SaveGlobalData")]
        internal static class SaveGameSystem_SaveGlobalData
        {
            private static void Postfix(SlotData slot)
            {
                SwitchSaveData.OnGameSaved(slot);
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), "RestoreGlobalData")]
        internal static class SaveGameSystem_RestoreGlobalData
        {
            private static void Postfix(string name)
            {
                SwitchSaveData.OnGameRestored(name);
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), "SetCurrentSaveInfo")]
        internal static class SaveGameSystem_SetCurrentSaveInfo
        {
            private static void Postfix(Episode episode, SaveSlotType gameMode, uint saveId, string savename)
            {
                SwitchSaveData.OnSaveInfoChanged(saveId, savename);
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), "GenerateNewSaveName")]
        internal static class SaveGameSystem_GenerateNewSaveName
        {
            private static void Postfix()
            {
                if (GameManager.IsMainMenuActive() || !GameManager.HasPlayerObject())
                    SwitchSaveData.OnNewGameStarted();
                else
                    NearbyLightSwitchMod.DebugLog("GenerateNewSaveName while a game is running; keeping in-memory switch state (" + SwitchSaveData.SceneCount + " scenes).");
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), "DeleteSaveFilesForGameId")]
        internal static class SaveGameSystem_DeleteSaveFilesForGameId
        {
            private static void Prefix(uint gameId)
            {
                SwitchSaveData.OnGameDeleted(gameId);
            }
        }

        [HarmonyPatch(typeof(SaveGameSlots), "DeleteAllSlotsForGameId")]
        internal static class SaveGameSlots_DeleteAllSlotsForGameId
        {
            private static void Prefix(uint gameId)
            {
                SwitchSaveData.OnGameDeleted(gameId);
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), "DeleteSaveFiles")]
        internal static class SaveGameSystem_DeleteSaveFiles
        {
            private static void Prefix(string name)
            {
                SwitchSaveData.OnSaveDeleted(name);
            }
        }
    }

    internal static class StateRestore
    {
        internal static void RestoreForCurrentScene(string reason)
        {
            if (!HouseLightsBridge.Available)
                return;

            string raw = GameManager.m_ActiveScene;
            if (IsIgnoredScene(raw))
            {
                NearbyLightSwitchMod.DebugLog("Restore (" + reason + "): skipped ignored scene '" + raw + "'.");
                return;
            }

            string key = SwitchSaveData.NormalizeScene(raw);
            bool lightsOn = false;
            bool found = SwitchSaveData.TryGetState(raw, out lightsOn);
            int switches = HouseLightsBridge.GetSwitches().Count;

            // GetSwitches just rebuilt the prefabs; this is the only safe moment
            // to capture the off pose. Recaching later would treat an already
            // flipped "on" paddle as off and flip it back.
            SwitchPaddles.CaptureOffPoses();
            HouseLightsBridge.SetLightsOn(lightsOn);
            SwitchPaddles.SyncAll(lightsOn);
            SwitchPaddles.BeginSettle();

            NearbyLightSwitchMod.DebugLog("Restore (" + reason + "): scene='" + raw + "' key='" + key + "' saved=" +
                (found ? (lightsOn ? "on" : "off") : "none (defaults to off)") +
                ", switches=" + switches + ".");
        }

        /// <summary>
        /// Safety net after a scene finishes initializing. Ignored scenes
        /// (Empty, main menu, loading) are skipped entirely and must not fall
        /// back to m_ActiveScene, which can still be the previous interior.
        /// Only applies a saved value; does not force lights off when there is
        /// no record for this scene.
        /// </summary>
        internal static void RestoreIfKnown(string sceneName, string reason)
        {
            if (!HouseLightsBridge.Available)
                return;

            if (IsIgnoredScene(sceneName))
            {
                if (IsMainMenuScene(sceneName))
                    SwitchSaveData.OnReturnedToMenu();
                else
                    NearbyLightSwitchMod.DebugLog("Restore (" + reason + "): skipped ignored scene '" + sceneName + "' (active='" + GameManager.m_ActiveScene + "').");
                return;
            }

            bool lightsOn;
            bool found = SwitchSaveData.TryGetState(sceneName, out lightsOn);
            if (!found)
                found = SwitchSaveData.TryGetState(GameManager.m_ActiveScene, out lightsOn);
            if (!found)
            {
                NearbyLightSwitchMod.DebugLog("Restore (" + reason + "): scene='" + sceneName +
                    "' active='" + GameManager.m_ActiveScene + "' has no saved state; leaving lightsOn=" +
                    (HouseLightsBridge.GetLightsOn() ? "on" : "off") + ".");
                return;
            }

            HouseLightsBridge.SetLightsOn(lightsOn);
            SwitchPaddles.SyncAll(lightsOn);
            SwitchPaddles.BeginSettle();
            NearbyLightSwitchMod.DebugLog("Restore (" + reason + "): scene='" + sceneName +
                "' active='" + GameManager.m_ActiveScene + "' key='" + SwitchSaveData.NormalizeScene(sceneName) +
                "' saved=" + (lightsOn ? "on" : "off") +
                ", switches=" + HouseLightsBridge.GetSwitches().Count + ".");
        }

        internal static bool IsIgnoredScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return true;
            string lower = sceneName.ToLowerInvariant();
            return lower.Contains("mainmenu") || lower == "empty" || lower == "boot" || lower.Contains("loading");
        }

        internal static bool IsMainMenuScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return false;
            return sceneName.ToLowerInvariant().Contains("mainmenu");
        }
    }
}
