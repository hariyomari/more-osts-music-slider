using System.Reflection;
using HarmonyLib;
using RoR2;

namespace MoreOSTsMusicSlider
{
    internal static class VanillaMusic
    {
        private static readonly MethodInfo SetTrack = AccessTools.PropertySetter(typeof(MusicController), "currentTrack");
        private static bool suppressed;
        private static MusicController deferredStart;

        public static void Install(Harmony harmony)
        {
            var start = AccessTools.DeclaredMethod(typeof(MusicController), nameof(MusicController.StartIntroMusic));
            if (start == null || SetTrack == null || SetTrack.GetParameters()[0].ParameterType != typeof(MusicTrackDef))
                throw new System.NotSupportedException("couldn't find the game's music player");

            harmony.Patch(start, prefix: new HarmonyMethod(typeof(VanillaMusic), nameof(AllowStart)));
            harmony.Patch(SetTrack, prefix: new HarmonyMethod(typeof(VanillaMusic), nameof(FilterTrack)));
        }

        public static void Suppress()
        {
            if (suppressed)
                return;

            suppressed = true;
            var controller = MusicController.Instance;
            if (!controller)
                return;

            SetTrack.Invoke(controller, new object[] { null });
            if (controller.enableMusicSystem && AkSoundEngine.IsInitialized())
            {
                deferredStart = controller;
                AkSoundEngine.ExecuteActionOnEvent("Play_Music_System",
                    AkActionOnEventType.AkActionOnEventType_Stop, controller.gameObject);
            }
        }

        private static bool AllowStart(MusicController __instance)
        {
            if (!suppressed)
                return true;

            deferredStart = __instance;
            return false;
        }

        private static void FilterTrack(ref MusicTrackDef __0)
        {
            if (suppressed)
                __0 = null;
        }

        public static void Restore(bool quitting)
        {
            suppressed = false;
            if (!quitting && deferredStart && deferredStart == MusicController.Instance)
                deferredStart.StartIntroMusic();

            deferredStart = null;
        }
    }
}
