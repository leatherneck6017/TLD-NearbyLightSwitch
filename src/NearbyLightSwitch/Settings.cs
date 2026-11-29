using ModSettings;
using UnityEngine;

namespace NearbyLightSwitch
{
    internal class NearbyLightSwitchSettings : JsonModSettings
    {
        [Name("Enabled")]
        [Description("When on, the keybind toggles the nearest House Lights switch within reach. Per-scene save and paddle sync still run when this is off, so lights stay as you left them.")]
        public bool enabled = true;

        [Name("Toggle key")]
        [Description("Press this key to toggle the nearest House Lights switch within reach. Default is L.")]
        public KeyCode toggleKey = KeyCode.L;

        [Name("Reach (meters)")]
        [Description("How far from the camera a switch can be and still toggle. Default is 1 meter (a little over 3 feet).")]
        [Slider(0.5f, 3.0f, 26)]
        public float reach = 1.0f;

        [Name("Show on-screen message")]
        [Description("When on, a short HUD message is shown when the lights turn on or off, and when no switch is within reach.")]
        public bool showMessage = true;

        [Name("Debug logging")]
        [Description("When on, writes restore, toggle, save, and load lines to the MelonLoader log. Turn this on if you are tracking down a problem.")]
        public bool debugLogging = false;
    }

    internal static class Settings
    {
        internal static NearbyLightSwitchSettings settings;

        public static void OnLoad()
        {
            settings = new NearbyLightSwitchSettings();
            settings.AddToModSettings("Nearby Light Switch");
        }
    }
}
