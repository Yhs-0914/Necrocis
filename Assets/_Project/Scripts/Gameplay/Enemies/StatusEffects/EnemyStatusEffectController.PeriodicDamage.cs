using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    internal enum PeriodicStatus { Poison, Bleed }

    // Each source owns its intensity, expiry and phase. Only the ownership token is
    // shared with a suspended snapshot, so an old acquisition cannot be restored.
    internal sealed class PeriodicDamageCourse
    {
        public HealthEffectSource Source;
        public StatusItemAcquisition Owner;
        public StatusItemAcquisition TransferOwner;
        public double End, Next;
        public double Interval;
        public float Damage;
        // A decimal interval such as 0.8 may miss its fifth deadline by a few double ULPs.
        internal const double DeadlineTolerance = 1e-8;
        public bool HasScheduledTick => Next <= End + DeadlineTolerance;
        public bool Valid => Owner?.Retired != true && TransferOwner?.Retired != true;
        public bool OwnsRemainder => Owner == null || TransferOwner != null;
        internal float NextTickDamage => Next <= lockedThrough ? lockedDamage : Damage;
        internal bool HasDurationExtension => durationExtension > 0d;

        private double lockedThrough = double.NegativeInfinity;
        private double restartAt = double.NegativeInfinity;
        private double durationExtension;
        private float lockedDamage;
        private double lockedInterval;

        public void Renew(double now, double duration, double interval, float damage)
        {
            // Another source's tick can synchronously cause a hit before this source's
            // due tick is dispatched. Preserve the amounts already owed at this instant.
            if (Next <= now + DeadlineTolerance && HasScheduledTick && Next > lockedThrough)
            {
                lockedThrough = Math.Min(now, End) + DeadlineTolerance;
                lockedDamage = Damage;
                lockedInterval = Interval;
            }
            if (End <= now)
            {
                durationExtension = 0d;
                if (Next <= lockedThrough) restartAt = now + interval;
                else Next = now + interval;
                Damage = damage;
                Interval = interval;
            }
            else if (damage / interval >= Damage / Interval)
            {
                Damage = damage;
                Interval = interval;
            }
            // Active renewals carry the same extension without granting another one.
            End = Math.Max(End, now + duration + durationExtension);
        }

        internal void ExtendDuration(double seconds)
        {
            durationExtension = seconds;
            End += seconds;
        }

        public float ClaimTick()
        {
            bool locked = Next <= lockedThrough;
            float amount = NextTickDamage;
            Next += locked ? lockedInterval : Interval;
            if (locked && Next > lockedThrough) Next = Math.Max(Next, restartAt);
            return amount;
        }

        public PeriodicDamageCourse Shift(double offset) => new PeriodicDamageCourse
        {
            Source = Source, Owner = Owner, TransferOwner = TransferOwner, End = End + offset, Next = Next + offset,
            Interval = Interval, Damage = Damage, lockedThrough = lockedThrough + offset,
            restartAt = restartAt + offset, lockedDamage = lockedDamage, lockedInterval = lockedInterval,
            durationExtension = durationExtension
        };
    }

    public partial class EnemyStatusEffectController
    {
        private sealed class DotState
        {
            public readonly List<PeriodicDamageCourse> Courses = new List<PeriodicDamageCourse>();
            public Coroutine Clock;
            public bool Processing;
            public uint Epoch;

            public bool IsActive
            {
                get
                {
                    double now = Time.timeAsDouble;
                    foreach (var course in Courses)
                        if (course.Valid && now < course.End) return true;
                    return false;
                }
            }

            public PeriodicDamageCourse Find(HealthEffectSource source)
            {
                foreach (var course in Courses)
                    if (course.Source == source) return course;
                return null;
            }

            public float DamageFor(HealthEffectSource source)
            {
                var course = Find(source);
                return course != null && course.Valid && Time.timeAsDouble < course.End ? course.Damage : 0f;
            }
        }

        private readonly DotState poison = new DotState();
        private readonly DotState bleed = new DotState();

        public bool IsPoisoned => poison.IsActive;
        public bool IsBleeding => bleed.IsActive;
        internal bool HasPoisonAndBleedForHit(PeriodicStatus? periodicHit)
            => (periodicHit == PeriodicStatus.Poison || IsPoisoned)
                && (periodicHit == PeriodicStatus.Bleed || IsBleeding);
        public float GetPoisonTickDamage(HealthEffectSource source) => poison.DamageFor(source);
        public float GetBleedTickDamage(HealthEffectSource source) => bleed.DamageFor(source);

        internal PeriodicDamageCourse FindExtendableBleed(double now)
        {
            if (resumeWaitersReserved) return null;
            PeriodicDamageCourse strongest = null;
            double bestRate = 0d;
            foreach (var course in bleed.Courses)
            {
                if (!course.Valid || course.End <= now || course.HasDurationExtension) continue;
                double rate = course.Damage / course.Interval;
                if (strongest == null || rate > bestRate || (rate == bestRate && course.Next < strongest.Next))
                {
                    strongest = course;
                    bestRate = rate;
                }
            }
            return strongest;
        }

        internal bool TryExtendBleed(PeriodicDamageCourse course, double now, double seconds)
        {
            if (enemy == null || enemy.IsDead || enemy.IsRetiringLifetime || resumeWaitersReserved
                || !course.Valid || course.End <= now || course.HasDurationExtension || !bleed.Courses.Contains(course)) return false;
            course.ExtendDuration(seconds);
            return true;
        }

        internal PeriodicDamageCourse FindFutureBleedTick(double now)
        {
            if (resumeWaitersReserved) return null;
            PeriodicDamageCourse strongest = null;
            foreach (var course in bleed.Courses)
            {
                if (!course.Valid || !course.HasScheduledTick || course.End <= now
                    || course.Next <= now + PeriodicDamageCourse.DeadlineTolerance) continue;
                if (strongest == null || course.NextTickDamage > strongest.NextTickDamage
                    || (course.NextTickDamage == strongest.NextTickDamage && course.Next < strongest.Next))
                    strongest = course;
            }
            return strongest;
        }

        internal bool TryAdvanceBleedTick(PeriodicDamageCourse course, double due, double now, out DamageResult hit)
        {
            hit = default;
            if (enemy == null || enemy.IsDead || resumeWaitersReserved || !course.Valid || !course.HasScheduledTick
                || course.Next != due || due <= now + PeriodicDamageCourse.DeadlineTolerance
                || !bleed.Courses.Contains(course)) return false;

            uint generation = enemy.SpawnGeneration;
            float amount = course.ClaimTick();
            hit = enemy.TryTakePeriodicDamage(amount, course.Source, PeriodicStatus.Bleed);
            if (enemy != null && enemy.SpawnGeneration == generation && !enemy.IsDead
                && hit.IsUnblockedHit && course.Valid)
                statusVisualOverlay?.PulseBleed();
            return true;
        }

        internal bool TryGetTransferablePoison(out PeriodicDamageCourse strongest)
        {
            strongest = null;
            double bestRate = 0;
            foreach (var course in poison.Courses)
            {
                // The scheduler claims a tick before applying it, including a lethal tick.
                if (!course.Valid || course.TransferOwner != null || !course.HasScheduledTick) continue;
                double rate = course.Damage / course.Interval;
                if (rate < bestRate || (rate == bestRate && strongest != null && course.Next >= strongest.Next)) continue;
                bestRate = rate;
                strongest = course;
            }
            return strongest != null;
        }

        internal bool CanReceiveTransferredPoison => isActiveAndEnabled && enemy != null && !enemy.IsDead
            && !resumeWaitersReserved && !poison.IsActive && !poison.Courses.Exists(course => course.Valid && course.HasScheduledTick);

        internal bool TryReceiveTransferredPoison(PeriodicDamageCourse donor, StatusItemAcquisition acquisition)
        {
            if (!CanReceiveTransferredPoison || !donor.Valid || acquisition.Retired) return false;
            var transfer = donor.Shift(0);
            transfer.TransferOwner = acquisition;
            // Keep the donor's deadlines and tick payload, but start a separate HP remainder on the recipient.
            transfer.Source = HealthEffectSource.ForOwner(acquisition, "transferred-poison");
            RemoveDot(PeriodicStatus.Poison, transfer.Source);
            poison.Courses.Add(transfer);
            StartDotClock(poison);
            RefreshStatusVisuals();
            return true;
        }

        public void ApplyPoison(float duration, float interval, float damage)
            => ApplyPoison(duration, interval, damage, LegacySource("legacy-poison"));
        public void ApplyPoison(float duration, float interval, float damage, HealthEffectSource source)
            => ApplyPoisonCourse(duration, interval, damage, source);
        internal bool ApplyPoisonCourse(float duration, float interval, float damage, HealthEffectSource source)
            => RefreshDot(poison, duration, interval, damage, source, null);
        public void ApplyBleed(float duration, float tickInterval, float tickDamage)
            => ApplyBleed(duration, tickInterval, tickDamage, LegacySource("legacy-bleed"));
        public void ApplyBleed(float duration, float tickInterval, float tickDamage, HealthEffectSource source)
            => RefreshDot(bleed, duration, tickInterval, tickDamage, source, null);

        private HealthEffectSource LegacySource(string id) => enemy != null
            ? enemy.GetHealthEffectSource(id) : HealthEffectSource.ForOwner(this, id);

        internal bool ApplyItemDot(PeriodicStatus kind, double duration, double interval, float damage, StatusItemAcquisition owner)
            => RefreshDot(kind == PeriodicStatus.Poison ? poison : bleed, duration, interval, damage, owner.Source, owner);

        // Report a transition only after settling due ticks and checking all active sources.
        private bool RefreshDot(DotState state, double duration, double interval, float damage,
            HealthEffectSource source, StatusItemAcquisition owner)
        {
            if (!(duration > 0 && interval > 0 && damage > 0) || !double.IsFinite(duration)
                || !double.IsFinite(interval) || !float.IsFinite(damage) || enemy == null || enemy.IsDead) return false;
            interval = Math.Max(.05d, interval);
            double now = Time.timeAsDouble;
            uint generation = enemy.SpawnGeneration, epoch = state.Epoch;
            // Settle all due periods, including the exact deadline, at their previous strength.
            if (!resumeWaitersReserved) AdvanceDot(state, now);
            if (enemy == null || enemy.IsDead || enemy.SpawnGeneration != generation || state.Epoch != epoch || owner?.Retired == true) return false;
            bool wasActive = state.IsActive;
            var course = state.Find(source);
            if (course != null && now >= course.End && !course.HasScheduledTick)
            {
                // Reapplication from a damage callback on the final tick starts a fresh course.
                state.Courses.Remove(course);
                if (course.OwnsRemainder) enemy.Stats?.RemoveHealthEffectSource(course.Source);
                course = null;
            }
            if (course == null)
            {
                course = new PeriodicDamageCourse { Source = source, Owner = owner, Next = now + interval,
                    End = now + duration, Interval = interval, Damage = damage };
                state.Courses.Add(course);
            }
            else course.Renew(now, duration, interval, damage);
            StartDotClock(state);
            RefreshStatusVisuals();
            return !wasActive && state.IsActive;
        }

        private void StartDotClock(DotState state)
        {
            if (state.Clock == null && state.Courses.Count != 0 && !resumeWaitersReserved && isActiveAndEnabled)
                state.Clock = StartCoroutine(RunDotClock(state, state.Epoch));
        }

        private IEnumerator RunDotClock(DotState state, uint epoch)
        {
            while (epoch == state.Epoch && state.Courses.Count != 0)
            {
                yield return null;
                if (epoch == state.Epoch && Time.timeScale > 0f) AdvanceDot(state, Time.timeAsDouble);
            }
            if (epoch == state.Epoch) state.Clock = null;
        }

        private void AdvanceDot(DotState state, double now)
        {
            if (state.Processing || state.Courses.Count == 0 || Time.timeScale <= 0f || resumeWaitersReserved) return;
            if (enemy == null || enemy.IsDead)
            {
                ResetDot(state);
                RefreshStatusVisuals();
                return;
            }
            uint epoch = state.Epoch, generation = enemy.SpawnGeneration;
            state.Processing = true;
            try
            {
                while (true)
                {
                    PeriodicDamageCourse due = null;
                    foreach (var course in state.Courses)
                        if (course.Valid && course.Next <= now + PeriodicDamageCourse.DeadlineTolerance && course.HasScheduledTick && (due == null || course.Next < due.Next))
                            due = course;
                    if (due == null) break;
                    float amount = due.ClaimTick();
                    var hit = enemy.TryTakePeriodicDamage(amount, due.Source, state == bleed ? PeriodicStatus.Bleed : PeriodicStatus.Poison);
                    if (enemy == null || enemy.SpawnGeneration != generation || epoch != state.Epoch || enemy.IsDead) return;
                    if (hit.HitAccepted && hit.HpBlock == DamageBlockReason.None && due.Valid)
                    {
                        if (state == bleed) statusVisualOverlay?.PulseBleed();
                        else statusVisualOverlay?.PulsePoison();
                    }
                    if (Time.timeScale <= 0f) return;
                }
                for (int i = state.Courses.Count - 1; i >= 0; i--)
                {
                    var course = state.Courses[i];
                    if (course.Valid && now < course.End) continue;
                    state.Courses.RemoveAt(i);
                    if (course.OwnsRemainder) enemy.Stats?.RemoveHealthEffectSource(course.Source);
                    RefreshStatusVisuals();
                }
            }
            finally { state.Processing = false; }
        }

        internal void RemoveDot(PeriodicStatus kind, HealthEffectSource source)
        {
            var state = kind == PeriodicStatus.Poison ? poison : bleed;
            var course = state.Find(source);
            if (course == null) return;
            state.Courses.Remove(course);
            enemy?.Stats?.RemoveHealthEffectSource(source);
            RefreshStatusVisuals();
        }

        private void ResetDot(DotState state)
        {
            ++state.Epoch;
            if (state.Clock != null) StopCoroutine(state.Clock);
            state.Clock = null;
            foreach (var course in state.Courses) enemy?.Stats?.RemoveHealthEffectSource(course.Source);
            state.Courses.Clear();
        }

        private PeriodicDamageCourse[] CaptureDots(DotState state)
        {
            double now = Time.timeAsDouble;
            var saved = new List<PeriodicDamageCourse>(state.Courses.Count);
            foreach (var course in state.Courses)
                // A retired transfer can still have a fraction in the suspended HP ledger.
                if (course.Valid || course.TransferOwner != null) saved.Add(course.Shift(-now));
            return saved.ToArray();
        }

        private void RestoreDots(DotState state, PeriodicDamageCourse[] saved)
        {
            if (saved == null) return;
            foreach (var course in saved)
                if (course.Valid || course.TransferOwner != null)
                    state.Courses.Add(course.Shift(Time.timeAsDouble));
        }

        private void PruneInvalidDots(DotState state)
        {
            state.Courses.RemoveAll(course =>
            {
                if (course.Valid) return false;
                if (course.OwnsRemainder) enemy?.Stats?.RemoveHealthEffectSource(course.Source);
                return true;
            });
        }
    }
}
