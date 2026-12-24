using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Necrocis.RuntimeUiFactory;

namespace Necrocis
{
    [DisallowMultipleComponent]
    public class PlayerItemPickupNotifier : MonoBehaviour
    {
        [SerializeField] private float messageDuration = 2.2f;
        [SerializeField] private int fontSize = 28;

        private readonly Queue<IInventoryItemView> pending = new();
        private IInventoryDisplay inventory;
        private CanvasGroup panel;
        private RectTransform rect;
        private Image icon;
        private Text title, detail;
        private float elapsed;

        private void OnEnable()
        {
            inventory = PlayerDisplayBindings.Inventory(gameObject);
            if (inventory?.Owner != null) inventory.ItemAcquired += HandleItemAcquired;
            SceneManager.activeSceneChanged += ClearOnSceneChange;
            PlayerController.OnPlayerDied += Clear;
        }

        private void OnDisable()
        {
            if (inventory != null) inventory.ItemAcquired -= HandleItemAcquired;
            SceneManager.activeSceneChanged -= ClearOnSceneChange;
            PlayerController.OnPlayerDied -= Clear;
            Clear();
        }

        private void ClearOnSceneChange(Scene previous, Scene next) => Clear();

        private void Clear()
        {
            pending.Clear();
            if (panel != null) panel.gameObject.SetActive(false);
        }

        private void HandleItemAcquired(IInventoryItemView item)
        {
            if (item == null || inventory.IsRestoringSavedItems) return;
            pending.Enqueue(item);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
            {
                if (panel != null && panel.alpha > 0f) panel.alpha = 0f;
                return;
            }

            if (panel == null || !panel.gameObject.activeSelf)
            {
                if (pending.Count == 0) return;
                if (panel == null) BuildUi();
                Show(pending.Dequeue());
            }

            float duration = Mathf.Max(.8f, messageDuration);
            elapsed += Time.unscaledDeltaTime * (pending.Count > 0 ? 1.5f : 1f);
            float enter = Mathf.SmoothStep(0, 1, elapsed / .2f);
            float exit = Mathf.SmoothStep(0, 1, (duration - elapsed) / .24f);
            panel.alpha = enter * exit;
            rect.anchoredPosition = new Vector2(0, 244 - 24 * (1 - enter) + 12 * (1 - exit));
            icon.rectTransform.localScale = Vector3.one * (1.22f - .22f * enter);
            if (elapsed >= duration) panel.gameObject.SetActive(false);
        }

        private void Show(IInventoryItemView item)
        {
            elapsed = 0;
            icon.sprite = item.Icon;
            icon.enabled = icon.sprite != null;
            string label = string.IsNullOrWhiteSpace(item.DisplayName) ? item.ItemId : item.DisplayName;
            title.text = $"획득  ·  {label}";
            detail.text = item.Description ?? string.Empty;
            float x = icon.enabled ? 46 : 0;
            SetRect(title.rectTransform, Vector2.one * .5f, new Vector2(530, 38),
                new Vector2(x, string.IsNullOrWhiteSpace(detail.text) ? 0 : 26));
            SetRect(detail.rectTransform, Vector2.one * .5f, new Vector2(530, 55), new Vector2(x, -19));
            panel.gameObject.SetActive(true);
        }

        private void BuildUi()
        {
            var root = CreateUiObject("ItemPickupNotifierCanvas", transform);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 190;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var gold = new Color(1f, .8f, .49f);
            rect = CreateImage("Pickup", root.transform, new Color(.09f, .025f, .045f, .95f)).rectTransform;
            SetRect(rect, new Vector2(.5f, 0), new Vector2(660, 116), Vector2.zero);
            panel = rect.gameObject.AddComponent<CanvasGroup>();
            panel.blocksRaycasts = panel.interactable = false;
            foreach (float y in new[] { -57f, 57f })
                SetRect(CreateImage("Trim", rect, gold).rectTransform, Vector2.one * .5f,
                    new Vector2(660, 2), new Vector2(0, y));
            icon = CreateImage("Icon", rect, Color.white);
            icon.preserveAspect = true;
            SetRect(icon.rectTransform, Vector2.one * .5f, new Vector2(76, 76), new Vector2(-270, 0));
            var font = GameUiTheme.LoadFont();
            title = CreateText("Item", rect, "", font, fontSize, gold);
            detail = CreateText("Effect", rect, "", font, 22, new Color(1f, .93f, .86f));
            foreach (var line in new[] { title, detail })
            {
                line.alignment = TextAnchor.MiddleLeft;
                line.horizontalOverflow = HorizontalWrapMode.Wrap;
                line.verticalOverflow = VerticalWrapMode.Truncate;
                line.resizeTextMaxSize = line.fontSize;
                line.resizeTextMinSize = 16;
                line.resizeTextForBestFit = true;
            }
        }
    }
}
