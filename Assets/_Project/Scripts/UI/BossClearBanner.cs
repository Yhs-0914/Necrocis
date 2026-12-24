using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static Necrocis.RuntimeUiFactory;

namespace Necrocis
{
    internal static class BossClearBanner
    {
        // Owned by the arena, with no input scope or reward callbacks.
        internal static IEnumerator Show(Transform arena, BiomeType biome, bool hasPortal)
        {
            var root = CreateUiObject("BossClearBanner", arena);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            var group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            var accent = BossIntroPresentation.Accent(biome);
            var panel = CreateImage("Panel", root.transform, new Color(.09f, .018f, .045f, .94f));
            SetRect(panel.rectTransform, Vector2.one, new Vector2(564, 138), new Vector2(-312, -100));
            var trim = CreateImage("Trim", panel.transform, accent);
            SetRect(trim.rectTransform, Vector2.one * .5f, new Vector2(5, 110), new Vector2(-271, 0));
            var font = GameUiTheme.LoadFont();
            var title = CreateText("Title", panel.transform, BossIntroPresentation.ResolveBossTitle(biome) + " 처치",
                font, 34, accent);
            SetRect(title.rectTransform, Vector2.one * .5f, new Vector2(510, 48), new Vector2(0, 27));
            title.alignment = TextAnchor.MiddleCenter;
            var relics = WorldProgressBindings.Relics;
            string progress = relics != null && relics.IsAvailable && relics.HasRelic(biome)
                ? $"부산물 {relics.Count}/4" : "봉쇄 해제";
            var detail = CreateText("Next", panel.transform,
                hasPortal ? progress + "   ·   방 중앙의 포털로 귀환" : progress, font, 24, Color.white);
            SetRect(detail.rectTransform, Vector2.one * .5f, new Vector2(526, 42), new Vector2(0, -28));
            detail.alignment = TextAnchor.MiddleCenter;

            const float duration = 3.2f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (PlayerController.Instance != null && PlayerController.Instance.IsDead) break;
                float enter = Mathf.SmoothStep(0f, 1f, t / .24f);
                float exit = Mathf.SmoothStep(0f, 1f, (duration - t) / .38f);
                group.alpha = Time.timeScale > 0f ? enter * exit : 0f;
                panel.rectTransform.anchoredPosition = new Vector2(-312 + 72 * (1 - enter), -100);
                yield return null;
            }
            Object.Destroy(root);
        }
    }
}
