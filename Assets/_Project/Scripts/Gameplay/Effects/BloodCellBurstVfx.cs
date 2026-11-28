using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    internal sealed class BloodCellBurstVfx : MonoBehaviour
    {
        private const string PoolKey = "Item.BloodCellBurst";
        private const float Duration = .22f;
        private static readonly Func<GameObject> Factory = Create;
        private static readonly Dictionary<EnemyController, BloodCellBurstVfx> playing = new();
        private static readonly Vector2[] velocities =
        {
            new(-4.8f, 1.05f), new(-3.4f, 2.7f), new(-1.2f, 4.4f), new(3.8f, 3.1f),
            new(4.9f, .75f), new(2.2f, -1.65f), new(-3.1f, -1.5f)
        };
        private static readonly Color32[] pigments =
        {
            new(255, 247, 241, 255), new(249, 211, 219, 255), new(255, 237, 228, 255)
        };
        private static uint sequence;
        private ParticleSystem drops;
        private RuntimePoolAutoReturn lifetime;
        private EnemyController target;
        private uint targetGeneration;
        private int impactFrame;

        internal static void Play(Vector3 impact, EnemyController primary, float radius)
        {
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera == null) return;
            BloodCellBurstVfx burst;
            if (primary != null && playing.TryGetValue(primary, out var active)
                && active.targetGeneration == primary.SpawnGeneration)
            {
                if (active.impactFrame == Time.frameCount) return;
                burst = active;
            }
            else
            {
                var root = RuntimePool.Acquire(PoolKey, Factory);
                if (root == null) return;
                burst = root.GetComponent<BloodCellBurstVfx>();
                burst.target = primary;
                if (primary != null)
                {
                    burst.targetGeneration = primary.SpawnGeneration;
                    playing[primary] = burst;
                }
            }
            burst.impactFrame = Time.frameCount;
            // Keep the contact position even if a lethal hit already returned the enemy to its pool.
            Vector3 bodyOffset = primary != null && primary.isActiveAndEnabled
                ? CombatHitGeometry.EnemyBodyBounds(primary).center - primary.transform.position
                : Vector3.up * .68f;
            burst.transform.SetPositionAndRotation(impact + bodyOffset, camera.transform.rotation);
            burst.Emit(Mathf.Clamp(radius * .5f, .55f, 1.3f));
        }

        private void OnDisable()
        {
            if (!ReferenceEquals(target, null) && playing.TryGetValue(target, out var current) && current == this)
                playing.Remove(target);
            target = null;
        }

        private static GameObject Create()
        {
            var root = new GameObject("ExplosiveBloodCellFx");
            root.SetActive(false);
            var burst = root.AddComponent<BloodCellBurstVfx>();
            burst.drops = root.AddComponent<ParticleSystem>();
            burst.lifetime = RuntimePool.EnsureAutoReturn(root);

            var main = burst.drops.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = Duration;
            main.maxParticles = velocities.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSize3D = true;
            main.startSpeed = 0;
            var emission = burst.drops.emission;
            emission.enabled = false;
            var shape = burst.drops.shape;
            shape.enabled = false;
            var gravity = burst.drops.forceOverLifetime;
            gravity.enabled = true;
            gravity.space = ParticleSystemSimulationSpace.Local;
            gravity.y = -18f;
            var size = burst.drops.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new(0, .75f), new(.48f, 1f), new(1, .15f)));
            size.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new(0, 1f), new(.42f, .8f), new(1, .12f)));
            size.z = 1f;

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.sortingOrder = 5100;
            renderer.sharedMaterial = CombatVfxResources.GetBloodCellBurstMaterial();
            return root;
        }

        private void Emit(float scale)
        {
            uint variant = unchecked(sequence++);
            float mirror = (variant & 1) == 0 ? 1f : -1f;
            var turn = Quaternion.Euler(0, 0, ((int)(variant % 5) - 2) * 11f);
            drops.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            drops.Play(false);
            for (int i = 0; i < velocities.Length; i++)
            {
                Vector2 seed = velocities[i];
                Vector3 velocity = turn * new Vector3(seed.x * mirror, seed.y, 0);
                // The droplet's rounded head points down in its texture.
                float angle = Mathf.Atan2(-velocity.x, -velocity.y) * Mathf.Rad2Deg;
                bool large = i == 0 || i == 3 || i == 6;
                var drop = new ParticleSystem.EmitParams {
                    position = velocity.normalized * (.14f * scale),
                    velocity = velocity * scale,
                    rotation = angle,
                    startSize3D = (large ? new Vector3(.34f, .61f, 1) : new Vector3(.22f, .30f, 1)) * scale,
                    startLifetime = Duration - .018f * (i % 3),
                    startColor = pigments[i % pigments.Length]
                };
                drops.Emit(drop, 1);
            }
            lifetime.Schedule(Duration);
        }
    }
}
