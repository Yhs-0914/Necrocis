using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Necrocis
{
    // Airborne grains and loose husks share a pooled mesh; a lethal tick can finish scattering at its impact position.
    internal sealed class InfectionPowder : MonoBehaviour
    {
        private const float SpreadLifetime = .80f, BurstLifetime = .37f;
        private static readonly Color32 Ivory = new(255, 244, 202, 255), Gold = new(228, 178, 96, 255),
                                        Ochre = new(160, 116, 66, 255), Shell = new(110, 78, 55, 255);
        private static readonly Func<GameObject> Factory = Create;
        private readonly List<Vector3> vertices = new(256);
        private readonly List<Color32> colors = new(256);
        private readonly List<int> triangles = new(384);
        private struct Grain
        {
            public float Delay, Duration, Bend, Height, Phase, Size;
            public Vector2 Offset;
        }
        private readonly Grain[] grains = new Grain[18];
        private Mesh mesh;
        private MeshRenderer surface;
        private EnemyController target;
        private uint generation;
        private StatusItemAcquisition owner;
        private double born;
        private bool bursting;

        internal static void Spread(Vector3 origin, EnemyController enemy, StatusItemAcquisition token)
        {
            var body = enemy.StatusBody;
            var dust = Acquire(origin, token, false, body != null ? body.sortingLayerID : 0,
                               (body != null ? body.sortingOrder : 5000) + 10);
            dust.target = enemy;
            dust.generation = enemy.SpawnGeneration;
            dust.Draw();
        }

        internal static void Burst(Vector3 point, StatusItemAcquisition token, int layer, int order)
        {
            var dust = Acquire(point, token, true, layer, order);
            dust.Draw();
        }

        private static InfectionPowder Acquire(Vector3 origin, StatusItemAcquisition token, bool burst, int layer,
                                               int order)
        {
            var dust = RuntimePool.Acquire("PlayerItem.InfectionPowder", Factory).GetComponent<InfectionPowder>();
            dust.transform.position = origin;
            dust.owner = token;
            dust.born = Time.timeAsDouble;
            dust.bursting = burst;
            dust.surface.sortingLayerID = layer;
            dust.surface.sortingOrder = order;
            dust.gameObject.name = burst ? "InfectionCystBurst" : "InfectionPowderFlight";
            dust.SeedGrains();
            return dust;
        }

        private static GameObject Create()
        {
            var obj = new GameObject("InfectionPowder", typeof(MeshFilter), typeof(MeshRenderer));
            var dust = obj.AddComponent<InfectionPowder>();
            dust.mesh = new Mesh { name = "Infection grains" };
            dust.mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = dust.mesh;
            dust.surface = obj.GetComponent<MeshRenderer>();
            dust.surface.sharedMaterial = CombatVfxResources.GetLineMaterial();
            dust.surface.shadowCastingMode = ShadowCastingMode.Off;
            dust.surface.receiveShadows = false;
            dust.surface.enabled = false;
            return obj;
        }

        private void SeedGrains()
        {
            uint seed = unchecked((uint)(GetInstanceID() * 397 + Time.frameCount));
            float Unit()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return (seed >> 8) / 16777216f;
            }
            for (int i = 0; i < grains.Length; i++)
            {
                float angle = (i + Unit() * .8f) * (2f * Mathf.PI / grains.Length);
                grains[i] =
                    new Grain { Delay = Unit() * .09f,
                                Duration = .38f + Unit() * .30f,
                                Bend = (Unit() - .5f) * .90f,
                                Height = .32f + Unit() * .67f,
                                Phase = Unit() * 6.28f,
                                Size = .016f + Unit() * .020f,
                                Offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (.28f + .36f * Unit()) };
            }
        }

        private void LateUpdate() => Draw();

        private void Draw()
        {
            float age = (float)(Time.timeAsDouble - born);
            if (owner == null || owner.Retired || age >= (bursting ? BurstLifetime : SpreadLifetime) ||
                (!bursting && (target == null || target.IsDead || target.SpawnGeneration != generation ||
                               !target.gameObject.activeInHierarchy)))
            {
                RuntimePool.Release(gameObject);
                return;
            }
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera == null)
                return;
            transform.rotation = camera.transform.rotation;
            Vector3 end = bursting ? Vector3.zero
                                   : transform.InverseTransformPoint(InfectionCystVisual.BodyCenter(target, out _));
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
            float phase = Mathf.Clamp01(age / BurstLifetime);
            if (bursting && phase < .31f)
            {
                float radius = .15f * (1f - phase / .31f);
                Diamond(Vector3.zero, radius, .032f, Ivory);
                Diamond(Vector3.zero, .032f, radius, Ivory);
            }
            for (int i = 0; i < grains.Length; i++)
            {
                var g = grains[i];
                Vector3 pos;
                float size = g.Size;
                if (bursting)
                {
                    pos = (Vector3)(g.Offset * Mathf.Sqrt(phase)) +
                          Vector3.up * (.17f * Mathf.Sin(phase * Mathf.PI) - .18f * phase * phase);
                    size *= 1f - phase;
                }
                else
                {
                    float u = (age - g.Delay) / g.Duration;
                    if (u <= 0 || u >= 1)
                        continue;
                    float arc = Mathf.Sin(Mathf.PI * u);
                    // A handful of grains lift off the corpse; the rest drift onto the selected body.
                    pos = i < 4 ? (Vector3)(g.Offset * u) + Vector3.up * (.24f * arc)
                                : (end + (Vector3)g.Offset * .20f) * Mathf.SmoothStep(0f, 1f, u) +
                                      Vector3.right * ((g.Bend + .075f * Mathf.Sin(6.28f * u + g.Phase)) * arc) +
                                      Vector3.up * (g.Height * arc);
                    size *= Mathf.Min(1f, 5f * (1f - u));
                }
                if (i % 4 == 0)
                {
                    Diamond(pos, size * 1.9f, size, Shell);
                    Diamond(pos + Vector3.up * size * .5f, size * 1.55f, size * .68f, Ivory);
                }
                else
                    Diamond(pos, size, size * (i % 3 == 0 ? .56f : .96f),
                            i % 3 == 0   ? Ochre
                            : i % 3 == 1 ? Gold
                                         : Ivory);
            }
            surface.enabled = vertices.Count > 0;
            if (!surface.enabled)
                return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
        }

        private void Diamond(Vector3 p, float w, float h, Color32 color)
        {
            int at = vertices.Count;
            vertices.Add(p - Vector3.right * w);
            vertices.Add(p + Vector3.up * h);
            vertices.Add(p + Vector3.right * w);
            vertices.Add(p - Vector3.up * h);
            for (int i = 0; i < 4; i++)
                colors.Add(color);
            triangles.Add(at);
            triangles.Add(at + 1);
            triangles.Add(at + 2);
            triangles.Add(at);
            triangles.Add(at + 2);
            triangles.Add(at + 3);
        }

        private void OnDisable()
        {
            if (surface != null)
                surface.enabled = false;
            target = null;
            owner = null;
        }
        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
