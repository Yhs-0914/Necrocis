using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Necrocis
{
    /// <summary>Scene-local guidance. All positions come from the live hub and camera.</summary>
    internal sealed class HubGuideUI
    {
        private static readonly Color Wine = new Color(.10f, .025f, .055f, .93f);
        private static readonly Color Gold = new Color(1f, .81f, .48f);
        private static readonly Color Cream = new Color(1f, .92f, .84f);
        private static readonly Color Complete = new Color(.57f, .94f, .76f);
        private readonly RectTransform root;
        private readonly Text progress, objective, controls, altarLabel;
        private readonly Text[] regions = new Text[4], markers = new Text[4];
        private readonly RectTransform pointer;
        private int lastMask = -1;
        private float guideSeconds;

        public HubGuideUI(Transform owner)
        {
            root = (RectTransform)RuntimeUiFactory.CreateUiObject("HubGuide", owner).transform;
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;

            var art = Resources.LoadAll<Sprite>("Merchants/CellShop");
            var panelFrame = System.Array.Find(art, sprite => sprite.name == "ShopFrame");
            var portalFrame = System.Array.Find(art, sprite => sprite.name == "ShopAction");
            var panel = RuntimeUiFactory.CreateImage("RelicProgress", root, panelFrame,
                panelFrame != null ? Color.white : Wine).rectTransform;
            RuntimeUiFactory.SetRect(panel, Vector2.one, new Vector2(500, 186), new Vector2(-270, -109));
            var title = RuntimeUiFactory.CreateImage("RelicTitle", panel, portalFrame,
                portalFrame != null ? Color.white : Color.clear);
            RuntimeUiFactory.SetRect(title.rectTransform, Vector2.one * .5f, new Vector2(310, 58), new Vector2(0, 57));
            progress = Label("Count", title.transform, 26, 196, 38, 0, 0, Gold);
            objective = Label("Objective", panel, 23, 398, 38, 0, 4, Cream);
            for (int i = 0; i < markers.Length; i++)
            {
                regions[i] = Label("Region" + i, panel, 21, 96, 34, -144 + i * 96, -43, Cream);
                var frame = RuntimeUiFactory.CreateImage("Portal" + i, root, portalFrame,
                    portalFrame != null ? new Color(.82f, .78f, .85f) : Wine);
                frame.rectTransform.sizeDelta = new Vector2(192, 52);
                markers[i] = Label("Caption", frame.transform, 23, 118, 34, 0, 0, Cream);
                markers[i].GetComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
            }
            altarLabel = FramedTag("Altar", portalFrame, 356);
            controls = FramedTag("Controls", portalFrame, 1024);
            var bar = (RectTransform)controls.transform.parent;
            RuntimeUiFactory.SetRect(bar, new Vector2(.5f, 0), bar.sizeDelta, new Vector2(0, 214));

            // Two strokes keep the arrow independent of the font's symbol coverage.
            pointer = (RectTransform)RuntimeUiFactory.CreateUiObject("Direction", root).transform;
            for (int side = -1; side <= 1; side += 2)
            {
                var stroke = RuntimeUiFactory.CreateImage("Chevron", pointer, Gold);
                RuntimeUiFactory.SetRect(stroke.rectTransform, Vector2.one * .5f, new Vector2(25, 7), new Vector2(-8, side * 8));
                stroke.rectTransform.localRotation = Quaternion.Euler(0, 0, -45 * side);
                stroke.gameObject.AddComponent<Shadow>().effectColor = Wine;
            }
            Hide();
        }

        private Text FramedTag(string name, Sprite sprite, float width)
        {
            const float height = 58f;
            var plate = (RectTransform)RuntimeUiFactory.CreateUiObject(name, root).transform;
            plate.sizeDelta = new Vector2(width, height);
            if (sprite != null)
            {
                // Stretch only the center of ShopAction so the end ornaments retain their proportions.
                Rect rect = sprite.rect;
                var texture = sprite.texture;
                float cap = height * rect.width * .2f / rect.height;
                void Segment(string part, float x, float length, float u, float span)
                {
                    var image = RuntimeUiFactory.CreateUiObject(part, plate).AddComponent<RawImage>();
                    image.texture = texture;
                    image.uvRect = new Rect((rect.x + u * rect.width) / texture.width, rect.y / texture.height,
                        span * rect.width / texture.width, rect.height / texture.height);
                    image.color = new Color(.82f, .78f, .85f);
                    image.raycastTarget = false;
                    RuntimeUiFactory.SetRect(image.rectTransform, new Vector2(0, .5f),
                        new Vector2(length, height), new Vector2(x + length * .5f, 0));
                }
                Segment("Left", 0, cap, 0, .2f);
                Segment("Center", cap, width - 2 * cap, .2f, .6f);
                Segment("Right", width - cap, cap, .8f, .2f);
            }
            else
            {
                plate.gameObject.AddComponent<Image>().color = Wine;
            }
            var caption = Label("Caption", plate, 23, width - 136, 38, 0, 0, Cream);
            caption.GetComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
            return caption;
        }

        private static Text Label(string name, Transform parent, int size, float width, float height,
            float x, float y, Color color)
        {
            var text = RuntimeUiFactory.CreateText(name, parent, "", GameUiTheme.LoadFont(), size, color);
            RuntimeUiFactory.SetRect(text.rectTransform, Vector2.one * .5f, new Vector2(width, height), new Vector2(x, y));
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = size;
            return text;
        }

        public void Hide()
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        public void Refresh(HubBiomePortal[] portals, Altar altar)
        {
            var input = InputManager.ExistingInstance;
            var relics = WorldProgressBindings.Relics;
            var player = PlayerController.Instance;
            var camera = DontStarveCamera.GetActiveCamera();
            if (player == null || player.IsDead || camera == null || relics == null || !relics.IsAvailable ||
                WorldProgressBindings.Session?.IsRestorePending == true || input?.Gameplay?.CanReadGameplay != true)
            {
                Hide();
                return;
            }

            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
                var move = input.MoveAction;
                bool remapped = false;
                for (int i = 0; i < move.bindings.Count; i++)
                    remapped |= move.bindings[i].overridePath != null;
                string movement = remapped ? move.GetBindingDisplayString(0) : "방향키";
                controls.text = $"이동  {movement}     근접  {input.MeleeAttackAction.GetBindingDisplayString(0)}"
                    + $"     원거리  {input.RangedAttackAction.GetBindingDisplayString(0)}     대시  {input.DashAction.GetBindingDisplayString(0)}";
            }
            int mask = 0;
            for (int i = 0; i < portals.Length; i++)
                if (portals[i] != null && relics.HasRelic(portals[i].TargetBiome)) mask |= 1 << i;
            if (mask != lastMask)
            {
                lastMask = mask;
                progress.text = $"장기 부산물   {relics.Count} / 4";
                objective.text = relics.HasAll ? "중앙 제단에 들어가 대뇌에 도전하세요"
                    : "포털을 골라 지역 보스를 처치하세요";
                altarLabel.text = relics.HasAll ? "대뇌 진입" : $"제단 잠김  ·  {4 - relics.Count}개 필요";
                altarLabel.color = relics.HasAll ? Gold : Cream;
                for (int i = 0; i < portals.Length; i++)
                {
                    if (portals[i] == null) continue;
                    string name = portals[i].TargetBiome switch
                    {
                        BiomeType.Intestine => "장", BiomeType.Liver => "간",
                        BiomeType.Stomach => "위", BiomeType.Lung => "폐", _ => "지역"
                    };
                    bool done = (mask & (1 << i)) != 0;
                    regions[i].text = done ? name + " 완료" : name;
                    markers[i].text = done ? name + " 완료" : name + " 포털";
                    regions[i].color = markers[i].color = done ? Complete : Cream;
                }
            }

            guideSeconds += Time.deltaTime;
            Show(controls.transform.parent, mask == 0 && guideSeconds < 12f);
            Vector3 playerPoint = player.transform.position;
            Vector2 origin = Project(camera, playerPoint);
            for (int i = 0; i < portals.Length; i++)
            {
                var portal = portals[i];
                Place(markers[i], camera, portal == null ? null : portal.transform, origin);
            }
            bool altarVisible = Place(altarLabel, camera, altar == null ? null : altar.transform, origin);
            Vector2 direction = relics.HasAll && altar != null && !altarVisible
                ? ScreenDirection(camera, altar.transform.position - playerPoint)
                : Vector2.zero;
            Show(pointer, direction.sqrMagnitude > .01f);
            if (!pointer.gameObject.activeSelf) return;
            pointer.anchoredPosition = origin + direction.normalized * 136f;
            pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        // Project a ground-plane vector instead of a point behind the perspective camera.
        private static Vector2 ScreenDirection(Camera camera, Vector3 offset)
        {
            offset.y = 0;
            return new Vector2(Vector3.Dot(camera.transform.right, offset), Vector3.Dot(camera.transform.up, offset));
        }

        private Vector2 Project(Camera camera, Vector3 point)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, camera.WorldToScreenPoint(point), null, out var local);
            return local;
        }

        private bool Place(Text label, Camera camera, Transform target, Vector2 player)
        {
            var tag = (RectTransform)label.transform.parent;
            if (target == null || !target.gameObject.activeInHierarchy ||
                Vector3.Dot(camera.transform.forward, target.position - camera.transform.position) <= camera.nearClipPlane)
            {
                Show(tag, false);
                return false;
            }
            Vector2 point = Project(camera, target.position);
            Rect bounds = root.rect;
            bool visible = bounds.Contains(point);
            float half = tag.sizeDelta.x * .5f;
            Vector2 position = point + Vector2.up * 100f;
            if (visible)
                position.x = Mathf.Clamp(position.x, bounds.xMin + half + 4, bounds.xMax - half - 4);
            float top = bounds.yMax - (position.x + half > bounds.xMax - 520f ? 232f : 216f);
            float bottom = bounds.yMin + (controls.transform.parent.gameObject.activeSelf ? 272f : 204f);
            if (position.y > top || (position - player).sqrMagnitude < 10000f)
                position.y = point.y - 100f;
            bool clear = position.y <= top && position.y >= bottom && (position - player).sqrMagnitude >= 10000f;
            Show(tag, visible && clear && Mathf.Abs(position.x) + half < bounds.xMax);
            tag.anchoredPosition = position;
            return visible;
        }

        private static void Show(Transform target, bool visible)
        {
            if (target.gameObject.activeSelf != visible) target.gameObject.SetActive(visible);
        }
    }
}
