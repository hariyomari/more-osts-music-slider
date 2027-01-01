using System;
using System.Threading;

namespace MoreOSTsMusicSlider
{
    internal static class Loudness
    {
        public static float Measure(Func<float[], int, int, int> read, int rate, int channels, CancellationToken token)
        {
            if (rate <= 0 || rate > 384000 || channels <= 0 || channels > 32)
                return 1f;

            var buffer = new float[Math.Max(1, rate * 2 / 5) * channels];
            var energy = new double[150];
            double total = 0;
            int count = 0;
            for (int i = 0; i < energy.Length && !token.IsCancellationRequested; i++)
            {
                int n = read(buffer, 0, buffer.Length);
                if (n <= 0)
                    break;

                double sum = 0;
                for (int j = 0; j < n; j++)
                    sum += buffer[j] * buffer[j];

                double mean = sum / n;
                if (mean > 0.00001)
                {
                    energy[count++] = mean;
                    total += mean;
                }
            }

            if (count == 0)
                return 1f;

            double gate = total / count * 0.1;
            double loud = 0;
            int included = 0;
            for (int i = 0; i < count; i++)
            {
                if (energy[i] >= gate)
                {
                    loud += energy[i];
                    included++;
                }
            }

            return (float)Math.Min(1.0, Math.Pow(10, -18.0 / 20) / Math.Sqrt(loud / included));
        }
    }
}
