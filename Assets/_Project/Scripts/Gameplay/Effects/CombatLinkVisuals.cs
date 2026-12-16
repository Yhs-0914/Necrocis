using System;
using UnityEngine;

namespace Necrocis
{
    // Uses existing game art. The material is private to the new item effects.
    internal static class CombatLinkVisuals
    {
        private static Material material;
        private static Sprite blood;
        private static Sprite ring;
        private static Sprite cone;
        private static Sprite jet;
        private static readonly MaterialPropertyBlock pixels = new MaterialPropertyBlock();
        private static readonly int PixelGrid = Shader.PropertyToID("_PixelGrid");
        internal static void Density(SpriteRenderer renderer, float worldSize)
        {
            pixels.Clear();
            pixels.SetFloat(PixelGrid, Mathf.Clamp(Mathf.Round(worldSize * 32f), 12f, 96f));
            renderer.SetPropertyBlock(pixels);
        }
        internal static Material Material
        {
            get
            {
                if (material != null) return material;
                var shader = Resources.Load<Shader>("VFX/ItemLinksPixel");
                material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { name = "ItemLinks.Pixel" };
                return material;
            }
        }
        internal static Sprite Blood
        {
            get
            {
                if (blood != null) return blood;
                var texture = CreateBloodFleckTexture();
                blood = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f,
                    texture.height, 0, SpriteMeshType.FullRect);
                blood.name = "ItemLinks.ExistingBloodFleck";
                return blood;
            }
        }

