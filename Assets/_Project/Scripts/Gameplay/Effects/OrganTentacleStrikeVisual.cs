using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Necrocis
{
    internal sealed class OrganTentacleStrikeVisual : MonoBehaviour
    {
        private const int Segments = 10;
        private const float Rise = .11f, Hold = .045f, Retract = .18f;
        private static readonly Func<GameObject> Factory = Create;
        private readonly Vector3[] vertices = new Vector3[(Segments + 1) * 2];
        private readonly Vector2[] uv = new Vector2[(Segments + 1) * 2];
        private List<OrganTentacleStrikeVisual> active;
        private Mesh mesh;
        private MeshRenderer surface;
        private float height, bend;
        private double started;

        internal static void Play(EnemyController enemy, List<OrganTentacleStrikeVisual> strikes)
        {
            var obj = RuntimePool.Acquire("PlayerItem.GroundTentacle", Factory);
            var visual = obj.GetComponent<OrganTentacleStrikeVisual>();
            var body = enemy.StatusBody;
            var camera = DontStarveCamera.GetActiveCamera();
            Vector3 view = camera != null ? camera.transform.forward : Vector3.forward;
            Vector3 heading = Vector3.ProjectOnPlane(view, Vector3.up);
            Vector3 ground = enemy.transform.position;
            ground.y = GroundHeight(enemy, ground, ground.y);

            float drawnHeight = 1f;
            if (body != null && body.sprite != null)
            {
                var bounds = EnemyStatusSpriteBounds.Get(body.sprite);
                drawnHeight = body.transform.TransformVector(Vector3.up * bounds.size.y).magnitude;
                // A centered billboard pivot can project above the feet. Place its visible sole on the floor.
                if (Mathf.Abs(view.y) > .1f && Mathf.Abs(ground.y - enemy.transform.position.y) < .25f)
                {
                    var foot = body.transform.TransformPoint(new Vector3(body.flipX ? -bounds.center.x : bounds.center.x,
                        body.flipY ? -bounds.max.y : bounds.min.y, 0));
                    var sole = foot + view * ((ground.y - foot.y) / view.y);
                    float y = GroundHeight(enemy, sole, ground.y);
                    if (Mathf.Abs(y - ground.y) < .05f) ground = new Vector3(sole.x, y, sole.z);
                }
            }

            obj.transform.SetPositionAndRotation(ground, heading.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(heading) : Quaternion.identity);
            visual.surface.sortingLayerID = body != null ? body.sortingLayerID : 0;
            visual.surface.sortingOrder = body != null ? body.sortingOrder + 2 : 5230;
            visual.height = Mathf.Clamp(drawnHeight * .94f / Mathf.Max(.5f, heading.magnitude), 1.5f, 3.2f);
            visual.bend = (EnemyHitLife.Identity(enemy) & 1) == 0 ? 1f : -1f;
            visual.started = Time.timeAsDouble;
            visual.active = strikes;
            strikes.Add(visual);
            visual.Draw(.24f);
        }

        private static float GroundHeight(EnemyController enemy, Vector3 point, float fallback)
        {
            var terrain = enemy.WorldQueries;
            if (terrain != null && terrain.HasTerrain) return terrain.GetGroundHeight(point);
            var biome = BiomeManager.Active;
            return biome != null ? biome.GetGroundHeight(point) : fallback;
        }

        private static GameObject Create()
        {
            var obj = new GameObject("OrganTentacleStrike");
            obj.SetActive(false);
            var visual = obj.AddComponent<OrganTentacleStrikeVisual>();
            visual.mesh = new Mesh { name = "Ground tentacle strip" };
            visual.mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = visual.mesh;
            visual.surface = obj.AddComponent<MeshRenderer>();
            visual.surface.sharedMaterial = TextureSpriteCache.GetResourceSpriteMaterial(ItemCompanionResources.OrganTentacleEffectPath);
            visual.surface.shadowCastingMode = ShadowCastingMode.Off;
            visual.surface.receiveShadows = false;
            var indices = new int[Segments * 6];
            for (int i = 0; i < Segments; i++)
            {
                int a = 2*i, j = 6*i;
                indices[j] = a; indices[j+1] = a+2; indices[j+2] = a+1;
                indices[j+3] = a+1; indices[j+4] = a+2; indices[j+5] = a+3;
            }
            var colors = new Color32[visual.vertices.Length];
            Array.Fill(colors, (Color32)Color.white);
            visual.mesh.vertices = visual.vertices;
            visual.mesh.colors32 = colors;
            visual.mesh.triangles = indices;
            return obj;
        }

        private void LateUpdate()
        {
            float age = (float)(Time.timeAsDouble - started);
            if (age >= Rise + Hold + Retract) { RuntimePool.Release(gameObject); return; }
            float exposed = age < Rise ? Mathf.SmoothStep(.24f, 1f, age / Rise)
                : 1f - Mathf.SmoothStep(0f, 1f, (age - Rise - Hold) / Retract);
            Draw(exposed);
        }

        private void Draw(float exposed)
        {
            // Reveal the original tapered tip first. UVs keep their scale as the rest passes through the ground.
            float cut = 1f - exposed;
            float baseCurve = Mathf.Sin(Mathf.PI * cut);
            float halfWidth = height * .16f;
            for (int i = 0; i <= Segments; i++)
            {
                float along = exposed * i / Segments;
                float u = cut + along;
                float x = bend * height * .22f * (Mathf.Sin(Mathf.PI*u) - baseCurve);
                int v = i * 2;
                vertices[v] = new Vector3(x - halfWidth, height * along, 0f);
                vertices[v+1] = new Vector3(x + halfWidth, height * along, 0f);
                uv[v] = new Vector2(u, 1); uv[v+1] = new Vector2(u, 0);
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.RecalculateBounds();
        }

        private void OnDisable()
        {
            active?.Remove(this);
            active = null;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
