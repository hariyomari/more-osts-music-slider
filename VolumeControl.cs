using System;

namespace MoreOSTsMusicSlider
{
    internal sealed class VolumeControl
    {
        private readonly Func<float> readGameGain;
        private readonly Action<float> write;
        private float pollIn;
        private float trackGain;
        private float gameGain;
        private float correction;
        private float current;
        private float target;
        private float remaining;

        public object Destination => write.Target;

        public VolumeControl(Func<float> readGameGain, Action<float> write, float correction)
        {
            this.readGameGain = readGameGain;
            this.write = write;
            this.correction = correction;
            write(0f);
        }

        public void SetLevel(float trackVolume, float modPercent)
        {
            trackGain = trackVolume * (modPercent / 100f);
            Refresh(0f, true);
        }

        public void Refresh(float elapsed, bool force = false, float? normalization = null)
        {
            pollIn -= elapsed;
            if (force || pollIn <= 0f)
            {
                gameGain = readGameGain();
                pollIn = 0.25f;
            }

            correction = normalization ?? correction;
            float next = trackGain * gameGain * correction;
            if (!(next > 0f) || float.IsInfinity(next))
            {
                Mute();
                return;
            }

            if (next != target)
            {
                target = next;
                remaining = normalization.HasValue && !force ? 0.8f : 0.08f;
            }

            if (remaining <= 0f || elapsed <= 0f)
                return;

            float step = Math.Min(elapsed, remaining);
            current += (target - current) * (step / remaining);
            remaining -= step;
            if (remaining == 0f)
                current = target;
            write(current);
        }

        public void Mute()
        {
            if (current != 0f)
                write(0f);
            current = target = remaining = 0f;
        }
    }
}
