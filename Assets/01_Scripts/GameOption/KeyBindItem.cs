using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class KeyBindItem : MonoBehaviour
{
    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 EvenRowColor = new(239, 234, 211, 255);
    private static readonly Color32 OddRowColor = new(246, 241, 220, 255);

    public TMP_Text antionNameText;
    public TMP_Text keyBindText;
    public Button keyBindBtn;

    [Header("상태별 시각 스타일")]
    [SerializeField] private Image rowBackground;
    [SerializeField] private Sprite normalButtonFrame;
    [SerializeField] private Sprite listeningButtonFrame;
    [SerializeField] private TMP_FontAsset valueFont;
    [SerializeField] private TMP_FontAsset listeningFont;

    private Sprite cachedNormalFrame;
    private TMP_FontAsset cachedValueFont;
    private bool hasCachedDefaults;

    private void CacheDefaults()
    {
        if (hasCachedDefaults) return;
        hasCachedDefaults = true;
        if (keyBindBtn != null && keyBindBtn.image != null)
            cachedNormalFrame = normalButtonFrame != null ? normalButtonFrame : keyBindBtn.image.sprite;
        if (keyBindText != null)
            cachedValueFont = valueFont != null ? valueFont : keyBindText.font;
    }

    public void SetActionName(string actionName)
    {
        if (antionNameText != null)
            antionNameText.text = actionName;
    }

    public void SetBindText(string keyText)
    {
        CacheDefaults();
        if (keyBindText == null) return;
        if (cachedValueFont != null) keyBindText.font = cachedValueFont;
        keyBindText.color = InkColor;
        keyBindText.text = keyText;
    }

    public void SetRowStripe(bool isAlternate)
    {
        if (rowBackground == null) rowBackground = GetComponent<Image>();
        if (rowBackground != null)
            rowBackground.color = isAlternate ? EvenRowColor : OddRowColor;
    }

    // 키 입력 대기 상태에서는 단조 폰트와 연두 강조 프레임으로 전환해 일반 포커스와 즉시 구분한다.
    public void SetListening(bool isListening, string listeningText = null)
    {
        CacheDefaults();

        if (keyBindBtn != null && keyBindBtn.image != null)
        {
            if (isListening && listeningButtonFrame != null)
                keyBindBtn.image.sprite = listeningButtonFrame;
            else if (!isListening && cachedNormalFrame != null)
                keyBindBtn.image.sprite = cachedNormalFrame;
        }

        if (keyBindText == null) return;

        if (isListening)
        {
            TMP_FontAsset targetFont = listeningFont != null ? listeningFont : (antionNameText != null ? antionNameText.font : cachedValueFont);
            if (targetFont != null) keyBindText.font = targetFont;
            keyBindText.color = InkColor;
            if (!string.IsNullOrEmpty(listeningText))
                keyBindText.text = listeningText;
        }
        else if (cachedValueFont != null)
        {
            keyBindText.font = cachedValueFont;
            keyBindText.color = InkColor;
        }
    }
}
