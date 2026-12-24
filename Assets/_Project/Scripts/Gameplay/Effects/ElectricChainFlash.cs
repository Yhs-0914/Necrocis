using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Necrocis
{
    internal sealed class ElectricChainFlash : MonoBehaviour
    {
        internal struct Contact
        {
            private readonly EnemyController enemy;
            private readonly uint generation;
            private Vector3 position;

            internal Contact(EnemyController target)
            {
                enemy = target;
                generation = target.SpawnGeneration;
                position = BodyCenter(target);
            }

            // Keep the last visible contact when a victim dies or the pool recycles its body.
            internal Vector3 Resolve()
            {
                if (enemy != null && enemy.SpawnGeneration == generation && enemy.gameObject.activeInHierarchy && !enemy.IsDead)
                    position = BodyCenter(enemy);
                return position;
            }

            private static Vector3 BodyCenter(EnemyController target)
            {
                var body = target.StatusBody;
                if (body == null || body.sprite == null) return target.transform.position + Vector3.up * .45f;
                var center = EnemyStatusSpriteBounds.Get(body.sprite).center;
                if (body.flipX) center.x = -center.x;
                if (body.flipY) center.y = -center.y;
                return body.transform.TransformPoint(center);
            }
        }

        private const float Windup = .065f, HopInterval = .071f;
        private const float Travel = .022f, ArcLife = .139f, SparkLife = .15f;
        private static readonly Color32 Rim = new(48, 41, 88, 255), Fringe = new(64, 118, 221, 255),
            Cyan = new(98, 220, 255, 255), White = new(244, 255, 255, 255), SparkTip = new(221, 252, 255, 255);
        private static readonly Func<GameObject> Factory = Create;
        private readonly List<Vector3> vertices = new(1024);
        private readonly List<Color32> colors = new(1024);
        private readonly List<int> indices = new(1536);
        private readonly Vector2[] bends = new Vector2[36];
        private readonly Vector3[] path = new Vector3[36];
        private readonly Vector2[] sparks = new Vector2[7];
        private Mesh mesh;
        private MeshRenderer surface;
        private Contact source, target;
        private ItemKillEffectState state;
        private uint version;
        private int hop, pointCount;
        private double starts;

        internal static void Play(Contact from, Contact to, int hopIndex, ItemKillEffectState owner)
        {
            var obj = RuntimePool.Acquire("PlayerItem.ElectricChainFlash", Factory);
            var flash = obj.GetComponent<ElectricChainFlash>();
            flash.source = from;
            flash.target = to;
            flash.state = owner;
            flash.version = owner.electricChainLifetimeVersion;
            flash.hop = hopIndex;
            flash.starts = Time.timeAsDouble + Windup + hopIndex * HopInterval;
            flash.BuildShape(Vector3.Distance(from.Resolve(), to.Resolve()), hopIndex);
            flash.Draw();
        }

        private static GameObject Create()
        {
            var obj = new GameObject("ElectricChainFlash", typeof(MeshFilter), typeof(MeshRenderer));
            var flash = obj.AddComponent<ElectricChainFlash>();
            flash.mesh = new Mesh { name = "Electric discharge" };
            flash.mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = flash.mesh;
            flash.surface = obj.GetComponent<MeshRenderer>();
            flash.surface.sharedMaterial = CombatVfxResources.GetLineMaterial();
            flash.surface.shadowCastingMode = ShadowCastingMode.Off;
            flash.surface.receiveShadows = false;
            flash.surface.sortingOrder = 5230;
            flash.surface.enabled = false;
            return obj;
        }

        private void BuildShape(float length, int hopIndex)
        {
            // Stable per flash; visual variation must never advance gameplay's random stream.
            uint seed = unchecked((uint)(Time.frameCount * 397 + hopIndex * 997 + 17));
            float Next()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return (seed >> 8) / 16777216f;
            }
            int sections = Mathf.Clamp(Mathf.RoundToInt(length / .26f), 5, 24);
            pointCount = 0;
            bends[pointCount++] = Vector2.zero;
            for (int i = 1; i < sections; i++)
            {
                float t = (i + (Next() - .5f) * .48f) / sections;
                float offset = (i % 2 == 0 ? -1f : 1f) * (.35f + Next() * .65f) * Mathf.Sin(t * Mathf.PI);
                bends[pointCount++] = new Vector2(t, offset);
                if (i % 4 == 2) bends[pointCount++] = new Vector2(t - .22f / sections, offset * .32f);
            }
            bends[pointCount++] = Vector2.right;
            for (int i = 0; i < sparks.Length; i++)
            {
                float angle = (i + Next() * .65f) * (2f * Mathf.PI / sparks.Length);
                sparks[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Lerp(.16f, .38f, Next());
            }
        }

        private void LateUpdate() => Draw();

        private void Draw()
        {
            float age = (float)(Time.timeAsDouble - starts);
            if (state == null || version != state.electricChainLifetimeVersion || age >= Travel + SparkLife)
            {
                RuntimePool.Release(gameObject);
                return;
            }
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera == null) return;
            transform.SetPositionAndRotation(source.Resolve(), camera.transform.rotation);
            Vector3 end = transform.InverseTransformPoint(target.Resolve());
            vertices.Clear(); colors.Clear(); indices.Clear();

            if (hop == 0 && age < .085f) Burst(Vector3.zero, (age + .025f) / .11f, .58f);
            if (age >= 0 && age < ArcLife) Arc(end, age);
            Burst(end, (age - Travel) / SparkLife, hop == 2 ? 1f : .83f);

            surface.enabled = vertices.Count != 0;
            if (!surface.enabled) return;
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0, true);
        }

        private void Arc(Vector3 end, float age)
        {
            Vector3 side = new Vector3(-end.y, end.x, 0).normalized;
            float amplitude = Mathf.Min(.15f, new Vector2(end.x, end.y).magnitude * .10f);
            for (int i = 0; i < pointCount; i++)
                path[i] = end * bends[i].x + side * (amplitude * bends[i].y);
            float head = Mathf.Clamp01(age / Travel) * (pointCount - 1);
            float tail = Mathf.Clamp01((age - .085f) / .09f) * (pointCount - 1);
            float strength = 1f - Mathf.Clamp01((age - .042f) / (ArcLife - .042f));
            Stroke(tail, head, .125f, Rim, strength * .72f);
            Stroke(tail, head, .083f, Fringe, strength);
            Stroke(tail, head, .049f, Cyan, strength);
            Stroke(tail, head, age < .055f ? .027f : .014f, White, strength);

            for (int i = 1; i <= 2; i++)
            {
                int k = (pointCount - 1) * i / 3;
                if (k < tail || k > head) continue;
                Vector3 branch = end.normalized * Mathf.Min(.23f, end.magnitude * .20f)
                    + side * ((i == 1 ? 1 : -1) * amplitude * 1.8f);
                Vector3 p = path[k], tip = p + branch * strength;
                Vector3 elbow = Vector3.Lerp(p, tip, .55f) - side * amplitude * .4f;
                Strip(p, elbow, .026f, Cyan, strength);
                Strip(elbow, tip, .012f, White, strength);
            }
        }

        private void Stroke(float tail, float head, float width, Color32 color, float opacity)
        {
            for (int i = Mathf.FloorToInt(tail); i < Mathf.CeilToInt(head); i++)
            {
                Vector3 a = path[i], b = path[i + 1];
                Strip(Vector3.Lerp(a, b, tail - i), Vector3.Lerp(a, b, head - i), width, color, opacity);
            }
        }

        private void Burst(Vector3 center, float phase, float size)
        {
            if (phase < 0 || phase >= 1) return;
            float fade = 1f - phase;
            float radius = (.035f + .15f * Mathf.Exp(-phase * 8f)) * size;
            for (int i = 0; i < 4; i++)
            {
                Vector3 direction = i % 2 == 0 ? Vector3.right : Vector3.up;
                if (i >= 2) direction = -direction;
                Vector3 side = new Vector3(-direction.y, direction.x, 0) * radius * .21f;
                Quad(center - side, center + direction * radius, center + side, center, White, fade);
            }
            foreach (Vector3 direction in sparks)
            {
                Vector3 tip = center + direction * ((.18f + Mathf.Sqrt(phase)) * size);
                Vector3 tail = tip - direction.normalized * (.025f + .085f * fade) * size;
                Strip(tail, tip, .025f * fade, Cyan, fade);
                Strip(tip, tip + direction.normalized * .024f, .014f, SparkTip, fade);
            }
        }

        private void Strip(Vector3 a, Vector3 b, float width, Color32 color, float opacity)
        {
            Vector3 delta = b - a;
            Vector3 side = new Vector3(-delta.y, delta.x, 0).normalized * (width * .5f);
            Quad(a - side, a + side, b + side, b - side, color, opacity);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, float opacity)
        {
            int at = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            color.a = (byte)(255 * Mathf.Clamp01(opacity));
            for (int i = 0; i < 4; i++) colors.Add(color);
            indices.Add(at); indices.Add(at + 1); indices.Add(at + 2);
            indices.Add(at); indices.Add(at + 2); indices.Add(at + 3);
        }

        private void OnDisable()
        {
            if (surface != null) surface.enabled = false;
            source = default; target = default; state = null;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
