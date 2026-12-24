using UnityEngine;

namespace Necrocis
{
    // Reused by this enemy's pooled body. The slow ledger controls its visibility and expiry.
    internal sealed class TentacleColonyBindVisual : MonoBehaviour
    {
        private const int Samples = 21;
        private static readonly Color32 Ink = new Color32(53, 19, 47, 255);
        private static readonly Color32 Flesh = new Color32(166, 50, 86, 255);
        private static readonly Color32 Rim = new Color32(245, 142, 128, 255);
        private static readonly Vector2[] Curl = {
            new Vector2(-.90f,-.04f), new Vector2(-.69f,.25f), new Vector2(-.18f,.31f),
            new Vector2(.31f,.30f), new Vector2(.56f,.42f), new Vector2(.51f,.58f),
            new Vector2(.13f,.62f), new Vector2(-.26f,.61f), new Vector2(-.42f,.73f),
            new Vector2(-.34f,.87f), new Vector2(-.14f,.94f)
        };
        private readonly Arm[] arms = new Arm[2];
        private EnemyController enemy;
        private Vector3 ground;
        private double started, end;

        internal static TentacleColonyBindVisual Create(EnemyController enemy)
        {
            var obj = new GameObject("TentacleColonyBind");
            obj.transform.SetParent(enemy.transform, false);
            var visual = obj.AddComponent<TentacleColonyBindVisual>();
            visual.enemy = enemy;
            visual.arms[0] = new Arm(obj.transform, -1);
            visual.arms[1] = new Arm(obj.transform, 1);
            obj.SetActive(false);
            return visual;
        }

        internal void ShowUntil(double deadline)
        {
            if (!gameObject.activeSelf)
            {
                started = Time.timeAsDouble;
                ground = Foot(out _, out _);
                gameObject.SetActive(true);
            }
            end = deadline;
            Draw();
        }

        internal void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (enemy.IsDead || Time.timeAsDouble >= end) Hide();
            else Draw();
        }

        private Vector3 Foot(out float width, out float height)
        {
            var body = enemy.StatusBody;
            if (body == null || body.sprite == null)
            {
                width = .65f; height = .65f; return enemy.transform.position;
            }
            var bounds = EnemyStatusSpriteBounds.Get(body.sprite);
            width = Mathf.Clamp(body.transform.TransformVector(Vector3.right * bounds.size.x).magnitude * .69f, .51f, 1.35f);
            height = Mathf.Clamp(body.transform.TransformVector(Vector3.up * bounds.size.y).magnitude * .49f, .51f, 1.35f);
            return body.transform.TransformPoint(new Vector3(body.flipX ? -bounds.center.x : bounds.center.x,
                body.flipY ? -bounds.max.y : bounds.min.y, 0));
        }

        private void Draw()
        {
            Vector3 foot = Foot(out float width, out float height);
            var camera = DontStarveCamera.GetActiveCamera();
            Vector3 right = camera != null ? camera.transform.right : Vector3.right;
            Vector3 up = camera != null ? camera.transform.up : Vector3.up;
            var body = enemy.StatusBody;
            float age = (float)(Time.timeAsDouble - started);
            float reach = Mathf.Min(Mathf.Clamp01(.24f + age / .16f), Mathf.Clamp01((float)(end - Time.timeAsDouble) / .17f));
            Vector3 rootOffset = Vector3.ClampMagnitude(ground - foot, width * .75f);
            for (int i = 0; i < arms.Length; i++)
                arms[i].Draw(foot, right * width, up * height, rootOffset, reach,
                    body != null ? body.sortingLayerID : 0, (body != null ? body.sortingOrder : 5000) + 2 + i * 5);
        }

