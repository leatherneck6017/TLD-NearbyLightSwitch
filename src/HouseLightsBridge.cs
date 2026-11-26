using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace NearbyLightSwitch
{
    /// <summary>
    /// Talks to House Lights through reflection. The HouseLights type and
    /// ToggleLightsState() / Init() / GetSwitches() are internal, so a project
    /// reference would not help.
    /// </summary>
    internal static class HouseLightsBridge
    {
        private const string MelonName = "HouseLights";
        private const string ToggleMethodName = "ToggleLightsState";
        private const string InitMethodName = "Init";
        private const string GetSwitchesMethodName = "GetSwitches";
        private const string LightsOnFieldName = "lightsOn";
        private const string SwitchesFieldName = "lightSwitches";

        private static bool s_attempted;
        private static bool s_available;
        private static bool s_patched;
        private static Type s_type;
        private static FieldInfo s_lightsOn;
        private static FieldInfo s_lightSwitches;
        private static MethodInfo s_toggle;
        private static MethodInfo s_init;
        private static MethodInfo s_getSwitches;

        internal static bool Available
        {
            get
            {
                EnsureInit();
                return s_available;
            }
        }

        internal static void EnsureInit()
        {
            if (s_attempted)
                return;

            s_attempted = true;

            MelonBase melon = FindHouseLightsMelon();
            if (melon != null)
                s_type = melon.GetType();

            if (s_type == null)
                s_type = Type.GetType("HouseLights.HouseLights, HouseLights");

            if (s_type == null)
                s_type = FindTypeByName("HouseLights.HouseLights");

            if (s_type == null)
            {
                WarnOnce("HouseLights is not installed. NearbyLightSwitch needs House Lights to work, and will stay idle until it is.");
                return;
            }

            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            s_lightsOn = s_type.GetField(LightsOnFieldName, flags);
            s_lightSwitches = s_type.GetField(SwitchesFieldName, flags);
            s_toggle = s_type.GetMethod(ToggleMethodName, flags, null, Type.EmptyTypes, null);
            s_init = s_type.GetMethod(InitMethodName, flags, null, Type.EmptyTypes, null);
            s_getSwitches = s_type.GetMethod(GetSwitchesMethodName, flags, null, Type.EmptyTypes, null);

            if (s_lightsOn == null || s_lightSwitches == null || s_toggle == null)
            {
                WarnOnce("HouseLights is installed, but its lightsOn / lightSwitches / ToggleLightsState members could not be found. NearbyLightSwitch will stay idle. This usually means a House Lights version this mod does not support.");
                NearbyLightSwitchMod.DebugLog("Lookup: type=" + s_type.FullName + " assembly=" + s_type.Assembly.GetName().Name +
                    " lightsOn=" + DescribeMember(s_lightsOn) + " lightSwitches=" + DescribeMember(s_lightSwitches) +
                    " ToggleLightsState=" + DescribeMember(s_toggle) + ".");
                return;
            }

            s_available = true;
        }

        internal static void PatchHouseLights(HarmonyLib.Harmony harmony)
        {
            if (!Available || harmony == null || s_patched)
                return;

            try
            {
                harmony.Patch(s_toggle, postfix: new HarmonyMethod(typeof(Patches), nameof(Patches.ToggleLightsStatePostfix)));
                if (s_init != null)
                    harmony.Patch(s_init, postfix: new HarmonyMethod(typeof(Patches), nameof(Patches.InitPostfix)));
                if (s_getSwitches != null)
                    harmony.Patch(s_getSwitches, postfix: new HarmonyMethod(typeof(Patches), nameof(Patches.GetSwitchesPostfix)));
                s_patched = true;
            }
            catch (Exception ex)
            {
                WarnOnce("Could not patch HouseLights methods: " + ex.Message);
                s_available = false;
                s_patched = false;
            }

            LogStartupSummary();
        }

        internal static void LogStartupSummary()
        {
            string summary = "Startup: HouseLights type=" + (s_type != null ? s_type.FullName : "null") +
                (s_type != null ? " in " + s_type.Assembly.GetName().Name : "") +
                "; lightsOn=" + DescribeMember(s_lightsOn) +
                "; lightSwitches=" + DescribeMember(s_lightSwitches) +
                "; ToggleLightsState=" + DescribeMember(s_toggle) +
                "; Init=" + DescribeMember(s_init) +
                "; GetSwitches=" + DescribeMember(s_getSwitches) +
                "; available=" + s_available +
                "; patched=" + s_patched + ".";
            NearbyLightSwitchMod.DebugLog(summary);
        }

        internal static bool GetLightsOn()
        {
            if (!Available)
                return false;
            try
            {
                return (bool)s_lightsOn.GetValue(null);
            }
            catch
            {
                return false;
            }
        }

        internal static void SetLightsOn(bool value)
        {
            if (!Available)
                return;
            try
            {
                s_lightsOn.SetValue(null, value);
            }
            catch (Exception ex)
            {
                if (NearbyLightSwitchMod.Log != null)
                    NearbyLightSwitchMod.Log.Warning("Could not set HouseLights.lightsOn: " + ex.Message);
            }
        }

        /// <summary>Same path a House Lights click uses: ToggleLightsState().</summary>
        internal static void ToggleLightsState()
        {
            if (!Available)
                return;
            s_toggle.Invoke(null, null);
        }

        internal static List<GameObject> GetSwitches()
        {
            List<GameObject> result = new List<GameObject>();
            if (!Available)
                return result;

            object raw;
            try
            {
                raw = s_lightSwitches.GetValue(null);
            }
            catch
            {
                return result;
            }

            if (raw == null)
                return result;

            IEnumerable enumerable = raw as IEnumerable;
            if (enumerable == null)
                return result;

            foreach (object item in enumerable)
            {
                GameObject go = item as GameObject;
                if (go != null)
                    result.Add(go);
            }

            return result;
        }

        private static MelonBase FindHouseLightsMelon()
        {
            try
            {
                foreach (MelonBase melon in MelonBase.RegisteredMelons)
                {
                    if (melon != null && melon.Info != null && melon.Info.Name == MelonName)
                        return melon;
                }
            }
            catch
            {
            }

            return null;
        }

        private static Type FindTypeByName(string fullName)
        {
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type type = assemblies[i].GetType(fullName, false, false);
                    if (type != null)
                        return type;
                }
            }
            catch
            {
            }

            return null;
        }

        private static string DescribeMember(MemberInfo member)
        {
            if (member == null)
                return "missing";
            FieldInfo field = member as FieldInfo;
            if (field != null)
                return field.Name + " (" + field.FieldType.Name + ", " + (field.IsPublic ? "public" : "non-public") + ")";
            MethodInfo method = member as MethodInfo;
            if (method != null)
                return method.Name + " (" + (method.IsPublic ? "public" : "non-public") + " static)";
            return member.Name;
        }

        private static bool s_warned;

        private static void WarnOnce(string message)
        {
            if (s_warned)
                return;
            s_warned = true;
            MelonLogger.Instance log = NearbyLightSwitchMod.Log;
            if (log != null)
                log.Warning(message);
            else
                MelonLogger.Warning(message);
        }
    }
}