        // Use the same fleck palette as the reviewed item capture. Keep it local
        // because this branch does not include the separate blood-burst system.
        private static Texture2D CreateBloodFleckTexture()
        {
            string[] rows =
            {
                "............", "....1.......", "....12......", ".....12.....",
                ".....123....", "....12321...", "...1234321..", "..12344321..",
                "..12344321..", "..12233321..", "...1223221..", "....12221...",
                ".....111....", "............"
            };
            Color32[] inks =
            {
                new(0, 0, 0, 0), new(99, 33, 51, 255), new(174, 48, 61, 255),
                new(232, 76, 72, 255), new(255, 160, 119, 255)
            };
            var texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false)
            {
                name = "ItemLinks.BloodFleck",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var colors = new Color32[texture.width * texture.height];
            for (int y = 0; y < texture.height; y++)
                for (int x = 0; x < texture.width; x++)
                {
                    char ink = rows[y][x];
                    colors[(texture.height - y - 1) * texture.width + x] = inks[ink == '.' ? 0 : ink - '0'];
                }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            return texture;
        }
        internal static Sprite ProjectileSprite(int item) => item == 3 ? Blood : CombatVfxResources.GetArrowSprite();
        internal static Color ProjectileColor(int item) => item == 3 ? Color.white : new Color(.95f, .79f, .53f);
        internal static Quaternion Facing(Vector3 direction, float offset = 0)
        {
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera == null) return Quaternion.Euler(90, 0, offset);
            if (direction.sqrMagnitude < .00001f) return camera.transform.rotation;
            float angle = Mathf.Atan2(Vector3.Dot(direction, camera.transform.up), Vector3.Dot(direction, camera.transform.right)) * Mathf.Rad2Deg;
            return camera.transform.rotation * Quaternion.AngleAxis(angle + offset, Vector3.forward);
        }
        internal static void Configure(SpriteRenderer renderer, int item, float size)
        {
            renderer.sharedMaterial = Material;
            renderer.sprite = ProjectileSprite(item);
            renderer.color = ProjectileColor(item);
            renderer.transform.localScale = Vector3.one * TextureSpriteCache.GetUniformScaleForWorldSize(renderer.sprite, size);
            Density(renderer, size);
        }
        internal static void Pulse(Vector3 at, float radius, Color tint, float duration)
        {
            ItemLinkVisual.Spawn(CombatVfxResources.GetSplatSprite(), at, radius * 2, tint, duration, Vector3.zero);
        }

        internal static void GroundWave(Vector3 origin, float radius, int item)
        {
            if (ring == null) ring = CreateGroundMark("ItemLinks.GroundRing", p => Rim(p.magnitude));
            Color color = item == 14 ? new Color(.68f, .78f, 1f, .86f)
                : item == 11 ? new Color(.94f, .76f, .53f, .84f) : new Color(.96f, .42f, .33f, .84f);
            ItemLinkVisual.SpawnGround(ring, origin, Vector2.one * (radius * 2f), color, .24f, Vector3.forward);
        }

        internal static void Arc(Vector3 origin, Vector3 direction, float radius, int item)
        {
            if (cone == null)
                cone = CreateGroundMark("ItemLinks.ForwardWave", p => p.y >= p.magnitude * .6427876f ? Rim(p.magnitude) : 0f);
            Color edge = item == 14 ? new Color(.98f, .81f, .51f, .85f) : new Color(.71f, .86f, .66f, .8f);
            ItemLinkVisual.SpawnGround(cone, origin, Vector2.one * (radius * 2f), edge, .19f, direction);
            if (item != 14) return;
            for (int i = -1; i <= 1; i++)
            {
                var axis = Quaternion.AngleAxis(i * 25f, Vector3.up) * direction;
                ItemLinkVisual.Spawn(CombatVfxResources.GetSlashSprite(), origin + Vector3.up * .55f + axis * radius * .68f,
                    radius * .44f, edge, .17f, axis);
            }
        }

        internal static void Jet(Vector3 origin, Vector3 direction, float length)
        {
            if (length < .10f) return;
            if (jet == null)
                jet = CreateGroundMark("ItemLinks.NarrowJet", p =>
                {
                    float along = (p.y + 1f) * .5f;
                    float halfWidth = .68f * Mathf.Sin(along * Mathf.PI) + .12f;
                    float across = Mathf.Abs(p.x);
                    if (across < .10f + halfWidth * .2f || Mathf.Abs(across - halfWidth) < .09f) return 1f;
                    return 0f;
                });
            ItemLinkVisual.SpawnGround(jet, origin + direction * length * .5f, new Vector2(1f, length),
                new Color(.65f, .90f, .82f, .84f), .18f, direction);
        }

        private static float Rim(float radius) => radius >= .88f && radius < .98f ? 1f : 0f;

        private static Sprite CreateGroundMark(string name, Func<Vector2, float> shape)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    colors[y * size + x] = new Color(1, 1, 1, shape(new Vector2(2f * (x + .5f) / size - 1f,
                        2f * (y + .5f) / size - 1f)));
            texture.SetPixels(colors);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
        internal static void Impact(Vector3 at)
        {
            ItemLinkVisual.Spawn(CombatVfxResources.GetStarSprite(), at, .42f, new Color(1f, .85f, .58f), .14f, Vector3.zero);
            var camera = DontStarveCamera.GetActiveCamera();
            var right = camera != null ? camera.transform.right : Vector3.right;
            ItemLinkVisual.Spawn(Blood, at + right * .16f, .17f, Color.white, .18f, Vector3.zero, right * .6f);
            ItemLinkVisual.Spawn(Blood, at - right * .16f, .14f, Color.white, .16f, Vector3.zero, -right * .6f);
        }
        internal static void Trail(Vector3 at, int item, Vector3 direction)
            => ItemLinkVisual.Spawn(ProjectileSprite(item), at, item == 3 ? .25f : .38f,
                new Color(.65f, .36f, .48f, .45f), .12f, direction, Vector3.zero, -90f);
    }

    internal sealed class ItemLinkVisual : MonoBehaviour
    {
        private static readonly Func<GameObject> Factory = Create;
        private SpriteRenderer sprite;
        private float started, duration, angleOffset;
        private Vector3 scale;
        private bool isGroundMark;
        private Color tint;
        private Vector3 direction, drift, origin;
        internal static void Spawn(Sprite art, Vector3 at, float size, Color color, float duration,
            Vector3 direction, Vector3 drift = default, float angleOffset = 0)
        {
            if (art == null) return;
            var scale = Vector3.one * TextureSpriteCache.GetUniformScaleForWorldSize(art, size);
            Spawn(art, at, scale, size, color, duration, direction, drift, angleOffset, false);
        }
        internal static void SpawnGround(Sprite art, Vector3 at, Vector2 size, Color color, float duration, Vector3 direction)
        {
            Vector3 bounds = art.bounds.size;
            var scale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
            Spawn(art, at + Vector3.up * .09f, scale, Mathf.Max(size.x, size.y), color,
                duration, direction, Vector3.zero, 0f, true);
        }
        private static void Spawn(Sprite art, Vector3 at, Vector3 scale, float pixelSize, Color color, float duration,
            Vector3 direction, Vector3 drift, float angleOffset, bool isGroundMark)
        {
            var root = RuntimePool.Acquire("ItemLinks.PixelPop", Factory);
            var fx = root.GetComponent<ItemLinkVisual>();
            fx.sprite.sprite = art; fx.sprite.sharedMaterial = CombatLinkVisuals.Material;
            CombatLinkVisuals.Density(fx.sprite, pixelSize);
            fx.sprite.sortingOrder = isGroundMark ? 130 : 5315;
            fx.started = Time.time; fx.duration = Mathf.Max(.04f, duration); fx.tint = color;
            fx.origin = at; fx.drift = drift; fx.direction = direction; fx.angleOffset = angleOffset;
            fx.scale = scale;
            fx.isGroundMark = isGroundMark;
            root.transform.position = at;
            fx.Animate(0);
        }
        private static GameObject Create()
        {
            var root = new GameObject("연계 아이템 도트 효과");
            var fx = root.AddComponent<ItemLinkVisual>(); fx.sprite = root.AddComponent<SpriteRenderer>();
            fx.sprite.sortingOrder = 5315;
            return root;
        }
        private void Update()
        {
            float elapsed = Time.time - started;
            if (elapsed >= duration) { RuntimePool.Release(gameObject); return; }
            Animate(elapsed / duration);
        }
        private void Animate(float t)
        {
            // Four alpha steps retain a crisp silhouette instead of a soft glowing disk.
            var color = tint; color.a *= 1f - Mathf.Floor(t * 4f) * .25f; sprite.color = color;
            float expand = isGroundMark ? 1f
                : t < .25f ? Mathf.Lerp(.65f, 1f, t * 4f) : Mathf.Lerp(1f, 1.12f, (t - .25f) / .75f);
            transform.localScale = scale * expand;
            transform.position = origin + drift * (t * duration);
            transform.rotation = isGroundMark ? Quaternion.LookRotation(Vector3.down, direction)
                : CombatLinkVisuals.Facing(direction, angleOffset);
        }
    }
}