        private sealed class Arm
        {
            private readonly int side;
            private readonly LineRenderer outline, stem, ridges, fissure;
            private readonly SpriteRenderer[] suckers = new SpriteRenderer[4];
            private readonly Vector3[] points = new Vector3[Samples];
            internal Arm(Transform parent, int side)
            {
                this.side = side;
                outline = MakeLine(parent, "BindOutline", Ink, Ink);
                stem = MakeLine(parent, "BindArm", Flesh, Rim);
                ridges = MakeLine(parent, "BindRidges", Color.white, Color.white);
                ridges.sharedMaterial = TextureSpriteCache.GetResourceSpriteMaterial(ItemCompanionResources.TentacleColonyConnectionEffectPath);
                ridges.textureMode = LineTextureMode.Stretch;
                fissure = MakeLine(parent, "GroundFissure", Ink, Ink);
                fissure.positionCount = 4;
                for (int i = 0; i < suckers.Length; i++)
                {
                    var spot = new GameObject("Sucker");
                    spot.transform.SetParent(parent,false);
                    suckers[i] = spot.AddComponent<SpriteRenderer>();
                    suckers[i].sprite = TextureSpriteCache.GetCircleSprite();
                    suckers[i].color = new Color32(255,204,164,255);
                }
            }

            private static LineRenderer MakeLine(Transform parent, string name, Color start, Color tip)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(parent,false);
                var line = obj.AddComponent<LineRenderer>();
                line.sharedMaterial = TextureSpriteCache.GetSpriteMaterial();
                line.useWorldSpace = true;
                line.positionCount = Samples;
                line.widthCurve = AnimationCurve.EaseInOut(0,1,1,.23f);
                line.startColor = start; line.endColor = tip;
                line.numCapVertices = 3; line.numCornerVertices = 2;
                return line;
            }

            internal void Draw(Vector3 foot,Vector3 across,Vector3 up,Vector3 rootOffset,float reach,int layer,int order)
            {
                for (int i = 0; i < Samples; i++)
                {
                    float u = i / (Samples - 1f) * reach;
                    float t = u * (Curl.Length - 1);
                    int j = Mathf.Min((int)t, Curl.Length-2);
                    Vector2 p = Vector2.Lerp(Curl[j], Curl[j+1], t-j);
                    points[i] = foot + across * (side * p.x) + up * (p.y * (side < 0 ? 1.12f : .81f))
                        + rootOffset * ((1-u)*(1-u));
                }
                float thickness = Mathf.Clamp(across.magnitude * .32f,.17f,.31f);
                outline.widthMultiplier = thickness; stem.widthMultiplier = thickness * .73f;
                outline.sortingLayerID = stem.sortingLayerID = layer;
                outline.sortingOrder = order; stem.sortingOrder = order+1;
                outline.SetPositions(points); stem.SetPositions(points);
                ridges.widthMultiplier = thickness * 1.08f;
                ridges.sortingLayerID = fissure.sortingLayerID = layer;
                ridges.sortingOrder = order+2; ridges.SetPositions(points);
                fissure.sortingOrder = order-1; fissure.widthMultiplier = thickness * .40f;
                var basePoint = points[0];
                fissure.SetPosition(0, basePoint + across * (-.37f * reach));
                fissure.SetPosition(1, basePoint - up * .055f);
                fissure.SetPosition(2, basePoint + across * .13f + up * .025f);
                fissure.SetPosition(3, basePoint + across * (.33f * reach));
                Quaternion facing = Quaternion.LookRotation(Vector3.Cross(across, up), up);
                for (int i=0; i<suckers.Length; i++)
                {
                    var spot=suckers[i]; int j=4+i*3;
                    spot.enabled = reach > .45f;
                    spot.sortingLayerID = layer; spot.sortingOrder = order+3;
                    spot.transform.position = points[j] + up * .025f;
                    float scale = thickness * (.44f - i*.05f) / Mathf.Max(.001f,Mathf.Abs(spot.transform.parent.lossyScale.x));
                    spot.transform.localScale = Vector3.one * scale;
                    spot.transform.rotation = facing;
                }
            }
        }
    }
}
