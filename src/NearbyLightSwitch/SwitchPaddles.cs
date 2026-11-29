using System.Collections.Generic;
using UnityEngine;

namespace NearbyLightSwitch
{
    /// <summary>
    /// Remembers each switch's "off" local scale and applies the shared on/off
    /// state to every paddle. House Lights flips a paddle by negating localScale.y
    /// (see its InteractiveObjectsProcessInteraction postfix). The prefab pose
    /// right after GetSwitches, while lightsOn is still false, is the off pose.
    /// </summary>
    internal static class SwitchPaddles
    {
        private const float SettleSeconds = 3f;
        private const float ScaleEpsilonSqr = 0.0001f;

        private static readonly Dictionary<int, Vector3> s_offScale = new Dictionary<int, Vector3>();
        private static float s_settleUntil;
        private static bool s_loggedSettleFix;

        internal static void Clear()
        {
            s_offScale.Clear();
            s_settleUntil = 0f;
            s_loggedSettleFix = false;
        }

        /// <summary>
        /// Capture the current pose as off. Call only when House Lights has just
        /// instantiated the switches and has not flipped any paddles yet.
        /// </summary>
        internal static void CaptureOffPoses()
        {
            s_offScale.Clear();
            List<GameObject> switches = HouseLightsBridge.GetSwitches();
            for (int i = 0; i < switches.Count; i++)
            {
                GameObject sw = switches[i];
                if (sw == null)
                    continue;
                s_offScale[sw.GetInstanceID()] = sw.transform.localScale;
            }
        }

        internal static void BeginSettle()
        {
            s_settleUntil = Time.realtimeSinceStartup + SettleSeconds;
            s_loggedSettleFix = false;
        }

        internal static void TickSettle(bool lightsOn)
        {
            if (Time.realtimeSinceStartup > s_settleUntil)
                return;
            if (SyncAll(lightsOn) && !s_loggedSettleFix)
            {
                s_loggedSettleFix = true;
                NearbyLightSwitchMod.DebugLog("Paddle settle: corrected switch pose(s) to match lights " + (lightsOn ? "on" : "off") + ".");
            }
        }

        /// <summary>
        /// Set every paddle to the House Lights on or off pose. Returns true if
        /// any transform was changed.
        /// </summary>
        internal static bool SyncAll(bool lightsOn)
        {
            bool changed = false;
            List<GameObject> switches = HouseLightsBridge.GetSwitches();
            for (int i = 0; i < switches.Count; i++)
            {
                GameObject sw = switches[i];
                if (sw == null)
                    continue;

                int id = sw.GetInstanceID();
                Vector3 off;
                if (!s_offScale.TryGetValue(id, out off))
                {
                    // A newly seen switch is still at the prefab pose (off),
                    // which is how House Lights leaves it until a click.
                    off = sw.transform.localScale;
                    s_offScale[id] = off;
                }

                Vector3 target = lightsOn ? FlipY(off) : off;
                if (!ApproximatelyEqual(sw.transform.localScale, target))
                {
                    sw.transform.localScale = target;
                    changed = true;
                }
            }

            return changed;
        }

        // Same formula House Lights uses: new Vector3(x, y * -1, z).
        private static Vector3 FlipY(Vector3 scale)
        {
            return new Vector3(scale.x, scale.y * -1f, scale.z);
        }

        private static bool ApproximatelyEqual(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude < ScaleEpsilonSqr;
        }
    }
}
