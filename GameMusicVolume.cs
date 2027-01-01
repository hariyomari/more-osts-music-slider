using RoR2;
using UnityEngine;

namespace MoreOSTsMusicSlider
{
    internal sealed class GameMusicVolume
    {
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

        private static float ReadGain()
        {
            if (!RoR2.Console.loadingIsComplete || !MPEventSystemManager.availability.available
                || !AkSoundEngine.IsInitialized())
                return 0f;

            int scope = 1;
            if (AkSoundEngine.GetRTPCValue("Volume_MSX", ulong.MaxValue, 0, out float value, ref scope)
                != AKRESULT.AK_Success || !(value > 0f))
                return 0f;

            return Mathf.Min(value, 100f) / 100f;
        }
    }
}
