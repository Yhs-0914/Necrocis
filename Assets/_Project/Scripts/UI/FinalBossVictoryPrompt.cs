using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Necrocis.RuntimeUiFactory;

namespace Necrocis
{
    /// <summary>Scene-owned victory confirmation; declining leaves the completed arena playable.</summary>
    [DisallowMultipleComponent]
    public sealed class FinalBossVictoryPrompt : MonoBehaviour
    {
        private bool scheduled, answered, leaving;
        private GameObject canvasObject;
        private Text status;
        private string clearSaveError;
        private ModalInputScope inputScope;
        private bool previousCursorVisible;
        private CursorLockMode previousCursorLock;
        private GameObject previousSelection;

        public bool IsOpen { get; private set; }
        public Button YesButton { get; private set; }
        public Button NoButton { get; private set; }
        public Canvas PromptCanvas => canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;

        public void Schedule() => Schedule(true, string.Empty);

        public void Schedule(bool clearSaved, string saveError)
        {
            clearSaveError = clearSaved ? string.Empty : saveError;
            if (scheduled || answered) return;
            scheduled = true;
            StartCoroutine(ShowAfterVictory());
        }

        private IEnumerator ShowAfterVictory()
        {
            yield return new WaitForSecondsRealtime(5f);
            // Let any pause/level-up screen finish before taking ownership of input.
            while (Time.timeScale <= 0f) yield return null;
            if (SessionActionBindings.Menu.IsPlayerDead) yield break;
            Show();
        }

        private void Show()
        {
            if (IsOpen || answered) return;
            EnsureEventSystem();
            BuildInterface();
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            previousCursorVisible = Cursor.visible;
            previousCursorLock = Cursor.lockState;
            IsOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            canvasObject.SetActive(true);
            if (!string.IsNullOrEmpty(clearSaveError))
                status.text = "저장에 실패했습니다. ‘메인 메뉴로’를 누르면 다시 저장합니다.";
            NoButton.Select();
            inputScope = new ModalInputScope(this, canvasObject, true, allowAuxiliary: false);
            AudioManager.Instance?.PlaySFX("SettingsOpen");
        }

        public void Decline()
        {
            if (!IsOpen || leaving || inputScope?.CanInteract != true) return;
            answered = true;
            canvasObject.SetActive(false);
            RestoreInput();
            AudioManager.Instance?.PlaySFX("UIClose");
        }

        public void ReturnToMainMenu()
        {
            if (!IsOpen || leaving || inputScope?.CanInteract != true) return;
            if(!SessionActionBindings.Menu.TryPrepareVictoryReturn(ref clearSaveError,out var message))
            {
                status.text=message;AudioManager.Instance?.PlaySFX("UIInvalid");return;
            }
            leaving = true;
            answered = true;
            YesButton.interactable = NoButton.interactable = false;
            SessionActionBindings.Menu.SaveSettings();
            AudioManager.Instance?.PlaySFX("UISelect");
            RestoreInput();
            // Leave only after the fixed clear operation has completed.
            SessionActionBindings.Menu.LoadMainMenu();
        }

        private void RestoreInput()
        {
            if (!IsOpen) return;
            IsOpen = false;
            inputScope?.Dispose(); inputScope = null;
            Cursor.visible = previousCursorVisible;
            Cursor.lockState = previousCursorLock;
            if (EventSystem.current != null && InputManager.ExistingInstance != null && InputManager.ExistingInstance.Contexts.Count == 0)
                EventSystem.current.SetSelectedGameObject(previousSelection);

        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (canvasObject != null) canvasObject.SetActive(false);
            RestoreInput();
        }

