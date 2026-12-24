using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Necrocis
{
    /// <summary>
    /// Player health heart HUD.
    /// Creates a top-left heart row and syncs it with Health.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHeartUI : MonoBehaviour
    {
        [Header("Auto Setup")]
        [SerializeField] private bool autoCreateRuntimeUI = true;
        [SerializeField] private bool keepCanvasAcrossScenes = true;
        [SerializeField] private bool autoFindHealth = true;

        [Header("References")]
        [SerializeField] private MonoBehaviour health;
        private IHealthDisplay healthDisplay;
        [SerializeField] private RectTransform heartContainer;
        public RectTransform HeartContainer => heartContainer;

        [Header("Sprites")]
        [SerializeField] private Sprite fullHeartSprite;
        public Sprite FullHeartSprite => fullHeartSprite;
        [SerializeField] private Sprite halfHeartSprite;
        [SerializeField] private Sprite emptyHeartSprite;

        [Header("Layout")]
        [SerializeField] private string canvasName = "PlayerHudCanvas";
        [SerializeField] private string heartContainerName = "HeartContainer";
        [SerializeField] private int canvasSortingOrder = 60;
        [SerializeField] private Vector2 canvasReferenceResolution = new Vector2(1920f, 1080f);
        [SerializeField] private Vector2 anchoredPosition = new Vector2(18f, -18f);
        [SerializeField] private Vector2 heartSize = new Vector2(38f, 38f);
        [SerializeField] private float spacing = -4f;

        [Header("Heart Mapping")]
        [SerializeField] private int healthPerHeart = 2;
        [SerializeField] private Color emptyHeartTint = new Color(1f, 1f, 1f, 0.35f);

        private static GameObject persistentCanvas;
        private readonly List<Image> heartImages = new List<Image>();

        private RectTransform boundLayoutContainer;
        private bool subscribed;
        private const float GroupGap = 5f;

        private void Awake()
        {
            EnsureUIReady();
            ResolveHealth();
        }

        private void OnEnable()
        {
            EnsureUIReady();
            ResolveHealth();
            TrySubscribeHealth();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            RefreshNow();
        }

        private void OnValidate()
        {
            if (Application.isPlaying && heartContainer != null && healthDisplay != null) RefreshNow();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            TryUnsubscribeHealth();
        }

        private void HandleSceneLoaded(Scene _, LoadSceneMode __)
        {
            EnsureUIReady();
            ResolveHealth();
            TrySubscribeHealth();
            RefreshNow();
        }

        private void ResolveHealth()
        {
            if(health!=null && healthDisplay?.Owner==health)return;
            if(health==null && !autoFindHealth)return;
            TryUnsubscribeHealth();
            healthDisplay=PlayerDisplayBindings.Health(health!=null?health.gameObject:gameObject);
            health=healthDisplay?.Owner as MonoBehaviour;
        }

        private void TrySubscribeHealth()
        {
            if (subscribed || health == null)
            {
                return;
            }

            healthDisplay.OnHealthChanged += HandleHealthChanged;
            subscribed = true;
        }

        private void TryUnsubscribeHealth()
        {
            if (!subscribed || healthDisplay == null)
            {
                subscribed = false;
                return;
            }

            healthDisplay.OnHealthChanged -= HandleHealthChanged;
            subscribed = false;
        }

        private void HandleHealthChanged(float current, float max)
        {
            RefreshHearts(current, max);
        }

        private void RefreshNow()
        {
            if (health == null)
            {
                return;
            }

            RefreshHearts(healthDisplay.CurrentHealth, healthDisplay.MaxHealth);
        }

        private void EnsureUIReady()
        {
            if (heartContainer != null)
            {
                ApplyContainerLayoutSettings();
                EnsureCanvasPersistence();
                return;
            }

            TryBindExistingUI();
            if (heartContainer != null)
            {
                ApplyContainerLayoutSettings();
                EnsureCanvasPersistence();
                return;
            }

            if (!autoCreateRuntimeUI)
            {
                return;
            }

            BuildRuntimeUI();
            ApplyContainerLayoutSettings();
            EnsureCanvasPersistence();
        }

        private void TryBindExistingUI()
        {
            GameObject canvasObject = GameObject.Find(canvasName);
            if (canvasObject == null)
            {
                return;
            }

            Transform existingContainer = canvasObject.transform.Find(heartContainerName);
            if (existingContainer != null)
            {
                heartContainer = existingContainer as RectTransform;
            }
        }

        private void BuildRuntimeUI()
        {
            if (persistentCanvas == null)
            {
                persistentCanvas = GameObject.Find(canvasName);
            }

            if (persistentCanvas == null)
            {
                persistentCanvas = new GameObject(
                    canvasName,
                    typeof(RectTransform),
                    typeof(Canvas),
                    typeof(CanvasScaler),
                    typeof(GraphicRaycaster));

                Canvas canvas = persistentCanvas.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = canvasSortingOrder;

                CanvasScaler scaler = persistentCanvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = canvasReferenceResolution;
            }

            Transform existing = persistentCanvas.transform.Find(heartContainerName);
            if (existing != null)
            {
                heartContainer = existing as RectTransform;
                ApplyContainerLayoutSettings();
                return;
            }

            GameObject containerObject = new GameObject(heartContainerName, typeof(RectTransform));
            containerObject.transform.SetParent(persistentCanvas.transform, false);
            heartContainer = containerObject.GetComponent<RectTransform>();

            heartContainer.anchorMin = new Vector2(0f, 1f);
            heartContainer.anchorMax = new Vector2(0f, 1f);
            heartContainer.pivot = new Vector2(0f, 1f);
            heartContainer.anchoredPosition = anchoredPosition;
            heartContainer.localScale = Vector3.one;

            ApplyContainerLayoutSettings();
        }

        private void EnsureCanvasPersistence()
        {
            if (!keepCanvasAcrossScenes || heartContainer == null)
            {
                return;
            }

            Canvas canvas = heartContainer.GetComponentInParent<Canvas>(true);
            if (canvas == null)
            {
                return;
            }

            persistentCanvas = canvas.gameObject;
            DontDestroyOnLoad(persistentCanvas);
        }

        private void RefreshHearts(float current, float maximum)
        {
            if (heartContainer == null) return;
            EnsureStrip();
            int max = Mathf.Clamp(Mathf.RoundToInt(maximum), 0, PlayerHealthRules.MaximumHP);
            int hp = Mathf.Clamp(Mathf.RoundToInt(current), 0, max);
            int perHeart = Mathf.Max(1, healthPerHeart);
            int count = (max + perHeart - 1) / perHeart;
            while (heartImages.Count > count)
            {
                int last = heartImages.Count - 1;
                var image = heartImages[last];
                heartImages.RemoveAt(last);
                image.gameObject.SetActive(false);
                Destroy(image.gameObject);
            }
            while (heartImages.Count < count)
            {
                var obj = new GameObject($"Heart_{heartImages.Count + 1}", typeof(RectTransform), typeof(Image));
                obj.transform.SetParent(heartContainer, false);
                var image = obj.GetComponent<Image>();
                image.raycastTarget = false;
                image.preserveAspect = true;
                heartImages.Add(image);
            }

            ApplyContainerLayoutSettings();
            for (int i = 0; i < count; i++)
                ApplyHeartState(heartImages[i], ToHeartSpriteUnits(Mathf.Clamp(hp - i * perHeart, 0, perHeart), perHeart));
        }

        private void EnsureStrip()
        {
            if (boundLayoutContainer == heartContainer) return;
            boundLayoutContainer = heartContainer;
            heartImages.Clear();
            // A persistent HUD canvas can be rebound to a newly loaded player.
            for (int i = heartContainer.childCount - 1; i >= 0; i--)
            {
                var child = heartContainer.GetChild(i);
                if (!child.name.StartsWith("Heart_", System.StringComparison.Ordinal) && child.name != "HealthAmount") continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            var layout = heartContainer.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) layout.enabled = false;
            var fitter = heartContainer.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;
            var oldBackdrop = heartContainer.GetComponent<Image>();
            if (oldBackdrop != null)
            {
                oldBackdrop.enabled = false;
                Destroy(oldBackdrop);
            }
        }

        private void ApplyContainerLayoutSettings()
        {
            if (heartContainer == null) return;
            var topLeft = new Vector2(0f, 1f);
            heartContainer.anchorMin = heartContainer.anchorMax = heartContainer.pivot = topLeft;
            heartContainer.anchoredPosition = anchoredPosition;
            if (boundLayoutContainer != heartContainer) return;
            float x = 0f;
            for (int i = 0; i < heartImages.Count; i++)
            {
                if (i > 0) x += spacing;
                if (i == 5) x += GroupGap;
                var rect = heartImages[i].rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = topLeft;
                rect.sizeDelta = heartSize;
                rect.anchoredPosition = new Vector2(x, 0f);
                x += heartSize.x;
            }
            heartContainer.sizeDelta = new Vector2(x, heartImages.Count > 0 ? heartSize.y : 0f);
        }

        private void ApplyHeartState(Image image, int units)
        {
            if (image == null)
            {
                return;
            }

            if (units >= 2)
            {
                image.sprite = fullHeartSprite != null ? fullHeartSprite : halfHeartSprite;
                image.color = Color.white;
                return;
            }

            if (units == 1)
            {
                image.sprite = halfHeartSprite != null ? halfHeartSprite : fullHeartSprite;
                image.color = Color.white;
                return;
            }

            image.sprite = emptyHeartSprite != null ? emptyHeartSprite : fullHeartSprite;
            image.color = emptyHeartSprite != null ? Color.white : emptyHeartTint;
        }

        private static int ToHeartSpriteUnits(int healthUnitsInHeart, int valuePerHeart)
        {
            if (healthUnitsInHeart <= 0)
            {
                return 0;
            }

            return healthUnitsInHeart >= valuePerHeart ? 2 : 1;
        }
    }
}
