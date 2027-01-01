using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoreOSTsMusicSlider
{
    internal sealed class PlaybackWatch : IDisposable
    {
        private static FieldInfo song;
        private static FieldInfo path;
        private static FieldInfo output;
        private static EventInfo stopped;
        private static PropertyInfo error;
        private static PropertyInfo state;

        private readonly object player;
        private readonly object device;
        private readonly Delegate handler;
        private volatile Exception failure;

        public static void Install(Harmony harmony, Type player)
        {
            song = player.GetField("currentSong", AccessTools.all);
            path = player.GetField("currentSongFullName", AccessTools.all);
            output = player.GetField("outputDevice", AccessTools.all);
            stopped = output?.FieldType.GetEvent("PlaybackStopped");
            state = output?.FieldType.GetProperty("PlaybackState");
            var args = stopped?.EventHandlerType.GetMethod("Invoke")?.GetParameters();
            error = args?.Length == 2 && args[0].ParameterType == typeof(object)
                && typeof(EventArgs).IsAssignableFrom(args[1].ParameterType)
                ? args[1].ParameterType.GetProperty("Exception") : null;
            var play = AccessTools.DeclaredMethod(player, "PlayMusic", new[] { typeof(string), typeof(float) });
            if (song == null || path?.FieldType != typeof(string) || state == null || error == null
                || play?.ReturnType != typeof(IEnumerator<WaitForSeconds>))
                throw new NotSupportedException("couldn't find the expected playback controls");

            harmony.Patch(play, postfix: new HarmonyMethod(typeof(PlaybackWatch), nameof(WatchSong)));

            var silence = player.GetMethod("SilenceMusic", AccessTools.all, null, Type.EmptyTypes, null);
            if (silence?.ReturnType == typeof(IEnumerator<WaitForSeconds>))
                harmony.Patch(silence, postfix: new HarmonyMethod(typeof(VanillaMusic), nameof(VanillaMusic.Suppress)));
        }

        public PlaybackWatch(object player)
        {
            this.player = player;
            device = output.GetValue(player);
            if (device == null)
                return;

            handler = AccessTools.DeclaredMethod(typeof(PlaybackWatch), nameof(OnStopped))
                .CreateDelegate(stopped.EventHandlerType, this);
            stopped.AddEventHandler(device, handler);
        }

        public string File => (string)path.GetValue(player);

        public static bool HasSong(object player) => song.GetValue(player) != null;

        private void OnStopped(object sender, EventArgs args)
        {
            if (args != null && error.GetValue(args) is Exception exception)
                failure = exception;
        }

        public Exception TakeFailure()
        {
            var exception = failure;
            if (exception == null)
                return null;

            failure = null;
            return File != "<silence>" && state.GetValue(device).ToString() == "Stopped" ? exception : null;
        }

        public void Dispose()
        {
            if (handler != null)
                stopped.RemoveEventHandler(device, handler);
        }

        private static void WatchSong(object __instance, string __0, ref IEnumerator<WaitForSeconds> __result)
        {
            __result = PlaybackAttempt.Run(__result,
                () => !string.IsNullOrEmpty(__0) && __0 != "<silence>" && __0 == (string)path.GetValue(__instance),
                () => HasSong(__instance),
                PlayerVolume.PlaybackFailed);
        }
    }
}
