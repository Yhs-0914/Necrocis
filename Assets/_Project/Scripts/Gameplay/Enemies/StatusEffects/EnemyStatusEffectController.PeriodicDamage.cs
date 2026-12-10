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
        public bool HasScheduledTick => Next <= End + DeadlineTolerance;
        public bool Valid => Owner == null || !Owner.Retired;

        private double lockedThrough = double.NegativeInfinity;
        private double restartAt = double.NegativeInfinity;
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

        public float ClaimTick()
        {
            bool locked = Next <= lockedThrough;
            float amount = locked ? lockedDamage : Damage;
            Next += locked ? lockedInterval : Interval;
            if (locked && Next > lockedThrough) Next = Math.Max(Next, restartAt);
            return amount;
        }

        public PeriodicDamageCourse Shift(double offset) => new PeriodicDamageCourse
        {
            Source = Source, Owner = Owner, End = End + offset, Next = Next + offset,
            Interval = Interval, Damage = Damage, lockedThrough = lockedThrough + offset,
            restartAt = restartAt + offset, lockedDamage = lockedDamage, lockedInterval = lockedInterval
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

            public bool HasActive(bool includeCysts = true)
            {
                double now = Time.timeAsDouble;
                foreach (var course in Courses)
                    if (course.Valid && now < course.End && (includeCysts || course.Owner?.InfectionCysts != true)) return true;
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
                return course != null && course.Valid && Time.timeAsDouble < course.End ? course.Damage : 0f;
            }
        }

        private readonly DotState poison = new DotState();
        private readonly DotState bleed = new DotState();

        private InfectionCystVisual cysts;
        public bool IsPoisoned => poison.HasActive();
        public bool IsBleeding => bleed.HasActive();
        public float GetPoisonTickDamage(HealthEffectSource source) => poison.DamageFor(source);
        public float GetBleedTickDamage(HealthEffectSource source) => bleed.DamageFor(source);

        public void ApplyPoison(float duration, float interval, float damage)
            => ApplyPoison(duration, interval, damage, LegacySource("legacy-poison"));
        public void ApplyPoison(float duration, float interval, float damage, HealthEffectSource source)
            => RefreshDot(poison, duration, interval, damage, source, null);
        public void ApplyBleed(float duration, float tickInterval, float tickDamage)
            => ApplyBleed(duration, tickInterval, tickDamage, LegacySource("legacy-bleed"));
        public void ApplyBleed(float duration, float tickInterval, float tickDamage, HealthEffectSource source)
            => RefreshDot(bleed, duration, tickInterval, tickDamage, source, null);

        private HealthEffectSource LegacySource(string id) => enemy != null
            ? enemy.GetHealthEffectSource(id) : HealthEffectSource.ForOwner(this, id);

        internal void ApplyItemDot(PeriodicStatus kind, double duration, double interval, float damage, StatusItemAcquisition owner, Vector3? origin = null)
            => RefreshDot(kind == PeriodicStatus.Poison ? poison : bleed, duration, interval, damage, owner.Source, owner, origin);

        private void RefreshDot(DotState state, double duration, double interval, float damage,
            HealthEffectSource source, StatusItemAcquisition owner, Vector3? origin = null)
        {
            if (!(duration > 0 && interval > 0 && damage > 0) || !double.IsFinite(duration)
                || !double.IsFinite(interval) || !float.IsFinite(damage) || enemy == null || enemy.IsDead) return;
            interval = Math.Max(.05d, interval);
            double now = Time.timeAsDouble;
            uint generation = enemy.SpawnGeneration, epoch = state.Epoch;
            // Settle all due periods, including the exact deadline, at their previous strength.
            if (!resumeWaitersReserved) AdvanceDot(state, now);
            if (enemy == null || enemy.IsDead || enemy.SpawnGeneration != generation || state.Epoch != epoch || owner?.Retired == true) return;
            var course = state.Find(source);
            if (course != null && now >= course.End && !course.HasScheduledTick)
            {
                // Reapplication from a damage callback on the final tick starts a fresh course.
                state.Courses.Remove(course);
                if (course.Owner == null) enemy.Stats?.RemoveHealthEffectSource(course.Source);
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
            StartDotClock(state);
            RefreshStatusVisuals();
        }

        private void ShowCysts(PeriodicDamageCourse course, Vector3? origin)
        {
            if (cysts == null) cysts = InfectionCystVisual.Create(enemy);
            cysts.Show(course, origin);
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
                    bool cystTick = due.Owner?.InfectionCysts == true;
                    if (cystTick) cysts?.Rupture(due);
                    float amount = due.ClaimTick();
                    var hit = cystTick ? enemy.TakeDamageWithCustomImpact(amount, due.Source) : enemy.TryTakeDamage(amount, due.Source);
                    if (enemy == null || enemy.SpawnGeneration != generation || epoch != state.Epoch || enemy.IsDead) return;
                    if (hit.HitAccepted && hit.HpBlock == DamageBlockReason.None && due.Valid)
                    {
                        if (state == bleed) statusVisualOverlay?.PulseBleed();
                        else if (!cystTick) statusVisualOverlay?.PulsePoison();
                    }
                    if (Time.timeScale <= 0f) return;
                }
                for (int i = state.Courses.Count - 1; i >= 0; i--)
                {
                    var course = state.Courses[i];
                    if (course.Valid && now < course.End) continue;
                    state.Courses.RemoveAt(i);
                    if (course.Owner?.InfectionCysts == true) cysts?.Hide(course);
                    if (course.Owner == null) enemy.Stats?.RemoveHealthEffectSource(course.Source);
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
            if (course.Owner?.InfectionCysts == true) cysts?.Hide(course);
            enemy?.Stats?.RemoveHealthEffectSource(source);
            RefreshStatusVisuals();
        }

        private void ResetDot(DotState state)
        {
            if (state == poison) cysts?.Hide();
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
            foreach (var course in state.Courses) if (course.Valid) saved.Add(course.Shift(-now));
            return saved.ToArray();
        }

        private void RestoreDots(DotState state, PeriodicDamageCourse[] saved)
        {
            if (saved == null) return;
            foreach (var course in saved) if (course.Valid) state.Courses.Add(course.Shift(Time.timeAsDouble));
        }
    }
}
