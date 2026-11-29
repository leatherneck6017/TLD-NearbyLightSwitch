using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace NearbyLightSwitch
{
    public class NearbyLightSwitchMod : MelonMod
    {
        private static NearbyLightSwitchMod s_instance;

        internal static MelonLogger.Instance Log => s_instance != null ? s_instance.LoggerInstance : null;

        private static bool s_paddleSyncNeeded;

        internal static void RequestPaddleSync()
        {
            s_paddleSyncNeeded = true;
        }

        internal static void DebugLog(string message)
        {
            if (Settings.settings != null && !Settings.settings.debugLogging)
                return;
            if (Log != null)
                Log.Msg(message);
            else
                MelonLogger.Msg("[NearbyLightSwitch] " + message);
        }

        public override void OnInitializeMelon()
        {
            s_instance = this;
            Settings.OnLoad();
            HouseLightsBridge.EnsureInit();
            if (HouseLightsBridge.Available)
                HouseLightsBridge.PatchHouseLights(HarmonyInstance);
            else
                HouseLightsBridge.LogStartupSummary();
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            if (!HouseLightsBridge.Available)
                return;
            StateRestore.RestoreIfKnown(sceneName, "OnSceneWasInitialized");
        }

        public override void OnUpdate()
        {
            if (HouseLightsBridge.Available)
            {
                bool lightsOn = HouseLightsBridge.GetLightsOn();
                if (s_paddleSyncNeeded)
                {
                    s_paddleSyncNeeded = false;
                    SwitchPaddles.SyncAll(lightsOn);
                }
                SwitchPaddles.TickSettle(lightsOn);
            }

            if (Settings.settings == null || !Settings.settings.enabled)
                return;
            if (!HouseLightsBridge.Available)
                return;
            if (GameManager.IsMainMenuActive() || !GameManager.HasPlayerObject())
                return;
            if (InputManager.instance == null)
                return;

            // a focused text box (Crafting Search, Mod Settings fields and search) owns the keyboard
            if (UIInput.selection != null)
                return;

            KeyCode key = Settings.settings.toggleKey;
            if (key == KeyCode.None)
                return;
            if (!InputManager.GetKeyDown(InputManager.m_CurrentContext, key))
                return;

            // inventory, map, journal, crafting, pause, and other overlay panels
            if (InterfaceManager.IsOverlayActiveImmediate() || InterfaceManager.IsPanelLoadingEnabledOrLoading())
                return;
            if (CinematicManager.s_IsCutsceneActive)
                return;

            TryToggleNearest();
        }

        private static void TryToggleNearest()
        {
            Camera camera = GameManager.GetMainCamera();
            if (camera == null)
                return;

            float reach = Settings.settings.reach;
            if (reach < 0.5f)
                reach = 0.5f;

            GameObject nearest = FindNearestSwitch(camera.transform.position, reach);
            if (nearest == null)
            {
                if (Settings.settings.showMessage)
                    HUDMessage.AddMessage("No light switch nearby");
                DebugLog("Keybind: no switch within " + reach.ToString("0.0") + " m of the camera in '" + GameManager.m_ActiveScene + "'.");
                return;
            }

            HouseLightsBridge.ToggleLightsState();
            bool lightsOn = HouseLightsBridge.GetLightsOn();
            SwitchPaddles.SyncAll(lightsOn);

            GameObject player = GameManager.GetPlayerObject();
            if (player != null)
                GameAudioManager.PlaySound("Stop_RadioAurora", player);

            if (Settings.settings.showMessage)
                HUDMessage.AddMessage(lightsOn ? "Lights on" : "Lights off");
        }

        private static GameObject FindNearestSwitch(Vector3 origin, float reach)
        {
            GameObject best = null;
            float bestSq = reach * reach;
            System.Collections.Generic.List<GameObject> switches = HouseLightsBridge.GetSwitches();
            for (int i = 0; i < switches.Count; i++)
            {
                GameObject sw = switches[i];
                if (sw == null)
                    continue;

                float sq = (sw.transform.position - origin).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = sw;
                }
            }

            return best;
        }
    }
}
