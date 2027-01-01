using System;
using System.Collections.Generic;

namespace MoreOSTsMusicSlider
{
    internal static class PlaybackAttempt
    {
        public static IEnumerator<T> Run<T>(IEnumerator<T> attempt, Func<bool> isCurrent,
            Func<bool> hasSong, Action<Exception> recover)
        {
            using (attempt)
            {
                while (true)
                {
                    bool next;
                    try
                    {
                        next = attempt.MoveNext();
                    }
                    catch (Exception ex) when (isCurrent())
                    {
                        recover(ex);
                        yield break;
                    }

                    if (!next)
                        break;
                    yield return attempt.Current;
                }

                if (isCurrent() && !hasSong())
                    recover(null);
            }
        }
    }
}
