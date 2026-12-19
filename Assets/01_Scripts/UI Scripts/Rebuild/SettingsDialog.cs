using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingsDialog : MonoBehaviour
{
    private PixelButton template;
    private RectTransform panel;
    private TMP_Text title;
    private Action close;
    private float deadline;
    private int remaining;
    private ButtonSelectController controller;

    internal void Initialize(PixelButton source, Sprite panelSprite, Action onClose)
    {
        template = source;
        close = onClose;
        var root = (RectTransform)transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        gameObject.AddComponent<Image>().color = new Color32(7, 34, 44, 200);
        panel = (RectTransform)new GameObject("Panel", typeof(RectTransform), typeof(Image)).transform;
        panel.SetParent(root, false);
        var panelImage = panel.GetComponent<Image>();
        if (panelSprite != null)
        {
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
            panelImage.color = Color.white;
        }
        else
        {
            panelImage.color = new Color32(246, 241, 220, 255);
        }
        title = Instantiate(template.Label, panel);
        title.GetComponent<LocalizedLabel>()?.SetKey(null);
        title.fontSizeMax = 36;
        title.fontSizeMin = 22;
        title.color = new Color32(7, 53, 56, 255);
        title.alignment = TextAlignmentOptions.Center;
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f, 1);
        title.rectTransform.pivot = new Vector2(.5f, 1);
        title.rectTransform.sizeDelta = new Vector2(620, 76);
        title.rectTransform.anchoredPosition = new Vector2(0, -24);
        panel.gameObject.SetActive(false);
        controller = panel.gameObject.AddComponent<ButtonSelectController>();
        controller.tagetButtonList = new();
        panel.gameObject.SetActive(true);
    }

    private PixelButton Add(string id, Action action)
    {
        var item = Instantiate(template, panel);
        item.name = id;
        item.Label.GetComponent<LocalizedLabel>()?.SetKey(null);
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
        rect.sizeDelta = new Vector2(560, 68);
        rect.anchoredPosition = new Vector2(0, -108 - controller.tagetButtonList.Count * 84);
        item.Button.onClick = new Button.ButtonClickedEvent();
        item.Button.onClick.AddListener(() => action());
        if (id != "Close Options") item.SetIcon(null, 0);
        item.SetFontRange(18, 28);
        controller.tagetButtonList.Add(item.Button);
        return item;
    }

    internal void ShowGameplay()
    {
        panel.sizeDelta = new Vector2(680, 560);
        title.text = GameLanguage.Get("front.game");
        AddToggle("Play.ShowHints", "play1.hints");
        AddToggle("Play.ShowNumbers", "play1.numbers");
        AddToggle("Play.ShowClock", "front.timer");
        PixelButton scale = null;
        void RefreshScale() => scale.Text = GameLanguage.Get("front.scale") + $"   {ResponsiveLayoutController.Scale}%";
        scale = Add("UI Scale", () => { ResponsiveLayoutController.CycleScale(); RefreshScale(); });
        RefreshScale();
        Add("Close Options", close).Text = GameLanguage.Source("뒤로");
        controller.SelectFirstBtn();
    }

    private void AddToggle(string key, string label)
    {
        PixelButton item = null;
        bool enabledValue = PlayerPrefs.GetInt(key, 1) != 0;
        void Refresh() => item.Text = GameLanguage.Get(label) + (enabledValue ? "   ON" : "   OFF");
        item = Add(key, () =>
        {
            enabledValue = !enabledValue;
            PlayerPrefs.SetInt(key, enabledValue ? 1 : 0);
            PlayerPrefs.Save();
            Refresh();
        });
        Refresh();
    }

    internal void ShowDisplay(Action keep)
    {
        panel.sizeDelta = new Vector2(680, 308);
        Add("Keep Display", () => { keep(); close(); }).Text = GameLanguage.Get("front.keep");
        Add("Revert Display", close).Text = GameLanguage.Get("front.revert");
        controller.SelectFirstBtn();
        deadline = Time.unscaledTime + 15;
        Update();
    }

    private void Update()
    {
        if (deadline <= 0) return;
        int seconds = Mathf.CeilToInt(deadline - Time.unscaledTime);
        if (seconds <= 0) close();
        else if (seconds != remaining)
        {
            remaining = seconds;
            title.text = GameLanguage.Get("front.confirm", seconds);
        }
    }
}
