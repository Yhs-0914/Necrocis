using System;
using UnityEngine;
namespace Necrocis
{
    public sealed class EnemyStatusRuntimeSnapshot
    {
        public float Stun,Vulnerability,VulnerabilityRatio;
        internal EnemyStatusEffectController.SlowCourse[] Slows;
        internal PeriodicDamageCourse[] Poisons;
        internal PeriodicDamageCourse[] Bleeds;
    }
    public partial class EnemyStatusEffectController
    {
        public EnemyStatusRuntimeSnapshot CaptureSuspension()
        {
            float now=Time.time;
            return new EnemyStatusRuntimeSnapshot{
                Stun=stunEndTime-now,Vulnerability=vulnerabilityEndTime-now,VulnerabilityRatio=damageTakenIncreaseRatio,
                Slows=CaptureSlows(),
                Poisons=CaptureDots(poison), Bleeds=CaptureDots(bleed)};
        }
        public void RestoreSuspension(EnemyStatusRuntimeSnapshot state)
        {
            if(state==null)throw new ArgumentNullException(nameof(state));
            uint restoringGeneration=enemy.SpawnGeneration;
            ResetEffects();
            if(enemy==null||enemy.SpawnGeneration!=restoringGeneration)return;
            float now=Time.time;
            stunEndTime=now+state.Stun;vulnerabilityEndTime=now+state.Vulnerability;damageTakenIncreaseRatio=state.VulnerabilityRatio;
            resumeWaitersReserved=true;
            RestoreSlows(state.Slows);
            if(enemy==null||enemy.SpawnGeneration!=restoringGeneration)return;
            RestoreDots(poison, state.Poisons);
            RestoreDots(bleed, state.Bleeds);
            RefreshStatusVisuals();
        }
        internal void RefreshPreparedStatuses()
        {
            if (!resumeWaitersReserved) return;
            poison.Courses.RemoveAll(course => !course.Valid);
            bleed.Courses.RemoveAll(course => !course.Valid);
            if (slows.Count > 0) ReconcileSlows(Time.timeAsDouble);
            else RefreshStatusVisuals();
        }

        public void ResumeSuspensionRoutines(EnemyStatusRuntimeSnapshot state)
        {
            if (!resumeWaitersReserved) return; // Reset/reconfigure during activation owns its new routines.
            resumeWaitersReserved=false;
            foreach (var course in poison.Courses)
                if (course.Valid && course.Owner?.InfectionCysts == true && course.HasScheduledTick)
                    ShowCysts(course, null);
            StartDotClock(poison);
            StartDotClock(bleed);
            StartSlowClock();
        }
    }
}
