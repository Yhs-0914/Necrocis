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
        public double End, Next;
        public double Interval;
        public float Damage;
        // A decimal interval such as 0.8 may miss its fifth deadline by a few double ULPs.
        internal const double DeadlineTolerance = 1e-8;
        internal bool HasBaseTick => Next <= End + DeadlineTolerance;
        public bool HasScheduledTick => HasBaseTick || bonusTickPending;
        public bool Valid => Owner?.Retired != true;
        public bool OwnsRemainder => Owner == null;
        internal float NextTickDamage => Next <= lockedThrough ? lockedDamage : Damage;
        internal bool HasAddedTick { get; private set; }
        internal bool IsActiveAt(double now) => now < End || (bonusTickPending && now < Next);

        private double lockedThrough = double.NegativeInfinity;
        private double restartAt = double.NegativeInfinity;
        private bool bonusTickPending;
        private float lockedDamage;
        private double lockedInterval;

        public void Renew(double now, double duration, double interval, float damage)
        {
            // Another source's tick can synchronously cause a hit before this source's
            // due tick is dispatched. Preserve the amounts already owed at this instant.
            bool bonusAlreadyDue = bonusTickPending && !HasBaseTick && Next <= now + DeadlineTolerance;
            if (Next <= now + DeadlineTolerance && HasScheduledTick && Next > lockedThrough)
            {
                lockedThrough = (bonusAlreadyDue ? Next : Math.Min(now, End)) + DeadlineTolerance;
                lockedDamage = Damage;
                lockedInterval = Interval;
            }
            if (bonusAlreadyDue) bonusTickPending = false;
            if (!IsActiveAt(now))
            {
                // An overdue queued tick still belongs to the old application until it resolves.
                if (!bonusTickPending) HasAddedTick = false;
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
            End = Math.Max(End, now + duration);
        }

        internal void AddBonusTick()
        {
            HasAddedTick = true;
            bonusTickPending = true;
        }

        public float ClaimTick()
        {
            bool locked = Next <= lockedThrough;
            float amount = NextTickDamage;
            if (!HasBaseTick) bonusTickPending = false;
            Next += locked ? lockedInterval : Interval;
            if (locked && Next > lockedThrough) Next = Math.Max(Next, restartAt);
            return amount;
        }

        public PeriodicDamageCourse Shift(double offset) => new PeriodicDamageCourse
        {
            Source = Source, Owner = Owner, End = End + offset, Next = Next + offset,
            Interval = Interval, Damage = Damage, lockedThrough = lockedThrough + offset,
            restartAt = restartAt + offset, lockedDamage = lockedDamage, lockedInterval = lockedInterval,
            HasAddedTick = HasAddedTick, bonusTickPending = bonusTickPending
        };
    }

    public partial class EnemyStatusEffectController
    {
        private sealed class DotState
        {
            public readonly List<PeriodicDamageCourse> Courses = new List<PeriodicDamageCourse>();

            internal PeriodicDamageCourse NextDue(double now)
            {
                PeriodicDamageCourse next = null;
                foreach (var course in Courses)
                    if (course.Valid && course.HasScheduledTick && course.Next <= now + PeriodicDamageCourse.DeadlineTolerance
                        && (next == null || Earlier(course, next))) next = course;
                return next;
            }

            public bool HasActive(bool includeCysts = true)
            {
                double now = Time.timeAsDouble;
                foreach (var course in Courses)
                    if (course.Valid && course.IsActiveAt(now) && (includeCysts || course.Owner?.InfectionCysts != true)) return true;
                return false;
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
                return course != null && course.Valid && course.IsActiveAt(Time.timeAsDouble) ? course.Damage : 0f;
            }
        }

        // One enemy clock merges both timelines. Within a tied deadline, native skill
        // damage precedes item damage. Source identity breaks equal-strength ties.
        private Coroutine dotClock;
        private bool processingDots;
        private uint dotEpoch;
        private bool HasCourses => poison.Courses.Count != 0 || bleed.Courses.Count != 0;

        private static bool Earlier(PeriodicDamageCourse a, PeriodicDamageCourse b)
        {
            if (a.Next != b.Next) return a.Next < b.Next;
            if ((a.Owner == null) != (b.Owner == null)) return a.Owner == null;
            if (a.NextTickDamage != b.NextTickDamage) return a.NextTickDamage > b.NextTickDamage;
            return string.CompareOrdinal(a.Source.EffectId, b.Source.EffectId) < 0;
        }

        private readonly DotState poison = new DotState();
        private readonly DotState bleed = new DotState();

        private InfectionCystVisual cysts;
        public bool IsPoisoned => poison.HasActive();
        public bool IsBleeding => bleed.HasActive();
        internal bool HasPoisonAndBleedForHit(PeriodicStatus? periodicHit)
            => (periodicHit == PeriodicStatus.Poison || IsPoisoned)
                && (periodicHit == PeriodicStatus.Bleed || IsBleeding);
        public float GetPoisonTickDamage(HealthEffectSource source) => poison.DamageFor(source);
        public float GetBleedTickDamage(HealthEffectSource source) => bleed.DamageFor(source);

        internal PeriodicDamageCourse FindBleedForBonusTick(double now)
        {
            if (resumeWaitersReserved) return null;
            PeriodicDamageCourse strongest = null;
            double bestRate = 0d;
            foreach (var course in bleed.Courses)
            {
                if (!course.Valid || !course.IsActiveAt(now) || course.HasAddedTick) continue;
                double rate = course.Damage / course.Interval;
                if (strongest == null || rate > bestRate || (rate == bestRate && Earlier(course, strongest)))
                {
                    strongest = course;
                    bestRate = rate;
                }
            }
            return strongest;
        }

        internal bool TryAddBleedTick(PeriodicDamageCourse course, double now)
        {
            if (enemy == null || enemy.IsDead || enemy.IsRetiringLifetime || resumeWaitersReserved
                || !course.Valid || !course.IsActiveAt(now) || course.HasAddedTick || !bleed.Courses.Contains(course)) return false;
            course.AddBonusTick();
            return true;
        }

        internal PeriodicDamageCourse FindFutureBleedTick(double now)
        {
            if (resumeWaitersReserved) return null;
            PeriodicDamageCourse strongest = null;
            foreach (var course in bleed.Courses)
            {
                if (!course.Valid || !course.HasBaseTick || course.End <= now
                    || course.Next <= now + PeriodicDamageCourse.DeadlineTolerance) continue;
                if (strongest == null || course.NextTickDamage > strongest.NextTickDamage
                    || (course.NextTickDamage == strongest.NextTickDamage && Earlier(course, strongest)))
                    strongest = course;
            }
            return strongest;
        }

        internal bool TryAdvanceBleedTick(PeriodicDamageCourse course, double due, double now, out DamageResult hit)
        {
            hit = default;
            if (enemy == null || enemy.IsDead || resumeWaitersReserved || !course.Valid || !course.HasBaseTick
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

        internal bool ApplyItemDot(PeriodicStatus kind, double duration, double interval, float damage, StatusItemAcquisition owner, Vector3? origin = null)
            => RefreshDot(kind == PeriodicStatus.Poison ? poison : bleed, duration, interval, damage, owner.Source, owner, origin);

        // Report a transition only after settling due ticks and checking all active sources.
        private bool RefreshDot(DotState state, double duration, double interval, float damage,
            HealthEffectSource source, StatusItemAcquisition owner, Vector3? origin = null)
        {
            if (!(duration > 0 && interval > 0 && damage > 0) || !double.IsFinite(duration)
                || !double.IsFinite(interval) || !float.IsFinite(damage) || enemy == null || enemy.IsDead) return false;
            interval = Math.Max(.05d, interval);
            double now = Time.timeAsDouble;
            uint generation = enemy.SpawnGeneration, epoch = dotEpoch;
            // Settle all due periods, including the exact deadline, at their previous strength.
            if (!resumeWaitersReserved) AdvanceDots(now);
            if (enemy == null || enemy.IsDead || enemy.SpawnGeneration != generation || dotEpoch != epoch || owner?.Retired == true) return false;
            bool wasActive = state.HasActive();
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
            if (owner?.InfectionCysts == true) ShowCysts(course, origin);
            StartDotClock();
            RefreshStatusVisuals();
            return !wasActive && state.HasActive();
        }

        private void ShowCysts(PeriodicDamageCourse course, Vector3? origin)
        {
            if (cysts == null) cysts = InfectionCystVisual.Create(enemy);
            cysts.Show(course, origin);
        }

        private void StartDotClock()
        {
            if (dotClock == null && HasCourses && !resumeWaitersReserved && isActiveAndEnabled)
                dotClock = StartCoroutine(RunDotClock(dotEpoch));
        }

        private IEnumerator RunDotClock(uint epoch)
        {
            while (epoch == dotEpoch && HasCourses)
            {
                yield return null;
                if (epoch == dotEpoch) AdvanceDots(Time.timeAsDouble);
            }
            if (epoch == dotEpoch) dotClock = null;
        }

        private void AdvanceDots(double now)
        {
            if (processingDots || !HasCourses || Time.timeScale <= 0f || resumeWaitersReserved) return;
            if (enemy == null || enemy.IsDead)
            {
                ResetDots();
                RefreshStatusVisuals();
                return;
            }
            uint epoch = dotEpoch, generation = enemy.SpawnGeneration;
            processingDots = true;
            try
            {
                while (true)
                {
                    var venom = poison.NextDue(now);
                    var wound = bleed.NextDue(now);
                    if (venom == null && wound == null) break;
                    // An exact tie follows the same poison-before-bleed rule as a direct hit.
                    bool bleeding = venom == null || (wound != null && wound.Next < venom.Next);
                    var due = bleeding ? wound : venom;
                    bool cystTick = due.Owner?.InfectionCysts == true;
                    if (cystTick) cysts?.Rupture(due);
                    float amount = due.ClaimTick();
                    var hit = enemy.TryTakePeriodicDamage(amount, due.Source,
                        bleeding ? PeriodicStatus.Bleed : PeriodicStatus.Poison, customImpact: cystTick);
                    if (enemy == null || enemy.SpawnGeneration != generation || epoch != dotEpoch || enemy.IsDead) return;
                    if (hit.HitAccepted && hit.HpBlock == DamageBlockReason.None && due.Valid)
                    {
                        if (bleeding) statusVisualOverlay?.PulseBleed();
                        else if (!cystTick) statusVisualOverlay?.PulsePoison();
                    }
                    if (Time.timeScale <= 0f) return;
                }
                bool expired = ExpireCourses(poison, now);
                expired |= ExpireCourses(bleed, now);
                if (expired) RefreshStatusVisuals();
            }
            finally { processingDots = false; }
        }

        private bool ExpireCourses(DotState state, double now)
        {
            int previous = state.Courses.Count;
            for (int i = previous - 1; i >= 0; i--)
            {
                var course = state.Courses[i];
                if (course.Valid && course.IsActiveAt(now)) continue;
                state.Courses.RemoveAt(i);
                if (course.Owner?.InfectionCysts == true) cysts?.Hide(course);
                if (course.OwnsRemainder) enemy.Stats?.RemoveHealthEffectSource(course.Source);
            }
            return previous != state.Courses.Count;
        }

        internal void RemoveDot(PeriodicStatus kind, HealthEffectSource source)
        {
            var state = kind == PeriodicStatus.Poison ? poison : bleed;
            var course = state.Find(source);
            if (course == null) return;
            state.Courses.Remove(course);
            if (course.Owner?.InfectionCysts == true) cysts?.Hide(course);
            enemy?.Stats?.RemoveHealthEffectSource(source);
            RefreshStatusVisuals();
        }

        private void ResetDots()
        {
            ++dotEpoch;
            if (dotClock != null) StopCoroutine(dotClock);
            dotClock = null;
            cysts?.Hide();
            ClearCourses(poison);
            ClearCourses(bleed);
        }

        private void ClearCourses(DotState state)
        {
            foreach (var course in state.Courses) enemy?.Stats?.RemoveHealthEffectSource(course.Source);
            state.Courses.Clear();
        }

        private PeriodicDamageCourse[] CaptureDots(DotState state)
        {
            double now = Time.timeAsDouble;
            var saved = new List<PeriodicDamageCourse>(state.Courses.Count);
            foreach (var course in state.Courses)
                if (course.Valid) saved.Add(course.Shift(-now));
            return saved.ToArray();
        }

        private void RestoreDots(DotState state, PeriodicDamageCourse[] saved)
        {
            if (saved == null) return;
            foreach (var course in saved)
                if (course.Valid)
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
