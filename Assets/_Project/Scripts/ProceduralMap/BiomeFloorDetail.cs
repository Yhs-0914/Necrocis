using System;
using Necrocis;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace ProceduralMap
{
    // One transparent, collider-free layer. Its atlas repeats in world coordinates,
    // so loading neighbouring chunks in a different order cannot change the pattern.
    internal sealed class BiomeFloorDetail : IDisposable
    {
        private const int Pixels = 24;
        private const int Period = 8;
        private const int EdgeStart = Period * Period;
        private readonly Tile[] tiles = new Tile[EdgeStart + 16];
        private readonly Texture2D atlas;
        private readonly Tilemap layer;
        private readonly int seed;
        private TileBase[] buffer;

        public BiomeFloorDetail(Tilemap source, int seed, BiomeType biome)
        {
            this.seed = seed;
            var go = new GameObject($"{biome} floor detail", typeof(Tilemap), typeof(TilemapRenderer));
            go.layer = source.gameObject.layer;
            go.transform.SetParent(source.transform.parent, false);
            go.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            go.transform.localScale = source.transform.localScale;
            layer = go.GetComponent<Tilemap>();
            layer.tileAnchor = source.tileAnchor;
            layer.orientation = source.orientation;
            layer.orientationMatrix = source.orientationMatrix;
            var renderer = go.GetComponent<TilemapRenderer>();
            var original = source.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = original.sharedMaterial;
            renderer.sortingLayerID = original.sortingLayerID;
            renderer.sortingOrder = 0;

            int width = Pixels * Period;
            atlas = new Texture2D(width, Pixels * (Period + 2), TextureFormat.RGBA32, false)
            {
                name = $"{biome} floor atlas", filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            var colors = new Color32[width * atlas.height];
            for (int y = 0; y < atlas.height; y++)
            for (int x = 0; x < width; x++)
            {
                int index = y / Pixels * Period + x / Pixels;
                colors[y * width + x] = index < EdgeStart
                    ? Pattern(biome, x * (2f * Mathf.PI / width), y * (2f * Mathf.PI / width))
                    : ContactShadow(biome, index - EdgeStart, x % Pixels, y % Pixels);
            }
            atlas.SetPixels32(colors);
            atlas.Apply(false, true);
            for (int i = 0; i < tiles.Length; i++)
            {
                var area = new Rect(i % Period * Pixels, i / Period * Pixels, Pixels, Pixels);
                var tile = ScriptableObject.CreateInstance<Tile>();
                tile.hideFlags = HideFlags.HideAndDontSave;
                tile.colliderType = Tile.ColliderType.None;
                tile.sprite = Sprite.Create(atlas, area, Vector2.one * .5f, Pixels, 0, SpriteMeshType.FullRect);
                tiles[i] = tile;
            }
        }

        // Each coordinate spans one turn. Integer frequencies keep opposite edges seamless.
        private static Color32 Pattern(BiomeType biome, float x, float y) => biome switch
        {
            BiomeType.Intestine => Fold(x, y),
            BiomeType.Liver => Lobules(x, y),
            BiomeType.Stomach => GastricRidges(x, y),
            BiomeType.Lung => Alveoli(x, y),
            _ => default
        };

        private static Color32 Lobules(float x, float y)
        {
            // Warped staggered rows of lobules, with partial septa and a central vein.
            float u = 4f * x / Mathf.PI + .18f * Mathf.Sin(2f * y + x) + .06f * Mathf.Cos(5f * y);
            float v = 4f * y / Mathf.PI + .16f * Mathf.Sin(3f * x - y);
            float nearest = 10f, second = 10f;
            int row = Mathf.FloorToInt(v + .5f);
            for (int r = row - 1; r <= row + 1; r++)
            {
                float offset = u - .5f * (r & 1);
                float dx = Mathf.Abs(offset - Mathf.Floor(offset + .5f));
                float dy = (v - r) * .87f;
                float d = dx * dx + dy * dy;
                second = Mathf.Min(second, d + 1f - 2f * dx);
                if (d < nearest) { second = Mathf.Min(second, nearest); nearest = d; }
                else second = Mathf.Min(second, d);
            }
            float fade = Mathf.Clamp01(.55f + .38f * Mathf.Sin(x + 2f * y) + .27f * Mathf.Cos(3f * x - y));
            if (nearest < .011f) return new Color32(121, 39, 89, (byte)(44 * fade));
            if (second - nearest < .085f) return new Color32(133, 48, 104, (byte)(36 * fade));
            return new Color32(255, 233, 210, (byte)(25 * fade * Mathf.Clamp01(1f - 4f * nearest)));
        }

        private static Color32 GastricRidges(float x, float y)
        {
            // Interrupted grooves, deliberately matte to keep acid and stepping stones distinct.
            float ridge = 4f * x + 2f * y + 1.4f * Mathf.Sin(2f * y + .8f * Mathf.Sin(x))
                + .45f * Mathf.Sin(4f * x - y) + .6f * Mathf.Cos(x + 3f * y);
            float wear = Mathf.Clamp01(.36f + .43f * Mathf.Cos(2f * x - y) + .29f * Mathf.Sin(5f * y + x));
            float groove = Mathf.Cos(ridge);
            if (groove > .78f) return new Color32(64, 14, 35, (byte)(48 * wear));
            if (groove > .48f && Mathf.Sin(ridge) > 0f)
                return new Color32(248, 154, 117, (byte)(38 * wear));
            return new Color32(83, 21, 41, (byte)(17 * wear));
        }

        private static Color32 Alveoli(float x, float y)
        {
            // Short, open arcs in clusters rather than full rings like landing warnings.
            float u = 3f * x / Mathf.PI + .12f * Mathf.Sin(x + 3f * y);
            float v = 3f * y / Mathf.PI + .13f * Mathf.Cos(2f * x - y);
            int column = Mathf.FloorToInt(u + .5f);
            int row = Mathf.FloorToInt(v + .5f);
            // Wrap the variation along with the six cells across each atlas axis.
            int key = (column % 6) * 7 + row % 6;
            float angle = key * 2.4f;
            float scale = 1f + .24f * Mathf.Sin(key * 1.7f);
            float dx = (u - column) / scale, dy = (v - row) / scale;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            u = cos * dx - sin * dy;
            v = sin * dx + cos * dy;
            float cluster = Mathf.Clamp01(.28f + .43f * Mathf.Sin(x - y) + .34f * Mathf.Cos(2f * x + y));
            float left = (u + .15f) * (u + .15f) + (v + .07f) * (v + .07f);
            float right = (u - .15f) * (u - .15f) + (v + .08f) * (v + .08f);
            float top = u * u + (v - .17f) * (v - .17f);
            float d = Mathf.Min(top, Mathf.Min(left, right));
            if (d < .013f) return new Color32(242, 225, 191, (byte)(35 * cluster));
            if (d < .028f && (v > .05f || Mathf.Abs(u) > .15f))
                return new Color32(72, 57, 64, (byte)(42 * cluster));
            return default;
        }

        private static Color32 Fold(float x, float y)
        {
            // Broken, paired ridges with a dark crease and a much quieter wet rim.
            float bend = 2f * Mathf.Sin(x + y) + .55f * Mathf.Sin(3f * x - y);
            float phase = 4f * y - 2f * x + bend;
            float ridge = Mathf.Abs(Mathf.Sin(phase));
            float fade = Mathf.Clamp01(.32f + .48f * Mathf.Cos(x + 2f * y) + .23f * Mathf.Sin(3f * x));
            if (ridge < .26f) return new Color32(8, 27, 38, (byte)(43 * fade));
            if (ridge < .45f && Mathf.Sin(2f * phase) > 0f)
                return new Color32(134, 224, 175, (byte)(24 * fade));
            return new Color32(5, 31, 44, (byte)(13 * fade));
        }

        private static Color32 ContactShadow(BiomeType biome, int mask, int x, int y)
        {
            int distance = Pixels;
            if ((mask & 1) != 0) distance = Mathf.Min(distance, x);
            if ((mask & 2) != 0) distance = Mathf.Min(distance, Pixels - 1 - x);
            if ((mask & 4) != 0) distance = Mathf.Min(distance, y);
            if ((mask & 8) != 0) distance = Mathf.Min(distance, Pixels - 1 - y);
            float weight = Mathf.Clamp01(1f - distance / 17f);
            float shade = weight * weight;
            return biome switch
            {
                BiomeType.Liver => new Color32(82, 29, 86, (byte)(60 * shade)),
                BiomeType.Stomach => new Color32(55, 12, 29, (byte)(85 * shade)),
                BiomeType.Lung => new Color32(53, 43, 53, (byte)(64 * shade)),
                _ => new Color32(6, 17, 35, (byte)(90 * shade))
            };
        }

        private static bool Raised(GridData grid, int x, int y)
        {
            if (!grid.IsInside(x, y)) return true;
            MapCell cell = grid.GetCell(x, y);
            return cell.IsVoid || cell.HasCliff || cell.HeightLevel > 0;
        }

        public void Paint(GridData grid, int x0, int y0, int x1, int y1, int emptyRows)
        {
            var bounds = Prepare(x0, y0, x1, y1);
            int i = 0;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++, i++)
            {
                var cell = grid.GetCell(x, y);
                if (y <= emptyRows || cell.IsVoid || cell.HasCliff || cell.HeightLevel != 0 ||
                    cell.TerrainType != TerrainType.Base || cell.HasGrass || cell.HasRoad ||
                    cell.HasLava || cell.HasStomachRock)
                {
                    buffer[i] = null;
                    continue;
                }
                int mask = (Raised(grid, x - 1, y) ? 1 : 0) | (Raised(grid, x + 1, y) ? 2 : 0)
                         | (Raised(grid, x, y - 1) ? 4 : 0) | (Raised(grid, x, y + 1) ? 8 : 0);
                int u = (x + (seed & 7)) % Period;
                int v = (y + ((seed >> 3) & 7)) % Period;
                buffer[i] = tiles[mask == 0 ? v * Period + u : EdgeStart + mask];
            }
            layer.SetTilesBlock(bounds, buffer);
        }

        public void Clear(int x0, int y0, int x1, int y1)
        {
            var bounds = Prepare(x0, y0, x1, y1);
            Array.Clear(buffer, 0, buffer.Length);
            layer.SetTilesBlock(bounds, buffer);
        }

        private BoundsInt Prepare(int x0, int y0, int x1, int y1)
        {
            int length = (x1 - x0) * (y1 - y0);
            if (buffer == null || buffer.Length != length) buffer = new TileBase[length];
            return new BoundsInt(x0, y0, 0, x1 - x0, y1 - y0, 1);
        }

        public void Dispose()
        {
            if (layer) Object.Destroy(layer.gameObject);
            foreach (var tile in tiles)
            {
                if (!tile) continue;
                Object.Destroy(tile.sprite);
                Object.Destroy(tile);
            }
            Object.Destroy(atlas);
        }
    }
}
