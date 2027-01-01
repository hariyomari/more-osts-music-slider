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
        private static FieldInfo provider;
        private static MethodInfo setVolume;
        private static VolumeControl volume;
        private static PlaybackWatch watch;
        private static TrackNormalizer normalizer;
        private static object failedProvider;

        public static void Install(Harmony harmony, Type player, bool normalize)
        {
            provider = player.GetField("volumeProvider", AccessTools.all)
                ?? player.GetField("currentSong", AccessTools.all);
            setVolume = provider?.FieldType.GetProperty("Volume")?.GetSetMethod();
            var update = AccessTools.DeclaredMethod(player, "Update", Type.EmptyTypes);
            var destroy = AccessTools.DeclaredMethod(player, "OnDestroy", Type.EmptyTypes);
            var updateVolume = AccessTools.DeclaredMethod(player, "UpdateVolume", Type.EmptyTypes);
            if (setVolume == null || setVolume.GetParameters()[0].ParameterType != typeof(float)
                || update == null || destroy == null || updateVolume?.ReturnType != typeof(void)
                || player.GetField("currentMusicVolume", AccessTools.all)?.FieldType != typeof(float)
                || player.GetField("globalMusicVolume", AccessTools.all)?.FieldType != typeof(ConfigEntry<float>))
                throw new NotSupportedException("couldn't find the expected volume controls");

            var reader = provider.FieldType.Assembly.GetType("NAudio.Wave.AudioFileReader");
            normalizer = reader != null ? new TrackNormalizer(reader) : null;
            SetNormalization(normalize);

            PlaybackWatch.Install(harmony, player);
            GameMusicVolume.Install(harmony);
            VanillaMusic.Install(harmony);
            var filter = new HarmonyMethod(typeof(PlayerVolume), nameof(KeepMusicSetting));
            harmony.Patch(update, transpiler: filter);
            harmony.Patch(destroy, transpiler: filter);
            harmony.Patch(updateVolume, prefix: new HarmonyMethod(typeof(PlayerVolume), nameof(ApplyVolume)));
        }

        public static void SetNormalization(bool enabled)
        {
            if (normalizer == null)
            {
                if (enabled)
                    Plugin.Warn("couldn't find the audio reader so normalization is off");
                return;
            }

            float gain = normalizer.SetEnabled(enabled);
            volume?.Refresh(0f, normalization: gain);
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
            if (destination == null || ___globalMusicVolume == null || !PlaybackWatch.HasSong(__instance)
                || ReferenceEquals(destination, failedProvider))
                return false;

            if (!ReferenceEquals(volume?.Destination, destination))
            {
                Disconnect();
                failedProvider = null;
                watch = new PlaybackWatch(__instance);
                var write = (Action<float>)setVolume.CreateDelegate(typeof(Action<float>), destination);
                volume = new VolumeControl(GameMusicVolume.ReadGain, write, normalizer?.Start(watch.File) ?? 1f);
                VanillaMusic.Suppress();
            }

            volume.SetLevel(___currentMusicVolume, ___globalMusicVolume.Value);
            return false;
        }

        public static void Refresh(float elapsed, bool force = false)
        {
            if (volume == null)
                return;

            if (watch.TakeFailure() is Exception error)
            {
                PlaybackFailed(error);
                return;
            }

            if (normalizer != null && normalizer.TryFinish(out float gain))
                volume.Refresh(elapsed, force, gain);
            else
                volume.Refresh(elapsed, force);
        }

        public static void PlaybackFailed(Exception error)
        {
            if (volume != null)
            {
                failedProvider = volume.Destination;
                volume.Mute();
            }
            Disconnect();
            VanillaMusic.Restore(false);
            Plugin.Warn("couldn't play this song, switching to the game's music until the next track", error);
        }

        private static void Disconnect()
        {
            normalizer?.Stop();
            watch?.Dispose();
            watch = null;
            volume = null;
        }

        public static void Restore(bool quitting)
        {
            Disconnect();
            failedProvider = null;
            VanillaMusic.Restore(quitting);
        }
    }
}