        private void BuildInterface()
        {
            if (canvasObject != null) return;
            canvasObject = CreateUiObject("FinalBossVictoryCanvas", transform);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            Image dim = CreateImage("Backdrop", canvasObject.transform, new Color(.005f, .002f, .006f, .76f));
            Stretch(dim.rectTransform);
            Image panel = CreateImage("VictoryPanel", dim.transform, new Color(.055f, .012f, .024f, .98f));
            SetRect(panel.rectTransform, Vector2.one * .5f, new Vector2(860f, 500f), Vector2.zero);
            Outline border = panel.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(.67f, .12f, .08f, .95f);
            border.effectDistance = new Vector2(3f, -3f);
            Font font = GameUiTheme.LoadFont();
            Text title = CreateText("Title", panel.transform, "대뇌 처치", font, 54, new Color(1f, .84f, .53f));
            SetRect(title.rectTransform, Vector2.one * .5f, new Vector2(700f, 66f), new Vector2(0f, 168f));
            title.alignment = TextAnchor.MiddleCenter;
            var progress = PlayerDisplayBindings.Progression;
            if (progress != null)
            {
                string job = progress.Job switch
                {
                    JobType.Warrior => "전사",
                    JobType.Archer => "궁수",
                    JobType.Mage => "법사",
                    _ => "미전직"
                };
                var summary = CreateText("RunSummary", panel.transform,
                    $"{job}   ·   Lv.{progress.Level}", font, 28, new Color(.8f, .94f, .9f));
                SetRect(summary.rectTransform, Vector2.one * .5f, new Vector2(720, 48), new Vector2(0, 96));
                summary.alignment = TextAnchor.MiddleCenter;
            }
            var divider = CreateImage("Divider", panel.transform, new Color(.78f, .45f, .25f, .72f));
            SetRect(divider.rectTransform, Vector2.one * .5f, new Vector2(660, 2), new Vector2(0, 55));
            Text question = CreateText("Question", panel.transform, "메인 메뉴로 돌아가시겠습니까?", font, 30, new Color(1f, .91f, .8f));
            SetRect(question.rectTransform, Vector2.one * .5f, new Vector2(730f, 66f), new Vector2(0f, -5f));
            question.alignment = TextAnchor.MiddleCenter;
            question.horizontalOverflow = HorizontalWrapMode.Wrap;
            YesButton = CreateChoice(panel.transform, "YesButton", "메인 메뉴로", new Vector2(-178f, -100f), font);
            NoButton = CreateChoice(panel.transform, "NoButton", "여기 남기", new Vector2(178f, -100f), font);
            YesButton.onClick.AddListener(ReturnToMainMenu);
            NoButton.onClick.AddListener(Decline);
            Navigation navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = NoButton, selectOnRight = NoButton };
            YesButton.navigation = navigation;
            navigation.selectOnLeft = navigation.selectOnRight = YesButton;
            NoButton.navigation = navigation;
            status = CreateText("Status", panel.transform, string.Empty, font, 22, new Color(1f, .55f, .45f));
            SetRect(status.rectTransform, Vector2.one * .5f, new Vector2(780f, 76f), new Vector2(0f, -187f));
            status.alignment = TextAnchor.MiddleCenter;
            status.horizontalOverflow = HorizontalWrapMode.Wrap;
            status.resizeTextForBestFit = true;
            status.resizeTextMinSize = 16;
            status.resizeTextMaxSize = 22;
        }

        private static Button CreateChoice(Transform parent, string name, string label, Vector2 position, Font font)
        {
            Image image = CreateImage(name, parent, Color.white);
            SetRect(image.rectTransform, Vector2.one * .5f, new Vector2(300f, 70f), position);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(.21f, .06f, .09f);
            colors.highlightedColor = colors.selectedColor = new Color(.49f, .16f, .11f);
            colors.pressedColor = new Color(.33f, .08f, .05f);
            colors.fadeDuration = .1f;
            button.colors = colors;
            Outline outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.8f, .48f, .16f, .65f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            Text text = CreateText("Label", image.transform, label, font, 34, new Color(1f, .87f, .62f));
            Stretch(text.rectTransform);
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }
}
