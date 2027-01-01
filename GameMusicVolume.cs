using System;
using System.Reflection;
using HarmonyLib;
using RoR2;
using RoR2.ConVar;
using UnityEngine;

namespace MoreOSTsMusicSlider
{
    internal static class GameMusicVolume
    {
        private static bool focused;
        private static bool warned;

        public static void Install(Harmony harmony)
        {
            var volume = typeof(AudioManager).GetNestedType("VolumeConVar", BindingFlags.NonPublic);
            var setter = volume?.GetMethod("SetString", new[] { typeof(string) });
            if (setter == null || setter.DeclaringType != volume)
                throw new NotSupportedException("couldn't find the game's volume controls");

            harmony.Patch(setter, postfix: new HarmonyMethod(typeof(GameMusicVolume), nameof(VolumeChanged)));
        }

        private static void VolumeChanged(BaseConVar __instance)
        {
            switch (__instance.name)
            {
                case "volume_master":
                case "parent_volume_music":
                case "volume_music":
                    PlayerVolume.Refresh(0f, true);
                    break;
            }
        }

        public static void SetFocus(bool hasFocus)
        {
            focused = hasFocus;
            PlayerVolume.Refresh(0f, true);
        }

        public static float ReadGain()
        {
            if (!RoR2.Console.loadingIsComplete || !MPEventSystemManager.availability.available)
                return 0f;

            if (!focused && RoR2.Console.instance?.FindConVar("audio_focused_only")?.GetString() == "1")
                return 0f;

            if (!AkSoundEngine.IsInitialized())
                return 0f;

            int scope = 1;
            if (AkSoundEngine.GetRTPCValue("Volume_MSX", ulong.MaxValue, 0, out float value, ref scope)
                != AKRESULT.AK_Success)
            {
                if (!warned)
                    Plugin.Warn("muting the soundtrack until the game reports its music volume");
                warned = true;
                return 0f;
            }

            warned = false;
            return Mathf.Clamp01(value / 100f);
        }
    }
}
