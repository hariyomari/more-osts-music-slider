using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using RoR2.ConVar;

namespace MoreOSTsMusicSlider
{
    internal static class PlayerVolume
    {
        private static readonly GameMusicVolume GameVolume = new GameMusicVolume();
        private static FieldInfo provider;
        private static MethodInfo setVolume;
        private static Action<float> write;
        private static float trackVolume;
        private static float modPercent;

        public static void Install(Harmony harmony, Type player)
        {
            provider = player.GetField("volumeProvider", AccessTools.all)
                ?? player.GetField("currentSong", AccessTools.all);
            setVolume = provider?.FieldType.GetProperty("Volume")?.GetSetMethod();
            if (setVolume == null || player.GetField("currentMusicVolume", AccessTools.all)?.FieldType != typeof(float)
                || player.GetField("globalMusicVolume", AccessTools.all)?.FieldType != typeof(ConfigEntry<float>))
                throw new NotSupportedException("couldn't find the expected volume controls in this version of more osts");

            VanillaMusic.Install(harmony);
            var filter = new HarmonyMethod(typeof(PlayerVolume), nameof(KeepMusicSetting));
            harmony.Patch(AccessTools.DeclaredMethod(player, "Update"), transpiler: filter);
            harmony.Patch(AccessTools.DeclaredMethod(player, "OnDestroy"), transpiler: filter);
            harmony.Patch(AccessTools.DeclaredMethod(player, "UpdateVolume"),
                prefix: new HarmonyMethod(typeof(PlayerVolume), nameof(ApplyVolume)));
        }

        private static IEnumerable<CodeInstruction> KeepMusicSetting(IEnumerable<CodeInstruction> instructions)
        {
            return instructions.MethodReplacer(AccessTools.Method(typeof(BaseConVar), nameof(BaseConVar.SetString)),
                AccessTools.Method(typeof(PlayerVolume), nameof(SetNonMusicValue)));
        }

        private static void SetNonMusicValue(BaseConVar variable, string value)
        {
            if (variable.name != "volume_music")
                variable.SetString(value);
        }

        private static bool ApplyVolume(object __instance, float ___currentMusicVolume,
            ConfigEntry<float> ___globalMusicVolume)
        {
            var destination = provider.GetValue(__instance);
            if (destination == null || ___globalMusicVolume == null)
            {
                write = null;
                return false;
            }

            if (!ReferenceEquals(write?.Target, destination))
                write = (Action<float>)setVolume.CreateDelegate(typeof(Action<float>), destination);

            trackVolume = ___currentMusicVolume;
            modPercent = ___globalMusicVolume.Value;
            write(GameVolume.Scale(trackVolume, modPercent));
            VanillaMusic.Suppress();
            return false;
        }

        public static void Refresh()
        {
            if (write != null && GameVolume.Refresh())
                write(GameVolume.Scale(trackVolume, modPercent));
        }

        public static void Restore(bool quitting)
        {
            write = null;
            VanillaMusic.Restore(quitting);
        }
    }
}
