using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    internal sealed class UnstableCoreRuntime
    {
        // Absorb double-precision roundoff when a scheduled pulse falls exactly on a deadline.
        private const double Tolerance = 1e-9;

        private readonly struct Window
        {
            internal readonly double Start, FirstReroll, Period;
            private readonly uint seed;
            private readonly float firstValue, low, high;

            internal Window(double now, float min, float max, float interval, SavedItemStateData saved)
            {
                Start = now;
                Period = Math.Max(.1d, interval);
                low = Mathf.Max(0, min);
                high = Mathf.Max(low, max);
                seed = ((uint)UnityEngine.Random.Range(0, 65536) << 16) | (uint)UnityEngine.Random.Range(0, 65536);
                bool valid = saved != null && saved.hasUnstableCoreRoll && float.IsFinite(saved.unstableCoreMultiplier)
                    && saved.unstableCoreMultiplier >= low && saved.unstableCoreMultiplier <= high
                    && double.IsFinite(saved.unstableCoreSecondsRemaining) && saved.unstableCoreSecondsRemaining >= 0;
                firstValue = valid ? saved.unstableCoreMultiplier : Sample(seed, 0, low, high);
                FirstReroll = now + (valid ? Math.Min(Period, saved.unstableCoreSecondsRemaining) : Period);
            }

            private long PeriodAt(double now) => now + Tolerance < FirstReroll ? 0
                : 1 + (long)Math.Floor((now + Tolerance - FirstReroll) / Period);

            internal float ValueAt(double time)
            {
                long index = PeriodAt(time);
                return index == 0 ? firstValue : Sample(seed, index, low, high);
            }

            internal void Capture(SavedItemStateData data, double now)
            {
                long index = PeriodAt(now);
                data.hasUnstableCoreRoll = true;
                data.unstableCoreMultiplier = index == 0 ? firstValue : Sample(seed, index, low, high);
                data.unstableCoreSecondsRemaining = Math.Clamp(FirstReroll + index * Period - now, 0d, Period);
            }

            // Counter-based sampling lets a late beam read its original period in any order,
            // without changing either that roll or Unity's random state when the HUD is read.
            private static float Sample(uint seed, long period, float low, float high)
            {
                unchecked
                {
                    uint value = seed + (uint)period * 0x9e3779b9u;
                    value ^= value >> 16;
                    value *= 0x85ebca6bu;
                    value ^= value >> 13;
                    value *= 0xc2b2ae35u;
                    value ^= value >> 16;
                    return Mathf.Lerp(low, high, (value >> 8) / 16777215f);
                }
            }
        }

        private Window? current;
        private readonly List<(Window window, double end)> retired = new List<(Window,double)>();
        internal bool Owned => current.HasValue;

        internal void Acquire(double now, float low, float high, float interval, SavedItemStateData saved)
        {
            if (saved != null) retired.Clear();
            if (!Owned || saved != null) current = new Window(now, low, high, interval, saved);
        }

        internal void Remove(double now, double? lastChannelPulse)
        {
            if (!current.HasValue) return;
            if (lastChannelPulse.HasValue)
            {
                double last = lastChannelPulse.Value;
                while (retired.Count > 0 && retired[0].end <= last) retired.RemoveAt(0);
                if (last < now && current.Value.Start < now) retired.Add((current.Value, now));
            }
            else retired.Clear();
            current = null;
        }

        internal float At(double time)
        {
            if (current.HasValue && time >= current.Value.Start) return current.Value.ValueAt(time);
            for (int i = retired.Count-1; i >= 0; --i)
            {
                var past = retired[i];
                if (time >= past.end) break;
                if (time >= past.window.Start) return past.window.ValueAt(time);
            }
            return 1f;
        }

        internal void Capture(SavedItemStateData data, double now) => current?.Capture(data, now);
        internal void Clear() { current = null; retired.Clear(); }
    }
}
