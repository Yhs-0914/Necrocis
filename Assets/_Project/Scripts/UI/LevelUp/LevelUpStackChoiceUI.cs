using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class LevelUpStackChoiceUI : MonoBehaviour
{
    private const int VisibleChoiceCount = 5;
    private const float BioGambleResultRevealSeconds = 0.8f;

    private static readonly Color32 NormalBadgeColor = new Color32(58, 31, 37, 248);
    private static readonly Color32 BioGambleBadgeColor = new Color32(49, 28, 54, 250);
    private static readonly Color32 NormalValueColor = new Color32(236, 207, 199, 255);
    private static readonly Color32 UnknownValueColor = new Color32(246, 207, 99, 255);
    private static readonly Color32 PositiveValueColor = new Color32(143, 227, 136, 255);
    private static readonly Color32 ZeroValueColor = new Color32(193, 183, 183, 255);
    private static readonly Color32 NegativeValueColor = new Color32(255, 119, 119, 255);

    [Header("References")]
    [SerializeField] private GameObject levelUpCanvas;
    [SerializeField] private GameObject stackChoicePanel;
    [SerializeField] private Button[] statButtons = new Button[VisibleChoiceCount];

    [Header("Player Canvas")]
    [SerializeField] private bool attachScriptObjectToPlayer = true;
    [SerializeField] private bool createPlayerLevelUpCanvasIfMissing = true;
    [SerializeField] private string playerLevelUpCanvasName = "LevelUpCanvas";
    [SerializeField] private int canvasSortingOrder = 130;
    [SerializeField] private Vector2 canvasReferenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private bool compensatePlayerScaleForCanvas = true;

    [Header("Settings")]
    [SerializeField] private bool autoFindReferences = true;
    [SerializeField] private bool pauseGameWhileOpen = true;
    [SerializeField] private bool disableBuiltInLevelUpUI = true;
    [SerializeField] private float uiScaleMultiplier = 2.5f;

    [Header("Stat Sprites")]
    [SerializeField] private Sprite attackPowerSprite;
    [SerializeField] private Sprite attackRangeSprite;
    [SerializeField] private Sprite attackSpeedSprite;
    [SerializeField] private Sprite magicSprite;
    [SerializeField] private Sprite moveSpeedSprite;
    [UnityEngine.Serialization.FormerlySerializedAs("healthCardFrame")]
    [SerializeField] private Sprite cardFrame;

    private readonly List<LevelUpRewardType> currentChoices = new List<LevelUpRewardType>(VisibleChoiceCount);
    private readonly Dictionary<Button, UnityEngine.Events.UnityAction> boundButtonActions = new Dictionary<Button, UnityEngine.Events.UnityAction>();
    private readonly Text[] statValueTexts = new Text[VisibleChoiceCount];
    private readonly Text[] statRangeTexts = new Text[VisibleChoiceCount];
    private readonly Image[] statValueBadges = new Image[VisibleChoiceCount];

    private Canvas levelUpCanvasRoot;
    private ModalInputScope inputScope;
    private bool cachedAuthoredUIScale;
    private Vector3 authoredUIScale = Vector3.one;
    private bool selectionInProgress;
    private int selectionSerial;
    private readonly LevelUpCardFace[] cardFaces = new LevelUpCardFace[VisibleChoiceCount];
    private Sprite heartIcon;

    private void Awake()
    {
        RefreshUIContext();

        if (disableBuiltInLevelUpUI)
        {
            LevelUpUI[] allLevelUpUIs = FindObjectsByType<LevelUpUI>(FindObjectsSortMode.None);
            for (int i = 0; i < allLevelUpUIs.Length; i++)
            {
                if (allLevelUpUIs[i] != null)
                {
                    allLevelUpUIs[i].enabled = false;
                }
            }
        }

        HideUI(forceRestoreTimeScale: false);
    }

    private void OnEnable()
    {
        LevelUpManager.OnLevelUp += ShowLevelUpChoices;
        LevelUpManager.ChoicePresentationReset += ResetChoicePresentation;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        LevelUpManager.OnLevelUp -= ShowLevelUpChoices;
        LevelUpManager.ChoicePresentationReset -= ResetChoicePresentation;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindButtons();
        HideUI();
    }

    private void ResetChoicePresentation()
    {
        StopAllCoroutines();
        selectionInProgress = false;
        HideUI();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshUIContext();
        if (scene.name != SceneLoader.SCENE_MAIN_MENU && !SaveService.IsRestorePending && LevelUpManager.HasOpenStatChoice)
            ShowLevelUpChoices();
    }

    private void Update()
    {
        if (!SaveService.IsRestorePending) LevelUpManager.ResumeChoicePresentation();
        if (stackChoicePanel == null || !stackChoicePanel.activeInHierarchy || selectionInProgress || inputScope?.CanInteract != true)
        {
            return;
        }

        InputManager input = InputManager.Instance;
        if (input == null)
        {
            return;
        }

        int selectedIndex = GetKeyboardSelectedIndex(input);
        if (selectedIndex >= 0)
        {
            SelectChoice(selectedIndex);
        }
    }

    private void ShowLevelUpChoices()
    {
        RefreshUIContext();

        if (stackChoicePanel == null)
        {
            Debug.LogWarning("[LevelUpStackChoiceUI] Stack_Choice_UI reference is missing.");
            return;
        }

        currentChoices.Clear();
        currentChoices.AddRange(LevelUpManager.GetStatChoices(LevelUpChoiceService.BuildChoices));
        selectionInProgress = false;
        EnsureStatValueUI();

        LevelProgressionConfig config = LevelUpManager.Config;
        bool hasBioGamble = HasBioGamble(config);
        if (cardFrame == null) cardFrame = Resources.Load<Sprite>("UI/Inventory/inventory_card");
        if (heartIcon == null)
        {
            var hud = Object.FindFirstObjectByType<PlayerHeartUI>();
            if (hud != null) heartIcon = hud.FullHeartSprite;
        }

        for (int i = 0; i < statButtons.Length; i++)
        {
            Button button = statButtons[i];
            if (button == null)
            {
                continue;
            }

            bool canUse = i < currentChoices.Count;
            button.gameObject.SetActive(canUse);
            button.interactable = canUse;
            if (!canUse)
            {
                continue;
            }

            Image image = button.targetGraphic as Image;
            if (image == null)
            {
                image = button.GetComponent<Image>();
            }

            if (image == null)
            {
                continue;
            }

            image.sprite = cardFrame;
            image.preserveAspect = true;
            if (cardFaces[i] == null) cardFaces[i] = LevelUpCardFace.Create(button.transform);
            cardFaces[i].Show(currentChoices[i], heartIcon, GetStatArtwork(currentChoices[i]));
            UpdateStatValueDisplay(i, currentChoices[i], config, hasBioGamble);
        }

        ShowUI();
    }

    private static bool IsHealthReward(LevelUpRewardType type) =>
        type == LevelUpRewardType.MaxHealth || type == LevelUpRewardType.RestoreHealth;

    private void SelectChoice(int index)
    {
        if (inputScope?.CanInteract != true) return;
        Debug.Log($"[LevelUpStackChoiceUI] SelectChoice called. index={index}, currentChoices={currentChoices.Count}, panelActive={(stackChoicePanel != null && stackChoicePanel.activeInHierarchy)}");

        if (selectionInProgress)
        {
            Debug.Log("[LevelUpStackChoiceUI] SelectChoice ignored: selectionInProgress=true");
            AudioManager.Instance?.PlaySFX("UIInvalid");
            return;
        }

        if (index < 0 || index >= currentChoices.Count)
        {
            Debug.LogWarning($"[LevelUpStackChoiceUI] SelectChoice ignored: invalid index {index}");
            AudioManager.Instance?.PlaySFX("UIInvalid");
            return;
        }

        var recipient = GrowthChoiceBindings.ResolveRecipient?.Invoke();
        if (!LevelUpManager.HasOpenStatChoice || recipient == null || !recipient.IsAvailable) return;
        PlayStatSelectionSfx(currentChoices[index]);
        selectionInProgress = true;
        SetButtonsInteractable(false);

        int? bioGambleResult = null;
        recipient.CommitGrowthChoice(() =>
        {
            bioGambleResult = ApplyStat(currentChoices[index], recipient);
            LevelUpChoiceService.RecordSelection(currentChoices[index]);
        });

        if (bioGambleResult.HasValue && !IsHealthReward(currentChoices[index]))
        {
            levelPrompt.text = $"바이오 갬블   ·   {bioGambleResult.Value:+0;-0;0}";
            ShowBioGambleResult(index, bioGambleResult.Value);
            StartCoroutine(CompleteBioGambleSelectionAfterReveal());
            return;
        }

        CompleteSelection();
    }

    private void CompleteSelection()
    {
        if (LevelUpManager.HasPendingLevelUp())
        {
            HideUI();
            StartCoroutine(ProcessPendingLevelUpNextFrame());
            return;
        }

        HideUI();
        GrantPostLevelUpInvincibility();
        selectionInProgress = false;
    }

    private IEnumerator CompleteBioGambleSelectionAfterReveal()
    {
        yield return new WaitForSecondsRealtime(BioGambleResultRevealSeconds);
        CompleteSelection();
    }

    private IEnumerator ProcessPendingLevelUpNextFrame()
    {
        yield return null;
        LevelUpManager.ProcessNextPendingLevelUp();
        selectionInProgress = false;
    }

    private int? ApplyStat(LevelUpRewardType statType, IPlayerGrowthRecipient recipient)
    {
        string source = $"LevelUpStackChoiceUI_{statType}_{selectionSerial++}";
        bool ownsBioGamble = GrowthChoiceBindings.OwnsBioGamble?.Invoke(recipient) ?? false;
        return LevelUpChoiceService.ApplyRewardTo(recipient,ownsBioGamble,LevelUpManager.Config,statType,source,LevelUpManager.RecordResolvedModifier);
    }

    private static bool HasBioGamble(LevelProgressionConfig config)
        => config != null && config.bioGambleEnabled && (GrowthChoiceBindings.AnyPlayerOwnsBioGamble?.Invoke() ?? false);

    private static void PlayStatSelectionSfx(LevelUpRewardType statType)
    {
        string soundKey = statType switch
        {
            LevelUpRewardType.AttackPower => "StatAttackPowerSelect",
            LevelUpRewardType.AttackRange => "StatAttackRangeSelect",
            LevelUpRewardType.AttackSpeed => "StatAttackRangeSelect",
            LevelUpRewardType.Magic => "StatMagicSelect",
            LevelUpRewardType.MoveSpeed => "StatMoveSpeedSelect",
            LevelUpRewardType.MaxHealth => "StatHealthSelect",
            LevelUpRewardType.RestoreHealth => "StatHealthSelect",
            _ => "UISelect"
        };

        AudioManager.Instance?.PlaySFX(soundKey);
    }

    private void EnsureStatValueUI()
    {
        if (statButtons == null)
        {
            return;
        }

        for (int i = 0; i < statButtons.Length && i < VisibleChoiceCount; i++)
        {
            Button button = statButtons[i];
            if (button == null)
            {
                continue;
            }

            Transform existingBadge = button.transform.Find("DynamicStatValueBadge");
            GameObject badgeObject;
            if (existingBadge != null)
            {
                badgeObject = existingBadge.gameObject;
            }
            else
            {
                badgeObject = new GameObject(
                    "DynamicStatValueBadge",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                badgeObject.layer = button.gameObject.layer;
                badgeObject.transform.SetParent(button.transform, false);
            }

            RectTransform badgeRect = badgeObject.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.26f, 0.39f);
            badgeRect.anchorMax = new Vector2(0.74f, 0.54f);
            badgeRect.anchoredPosition = Vector2.zero;
            badgeRect.sizeDelta = Vector2.zero;
            badgeRect.localScale = Vector3.one;

            Image badgeImage = badgeObject.GetComponent<Image>();
            badgeImage.color = NormalBadgeColor;
            badgeImage.raycastTarget = false;

            Outline badgeOutline = badgeObject.GetComponent<Outline>();
            if (badgeOutline == null)
            {
                badgeOutline = badgeObject.AddComponent<Outline>();
            }
            badgeOutline.effectColor = new Color32(31, 15, 21, 230);
            badgeOutline.effectDistance = new Vector2(1f, -1f);
            badgeOutline.useGraphicAlpha = true;

            statValueBadges[i] = badgeImage;
            statValueTexts[i] = BadgeText(badgeRect, "Value", 18, 12);
            statRangeTexts[i] = BadgeText(badgeRect, "Range", 8, 5);
            badgeObject.transform.SetAsLastSibling();
        }
    }

    private static Text BadgeText(RectTransform badge, string name, int size, int minimum)
    {
        var region = badge.Find(name) as RectTransform;
        if (region == null)
        {
            region = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            region.gameObject.layer = badge.gameObject.layer;
            region.SetParent(badge, false);
        }
        else
        {
            var existing = region.GetComponentInChildren<Text>(true);
            if (existing != null) return existing;
            var obsolete = region.GetComponent<Graphic>();
            if (obsolete != null) obsolete.enabled = false;
        }
        return LevelUpCardFace.CreateText(region, size, minimum);
    }

    private static void SetBadgeLayout(Text value, Text range, bool twoLines)
    {
        var main = (RectTransform)value.transform.parent;
        var sub = (RectTransform)range.transform.parent;
        main.anchorMin = new Vector2(.025f, twoLines ? .32f : 0f);
        main.anchorMax = new Vector2(.975f, 1f);
        main.offsetMin = main.offsetMax = Vector2.zero;
        sub.anchorMin = new Vector2(.02f, 0f);
        sub.anchorMax = new Vector2(.98f, .32f);
        sub.offsetMin = sub.offsetMax = Vector2.zero;
        sub.gameObject.SetActive(twoLines);
    }

    private void UpdateStatValueDisplay(
        int index,
        LevelUpRewardType statType,
        LevelProgressionConfig config,
        bool hasBioGamble)
    {
        if (!TryGetStatValueUI(index, out Image badge, out Text valueText, out Text rangeText))
        {
            return;
        }

        // The same button may show a health reward now and a numeric stat next time.
        bool healthReward = IsHealthReward(statType);
        bool showValue = !healthReward || hasBioGamble;
        badge.gameObject.SetActive(showValue);
        if (!showValue)
        {
            valueText.text = rangeText.text = string.Empty;
            return;
        }

        SetBadgeLayout(valueText, rangeText, hasBioGamble && !healthReward);
        if (hasBioGamble)
        {
            badge.color = BioGambleBadgeColor;
            valueText.text = "?";
            valueText.color = UnknownValueColor;
            rangeText.text = healthReward ? string.Empty : "x0 / x1 / x2";
            rangeText.color = NormalValueColor;
            return;
        }

        float displayedValue = 1f;
        bool isPercent = false;
        CharacterStatType characterStatType = (CharacterStatType)statType;
        if (config != null && config.TryGetLevelUpStatValue(characterStatType, out LevelUpStatValueConfig valueConfig))
        {
            displayedValue = valueConfig.value;
            isPercent = valueConfig.mode == CharacterStatModifierMode.PercentAdd
                || characterStatType == CharacterStatType.Magic;
        }

        badge.color = NormalBadgeColor;
        valueText.text = FormatSignedValue(displayedValue) + (isPercent ? "%" : string.Empty);
        valueText.color = NormalValueColor;
        rangeText.text = string.Empty;
    }

    private void ShowBioGambleResult(int selectedIndex, int result)
    {
        if (!TryGetStatValueUI(selectedIndex, out Image badge, out Text valueText, out Text rangeText))
        {
            return;
        }

        badge.color = BioGambleBadgeColor;
        SetBadgeLayout(valueText, rangeText, false);
        valueText.text = $"x{result}";
        valueText.color = result > 0
            ? PositiveValueColor
            : result < 0
                ? NegativeValueColor
                : ZeroValueColor;
        rangeText.text = string.Empty;
    }

    private bool TryGetStatValueUI(int index, out Image badge, out Text valueText, out Text rangeText)
    {
        badge = null;
        valueText = null;
        rangeText = null;

        if (index < 0 || index >= VisibleChoiceCount)
        {
            return false;
        }

        badge = statValueBadges[index];
        valueText = statValueTexts[index];
        rangeText = statRangeTexts[index];
        return badge != null && valueText != null && rangeText != null;
    }

    private static string FormatSignedValue(float value)
    {
        string magnitude = Mathf.Abs(value).ToString("0.##", CultureInfo.InvariantCulture);
        if (value > 0f)
        {
            return $"+{magnitude}";
        }

        if (value < 0f)
        {
            return $"-{magnitude}";
        }

        return "0";
    }

    private void ResolveReferences()
    {
        if (levelUpCanvas == null && levelUpCanvasRoot != null)
        {
            levelUpCanvas = levelUpCanvasRoot.gameObject;
        }

        if (!autoFindReferences)
        {
            return;
        }

        if (stackChoicePanel == null && levelUpCanvasRoot != null)
        {
            Transform panel = levelUpCanvasRoot.transform.Find("Stack_Choice_UI");
            if (panel != null)
            {
                stackChoicePanel = panel.gameObject;
            }
        }

        if (stackChoicePanel == null && levelUpCanvas != null)
        {
            Transform panel = levelUpCanvas.transform.Find("Stack_Choice_UI");
            if (panel != null)
            {
                stackChoicePanel = panel.gameObject;
            }
        }

        if (stackChoicePanel == null)
        {
            GameObject found = FindSceneObjectByName("Stack_Choice_UI");
            if (found != null)
            {
                stackChoicePanel = found;
            }
        }

        if (statButtons == null || statButtons.Length != 5 || statButtons.Any(button => button == null))
        {
            statButtons = new Button[VisibleChoiceCount];
            if (stackChoicePanel == null)
            {
                return;
            }

            Button[] buttons = stackChoicePanel.GetComponentsInChildren<Button>(true);
            for (int i = 1; i <= VisibleChoiceCount; i++)
            {
                statButtons[i - 1] = buttons.FirstOrDefault(button => button != null && button.name == $"Stack{i}");
            }

            if (statButtons.Any(button => button == null))
            {
                Button[] ordered = buttons
                    .Where(button => button != null)
                    .OrderBy(button => button.transform.GetSiblingIndex())
                    .ToArray();

                int cursor = 0;
                for (int i = 0; i < statButtons.Length && cursor < ordered.Length; i++)
                {
                    if (statButtons[i] != null)
                    {
                        continue;
                    }

                    while (cursor < ordered.Length && statButtons.Contains(ordered[cursor]))
                    {
                        cursor++;
                    }

                    if (cursor < ordered.Length)
                    {
                        statButtons[i] = ordered[cursor];
                        cursor++;
                    }
                }
            }
        }
    }

    private void BindButtons()
    {
        ResolveReferences();

        if (boundButtonActions.Count > 0)
        {
            HashSet<Button> activeButtons = new HashSet<Button>(statButtons.Where(button => button != null));
            List<Button> staleButtons = new List<Button>();

            foreach (KeyValuePair<Button, UnityEngine.Events.UnityAction> pair in boundButtonActions)
            {
                Button boundButton = pair.Key;
                if (boundButton == null || !activeButtons.Contains(boundButton))
                {
                    if (boundButton != null)
                    {
                        boundButton.onClick.RemoveListener(pair.Value);
                    }

                    staleButtons.Add(boundButton);
                }
            }

            for (int i = 0; i < staleButtons.Count; i++)
            {
                boundButtonActions.Remove(staleButtons[i]);
            }
        }

        for (int i = 0; i < statButtons.Length; i++)
        {
            Button button = statButtons[i];
            if (button == null)
            {
                continue;
            }

            if (boundButtonActions.TryGetValue(button, out UnityEngine.Events.UnityAction existingAction))
            {
                button.onClick.RemoveListener(existingAction);
            }

            int captured = i;
            UnityEngine.Events.UnityAction action = () => SelectChoice(captured);
            button.onClick.AddListener(action);
            boundButtonActions[button] = action;
        }
    }

    private void UnbindButtons()
    {
        if (boundButtonActions.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<Button, UnityEngine.Events.UnityAction> pair in boundButtonActions)
        {
            if (pair.Key != null)
            {
                pair.Key.onClick.RemoveListener(pair.Value);
            }
        }

        boundButtonActions.Clear();
    }

    private void RefreshUIContext()
    {
        EnsureEventSystem();
        EnsurePlayerOwnedCanvasHierarchy();
        ResolveReferences();
        BindButtons();
    }

    private int GetKeyboardSelectedIndex(InputManager input)
    {
        if (input.Digit1Action.WasPressedThisFrame() && currentChoices.Count >= 1) return 0;
        if (input.Digit2Action.WasPressedThisFrame() && currentChoices.Count >= 2) return 1;
        if (input.Digit3Action.WasPressedThisFrame() && currentChoices.Count >= 3) return 2;
        if (input.Digit4Action.WasPressedThisFrame() && currentChoices.Count >= 4) return 3;
        if (input.Digit5Action.WasPressedThisFrame() && currentChoices.Count >= 5) return 4;
        return -1;
    }

    private void EnsurePlayerOwnedCanvasHierarchy()
    {
        PlayerController player = ResolvePlayerController();
        if (player == null)
        {
            return;
        }

        Transform playerTransform = player.transform;
        if (attachScriptObjectToPlayer && transform != playerTransform && transform.parent != playerTransform)
        {
            transform.SetParent(playerTransform, false);
        }

        levelUpCanvasRoot = FindOrCreatePlayerLevelUpCanvas(playerTransform);
        if (levelUpCanvasRoot != null)
        {
            levelUpCanvas = levelUpCanvasRoot.gameObject;
        }

        if (stackChoicePanel == null)
        {
            Transform panelInCanvas = levelUpCanvasRoot != null ? levelUpCanvasRoot.transform.Find("Stack_Choice_UI") : null;
            if (panelInCanvas != null)
            {
                stackChoicePanel = panelInCanvas.gameObject;
            }
        }

        if (stackChoicePanel == null)
        {
            GameObject found = FindSceneObjectByName("Stack_Choice_UI");
            if (found != null)
            {
                stackChoicePanel = found;
            }
        }

        if (stackChoicePanel != null && levelUpCanvasRoot != null && stackChoicePanel.transform.parent != levelUpCanvasRoot.transform)
        {
            stackChoicePanel.transform.SetParent(levelUpCanvasRoot.transform, false);
        }

        ApplyCanvasParentScaleCompensation(playerTransform);
        NormalizeStackChoiceRect();
    }

    private Canvas FindOrCreatePlayerLevelUpCanvas(Transform playerTransform)
    {
        if (playerTransform == null)
        {
            return null;
        }

        Transform existing = playerTransform.Find(playerLevelUpCanvasName);
        if (existing != null)
        {
            Canvas existingCanvas = existing.GetComponent<Canvas>();
            if (existingCanvas != null)
            {
                ConfigureCanvas(existingCanvas);
                return existingCanvas;
            }
        }

        if (!createPlayerLevelUpCanvasIfMissing)
        {
            return null;
        }

        GameObject canvasObject = new GameObject(
            playerLevelUpCanvasName,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        canvasObject.transform.SetParent(playerTransform, false);
        Canvas createdCanvas = canvasObject.GetComponent<Canvas>();
        ConfigureCanvas(createdCanvas);

        RectTransform rect = canvasObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        return createdCanvas;
    }

    private void ConfigureCanvas(Canvas canvas)
    {
        if (canvas == null)
        {
            return;
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = canvasReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        if (canvas.GetComponent<GraphicRaycaster>() == null)
        {
            canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    private void NormalizeStackChoiceRect()
    {
        if (stackChoicePanel == null)
        {
            return;
        }

        RectTransform rect = stackChoicePanel.GetComponent<RectTransform>();
        if (rect == null)
        {
            return;
        }

        if (!cachedAuthoredUIScale)
        {
            authoredUIScale = rect.localScale;
            cachedAuthoredUIScale = true;
        }

        rect.localScale = authoredUIScale * Mathf.Max(0.1f, uiScaleMultiplier);
        rect.localRotation = Quaternion.identity;
        rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);
    }

    private void ApplyCanvasParentScaleCompensation(Transform playerTransform)
    {
        if (!compensatePlayerScaleForCanvas || levelUpCanvasRoot == null || playerTransform == null)
        {
            return;
        }

        Vector3 parentScale = playerTransform.lossyScale;
        float x = Mathf.Max(0.0001f, Mathf.Abs(parentScale.x));
        float y = Mathf.Max(0.0001f, Mathf.Abs(parentScale.y));

        RectTransform canvasRect = levelUpCanvasRoot.GetComponent<RectTransform>();
        if (canvasRect != null)
        {
            canvasRect.localScale = new Vector3(1f / x, 1f / y, 1f);
        }
    }

    private Text levelPrompt;
    private Coroutine reveal;
    private CanvasGroup choiceGroup;

    private void PrepareLevelPrompt()
    {
        if (levelPrompt == null)
        {
            var background = stackChoicePanel.transform.Find("Background_Image")?.GetComponent<Image>();
            var parent = background != null ? background.transform : stackChoicePanel.transform;
            var anchor = new Vector2(.5f, background != null ? 164f / 1064f : .5f);
            if (background != null && background.sprite != null && background.sprite.name == "스탯창")
            {
                // [선택] is baked into the art. Reuse the matching motif one repeat to the right.
                var patch = RuntimeUiFactory.CreateUiObject("FooterPattern", parent).AddComponent<RawImage>();
                patch.raycastTarget = false;
                patch.texture = background.sprite.texture;
                patch.uvRect = new Rect(1970f / 2453f, 135f / 1064f, 112f / 2453f, 58f / 1064f);
                patch.rectTransform.anchorMin = anchor - new Vector2(56f / 2453f, 29f / 1064f);
                patch.rectTransform.anchorMax = anchor + new Vector2(56f / 2453f, 29f / 1064f);
                patch.rectTransform.sizeDelta = Vector2.zero;
                patch.rectTransform.anchoredPosition = Vector2.zero;
            }
            levelPrompt = RuntimeUiFactory.CreateText("LevelPrompt", parent, "",
                GameUiTheme.LoadFont(), 31, Color.white);
            RuntimeUiFactory.SetRect(levelPrompt.rectTransform, anchor, new Vector2(980, 60),
                background != null ? Vector2.zero : new Vector2(0, -110));
            levelPrompt.rectTransform.localScale = Vector3.one * .4f;
            levelPrompt.alignment = TextAnchor.MiddleCenter;
        }
        string guide = LevelUpManager.HasPendingLevelUp()
            ? "하나 선택 후 다음 선택이 이어집니다"
            : "능력치 하나를 선택하세요";
        levelPrompt.text = $"레벨 업   Lv. {LevelUpManager.GetCurrentLevel()}   ·   {guide}";
    }

    private IEnumerator RevealChoices()
    {
        Vector3 scale = authoredUIScale * Mathf.Max(.1f, uiScaleMultiplier);
        for (float t = 0; t < .23f; t += Time.unscaledDeltaTime)
        {
            float progress = t / .23f;
            choiceGroup.alpha = Mathf.SmoothStep(.25f, 1f, progress * 1.4f);
            stackChoicePanel.transform.localScale = scale * (1f - .07f * Mathf.Pow(1f - progress, 3));
            yield return null;
        }
        choiceGroup.alpha = 1f;
        stackChoicePanel.transform.localScale = scale;
        reveal = null;
    }

    private void ShowUI()
    {
        EnsureEventSystem();

        if (stackChoicePanel == null)
        {
            return;
        }

        if (!stackChoicePanel.activeSelf)
        {
            stackChoicePanel.SetActive(true);
        }

        stackChoicePanel.transform.SetAsLastSibling();
        PrepareLevelPrompt();
        if (!stackChoicePanel.TryGetComponent(out choiceGroup))
            choiceGroup = stackChoicePanel.AddComponent<CanvasGroup>();
        if (reveal != null) StopCoroutine(reveal);
        reveal = StartCoroutine(RevealChoices());

        inputScope ??= new ModalInputScope(this,
            levelUpCanvasRoot != null ? levelUpCanvasRoot.gameObject : stackChoicePanel, pauseGameWhileOpen);
    }

    private void HideUI(bool forceRestoreTimeScale = true)
    {
        if (reveal != null)
        {
            StopCoroutine(reveal);
            reveal = null;
            if (choiceGroup != null) choiceGroup.alpha = 1f;
            if (stackChoicePanel != null) NormalizeStackChoiceRect();
        }
        if (stackChoicePanel != null && stackChoicePanel.activeSelf) stackChoicePanel.SetActive(false);
        inputScope?.Dispose(); inputScope = null;
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (statButtons == null)
        {
            return;
        }

        for (int i = 0; i < statButtons.Length; i++)
        {
            if (statButtons[i] != null)
            {
                statButtons[i].interactable = interactable;
            }
        }
    }

    private void GrantPostLevelUpInvincibility()
    {
        Health health = FindFirstObjectByType<Health>();
        if (health != null)
        {
            health.GrantTemporaryInvincibility(1f);
        }
    }

    private Sprite GetStatArtwork(LevelUpRewardType statType)
    {
        return statType switch
        {
            LevelUpRewardType.AttackPower => attackPowerSprite,
            LevelUpRewardType.AttackRange => attackRangeSprite,
            LevelUpRewardType.AttackSpeed => attackSpeedSprite,
            LevelUpRewardType.Magic => magicSprite,
            LevelUpRewardType.MoveSpeed => moveSpeedSprite,
            _ => null
        };
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            eventSystem = esObj.AddComponent<EventSystem>();
        }

        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
        {
            inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        if (!eventSystem.enabled)
        {
            eventSystem.enabled = true;
        }

        if (!inputModule.enabled)
        {
            inputModule.enabled = true;
        }
    }

    private static PlayerController ResolvePlayerController()
    {
        PlayerController player = PlayerController.Instance;
        if (player == null)
        {
            player = Object.FindFirstObjectByType<PlayerController>();
        }

        return player;
    }

    private static GameObject FindSceneObjectByName(string objectName)
    {
        Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform tr = allTransforms[i];
            if (tr == null || !tr.gameObject.scene.IsValid())
            {
                continue;
            }

            if (tr.name == objectName)
            {
                return tr.gameObject;
            }
        }

        return null;
    }

}
