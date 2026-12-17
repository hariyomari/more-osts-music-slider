using System.Reflection;
using RoR2;
using UnityEngine;

namespace MoreOSTsMusicSlider
{
    internal sealed class GameMusicVolume
    {
        private static readonly FieldInfo ListenerId = typeof(MusicController).GetField(
            "musicListenerId", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private MusicController mutedController;
        private ulong outputId;
        private bool warned;
        private float gain;

        public float Scale(float trackVolume, float modPercent)
        {
            return trackVolume * (modPercent / 100f) * gain;
        }

        public bool Refresh()
        {
            float next = ReadGain();
            if (next == gain)
                return false;

            gain = next;
            return true;
        }

        private float ReadGain()
        {
            var controller = MusicController.Instance;
            if (!controller || !AkSoundEngine.IsInitialized())
                return 0f;

            if (controller != mutedController)
            {
                if (!(ListenerId?.GetValue(controller) is ulong id) || id == 0 || id == ulong.MaxValue
                    || AkSoundEngine.SetOutputVolume(id, 0f) != AKRESULT.AK_Success)
                {
                    if (!warned)
                        Debug.LogWarning("more osts is still trying to mute the game's music");
                    warned = true;
                    return 0f;
                }

                mutedController = controller;
                outputId = id;
            }

            if (!RoR2.Console.loadingIsComplete || !MPEventSystemManager.availability.available)
                return 0f;

            int scope = 1;
            if (AkSoundEngine.GetRTPCValue("Volume_MSX", ulong.MaxValue, 0, out float value, ref scope)
                != AKRESULT.AK_Success || !(value > 0f))
                return 0f;

            return Mathf.Min(value, 100f) / 100f;
        }

        public void Restore()
        {
            if (mutedController && mutedController == MusicController.Instance && AkSoundEngine.IsInitialized())
                AkSoundEngine.SetOutputVolume(outputId, 1f);

            mutedController = null;
            gain = 0f;
        }
    }
}
