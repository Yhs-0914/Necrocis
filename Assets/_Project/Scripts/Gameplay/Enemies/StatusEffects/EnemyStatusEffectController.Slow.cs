using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class EnemyStatusEffectController
    {
        private const double SlowClockTolerance = 1e-7;

        // Times are absolute while active and relative to capture time in a chunk snapshot.
        internal readonly struct SlowCourse
        {
            internal readonly StatusItemAcquisition Owner;
            internal readonly HealthEffectSource? External;
            internal readonly float Ratio;
            internal readonly double End;

            internal SlowCourse(StatusItemAcquisition owner, HealthEffectSource? external, float ratio, double end)
            {
                Owner = owner;
                External = external;
                Ratio = ratio;
                End = end;
            }

            // Equal strength and expiry: spend a non-spreading copy before a slow
            // that can still trigger 130. Then use the same source in either application order.
            internal bool Outranks(SlowCourse other)
            {
                if (Ratio != other.Ratio) return Ratio > other.Ratio;
                if (End != other.End) return End > other.End;
                bool propagated = Owner?.IsPropagatedSlow == true;
                if (propagated != (other.Owner?.IsPropagatedSlow == true)) return propagated;
                if ((Owner == null) != (other.Owner == null)) return Owner == null;
                return string.CompareOrdinal(External?.EffectId ?? Owner?.Source.EffectId,
                    other.External?.EffectId ?? other.Owner?.Source.EffectId) < 0;
            }

            internal bool AliveAt(double now) => Owner?.Retired != true && End > now + SlowClockTolerance;
            internal SlowCourse WithEnd(double end) => new SlowCourse(Owner, External, Ratio, end);
        }

        private readonly List<SlowCourse> slows = new List<SlowCourse>();
        private float appliedSlowRatio;
        internal float ColdSlowRatio { get; private set; }
        private TentacleColonyBindVisual bindVisual;
        private double nextSlowExpiry = double.PositiveInfinity;
        private Coroutine slowClock;
        private uint slowEpoch;

        public bool IsSlowed => ActiveSlowRatio > 0f;
        // Kept for existing presentation clients. A slow does not set IsStunned.
        public bool IsFrozenVisualActive => ColdSlowRatio > 0;
        public float ActiveSlowRatio
        {
            get
            {
                double now = Time.timeAsDouble;
                if (now + SlowClockTolerance < nextSlowExpiry) return appliedSlowRatio;
                float strongest = 0f;
                foreach (var slow in slows)
                    if (slow.AliveAt(now)) strongest = Mathf.Max(strongest, slow.Ratio);
                return strongest;
            }
        }

        public void ApplyMoveSpeedSlow(float ratio, float duration)
            => ApplySlow(ratio, duration, null, null);

        internal bool HasNonPropagatedSlow(double now)
        {
            foreach (var course in slows)
                if (course.Owner?.IsPropagatedSlow != true && course.AliveAt(now)) return true;
            return false;
        }

        internal SlowCourse? CaptureStrongestSlow(double now)
        {
            SlowCourse? strongest = null;
            foreach (var course in slows)
            {
                if (!course.AliveAt(now)) continue;
                if (!strongest.HasValue || course.Outranks(strongest.Value))
                    strongest = course;
            }
            return strongest;
        }

        internal bool TryConsumeSlow(SlowCourse captured, double now, double maximum)
        {
            double amount = Math.Min(maximum, captured.End - now);
            if (amount <= 0 || !captured.AliveAt(now)) return false;
            for (int i = 0; i < slows.Count; i++)
            {
                var course = slows[i];
                if (!course.AliveAt(now) || !ReferenceEquals(course.Owner, captured.Owner)
                    || course.External != captured.External || course.Ratio != captured.Ratio) continue;
                double consumed = Math.Min(amount, course.End - now);
                course.Owner?.ConsumeFixedSlow(enemy.LogicalLife, consumed);
                slows[i] = course.WithEnd(course.End - consumed);
                ReconcileSlows(now);
                return true;
            }
            return false;
        }

        public void ApplyMoveSpeedSlow(float ratio, float duration, HealthEffectSource source)
            => ApplySlow(ratio, duration, null, source);

        internal void ApplyItemSlow(float ratio, float duration, StatusItemAcquisition owner)
            => ApplySlow(ratio, duration, owner, null);

        private void ApplySlow(float ratio, float duration, StatusItemAcquisition owner, HealthEffectSource? external)
            => ApplySlowUntil(ratio, Time.timeAsDouble + duration, owner, external);

        internal void ApplyItemSlowUntil(float ratio, double deadline, StatusItemAcquisition owner)
            => ApplySlowUntil(ratio, deadline, owner, null);

        private void ApplySlowUntil(float ratio, double deadline, StatusItemAcquisition owner, HealthEffectSource? external)
        {
            double now = Time.timeAsDouble;
            if (enemy == null || enemy.IsDead || enemy.Stats == null || owner?.Retired == true
                || !float.IsFinite(ratio) || !double.IsFinite(deadline) || ratio <= 0f || deadline <= now) return;
            ratio = Mathf.Clamp01(ratio);
            var course = new SlowCourse(owner, external, ratio, deadline);
            for (int i = 0; i < slows.Count; i++)
            {
                var old = slows[i];
                if (!ReferenceEquals(old.Owner, owner) || old.External != external || old.Ratio != ratio) continue;
                if (old.End >= deadline) return;
                slows[i] = course;
                ReconcileSlows(now);
                return;
            }
            slows.Add(course);
            ReconcileSlows(now);
        }

        internal void RemoveItemSlow(StatusItemAcquisition owner)
        {
            int before = slows.Count;
            for (int i = slows.Count - 1; i >= 0; i--)
                if (ReferenceEquals(slows[i].Owner, owner)) slows.RemoveAt(i);
            if (slows.Count != before) ReconcileSlows(Time.timeAsDouble);
        }

        private void ReconcileSlows(double now)
        {
            float strongest = 0f, cold = 0f;
            double bindEnd = 0;
            nextSlowExpiry = double.PositiveInfinity;
            for (int i = slows.Count - 1; i >= 0; i--)
            {
                var course = slows[i];
                if (!course.AliveAt(now)) { slows.RemoveAt(i); continue; }
                strongest = Mathf.Max(strongest, course.Ratio);
                if (course.Owner?.TentacleBind == true) bindEnd = Math.Max(bindEnd, course.End);
                else cold = Mathf.Max(cold, course.Ratio);
                nextSlowExpiry = Math.Min(nextSlowExpiry, course.End);
            }
            ColdSlowRatio = cold;
            if (bindEnd > now)
            {
                if (bindVisual == null) bindVisual = TentacleColonyBindVisual.Create(enemy);
                bindVisual.ShowUntil(bindEnd);
            }
            else if (bindVisual != null) bindVisual.Hide();
            if (appliedSlowRatio != strongest)
            {
                // Set the cached value before notifying observers through the stat change.
                appliedSlowRatio = strongest;
                enemy?.Stats?.SetSourceModifier(CharacterStatType.MoveSpeed, -strongest, CharacterStatModifierMode.PercentMultiply, this);
            }
            StartSlowClock();
            RefreshStatusVisuals();
        }

        private void StartSlowClock()
        {
            if (slows.Count > 0 && slowClock == null && !resumeWaitersReserved && isActiveAndEnabled)
                slowClock = StartCoroutine(RunSlowClock(slowEpoch));
        }

        private IEnumerator RunSlowClock(uint epoch)
        {
            while (epoch == slowEpoch && slows.Count > 0)
            {
                yield return null;
                double now = Time.timeAsDouble;
                if (epoch == slowEpoch && now + SlowClockTolerance >= nextSlowExpiry) ReconcileSlows(now);
            }
            if (epoch == slowEpoch) slowClock = null;
        }

        private void ResetSlowClock()
        {
            ++slowEpoch;
            if (slowClock != null) StopCoroutine(slowClock);
            slowClock = null;
            slows.Clear();
            ColdSlowRatio = 0;
            if (bindVisual != null) bindVisual.Hide();
            appliedSlowRatio = 0f;
            nextSlowExpiry = double.PositiveInfinity;
        }

        private SlowCourse[] CaptureSlows()
        {
            double now = Time.timeAsDouble;
            var saved = new List<SlowCourse>(slows.Count);
            foreach (var course in slows)
                if (course.AliveAt(now)) saved.Add(course.WithEnd(course.End - now));
            return saved.ToArray();
        }

        private void RestoreSlows(SlowCourse[] saved)
        {
            double now = Time.timeAsDouble;
            if (saved != null)
                foreach (var course in saved)
                    if (course.AliveAt(0)) slows.Add(course.WithEnd(now + course.End));
            ReconcileSlows(now);
        }
    }
}
