using System;
using UnityEngine;

namespace Necrocis
{
    internal static class GroundStatusArt
    {
        private static Sprite acidPool;
        private static Sprite acidSeal;
        private static Sprite frictionMucusTrace;
        public static Sprite AcidPool => acidPool != null ? acidPool : acidPool = Bake("Acid pool", 96, AcidPixel);
        public static Sprite AcidSeal => acidSeal != null ? acidSeal : acidSeal = Bake("Acid seal", 128, SealPixel);
        public static Sprite FrictionMucusTrace => frictionMucusTrace != null ? frictionMucusTrace
            : frictionMucusTrace = Bake("Friction mucus trace", 192, MucusPixel);

        private static Sprite Bake(string name, int size, Func<float, float, Color> sample)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = sample((2f*x+1)/size-1, (2f*y+1)/size-1);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0,0,size,size), Vector2.one * .5f, size, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        private static Color AcidPixel(float x, float y)
        {
            float angle = Mathf.Atan2(y, x);
            float edge = .953f + .032f*Mathf.Sin(3*angle+.4f) + .014f*Mathf.Sin(5*angle);
            float depth = edge - Mathf.Sqrt(x*x+y*y);
            if (depth <= 0) return Color.clear;
            Color color = Color.Lerp(new Color(.31f,.49f,.22f), new Color(.42f,.59f,.27f), Mathf.Clamp01(depth*3));
            // Three quiet, stationary bubbles distinguish the pool from a targeting disc.
            float bubbles = Mathf.Max(Bubble(x+.40f,y-.23f,.044f), Bubble(x+.30f,y-.31f,.026f));
            bubbles = Mathf.Max(bubbles, Bubble(x-.43f,y+.20f,.035f));
            color = Color.Lerp(color, new Color(.58f,.70f,.35f), bubbles*.65f);
            color.a = Mathf.SmoothStep(0, 1, depth/.045f);
            return color;
        }

        private static float Bubble(float x, float y, float radius)
            => Mathf.Clamp01((radius - Mathf.Sqrt(x*x+y*y)) / .018f);

        private static Color SealPixel(float x, float y)
        {
            float distance = Mathf.Sqrt(x * x + y * y);
            float depth = 1f - distance;
            if (depth <= 0f) return Color.clear;
            float angle = Mathf.Atan2(y, x);
            float rimDepth = .04f + .014f * Mathf.Sin(angle * 7f);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(depth - rimDepth) / .035f);
            float flow = Mathf.PerlinNoise(5f + x * 3f, 2f + y * 4f);
            float bubbles = Mathf.Max(Bubble(x + .34f, y - .27f, .056f), Bubble(x - .40f, y + .22f, .043f));
            bubbles = Mathf.Max(bubbles, Bubble(x - .28f, y + .31f, .027f));
            var water = Color.Lerp(new Color(.24f, .28f, .04f), new Color(.60f, .68f, .12f), flow);
            var color = Color.Lerp(water, new Color(.94f, .93f, .36f), Mathf.Max(rim, bubbles * .65f));
            color.a = Mathf.SmoothStep(0f, 1f, depth / .02f) * Mathf.Lerp(.43f + .25f * flow, 1f, rim);
            return color;
        }

        private static Color MucusPixel(float x, float y)
        {
            float depth = 1f - Mathf.Sqrt(x * x + y * y);
            if (depth <= 0f) return Color.clear;
            // Keep the rim at the hit radius; use thinner, irregular streaks in the translucent interior.
            float edgeFeather = Mathf.SmoothStep(0f, 1f, depth / .018f);
            float rim = 1f - Mathf.SmoothStep(0f, 1f, (depth - .022f) / .036f);
            float flow = Mathf.PerlinNoise(4f + x * 2.5f, 8f + y * 4f);
            float wave = Mathf.Cos((y + x * .26f + .18f * flow) * 18f);
            float streak = Mathf.Pow(Mathf.Max(0f, wave), 4f) * flow * Mathf.Clamp01(depth * 6f);
            var color = Color.Lerp(new Color(.43f, .49f, .18f), new Color(.85f, .81f, .37f), Mathf.Max(rim, streak));
            color.a = edgeFeather * Mathf.Lerp(.13f + .19f * flow + .16f * streak, .68f, rim);
            return color;
        }
    }
}
