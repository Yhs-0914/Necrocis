using System;
using UnityEngine;

namespace Necrocis
{
    // Single cached, point-sampled sprites. Coordinates of the radial masks are in [-1, 1].
    internal static class CombatLinkArt
    {
        private static Sprite shard, arrow, crescent, bloom, splinter;

        private static readonly Color32[] Ink =
        {
            new(0,0,0,0), new(49,25,55,255), new(116,55,75,255), new(199,96,81,255),
            new(249,173,110,255), new(255,227,170,255), new(255,254,223,255),
            new(21,78,89,255), new(33,156,137,255), new(90,229,183,255),
            new(191,255,209,255), new(100,61,157,255), new(196,120,232,255), new(255,184,222,255)
        };

        // The forked root and hairline crack keep a rotating fragment recognizable as bone.
        internal static Sprite Shard => shard != null ? shard : shard = Pixel("Bone shard",
            "..222.................",
            ".25552................",
            "256665222.............",
            "256655555222....22....",
            ".255435666665222552...",
            "..2442555555666655542.",
            "..233344455533344442..",
            ".25443222334222..22...",
            "255542...222..........",
            "24432.................",
            ".222..................");

        internal static Sprite Splinter => splinter != null ? splinter : splinter = Pixel("Marrow chip",
            "...2....", ".2552...", "2566542.", ".2455432", "..22232.", ".....2..");

        // Horizontal arrowhead with split fins and a suspended nucleus.
        internal static Sprite Arrow => arrow != null ? arrow : arrow = Pixel("Stem cell arrow",
            "..........................77...........",
            "....77...................7887..........",
            ".....797..................79987........",
            "......7987.............777.79A987......",
            ".......79A7777.......779A9779A6A987....",
            ".77777779AAA9977777779A66389996AAA987..",
            "...8999999AAAA9999999A643369AAAA6666A97",
            ".....77789AAAA88888889A433899AAA99887..",
            ".......79A8888777777777999779A99887....",
            "......7987.............777.799887......",
            ".....788..................79987........",
            "....77...................7887..........",
            "..........................77...........");

        internal static Sprite Crescent => crescent != null ? crescent : crescent = Radial("Split blade", 112, p =>
        {
            float r = p.magnitude;
            float angle = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
            float t = Mathf.Abs(angle) / 50f;
            if (t > 1) return 0;
            float width = .17f * (1 - t * t);
            float d = .975f - r;
            if (d >= 0 && d < width)
            {
                if (d < .028f) return 6;
                if (d < width * .6f) return 5;
                return d < width * .85f ? 4 : 2;
            }
            // A second broken edge, three ridged teeth and tapered tips.
            float tooth = Mathf.Repeat(angle + 12, 24f) / 24f;
            if (t < .71f && d < width + .13f * tooth && d >= width && tooth > .32f)
                return tooth > .86f ? 6 : 4;
            if (t < .82f && d > .32f && d < .32f + width * .30f) return 5;
            return 0;
        });

        internal static Sprite Bloom => bloom != null ? bloom : bloom = Radial("Cell division", 152, p =>
        {
            float r = p.magnitude;
            float a = Mathf.Atan2(p.y, p.x);
            float petal = .5f + .5f * Mathf.Cos(8 * a);
            float d = .97f - .12f * petal - r;
            if (d >= 0 && d < .084f)
                return d < .021f ? 6 : d < .052f ? 13 : 11;
            if (d > .12f && d < .15f && petal < .60f) return 12;
            float sector = Mathf.Repeat(a + Mathf.PI / 8f, Mathf.PI / 4f) - Mathf.PI / 8f;
            float nucleus = new Vector2((r - .74f) * .8f, sector).magnitude;
            if (nucleus < .078f)
                return nucleus < .027f ? 6 : nucleus < .056f ? 13 : 11;
            if (nucleus > .096f && nucleus < .122f && r < .74f) return 12;
            return 0;
        });

        private static Sprite Pixel(string name, params string[] rows)
        {
            int w = rows[0].Length;
            var pixels = new Color32[w * rows.Length];
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < w; x++)
                {
                    char c = rows[y][x];
                    pixels[(rows.Length - 1 - y) * w + x] = Ink[c == '.' ? 0 : c == 'A' ? 10 : c - '0'];
                }
            return Bake(name, w, rows.Length, pixels);
        }

        private static Sprite Radial(string name, int size, Func<Vector2, int> draw)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = Ink[draw(new Vector2(2f * (x + .5f) / size - 1f, 2f * (y + .5f) / size - 1f))];
            return Bake(name, size, size, pixels);
        }

        private static Sprite Bake(string name, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f, width,
                0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            sprite.name = name;
            return sprite;
        }
    }
}
