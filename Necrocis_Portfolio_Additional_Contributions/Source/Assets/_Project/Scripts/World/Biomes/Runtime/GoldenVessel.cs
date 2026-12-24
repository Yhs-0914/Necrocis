using System.Collections;
using ProceduralMap;
using UnityEngine;

namespace Necrocis
{
    public sealed class GoldenVessel : MonoBehaviour
    {
        private const int VesselCount = 5;
        private const float VesselHealth = 5f;
        private const int GoldPerVessel = 10;
        private Sprite coin;
        private Sprite chipSprite;

        public void Initialize(ProceduralBiomeBridge biome, MapGenerator terrain, WorldMerchantSpawner merchant)
        {
            var clot = Resources.Load<Sprite>("GoldenClot");
            if (clot == null)
            {
                Debug.LogWarning("[GoldenVessel] Missing GoldenClot sprite.", this);
                return;
            }
            coin = Resources.Load<Sprite>(PlayerCurrencyUI.CoinResourcePath);
            var white = Texture2D.whiteTexture;
            chipSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                new Vector2(.5f, .5f), white.width);
            var entrance = biome.WorldToGrid(biome.GetPlayerSpawnPosition());
            bool Walkable(Vector2Int cell) => biome.IsWalkable(cell.x, cell.y)
                && !terrain.Data.GetCell(cell.x, cell.y).Occupied;
            bool Excluded(Vector2Int cell) => terrain.IsCellReservedForBossArena(cell.x, cell.y)
                || terrain.Data.GetCell(cell.x, cell.y).HasLava
                || (merchant?.Merchant != null && (cell - merchant.Merchant.Cell).sqrMagnitude < 9);
            var candidates = MerchantPlacement.FindCandidates(biome.MapWidth, biome.MapHeight, entrance,
                merchant?.BossArea, Walkable, biome.CanStepBetweenHeights, Excluded);
            var random = new System.Random(unchecked(biome.Seed * 397 ^ (int)biome.BiomeType ^ 0x434C4F54));
            for (int slot = 0; slot < VesselCount; slot++)
            {
                if (candidates.Count == 0)
                {
                    Debug.LogWarning($"[GoldenVessel] Only {slot} safe locations in {biome.BiomeType}.", this);
                    break;
                }
                var cell = candidates[random.Next(candidates.Count)].Cell;
                candidates.RemoveAll(c => (c.Cell - cell).sqrMagnitude < 9);
                // Select every slot even after collection so remaining positions are repeatable.
                string id = $"region.{biome.BiomeType}.gold-clot.{biome.Seed}.{slot}";
                if (SaveService.FindWorldReward(id)?.collected == true) continue;
                var position = biome.GridToWorldWithHeight(cell.x, cell.y, .16f);
                var art = MakeSprite("Gold clot", clot, position + Vector3.up * .82f, 2.3f);
                var restingScale = art.transform.localScale;
                Coroutine reaction = null;
                ResidueRubble.CreateFieldTarget(transform, position, VesselHealth, () =>
                {
                    if (SaveService.FindWorldReward(id)?.collected == true) return;
                    SaveService.CreditCurrency(GoldPerVessel);
                    SaveService.RememberWorldReward(new WorldRewardSaveData
                    {
                        id = id, biome = biome.BiomeType, collected = true,
                        x = position.x, y = position.y, z = position.z
                    });
                    StartCoroutine(ShowGold(position));
                }, broken =>
                {
                    if (reaction != null) StopCoroutine(reaction);
                    reaction = StartCoroutine(Recoil(art, restingScale, broken));
                    StartCoroutine(ScatterChips(art, broken));
                });
            }
        }
        private SpriteRenderer MakeSprite(string label, Sprite sprite, Vector3 position, float width)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform,false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
            go.AddComponent<Billboard>();
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 250;
            return renderer;
        }

        private IEnumerator Recoil(SpriteRenderer art, Vector3 restingScale, bool broken)
        {
            var ember = new Color(1f, .49f, .19f);
            for (float elapsed = 0; elapsed < .15f; elapsed += Time.deltaTime)
            {
                float t = elapsed / .15f;
                float kick = Mathf.Cos(t * Mathf.PI * 1.5f) * (1f - t);
                art.transform.localScale = Vector3.Scale(restingScale,
                    new Vector3(1f + .13f * kick, 1f - .18f * kick, 1f));
                art.color = Color.Lerp(ember, Color.white, t);
                if (broken) art.color = new Color(art.color.r, art.color.g, art.color.b, 1f - t);
                yield return null;
            }
            if (broken) Destroy(art.gameObject);
            else
            {
                art.transform.localScale = restingScale;
                art.color = Color.white;
            }
        }

        private IEnumerator ScatterChips(SpriteRenderer art, bool broken)
        {
            var origin = art.transform.position;
            var camera = DontStarveCamera.GetActiveCamera();
            var rotation = camera != null ? camera.transform.rotation : art.transform.rotation;
            int count = broken ? 7 : 4;
            var chips = new SpriteRenderer[count];
            var velocities = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var chip = new GameObject("Ore chip");
                chip.transform.SetParent(transform, false);
                float angle = Mathf.Lerp(.16f, Mathf.PI - .16f, (float)i / (count - 1));
                velocities[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (broken ? 5.4f : 3.6f);
                chip.transform.rotation = rotation * Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg - 35f);
                chip.transform.localScale = new Vector3(.16f, .075f, 1f);
                chips[i] = chip.AddComponent<SpriteRenderer>();
                chips[i].sprite = chipSprite;
                chips[i].sortingOrder = art.sortingOrder + 1;
            }
            const float duration = .32f;
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float t = time / duration;
                for (int i = 0; i < count; i++)
                {
                    Vector2 offset = velocities[i] * time + Vector2.down * (8f * time * time);
                    chips[i].transform.position = origin + rotation * (Vector3)offset;
                    chips[i].color = new Color(1f, .9f - .38f * t, .55f - .4f * t, 1f - t * t);
                }
                yield return null;
            }
            foreach (var chip in chips) Destroy(chip.gameObject);
        }

        private void OnDestroy()
        {
            if (chipSprite != null) Destroy(chipSprite);
        }

        private IEnumerator ShowGold(Vector3 origin)
        {
            if (coin == null) yield break;
            const int count = 8;
            var particles = new SpriteRenderer[count];
            for (int i = 0; i < count; i++) particles[i] = MakeSprite("Gold",coin,origin,.52f);
            for (float time = 0; time < 1.6f; time += Time.deltaTime)
            {
                for (int i = 0; i < count; i++)
                {
                    float t = Mathf.Clamp01(time / 1.3f - i * .035f);
                    float angle = i * Mathf.PI * 2 / count;
                    Vector3 pos = origin + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * (2 * t);
                    particles[i].transform.position = pos + Vector3.up * (.45f + Mathf.Sin(t * Mathf.PI) * 1.1f);
                    particles[i].color = new Color(1,1,1,Mathf.Clamp01((1-t)*5));
                }
                yield return null;
            }
            foreach (var particle in particles) Destroy(particle.gameObject);
        }

    }
}
