using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 도트 프레임 버튼 공통 프리팹의 라벨·아이콘 배치를 맡는다.
// 라벨을 프레임 테두리 안쪽으로 늘려 두어, 버튼 크기나 언어 길이가 바뀌어도 글자가 테두리와 겹치지 않는다.
[RequireComponent(typeof(Button))]
public sealed class PixelButton : MonoBehaviour
{
    private const float MinIconCenteredLabelWidthRatio = 0.42f;
    private const float MinIconCenteredLabelWidth = 52f;

    [SerializeField] private TMP_Text label;
    [SerializeField] private Image icon;
    [SerializeField] private Vector2 frameInset = new(20, 12);
    [SerializeField] private float iconGap = 8;
    [Header("선택 상태")]
    [SerializeField] private Sprite highlightFrame;
    [SerializeField] private Color highlightLabelColor = new Color32(7, 53, 56, 255);

    private Button button;
    private Sprite normalFrame;
    private Color normalLabelColor;
    private bool hasNormalStyle;

    public Button Button => button != null ? button : button = GetComponent<Button>();
    public TMP_Text Label => label;
    public Image Icon => icon;
    public Vector2 FrameInset => frameInset;

    public string Text
    {
        get => label.text;
        set => label.text = value;
    }

    public void SetIcon(Sprite sprite, float size)
    {
        bool hasIcon = sprite != null;
        icon.sprite = sprite;
        icon.gameObject.SetActive(hasIcon);
        icon.rectTransform.sizeDelta = new Vector2(size, size);
        icon.rectTransform.anchoredPosition = new Vector2(frameInset.x + size * 0.5f, 0f);
        ApplyIconLabelInsets(hasIcon, size);
    }

    public void SetLabelInsets(float left, float right)
    {
        var rect = label.rectTransform;
        bool stretchY = Mathf.Approximately(rect.anchorMin.y, 0f) && Mathf.Approximately(rect.anchorMax.y, 1f);
        float minY = stretchY ? frameInset.y : rect.offsetMin.y;
        float maxY = stretchY ? -frameInset.y : rect.offsetMax.y;
        rect.offsetMin = new Vector2(left, minY);
        rect.offsetMax = new Vector2(-right, maxY);
    }

    public void SetFontRange(float min, float max)
    {
        label.fontSizeMin = min;
        label.fontSizeMax = max;
    }

    // 다국어 긴 문자열에서도 한 줄 자동 축소·말줄임과 대칭 여백을 유지하도록 표준 버튼 규칙을 적용한다.
    public void ApplyStandardLabelLayout(bool preserveHorizontalAlignment = false)
    {
        if (label == null) return;

        bool hasIcon = icon != null && icon.gameObject.activeSelf && icon.sprite != null;
        if (hasIcon)
        {
            float iconSize = Mathf.Max(icon.rectTransform.sizeDelta.x, icon.rectTransform.sizeDelta.y);
            icon.rectTransform.anchoredPosition = new Vector2(frameInset.x + iconSize * 0.5f, 0f);
            ApplyIconLabelInsets(true, iconSize);
        }
        else
        {
            SetLabelInsets(frameInset.x, frameInset.x);
        }

        if (!preserveHorizontalAlignment)
            label.alignment = TextAlignmentOptions.Center;

        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    // 넓은 아이콘 버튼은 좌우 대칭 인셋으로 글자를 버튼 정중앙에 두고, 좁은 도구 버튼은 라벨 가용 폭을 확보한다.
    private void ApplyIconLabelInsets(bool hasIcon, float iconSize)
    {
        if (!hasIcon)
        {
            SetLabelInsets(frameInset.x, frameInset.x);
            return;
        }

        float leftInset = frameInset.x + iconSize + iconGap;
        var rect = transform as RectTransform;
        float buttonWidth = rect != null ? (rect.rect.width > 1f ? rect.rect.width : rect.sizeDelta.x) : 0f;
        float rightInset = leftInset;

        if (buttonWidth > 1f)
        {
            float minLabelWidth = Mathf.Max(buttonWidth * MinIconCenteredLabelWidthRatio, MinIconCenteredLabelWidth);
            float maxSymmetricRight = buttonWidth - leftInset - minLabelWidth;
            rightInset = Mathf.Clamp(maxSymmetricRight, frameInset.x, leftInset);
        }

        SetLabelInsets(leftInset, rightInset);
    }

    // 맵 에디터의 현재 도구·팔레트처럼 고른 항목을 선택 전용 프레임으로 구분한다.
    public void SetHighlighted(bool isHighlighted)
    {
        if (!hasNormalStyle)
        {
            normalFrame = Button.image.sprite;
            normalLabelColor = label.color;
            hasNormalStyle = true;
        }
        Button.image.sprite = isHighlighted && highlightFrame != null ? highlightFrame : normalFrame;
        label.color = isHighlighted ? highlightLabelColor : normalLabelColor;
    }
}
