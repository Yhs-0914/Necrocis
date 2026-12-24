using System;
using System.Collections.Generic;

namespace Necrocis
{
    internal sealed class SeveranceReflexRuntime
    {
        private const double Epsilon = 1e-9;
        // Disjoint intervals are needed only while a channel still has earlier pulses to deliver.
        private readonly List<(double start, double end)> intervals = new List<(double, double)>(2);

        internal void OnHit(double now, double duration, double? lastChannelPulse)
        {
            Prune(lastChannelPulse ?? now);
            double end = now + Math.Max(.1, duration);
            int last = intervals.Count - 1;
            if (last >= 0 && now <= intervals[last].end + Epsilon)
                intervals[last] = (intervals[last].start, end);
            else
                intervals.Add((now, end));
        }

        internal bool ActiveAt(double time)
        {
            for (int i = intervals.Count - 1; i >= 0; i--)
            {
                var interval = intervals[i];
                if (time + Epsilon >= interval.start)
                    return time + Epsilon < interval.end;
            }
            return false;
        }

        internal void End(double now, double? lastChannelPulse)
        {
            int last = intervals.Count - 1;
            if (last >= 0 && intervals[last].end > now)
                intervals[last] = (intervals[last].start, now);
            Prune(lastChannelPulse ?? now);
        }

        private void Prune(double through)
        {
            int count = 0;
            while (count < intervals.Count && intervals[count].end <= through + Epsilon) count++;
            if (count > 0) intervals.RemoveRange(0, count);
        }

        internal double Remaining(double now) =>
            ActiveAt(now) ? Math.Max(0, intervals[intervals.Count - 1].end - now) : 0;

        internal void Clear() => intervals.Clear();

        internal void Restore(double now, double remaining, double duration)
        {
            Clear();
            if (double.IsFinite(remaining) && remaining > 0)
                intervals.Add((now, now + Math.Min(remaining, Math.Max(.1, duration))));
        }
    }
}
