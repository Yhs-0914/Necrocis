using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    public partial class PlayerAttack
    {
        // A damage pulse and a basic-attack notification have separate clocks.
        // Stopping a channel keeps cooldown history, so repeated presses cannot add free hits.
        // A beam has three damage pulses per W interval. Share one on-hit
        // budget between these pulses, as with a multi-projectile volley.
        private CombatLinkItems.BasicAttack sustainedLinks;
        private bool sustainedBeamActive;
        private bool sustainedNeedsRelease;
        private bool renderingSustainedPulse;
        private int sustainedSceneHandle;
        private int sustainedVisualCursor;
        private float sustainedAccuracyAngle;
        private float sustainedPowerWidth = 1f;
        private double lastSustainedPulseTime;
        internal double? LastActiveChannelPulse => sustainedBeamActive ? lastSustainedPulseTime : null;
        private double lastBasicAttackEventTime = double.NegativeInfinity;
        private readonly List<PlayerBeamVisual> sustainedVisuals = new List<PlayerBeamVisual>(5);

        private void TickSustainedBeam(double now, float basicInterval)
        {
            bool drewPulse = false;
            double pulseInterval = basicInterval / (double)BeamItemCatalog.DamagePeriodsPerBasicAttack;
            if (!sustainedBeamActive)
            {
                if (now + 0.000001 < lastAttackTime + pulseInterval) return;
                sustainedBeamActive = true;
                sustainedSceneHandle = SceneManager.GetActiveScene().handle;
                lastSustainedPulseTime = now;
                playerController.UpdateBeamChannelPose();
                FireSustainedPulse(now, basicInterval);
                drewPulse = true;
            }
            else
            {
                playerController.UpdateBeamChannelPose();
                // Retain overdue periods instead of silently discarding them at a slow frame.
                // Bound work per Update; any remaining debt belongs only to this live channel.
                for (int processed = 0; processed < 64 && sustainedBeamActive; processed++)
                {
                    basicInterval = PlayerCombatCalculator.GetBasicAttackCooldown(attackCooldown, playerController.Stats)
                        * itemEffects.GetAttackCooldownMultiplier();
                    pulseInterval = basicInterval / (double)BeamItemCatalog.DamagePeriodsPerBasicAttack;
                    double due = lastSustainedPulseTime + pulseInterval;
                    if (due > now + 0.000001) break;
                    // A zero configured cooldown still has at most one pulse per frame.
                    lastSustainedPulseTime = pulseInterval > 0 ? due : now;
                    FireSustainedPulse(lastSustainedPulseTime, basicInterval);
                    drewPulse = true;
                    if (pulseInterval <= 0) break;
                }
            }
            // Preserve the actual hit line on pulse frames even when that hit retires its target.
            if (!drewPulse) RefreshSustainedBeamVisuals();
        }

        private void FireSustainedPulse(double scheduledTime, float basicInterval)
        {
            if (!CanKeepSustainedBeam()) { StopSustainedBeam(requireRelease: true); return; }
            bool notify = scheduledTime + 0.000001 >= lastBasicAttackEventTime + basicInterval;
            lastAttackTime = Time.timeAsDouble;
            sustainedVisualCursor = 0;
            renderingSustainedPulse = true;
            try { PerformRangedAttack(notify, scheduledTime); }
            finally { renderingSustainedPulse = false; }
            if (!CanKeepSustainedBeam()) StopSustainedBeam(requireRelease: true);
            else TrimSustainedVisuals(sustainedVisualCursor);
        }

        private bool CanKeepSustainedBeam()
            => sustainedBeamActive && isActiveAndEnabled && HasItemEffects && itemEffects.HasBeamOrgan
                && playerController != null && !playerController.IsDead && playerController.Stats != null
                && !playerController.Stats.IsDead && !playerController.IsBossDisplaced
                && !playerController.MovementExecutions.BlocksOrdinaryInput && Time.timeScale > Mathf.Epsilon
                && InputManager.ExistingInstance != null && InputManager.ExistingInstance.Gameplay.CanReadGameplay
                && sustainedSceneHandle == SceneManager.GetActiveScene().handle;

        private void RefreshSustainedBeamVisuals()
        {
            if (!CanKeepSustainedBeam()) { StopSustainedBeam(); return; }
            float range = PlayerCombatCalculator.GetBasicAttackRange(projectileRange, playerController.Stats) * itemEffects.GetRangeMultiplier();
            Vector3 facing = GetAttackDirection();
            Vector3? mouth = CurrentBeamMuzzle();
            Vector3 direction = ResolveBeamAxis(facing, range, sustainedAccuracyAngle, mouth);
            int count = itemEffects.GetForwardProjectileCount();
            float spread = itemEffects.GetSpreadAngleForCount(count);
            int visualTier = itemEffects.CaptureBeamProfile().VisualTier;
            int index = 0;
            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) * .5f) * spread;
                RefreshSustainedLine(index++, Quaternion.Euler(0, angle, 0) * direction, range, visualTier, mouth);
            }
            if (itemEffects.HasLaryngealNerve) RefreshSustainedLine(index++, RearBeamDirection(facing, direction), range, visualTier, null);
            TrimSustainedVisuals(index);
        }

        private void RefreshSustainedLine(int index, Vector3 direction, float range, int visualTier, Vector3? mouth)
        {
            Vector3 forward = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            GetBeamSegment(forward, range, mouth, out Vector3 start, out Vector3 end);
            float radius = itemEffects.BeamRadius * sustainedPowerWidth;
            ShowSustainedBeamLine(index, start, end, radius, visualTier, false);
        }

        private Vector3 RearBeamDirection(Vector3 facing, Vector3 forwardAxis) =>
            HasItemEffects && itemEffects.HasHomingCell ? -forwardAxis : -facing;

        private Vector3 BeamOrigin() => GetConfiguredSpawnPosition(Vector3.zero) + Vector3.up * beamHeightOffset;

        private Vector3? CurrentBeamMuzzle()
        {
            // A separately authored emitter takes precedence over the character's body socket.
            if (firePoint != null && firePoint != transform) return null;
            return RangedMuzzleSockets.TryGetWorldPosition(playerController.AuthoredSpriteRenderer, out var socket)
                ? socket : (Vector3?)null;
        }

        private void GetBeamSegment(Vector3 forward, float range, Vector3? muzzle, out Vector3 start, out Vector3 end)
        {
            start = muzzle ?? (BeamOrigin() + forward * projectileSpawnOffset);
            end = start + forward * Mathf.Max(.5f, range);
        }

        private void ShowSustainedBeamLine(int index, Vector3 start, Vector3 end, float radius, int tier, bool pulse)
        {
            while (sustainedVisuals.Count <= index) sustainedVisuals.Add(null);
            var visual = sustainedVisuals[index];
            if (visual == null || !visual.gameObject.activeSelf)
            {
                GameObject fx = RuntimePool.Acquire(BeamVisualPoolName, CreateBeamVisualFunc);
                if (fx == null || !fx.TryGetComponent(out visual)) { RuntimePool.Release(fx); return; }
                sustainedVisuals[index] = visual;
            }
            visual.ShowContinuous(start, end, radius, GetBeamMaterial(), tier, pulse);
        }

        private void TrimSustainedVisuals(int count)
        {
            for (int i = sustainedVisuals.Count - 1; i >= count; i--)
            {
                var visual = sustainedVisuals[i];
                if (visual != null && visual.gameObject.activeSelf) RuntimePool.Release(visual.gameObject);
                sustainedVisuals.RemoveAt(i);
            }
        }

        private void StopSustainedBeam(bool requireRelease = false)
        {
            if (sustainedBeamActive && playerController != null) playerController.EndBeamChannelPose(requireRelease);
            sustainedBeamActive = false;
            sustainedLinks = null;
            sustainedPowerWidth = 1f;
            sustainedNeedsRelease |= requireRelease;
            TrimSustainedVisuals(0);
        }
    }
}
