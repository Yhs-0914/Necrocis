using System;
using UnityEngine;

namespace Necrocis
{
    // Uses existing game art. The material is private to the new item effects.
    internal static class CombatLinkVisuals
    {
        private static Material material;
        private static Sprite blood;
        private static Sprite pressure;
        private static readonly float[] BoneAngles = { 4, 47, 115, 159, 202, 267, 310 };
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
        internal static Quaternion Facing(Vector3 direction, float offset = 0)
        {
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera == null) return Quaternion.Euler(90, 0, offset);
            if (direction.sqrMagnitude < .00001f) return camera.transform.rotation;
            float angle = Mathf.Atan2(Vector3.Dot(direction, camera.transform.up), Vector3.Dot(direction, camera.transform.right)) * Mathf.Rad2Deg;
            return camera.transform.rotation * Quaternion.AngleAxis(angle + offset, Vector3.forward);
        }
        internal static void Configure(SpriteRenderer renderer, string item, float size)
        {
            renderer.sharedMaterial = Material;
            renderer.sprite = item == PlayerItemIds.OrbitVesicleId ? Blood : CombatLinkArt.Arrow;
            renderer.color = Color.white;
            renderer.transform.localScale = Vector3.one * TextureSpriteCache.GetUniformScaleForWorldSize(renderer.sprite, size);
            Density(renderer, size);
        }
        internal static void GroundWave(Vector3 origin, float radius, string item)
        {
            if (item == PlayerItemIds.ResonantBoneId)
            {
                // Break into asymmetrical bone fragments without consuming the combat RNG.
                Vector3 center = origin + Vector3.up * .62f;
                for (int i = 0; i < BoneAngles.Length; i++)
                {
                    var axis = Quaternion.AngleAxis(BoneAngles[i], Vector3.up) * Vector3.forward;
                    var cross = Vector3.Cross(Vector3.up, axis);
                    float side = i % 2 == 0 ? 1f : -1f;
                    float size = .59f + (i % 3) * .14f;
                    float delay = (i % 3) * .018f;
                    ItemLinkVisual.Spawn(CombatLinkArt.Shard, center + axis * .29f, size, Color.white,
                        .35f, axis, axis * ((radius - size * .48f) / .35f), -12 * side, delay, 43 * side);
                    var chip = (axis + cross * .34f).normalized;
                    ItemLinkVisual.Spawn(CombatLinkArt.Splinter, center + chip * .36f, .23f, Color.white,
                        .29f, chip, chip * (radius / .29f), 0, delay + .04f, -94 * side);
                }
                return;
            }
            ItemLinkVisual.SpawnGround(CombatLinkArt.Bloom, origin, Vector2.one * (radius * 2f),
                new Color(1f, 1f, 1f, .93f), .37f, Vector3.forward, expand: true, overlay: true);
        }

        internal static void Arc(Vector3 origin, Vector3 direction, float radius, string item)
        {
            if (item == PlayerItemIds.CompressedAlveolusId)
            {
                if (pressure == null)
                    pressure = CreateGroundMark("ItemLinks.Pressure", p =>
                    {
                        float r = p.magnitude;
                        if (p.y < r * .5f) return 0;
                        return r >= .88f && r < .99f || r >= .66f && r < .72f && Mathf.Abs(p.x) < .46f ? 1 : 0;
                    });
                ItemLinkVisual.SpawnGround(pressure, origin, Vector2.one * (radius * 2f),
                    new Color(.65f, 1f, .88f, .86f), .26f, direction, expand: true);
                return;
            }

            // The damage is immediate. Offset only the secondary swing from the warrior's E.
            ItemLinkVisual.SpawnGround(CombatLinkArt.Crescent, origin, Vector2.one * (radius * 2f),
                new Color(1f, 1f, 1f, .96f), .31f, direction, expand: true, overlay: true, delay: .16f);
        }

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
        internal static void ArrowEcho(Vector3 at, Vector3 direction)
            => ItemLinkVisual.Spawn(CombatLinkArt.Arrow, at - direction * .22f, .56f,
                new Color(.56f, .95f, .81f, .38f), .085f, direction);
    }

    internal sealed class ItemLinkVisual : MonoBehaviour
    {
        private static readonly Func<GameObject> Factory = Create;
        private SpriteRenderer sprite;
        private float started, duration, angleOffset, spin;
        private Vector3 scale;
        private bool isGroundMark, expands;
        private Color tint;
        private Vector3 direction, drift, origin;
        internal static void Spawn(Sprite art, Vector3 at, float size, Color color, float duration,
            Vector3 direction, Vector3 drift = default, float angleOffset = 0, float delay = 0, float spin = 0)
        {
            if (art == null) return;
            var scale = Vector3.one * TextureSpriteCache.GetUniformScaleForWorldSize(art, size);
            Spawn(art, at, scale, size, color, duration, direction, drift, angleOffset, false, delay: delay, spin: spin);
        }
        internal static void SpawnGround(Sprite art, Vector3 at, Vector2 size, Color color, float duration, Vector3 direction,
            bool expand = false, bool overlay = false, float delay = 0)
        {
            Vector3 bounds = art.bounds.size;
            var scale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
            Spawn(art, at + Vector3.up * .09f, scale, Mathf.Max(size.x, size.y), color,
                duration, direction, Vector3.zero, 0f, true, expand, overlay, delay);
        }
        private static void Spawn(Sprite art, Vector3 at, Vector3 scale, float pixelSize, Color color, float duration,
            Vector3 direction, Vector3 drift, float angleOffset, bool isGroundMark, bool expand = false,
            bool overlay = false, float delay = 0, float spin = 0)
        {
            var root = RuntimePool.Acquire("ItemLinks.PixelPop", Factory);
            var fx = root.GetComponent<ItemLinkVisual>();
            fx.sprite.sprite = art; fx.sprite.sharedMaterial = CombatLinkVisuals.Material;
            CombatLinkVisuals.Density(fx.sprite, pixelSize);
            fx.sprite.sortingOrder = isGroundMark && !overlay ? 130 : 5315;
            fx.started = Time.time + delay; fx.spin = spin; fx.duration = Mathf.Max(.04f, duration); fx.tint = color;
            fx.origin = at; fx.drift = drift; fx.direction = direction; fx.angleOffset = angleOffset;
            fx.scale = scale;
            fx.isGroundMark = isGroundMark; fx.expands = expand;
            root.transform.position = at;
            fx.sprite.enabled = delay <= 0;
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
            if (elapsed < 0f) return;
            sprite.enabled = true;
            if (elapsed >= duration) { RuntimePool.Release(gameObject); return; }
            Animate(elapsed / duration);
        }
        private void Animate(float t)
        {
            // Four alpha steps retain a crisp silhouette instead of a soft glowing disk.
            var color = tint; color.a *= 1f - Mathf.Floor(t * 4f) * .25f; sprite.color = color;
            float expand = expands ? Mathf.Lerp(.25f, 1f, Mathf.Clamp01(t * 1.7f)) : isGroundMark ? 1f
                : t < .25f ? Mathf.Lerp(.65f, 1f, t * 4f) : Mathf.Lerp(1f, 1.12f, (t - .25f) / .75f);
            transform.localScale = scale * expand;
            transform.position = origin + drift * ((spin == 0 ? t : t * (2f - t)) * duration);
            transform.rotation = isGroundMark ? Quaternion.LookRotation(Vector3.down, direction)
                : CombatLinkVisuals.Facing(direction, angleOffset + spin * t);
        }
    }
}
