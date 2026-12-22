using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class CardDescriptionChecks
    {
        [Serializable] private sealed class Row
        {
            public string id, name, rules, caption;
            public int lines;
        }

        [Serializable] private sealed class Report : HubItemReport
        {
            public int width, height, rewardCards, inventoryCards;
            public float leastSideMargin = float.MaxValue;
            public List<Row> rows = new List<Row>();
            public List<string> rewardCardsWithoutIcon = new List<string>();
            public List<string> inventoryCardsWithoutIcon = new List<string>();
        }

        private static Report report;
        private static readonly string[] Preview = { "regeneration_fragment", "beam_organ", "hemorrhage_organ" };

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("cardCopy", report, Cases, allowGameView: true);
        }

        private static string Family(string id) => ItemTierCatalog.TryGet(id, out var def) ? def.FamilyId : id;
        private static bool Featured(string id) => ItemTierCatalog.TryGet(id, out _) || PlayerStatItemCatalog.IsRepeatable(id) || id == "reflective_skin";

        private static IEnumerable<string[]> OfferGroups(IEnumerable<string> ids)
        {
            var pending = ids.OrderBy(id => id, StringComparer.Ordinal).ToList();
            while (pending.Count > 0)
            {
                var group = pending.GroupBy(Family).Take(3).Select(x => x.First()).ToArray();
                foreach (string id in group) pending.Remove(id);
                yield return group;
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 10, job = JobType.Warrior });
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            var args = Environment.GetCommandLineArgs();
            int subset = Array.IndexOf(args, "-cardIds");
            if (subset >= 0 && subset + 1 >= args.Length) throw new ArgumentException("-cardIds requires comma-separated item IDs.");
            var ids = subset < 0 ? inv.ItemEntries.Select(e => e.ItemId).ToArray() : args[subset + 1].Split(',');
            if (subset >= 0) Check(ids.Length > 0 && ids.Length <= 3 && ids.Distinct().Count() == ids.Length && ids.All(inv.CanAcquireItem), "requested reward cards are acquirable");
            var rewardIds = ids.Where(id => !CampaignRewardRules.IsRetiredReward(id)).ToArray();
            var groups = subset >= 0 ? new[] { rewardIds }.Where(group => group.Length > 0) : new[]{Preview}.Concat(OfferGroups(rewardIds.Where(id => Featured(id) && !Preview.Contains(id))))
                .Concat(OfferGroups(rewardIds.Where(id => !Featured(id))));
            bool capture = !Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-captureCards");
            if (capture) yield return new WaitForSeconds(2.5f);
            foreach (var group in groups)
            {
                Reset();
                Check(ui.RequestReward(group, _ => { }), "offer opened " + string.Join("/", group));
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                CheckCards(ui, group, true);
                if (capture && (subset >= 0 || Featured(group[0])))
                {
                    yield return new WaitForEndOfFrame();
                    Capture(ui, group, subset >= 0 || group.SequenceEqual(Preview) ? "selection" : null);
                }
                Cards(ui)[0].GetComponentInChildren<Button>().onClick.Invoke();
                Check(!ui.IsOpen && inv.ContainsItem(group[0]), "selected card acquired");
                foreach (string id in group.Skip(1)) Acquire(id);
                if (capture && subset >= 0) yield return new WaitForSeconds(2.5f);
                ui.SetOpen(true);
                yield return null;
                Canvas.ForceUpdateCanvases();
                CheckCards(ui, group, false);
                var ownedBefore = inv.AcquiredItems.Select(i => i.ItemId).ToArray();
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                foreach (var card in Cards(ui))
                    ExecuteEvents.ExecuteHierarchy(card.Find("Description").gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Check(ui.IsOpen && inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(ownedBefore),
                    "clicking owned cards keeps every acquisition");
                if (capture && subset >= 0)
                {
                    yield return new WaitForEndOfFrame();
                    Capture(ui, group, "inventory", "owned-");
                }
                ui.SetOpen(false);
            }
            foreach (var id in ids.Where(CampaignRewardRules.IsRetiredReward))
            {
                Reset(id);
                ui.SetOpen(true);
                yield return null;
                Canvas.ForceUpdateCanvases();
                CheckCards(ui, new[] { id }, false);
                ui.SetOpen(false);
            }
            if (subset < 0)
            {
                Reset();
                Check(ui.RequestReward(Preview, _ => { }, true), "mandatory starter selection opens");
                yield return null;
                CheckPrompts(ui);
                Cards(ui)[0].GetComponentInChildren<Button>().onClick.Invoke();
                var original = inv.AcquiredItems.Single();
                using (InputManager.Instance.Contexts.Register(new object(), 10000, false, allowAuxiliary: false))
                {
                    ui.SetOpen(true);
                    Check(!ui.IsOpen && !ui.RequestReward(new[] { Preview[1] }, _ => { }), "another modal blocks inventory and reward requests");
                }
                ui.SetOpen(true);
                yield return null;
                Check(ui.IsOpen && Cards(ui).Single().GetComponentsInChildren<Button>(true).Length == 0,
                    "reopening the owned inventory after a blocked request has no item action");
                ui.SetOpen(false);

                Check(ui.RequestReward(new[] { Preview[1] }, _ => { }), "offer an unrelated item");
                yield return null;
                Cards(ui).Single().GetComponentInChildren<Button>().onClick.Invoke();
                Check(!ui.IsOpen && inv.ItemCount == 2 && ReferenceEquals(inv.AcquiredItems[0], original)
                    && inv.ContainsItem(Preview[1]), "unrelated reward appends to the inventory");

                Check(ui.RequestReward(new[] { "focusing_organ" }, _ => { }), "offer higher beam tier");
                yield return null;
                Cards(ui).Single().GetComponentInChildren<Button>().onClick.Invoke();
                Check(!ui.IsOpen && inv.ItemCount == 2 && ReferenceEquals(inv.AcquiredItems[0], original)
                    && inv.AcquiredItems[1].ItemId == "focusing_organ" && !inv.ContainsItem(Preview[1]),
                    "reward selection upgrades only the held tier");
            }
            report.width = Screen.width;
            report.height = Screen.height;
            Check(report.inventoryCards == ids.Length && report.rewardCards == rewardIds.Length, "all eligible reward cards and all owned cards checked");
            Check(report.rewardCardsWithoutIcon.Count == 0 && report.inventoryCardsWithoutIcon.Count == 0,
                "missing icons on rewards [" + string.Join(", ", report.rewardCardsWithoutIcon) +
                "] or inventory [" + string.Join(", ", report.inventoryCardsWithoutIcon) + "]");
        }

        private static RectTransform[] Cards(PlayerItemInventoryUI ui) => Get<Transform>(ui,"cardContainer")
            .Cast<RectTransform>().Where(t => t.gameObject.activeInHierarchy).ToArray();

        private static void CheckCards(PlayerItemInventoryUI ui, string[] ids, bool offer)
        {
            CheckPrompts(ui);
            var cards = Cards(ui);
            Check(cards.Length == ids.Length, "all visible card slots populated");
            var viewport = Get<ScrollRect>(ui, "itemScroll").viewport;
            float left = viewport.InverseTransformPoint(cards[0].TransformPoint(cards[0].rect.min)).x;
            float right = viewport.InverseTransformPoint(cards.Last().TransformPoint(cards.Last().rect.max)).x;
            Check(Mathf.Abs((left + right) * 0.5f - viewport.rect.center.x) < 0.5f,
                $"centered {(offer ? "reward" : "inventory")} row of {cards.Length} cards");
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                Check(inv.TryGetItemEntry(id, out var entry), "catalog row " + id);
                var card = cards[i];
                var icon = card.Find("IconFrame/Icon")?.GetComponent<Image>();
                if (entry.Icon == null)
                {
                    var placeholder = card.Find("IconFrame/NoIcon")?.GetComponent<Text>();
                    Check(icon == null && placeholder != null && placeholder.text == "이미지 없음", "missing icon fallback " + id);
                    (offer ? report.rewardCardsWithoutIcon : report.inventoryCardsWithoutIcon).Add(id);
                }
                else
                {
                    Check(icon != null && icon.isActiveAndEnabled && icon.sprite == entry.Icon && icon.preserveAspect
                        && icon.color.a > 0f, "catalog icon on card " + id);
                }
                var title = card.Find("Name").GetComponent<Text>();
                var body = card.Find("Description").GetComponent<Text>();
                var buttons = card.GetComponentsInChildren<Button>(true);
                Check(title.text == entry.DisplayName, "card title " + id);
                Check(buttons.Length == (offer ? 1 : 0), "owned cards have no action, offers have one: " + id);
                var texts = new List<Text> { title, body };
                if (offer)
                {
                    var label = buttons[0].GetComponentInChildren<Text>();
                    Check(label.text == "선택" && buttons[0].interactable, "reward select action " + id);
                    texts.Add(label);
                }
                Check(!string.IsNullOrWhiteSpace(body.text) && body.text == entry.CardDescription, "card caption " + id);
                foreach (var text in texts)
                {
                    var mesh = text.canvasRenderer.GetMesh();
                    Check(mesh != null && mesh.vertexCount > 0, "visible glyphs " + id + "/" + text.name);
                    float minY = float.MaxValue, maxY = float.MinValue, margin = float.MaxValue;
                    foreach (var vertex in mesh.vertices)
                    {
                        var pos = card.InverseTransformPoint(text.transform.TransformPoint(vertex));
                        minY = Mathf.Min(minY, pos.y);
                        maxY = Mathf.Max(maxY, pos.y);
                        margin = Mathf.Min(margin, pos.x - card.rect.xMin, card.rect.xMax - pos.x);
                    }
                    Check(margin >= 51f && minY >= card.rect.yMin && maxY <= card.rect.yMax,
                        "glyphs plus shadow stay inside frame " + id + "/" + text.name + " inset=" + margin);
                    report.leastSideMargin = Mathf.Min(report.leastSideMargin, margin);
                    Check(text.preferredHeight <= text.rectTransform.rect.height + 1f, "all lines fit vertically " + id + "/" + text.name);
                }
                int lines = body.cachedTextGenerator.lineCount;
                Check(lines >= 1 && lines <= 2, "one or two complete lines " + id + " actual=" + lines);
                if (offer)
                {
                    report.rewardCards++;
                    report.rows.Add(new Row{id=id, name=entry.DisplayName, rules=entry.Description, caption=body.text, lines=lines});
                }
                else report.inventoryCards++;
            }
        }

        private static void CheckPrompts(PlayerItemInventoryUI ui)
        {
            Canvas.ForceUpdateCanvases();
            var header = Get<Text>(ui, "inventoryHeading");
            var footer = Get<Text>(ui, "inventoryHint");
            foreach (var text in new[]{header, footer})
            {
                if (string.IsNullOrEmpty(text.text)) continue;
                Check(text.cachedTextGenerator.lineCount == 1 && text.preferredHeight <= text.rectTransform.rect.height + 1,
                    "single complete instruction line " + text.text);
                var rect = text.rectTransform;
                var mesh = text.canvasRenderer.GetMesh();
                Check(mesh != null && mesh.vertexCount > 0, "visible panel instruction");
                foreach (var v in mesh.vertices)
                {
                    Vector3 pos = rect.parent.InverseTransformPoint(rect.TransformPoint(v));
                    // Printed title and ornament are part of the panel sprite, outside these two strips.
                    if (text == header && (pos.y < 236 || pos.y > 271)
                        || text == footer && (pos.y < -315 || pos.y > -281))
                        throw new InvalidOperationException("Panel instruction overlaps artwork " + text.name + " y=" + pos.y);
                }
            }
        }

        private static void Capture(PlayerItemInventoryUI ui, string[] ids, string fullName, string prefix = "")
        {
            var directory = Path.GetDirectoryName(HubItemPlayMode.ReportPath);
            var screen = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                if (fullName != null)
                    File.WriteAllBytes(Path.Combine(directory,fullName + ".png"),screen.EncodeToPNG());
                var cards = Cards(ui);
                for (int i=0; i<cards.Length; i++)
                {
                    var corners = new Vector3[4];
                    cards[i].GetWorldCorners(corners);
                    int x = Mathf.RoundToInt(corners[0].x), y = Mathf.RoundToInt(corners[0].y);
                    int w = Mathf.RoundToInt(corners[2].x)-x, h = Mathf.RoundToInt(corners[2].y)-y;
                    var crop = new Texture2D(w,h,TextureFormat.RGB24,false);
                    try
                    {
                        crop.SetPixels(screen.GetPixels(x,y,w,h));
                        crop.Apply();
                        File.WriteAllBytes(Path.Combine(directory,prefix+ids[i]+".png"),crop.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(crop); }
                }
            }
            finally { UnityEngine.Object.Destroy(screen); }
        }
    }
}
