using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MoreOSTsMusicSlider
{
    internal sealed class TrackNormalizer
    {
        private readonly Dictionary<string, float> cache = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Type readerType;
        private CancellationTokenSource cancellation;
        private Task<float> scan;
        private string file;
        private bool enabled;

        public TrackNormalizer(Type readerType)
        {
            this.readerType = readerType;
        }

        public float SetEnabled(bool value)
        {
            enabled = value;
            return Start(file);
        }

        public float Start(string path)
        {
            Stop();
            file = path;
            if (!enabled || string.IsNullOrEmpty(path) || path == "<silence>")
                return 1f;
            if (cache.TryGetValue(path, out float gain))
                return gain;

            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            scan = Task.Run(() => Analyze(path, token), token);
            return 1f;
        }

        public void Stop()
        {
            file = null;
            cancellation?.Cancel();
            cancellation?.Dispose();
            cancellation = null;
            scan = null;
        }

        public bool TryFinish(out float gain)
        {
            gain = 1f;
            if (scan == null || !scan.IsCompleted)
                return false;

            gain = scan.Result;
            cancellation.Dispose();
            cancellation = null;
            scan = null;
            if (float.IsNaN(gain))
            {
                Plugin.Warn("couldn't measure this song so it's playing at its usual volume");
                gain = 1f;
            }
            cache[file] = gain;
            return true;
        }

        private float Analyze(string path, CancellationToken token)
        {
            try
            {
                using var reader = (IDisposable)Activator.CreateInstance(readerType, path);
                var read = (Func<float[], int, int, int>)readerType
                    .GetMethod("Read", new[] { typeof(float[]), typeof(int), typeof(int) })
                    .CreateDelegate(typeof(Func<float[], int, int, int>), reader);

                var format = readerType.GetProperty("WaveFormat").GetValue(reader);
                int rate = (int)format.GetType().GetProperty("SampleRate").GetValue(format);
                int channels = (int)format.GetType().GetProperty("Channels").GetValue(format);
                return Loudness.Measure(read, rate, channels, token);
            }
            catch (Exception)
            {
                return float.NaN;
            }
        }
    }
}
