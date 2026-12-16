using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RecoveryItemChecks
    {
        private static readonly string[] Ids = {"regeneration_fragment", "recovery_factor", "regenerative_marrow"};
        private static readonly int[] Periods = {60, 45, 32};
        private static HubItemReport report;
        private static PlayerHeartUI hud;

        public static void Run()
        {
            report = new HubItemReport();
            HubItemPlayMode.Run("recovery", report, Cases);
        }

        private static float Wait(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id).recoveryFactorCooldownRemaining;
        private static SavedItemStateData Row(string id, float wait) => new SavedItemStateData {itemId = id, recoveryFactorCooldownRemaining = wait};

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Time.captureDeltaTime = .25f;
            hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            Check(hud != null && Get<int>(hud, "healthPerHeart") == 2, "Hub HUD maps 2 HP per heart");
            Check(inv.ItemEntries.Count == 105, "Hub catalog has 105 items");
            CheckOrders();
            CheckDamageTie();
            var upgrade = CheckUpgradeClock();
            while (upgrade.MoveNext()) yield return upgrade.Current;
            for (int tier = 0; tier < Ids.Length; tier++)
            {
                var run = CheckClock(tier);
                while (run.MoveNext()) yield return run.Current;
            }
            Reset();
        }

        private static void CheckOrders()
        {
            foreach (var order in Orders(Ids))
            {
                Reset();
                int highest = -1;
                foreach (string id in order)
                {
                    int tier = Array.IndexOf(Ids, id);
                    Check(inv.TryAcquireItem(id, out _) == (tier > highest), "acquisition order " + string.Join("/", order) + " at " + id);
                    highest = Math.Max(highest, tier);
                    Check(inv.ItemCount == 1 && inv.ContainsItem(Ids[highest]), "one highest tier");
                    Equal(Periods[highest], Wait(Ids[highest]), "initial interval and capped upgrade");
                }
                var legacyRows = order.Select(id => Row(id, Array.IndexOf(Ids, id) + .25f)).ToArray();
                inv.RestoreSavedItems(legacyRows);
                Check(inv.ItemCount == 1 && inv.ContainsItem(Ids[2]), "mixed legacy rows normalize to highest");
                Equal(2.25f, Wait(Ids[2]), "only highest saved timer retained");
            }
            for (int lower = 0; lower < 2; lower++)
            for (int higher = lower + 1; higher < 3; higher++)
            foreach (float left in new[]{5f, Periods[higher] + 2f})
            {
                inv.RestoreSavedItems(new[]{Row(Ids[lower], left)});
                Acquire(Ids[higher]);
                Equal(Math.Min(left, Periods[higher]), Wait(Ids[higher]), "transfer shorter of wait and new period");
                Check(!inv.TryAcquireItem(Ids[higher], out _) && !inv.TryAcquireItem(Ids[lower], out _), "reject same or lower tier");
                Acquire("exoskeleton");
                Equal(Math.Min(left, Periods[higher]), Wait(Ids[higher]), "unrelated inventory events preserve progress");
                Check(inv.RemoveItem(Ids[higher]), "remove active stage");
                Acquire(Ids[higher]);
                Equal(Periods[higher], Wait(Ids[higher]), "reacquisition starts fresh");
            }
            var offered = new HashSet<string>();
            for (int seed = 0; seed < 64; seed++)
            {
                var first = CampaignRewardRules.ChooseStarterOffers(Ids, null, seed);
                Check(first.Count == 1, "one family slot per reward draw");
                offered.Add(first[0]);
                Check(CampaignRewardRules.ChooseOffers(Ids, new[]{Ids[1]}, null, seed).SequenceEqual(new[]{Ids[2]}), "tier 2 offers only tier 3");
            }
            Check(offered.SetEquals(Ids), "all three stages offered");
        }

        private static void CheckDamageTie()
        {
            foreach (string id in Ids)
            foreach (bool atMax in new[]{true,false})
            foreach (bool updateFirst in new[]{true,false})
            {
                Reset();
                inv.RestoreSavedItems(new[]{Row(id, 0)});
                int max = (int)player.Stats.MaxHealth;
                int before = atMax ? max : 1;
                player.Stats.RuntimeStats.SetCurrentHealth(before);
                var attacker = Enemy(player.transform.position + Vector3.right * 3);
                effects.NotifyCombatInteraction();
                Call(player.HealthComponent, "StopInvincibilityRoutine");
                if (updateFirst) Call(effects, "Update");
                var hit = player.TryTakeDamage(new EnemyDamageRequest(1, attacker));
                Call(effects, "Update");
                Equal(1, hit.HpApplied, "same-time hit still commits one damage");
                Equal(atMax ? max-1 : 1, player.Stats.CurrentHealth, "heal before damage " + id + " updateFirst=" + updateFirst + " atMax=" + atMax);
                Equal(Periods[Array.IndexOf(Ids, id)], Wait(id), "same time consumes exactly one cycle");
            }
        }

        private static IEnumerator CheckUpgradeClock()
        {
            Reset();
            inv.RestoreSavedItems(new[]{Row(Ids[1], 5f)});
            player.Stats.RuntimeStats.SetCurrentHealth(4);
            var foe = Enemy(player.transform.position + Vector3.right * 3);
            effects.NotifyCombatInteraction();
            Acquire(Ids[2]);
            Equal(5, Wait(Ids[2]), "035 to 036 carries exactly 5 seconds");
            // Keep the upgrade test in combat past its five-second deadline; the stationary
            // fixture does not attack, and the last-interaction grace also lasts five seconds.
            for (int i=0; i<19; i++) { effects.NotifyCombatInteraction(); yield return null; }
            CheckHud(4);
            Equal(.25f, Wait(Ids[2]), "new stage cannot heal before carried deadline");
            yield return null;
            CheckHud(5);
            Equal(32, Wait(Ids[2]), "one heal at original deadline, then 32 seconds");
            foe.transform.position += Vector3.right * 30;
            inv.RestoreSavedItems(new[]{Row(Ids[1], 0)});
            for (int i=0; i<4; i++) yield return null;
            CheckHud(5);
            Equal(0, Wait(Ids[1]), "legacy due timer stays due outside combat");
            foe.transform.position = player.transform.position + Vector3.right * 3;
            effects.NotifyCombatInteraction();
            yield return null;
            CheckHud(6);
            float next = Wait(Ids[1]);
            Check(next >= 44.75f && next <= 45f, "restored due cycle fires once on combat re-entry");
        }

        private static void CheckHud(int hp)
        {
            Equal(hp, player.Stats.CurrentHealth, "actual player HP");
            var images = Get<List<Image>>(hud, "heartImages");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var empty = Get<Sprite>(hud, "emptyHeartSprite");
            Check(images.Count == Mathf.CeilToInt(player.Stats.MaxHealth / 2), "HUD heart count");
            for (int i = 0; i < images.Count; i++)
            {
                int units = Mathf.Clamp(hp - 2 * i, 0, 2);
                var expected = units == 1 ? half : units == 0 && empty != null ? empty : hud.FullHeartSprite;
                var color = units == 0 && empty == null ? Get<Color>(hud, "emptyHeartTint") : Color.white;
                Check(images[i].isActiveAndEnabled && images[i].sprite == expected && images[i].color == color,
                    "HUD " + hp + " HP, cell " + i + " has " + units + "/2");
            }
        }

        private static IEnumerator CheckClock(int tier)
        {
            string id = Ids[tier];
            int period = Periods[tier];
            Reset(id);
            Equal(period, Wait(id), "no immediate heal on acquisition " + id);
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            ui.SetOpen(true);
            yield return null;
            var card = Get<Transform>(ui, "cardContainer").Cast<Transform>().Single(t => t.gameObject.activeInHierarchy);
            var icon = card.Find("IconFrame/Icon").GetComponent<Image>();
            Check(inv.TryGetItemEntry(id, out var entry) && icon.isActiveAndEnabled && icon.sprite == entry.Icon
                && Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(icon.sprite)) == id, "inventory card uses authored sprite " + id);
            Check(entry.Description.Contains("전투 시간 " + period + "초") && entry.Description.Contains("체력 1 회복"), "live description " + id);
            Render(card.GetComponentInParent<Canvas>(), card.GetComponent<RectTransform>(), "card-" + (34+tier));
            ui.SetOpen(false);
            yield return null;
            int max = (int)player.Stats.MaxHealth;
            player.Stats.RuntimeStats.SetCurrentHealth(max);
            var foe = Enemy(player.transform.position + Vector3.right * 3);
            effects.NotifyCombatInteraction();
            // Run each full first period at maximum HP, refreshing engagement with the actual combat predicate.
            for (int frame = 0; frame < period * 4; frame++)
            {
                effects.NotifyCombatInteraction();
                yield return null;
            }
            Equal(period, Wait(id), "full HP consumes one complete cycle " + id);
            player.Stats.RuntimeStats.SetCurrentHealth(4);
            yield return null;
            CheckHud(4);
            for (int i=0; i<7; i++) yield return null;
            Equal(period - 2, Wait(id), "two combat seconds counted exactly once");
            foe.transform.position = player.transform.position + Vector3.right * 30;
            for (int i=0; i<24; i++) yield return null;
            Equal(period - 2, Wait(id), "six seconds outside combat preserve balance");
            foe.transform.position = player.transform.position + Vector3.right * 3;
            effects.NotifyCombatInteraction();
            yield return null;
            Equal(period - 2.25f, Wait(id), "re-entry resumes from same balance");
            using (InputManager.Instance.Contexts.Register(new object(), 10000, true))
            {
                for (int i=0; i<5; i++) yield return null;
                Equal(period - 2.25f, Wait(id), "pause freezes combat clock");
            }
            foreach (bool inCombat in new[]{true, false})
            {
                foe.transform.position = player.transform.position + Vector3.right * (inCombat ? 3 : 30);
                if (inCombat) effects.NotifyCombatInteraction();
                float saved = Wait(id);
                Check(SaveService.TrySaveActiveRun(out var error), "write real Normal slot " + error);
                SaveService.UseStorageRootForTests(report.saveRoot);
                bool saw = false;
                void OnRestored(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem acquired)
                {
                    if (acquired.ItemId != id) return;
                    saw = true;
                    Equal(saved, Wait(id), "timer restored before acquisition observers");
                }
                inv.ItemAcquired += OnRestored;
                try
                {
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out error)
                        && SaveService.TryRestorePendingSession(out _, out error), "reload Normal slot " + error);
                }
                finally { inv.ItemAcquired -= OnRestored; }
                Check(saw && inv.ItemCount == 1, "one restored stage " + id);
                Equal(saved, Wait(id), "disk restore preserves fractional seconds");
                CheckHud(4);
            }
            foe.transform.position = player.transform.position + Vector3.right * 3;
            int frames = Mathf.RoundToInt(Wait(id) * 4);
            for (int i=0; i<frames-1; i++) { effects.NotifyCombatInteraction(); yield return null; }
            Equal(.25f, Wait(id), "quarter second before restored tick");
            CheckHud(4);
            var hearts = Get<RectTransform>(hud, "heartContainer");
            if(tier==0) Render(hearts.GetComponentInParent<Canvas>(), hearts, "hp4");
            yield return null;
            Equal(period, Wait(id), "first restored tick exactly once");
            CheckHud(5);
            if(tier==0) Render(hearts.GetComponentInParent<Canvas>(), hearts, "hp5");
            for (int i=0; i<period*4; i++) { effects.NotifyCombatInteraction(); yield return null; }
            CheckHud(6);
            if(tier==0) Render(hearts.GetComponentInParent<Canvas>(), hearts, "hp6");
        }

        private static void Render(Canvas canvas, RectTransform focus, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var rect = (RectTransform)canvas.transform;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            var parts = rect.GetComponentsInChildren<Transform>(true);
            var layers = parts.Select(t => t.gameObject.layer).ToArray();
            var camera = new GameObject("Recovery UI capture").AddComponent<Camera>();
            camera.enabled = false;
            var buffer = new RenderTexture(name.StartsWith("hp") ? 560 : 480, name.StartsWith("hp") ? 112 : 640, 24);
            buffer.Create();
            try
            {
                Canvas.ForceUpdateCanvases();
                Vector2 extent = rect.rect.size;
                canvas.renderMode = RenderMode.WorldSpace;
                rect.sizeDelta = extent;
                foreach (var part in parts) part.gameObject.layer = 31;
                camera.cullingMask = 1 << 31;
                camera.orthographic = true;
                camera.aspect = (float)buffer.width / buffer.height;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.06f,.07f,.08f);
                Canvas.ForceUpdateCanvases();
                var corners = new Vector3[4];
                focus.GetWorldCorners(corners);
                var bounds = new Bounds(corners[0], Vector3.zero);
                foreach (var point in corners) bounds.Encapsulate(point);
                camera.orthographicSize = 1.06f * Mathf.Max(bounds.extents.y, bounds.extents.x / camera.aspect);
                camera.transform.position = bounds.center - Vector3.forward*100;
                HubItemPlayMode.Capture(camera, buffer, name);
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                for (int i=0; i<parts.Length; i++) parts[i].gameObject.layer = layers[i];
                buffer.Release();
                UnityEngine.Object.Destroy(buffer);
                UnityEngine.Object.Destroy(camera.gameObject);
            }
        }
    }
}
