using Necrocis;
using UnityEngine;
using UnityEngine.UI;

// All seven choices use the same typographic layout; stat icons come from the authored card art.
internal sealed class LevelUpCardFace : MonoBehaviour
{
    private Image firstHeart, extraHeart, crossHorizontal, crossVertical;
    private RectTransform cross;
    private RectTransform healthWell;
    private RawImage statArt;
    private Text title, caption;
    private static Font pixelFont;
    internal static Font PixelFont => pixelFont != null ? pixelFont :
        (pixelFont = Resources.Load<Font>("PFStardust") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
    private static readonly Color32 Gold = new Color32(255, 208, 132, 255);
    private static readonly Color32 Mint = new Color32(149, 240, 187, 255);

    internal static LevelUpCardFace Create(Transform parent)
    {
        var root = Rect("RewardFace", parent, 0, 0, 1, 1);
        var view = root.gameObject.AddComponent<LevelUpCardFace>();
        var well = Rect("Icon well", root, .24f, .665f, .76f, .88f);
        view.healthWell = well;
        ImageOf(well, new Color32(59, 33, 38, 255));
        view.firstHeart = ImageOf(Rect("Heart", well, 0, 0, 1, 1), Color.white);
        view.extraHeart = ImageOf(Rect("Extra capacity", well, .44f, .10f, .97f, .89f), new Color32(244, 202, 180, 135));
        view.firstHeart.preserveAspect = view.extraHeart.preserveAspect = true;
        view.cross = Rect("Plus", well, .63f, .04f, .88f, .39f);
        view.crossHorizontal = ImageOf(Rect("Horizontal", view.cross, 0, .32f, 1, .68f), Mint);
        view.crossVertical = ImageOf(Rect("Vertical", view.cross, .34f, 0, .66f, 1), Mint);
        // Only the icon region of the original sprite is visible. Titles, percentages
        // and descriptions below it are rendered from text, not baked-in lettering.
        view.statArt = Rect("Stat icon", root, .25f, .65f, .75f, .935f).gameObject.AddComponent<RawImage>();
        view.statArt.raycastTarget = false;
        view.title = Label("Title", root, .552f, .635f, 18);
        view.caption = Label("Description", root, .266f, .355f, 13);
        return view;
    }

    internal void Show(LevelUpRewardType type, Sprite heart, Sprite artwork)
    {
        gameObject.SetActive(true);
        bool capacity = type == LevelUpRewardType.MaxHealth;
        bool health = capacity || type == LevelUpRewardType.RestoreHealth;
        healthWell.gameObject.SetActive(health);
        statArt.gameObject.SetActive(!health && artwork != null);
        caption.transform.parent.gameObject.SetActive(!health);
        if (!health)
        {
            if (artwork != null)
            {
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(artwork);
                float width = uv.z - uv.x, height = uv.w - uv.y;
                statArt.texture = artwork.texture;
                statArt.uvRect = new Rect(uv.x + .25f * width, uv.y + .65f * height, .50f * width, .285f * height);
            }
            (title.text, caption.text) = type switch
            {
                LevelUpRewardType.AttackPower => ("공격력 (ATK)", "기본 데미지 증가"),
                LevelUpRewardType.AttackRange => ("공격 사거리", "공격 사거리 증가"),
                LevelUpRewardType.AttackSpeed => ("공격 속도", "공격 속도 증가"),
                LevelUpRewardType.MoveSpeed => ("이동 속도 (SPD)", "이동 속도 증가"),
                LevelUpRewardType.Magic => ("마력", "스킬 데미지 증가"),
                _ => throw new System.ArgumentOutOfRangeException(nameof(type))
            };
            return;
        }
        firstHeart.sprite = extraHeart.sprite = heart;
        extraHeart.gameObject.SetActive(capacity);
        var rect = firstHeart.rectTransform;
        rect.anchorMin = capacity ? new Vector2(.015f,.10f) : new Vector2(.08f,.04f);
        rect.anchorMax = capacity ? new Vector2(.55f,.89f) : new Vector2(.86f,.98f);
        cross.anchorMin = capacity ? new Vector2(.67f,.56f) : new Vector2(.64f,.06f);
        cross.anchorMax = capacity ? new Vector2(.89f,.85f) : new Vector2(.91f,.42f);
        crossHorizontal.color = crossVertical.color = capacity ? Gold : Mint;
        title.text = capacity ? "최대 HP 증가" : "HP 회복";
    }

    private static RectTransform Rect(string name, Transform parent, float left, float bottom, float right, float top)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image ImageOf(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(string name, Transform parent, float bottom, float top, int fontSize)
    {
        var area = Rect(name, parent, .085f, bottom, .915f, top);
        return CreateText(area, fontSize, 6);
    }

    internal static Text CreateText(RectTransform area, int fontSize, int minSize)
    {
        // Match the crisp pixel font of the inventory on the scaled game canvas.
        const int density = 4;
        var rect = Rect("Text", area, -.5f*(density-1), -.5f*(density-1), .5f*(density+1), .5f*(density+1));
        rect.localScale = Vector3.one / density;
        var label = rect.gameObject.AddComponent<Text>();
        label.font = PixelFont;
        label.alignByGeometry = true;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(252, 232, 215, 255);
        label.resizeTextForBestFit = true;
        label.fontSize = label.resizeTextMaxSize = fontSize * density;
        label.resizeTextMinSize = minSize * density;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.raycastTarget = false;
        return label;
    }
}
