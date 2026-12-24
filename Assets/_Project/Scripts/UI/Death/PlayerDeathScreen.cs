using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using static Necrocis.RuntimeUiFactory;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Necrocis
{
    [DisallowMultipleComponent]
    public class PlayerDeathScreen : MonoBehaviour
    {
        private const int SortingOrder = 9999;
        private const string DeathArtworkResourcePath = "UI/Death/death_screen";

        [Header("Artwork")]
        [SerializeField] private Sprite deathArtwork;
        [SerializeField] private Color fallbackOverlayColor = new Color(0.02f, 0.015f, 0.018f, 1f);

        [Header("Button")]
        [SerializeField] private Rect buttonImageNormalizedRect = new Rect(0.34f, 0.25f, 0.32f, 0.12f);

        private GameObject uiRoot;
        private CanvasGroup fade;
        private Button returnButton;
        private Text summary, policy, caption, errorLabel;
        private bool cursorVisible;
        private CursorLockMode cursorLock;
        private bool isShowing;
        private bool isLoading;
        private ModalInputScope inputScope;

        public bool IsShowing => isShowing;

        private void Start()
        {
            EnsureEventSystem();
            BuildUI();
            if (!isShowing) HideImmediate();
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            HideImmediate();
            isLoading = false;
        }

        private void OnDestroy() { inputScope?.Dispose(); inputScope = null; }

        public void ShowDeath()
        {
            if (isShowing || isLoading)
            {
                return;
            }

            if (uiRoot == null)
            {
                BuildUI();
            }

            EnsureEventSystem();
            RefreshSummary();
            cursorVisible = Cursor.visible;
            cursorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            fade.alpha = 0f;
            uiRoot.SetActive(true);
            isShowing = true;
            inputScope = new ModalInputScope(this, uiRoot, true, allowAuxiliary: false);
            inputScope.SetViewInteraction(false, true);
            StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            for (float t = 0; t < .42f; t += Time.unscaledDeltaTime)
            {
                fade.alpha = Mathf.SmoothStep(0f, 1f, t / .42f);
                yield return null;
            }
            fade.alpha = 1f;
            inputScope.SetViewInteraction(true, true);
            if (inputScope.CanInteract) returnButton.Select();
        }

        private void RefreshSummary()
        {
            string area = SceneManager.GetActiveScene().name switch
            {
                SceneLoader.SCENE_HUB => "허브",
                SceneLoader.SCENE_INTESTINE => "장",
                SceneLoader.SCENE_LIVER => "간",
                SceneLoader.SCENE_STOMACH => "위",
                SceneLoader.SCENE_LUNG => "폐",
                SceneLoader.SCENE_FINAL_BOSS => "대뇌",
                _ => "탐험 중"
            };
            var progress = PlayerDisplayBindings.Progression;
            string job = progress?.Job switch
            {
                JobType.Warrior => "전사", JobType.Archer => "궁수", JobType.Mage => "법사", _ => "미전직"
            };
            summary.text = progress == null ? area : $"{area}   ·   {job}   ·   Lv.{progress.Level}";
            var destination = SessionActionBindings.Death.Destination;
            policy.text = destination switch
            {
                DeathDestination.EndHardRun => "하드   ·   이번 도전이 종료되며 진행 기록이 초기화됩니다",
                DeathDestination.CompletedHardRun => "하드   ·   클리어 기록을 저장하고 메인 메뉴로 돌아갑니다",
                DeathDestination.RestoreNormal => "일반   ·   진행 기록을 유지하고 허브에서 부활합니다",
                _ => "허브에서 다시 시작합니다"
            };
            caption.text = destination == DeathDestination.EndHardRun || destination == DeathDestination.CompletedHardRun
                ? "메인 메뉴로" : "허브로 돌아가기";
            errorLabel.text = string.Empty;
        }

        private void ReturnToHub()
        {
            if (inputScope?.CanInteract != true || !fade.interactable) return;
            if (isLoading)
            {
                AudioManager.Instance?.PlaySFX("UIInvalid");
                return;
            }

            AudioManager.Instance?.PlaySFX("ButtonClick");
            StartCoroutine(ReturnToHubRoutine());
        }

        private IEnumerator ReturnToHubRoutine()
        {
            isLoading=true;
            if(!SessionActionBindings.Death.TryPrepare(out var plan,out var error))
            {
                Debug.LogError(error);
                isLoading = false;
                errorLabel.text = "저장 처리에 실패했습니다. 버튼을 눌러 다시 시도하세요.";
                AudioManager.Instance?.PlaySFX("UIInvalid");
                yield break;
            }
            HideImmediate();
            var routine=SessionActionBindings.Death.Execute(plan);
            try {while(routine.MoveNext())yield return routine.Current;}
            finally {(routine as System.IDisposable)?.Dispose();}
            isLoading=false;
        }

        private void HideImmediate()
        {
            if (uiRoot != null)
            {
                uiRoot.SetActive(false);
            }

            if (isShowing)
            {
                Cursor.lockState = cursorLock;
                Cursor.visible = cursorVisible;
            }
            isShowing = false;
            inputScope?.Dispose(); inputScope = null;
        }

        private void BuildUI()
        {
            if (uiRoot != null) return;
            uiRoot = CreateUiObject("PlayerDeathCanvas", transform);
            var canvas = uiRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = uiRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            uiRoot.AddComponent<GraphicRaycaster>();
            fade = uiRoot.AddComponent<CanvasGroup>();
            var backdrop = CreateImage("Backdrop", uiRoot.transform, fallbackOverlayColor);
            Stretch(backdrop.rectTransform, Vector2.zero, Vector2.zero);
            var artwork = deathArtwork != null ? deathArtwork : Resources.Load<Sprite>(DeathArtworkResourcePath);
            var frame = CreateImage("DeathArtwork", backdrop.transform, artwork, artwork != null ? Color.white : fallbackOverlayColor);
            float ratio = artwork != null ? artwork.rect.width / artwork.rect.height : 1.5f;
            SetRect(frame.rectTransform, Vector2.one * .5f, new Vector2(1080f * ratio, 1080f), Vector2.zero);
            if (artwork == null)
                Line("Title", frame.transform, .56f, 62, Color.white).text = "게임 오버";

            summary = Line("Summary", frame.transform, .483f, 26, new Color(1f, .83f, .59f));
            policy = Line("Progress", frame.transform, .405f, 26, new Color(1f, .92f, .85f));
            errorLabel = Line("Error", frame.transform, .163f, 25, new Color(1f, .68f, .58f));

            // Cover the permanent English label while retaining the original engraved border.
            var face = CreateImage("ReturnToHubHotspot", frame.transform, Color.white);
            var region = buttonImageNormalizedRect;
            face.rectTransform.anchorMin = new Vector2(region.xMin, region.yMin);
            face.rectTransform.anchorMax = new Vector2(region.xMax, region.yMax);
            face.rectTransform.offsetMin = new Vector2(13, 12);
            face.rectTransform.offsetMax = new Vector2(-13, -12);
            returnButton = face.gameObject.AddComponent<Button>();
            returnButton.targetGraphic = face;
            var colors = returnButton.colors;
            colors.normalColor = new Color(.16f, .042f, .039f);
            colors.selectedColor = colors.highlightedColor = new Color(.32f, .09f, .055f);
            colors.pressedColor = new Color(.1f, .022f, .025f);
            returnButton.colors = colors;
            returnButton.onClick.AddListener(ReturnToHub);
            caption = CreateText("Action", face.transform, "", GameUiTheme.LoadFont(), 37, new Color(1f, .88f, .69f));
            Stretch(caption.rectTransform, Vector2.zero, Vector2.zero);
            caption.alignment = TextAnchor.MiddleCenter;
        }

        private static Text Line(string name, Transform parent, float y, int size, Color color)
        {
            var label = CreateText(name, parent, "", GameUiTheme.LoadFont(), size, color);
            SetRect(label.rectTransform, new Vector2(.5f, y), new Vector2(960, size + 14), Vector2.zero);
            label.alignment = TextAnchor.MiddleCenter;
            return label;
        }
    }
}
