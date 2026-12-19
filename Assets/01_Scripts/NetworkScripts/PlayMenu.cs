using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;

namespace FlipFriends.Network
{
    internal sealed class PlayMenu
    {
        private enum Page { Closed, Main, Controls, Options, Restart, Leave }
        private const string HintsKey = "Play.ShowHints";
        private const string NumbersKey = "Play.ShowNumbers";
        private readonly Button[] items = new Button[5];
        private readonly RectTransform shade, panel;
        private readonly TMP_Text title, body;
        private readonly Button opener;
        private readonly Action leave, restart;
        private QuantumGameSession session;
        private Page page;
        private bool hasPaused, wasEnabled;
        private int lastBackFrame = -1;
        public bool IsOpen => page != Page.Closed;
        public bool ShowHints { get; private set; } = PlayerPrefs.GetInt(HintsKey, 1) != 0;
        public bool ShowNumbers { get; private set; } = PlayerPrefs.GetInt(NumbersKey, 1) != 0;

        public PlayMenu(Button opener, GameObject banner, TMP_Text label, Button normal, Button primary,
            Action leave, Action restart)
        {
            this.opener = opener;
            this.leave = leave;
            this.restart = restart;
            opener.GetComponent<PixelButton>()?.SetIcon(null, 0);
            SetLabel(opener, Text("open"));
            shade = Box("Play Menu", banner.transform.parent, new Color(0.01f, 0.06f, 0.11f, .72f));
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.sizeDelta = Vector2.zero;
            shade.gameObject.SetActive(false);
            panel = Box("Menu Panel", shade, Color.white);
            var image = panel.GetComponent<Image>();
            image.sprite = banner.GetComponent<Image>().sprite;
            image.type = Image.Type.Sliced;
            title = Caption(label, "Heading", 40);
            body = Caption(label, "Instructions", 26);
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i] = UnityEngine.Object.Instantiate(i == 0 ? primary : normal, panel);
                item.onClick = new Button.ButtonClickedEvent();
                item.GetComponent<PixelButton>()?.SetIcon(null, 0);
            }
        }

        private static RectTransform Box(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image.rectTransform;
        }

        private TMP_Text Caption(TMP_Text source, string name, int size)
        {
            var text = UnityEngine.Object.Instantiate(source, panel);
            text.name = name;
            text.GetComponent<LocalizedLabel>()?.SetKey(null);
            text.color = new Color32(7, 53, 56, 255);
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 19;
            text.fontSizeMax = size;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            text.gameObject.SetActive(true);
            return text;
        }

        private static string Text(string key) => GameLanguage.Get("play1." + key);

        private static void SetLabel(Button button, string caption)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.GetComponent<LocalizedLabel>()?.SetKey(null);
            label.text = caption;
        }

        public void Back()
        {
            if (lastBackFrame == Time.frameCount) return;
            lastBackFrame = Time.frameCount;
            NavigateBack();
        }

        private void NavigateBack()
        {
            if (page == Page.Main) Close();
            else if (IsOpen) Display(Page.Main, page);
            else
            {
                session = QuantumGameFlow.Instance?.Session;
                if (session?.Runner == null || !session.Runner.IsRunning) return;
                wasEnabled = session.IsInputEnabled;
                session.SetWaitingInput(false);
                // 온라인에서는 다른 참가자의 시뮬레이션을 멈추지 않는다.
                hasPaused = session.Client == null && !session.Runner.IsSessionUpdateDisabled;
                if (hasPaused)
                {
                    // 기본 시계는 재개 시 정지 시간까지 따라잡으므로 이 로컬 러너는 프레임 간격만 누적한다.
                    session.Runner.DeltaTimeType = Quantum.SimulationUpdateTime.EngineUnscaledDeltaTime;
                    session.Runner.IsSessionUpdateDisabled = true;
                }
                opener.gameObject.SetActive(false);
                shade.gameObject.SetActive(true);
                Display(Page.Main);
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            page = Page.Closed;
            if (hasPaused && session.Runner != null) session.Runner.IsSessionUpdateDisabled = false;
            if (wasEnabled) session.SetWaitingInput(true);
            session = null;
            shade.gameObject.SetActive(false);
            opener.gameObject.SetActive(true);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        }

        private void Display(Page next, Page focus = Page.Main)
        {
            page = next;
            bool online = session.Client != null;
            int count = 0, selected = 0;
            void Add(string name, string caption, Page target, Action action)
            {
                if (target == focus) selected = count;
                var item = items[count++];
                item.name = name;
                item.gameObject.SetActive(true);
                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() => action());
                SetLabel(item, caption);
            }
            body.text = string.Empty;
            if (next == Page.Main)
            {
                title.text = Text(online ? "menu" : "paused");
                if (online) body.text = Text("live");
                Add("Resume Button", Text("resume"), Page.Main, Close);
                Add("Controls Button", Text("help"), Page.Controls, () => Display(Page.Controls));
                Add("Options Button", Text("options"), Page.Options, () => Display(Page.Options));
                if (QuantumGameFlow.Instance.CanRetryStage)
                    Add("Restart Button", Text("retry"), Page.Restart, () => Display(Page.Restart));
                Add("Leave Stage Button", Text("leave"), Page.Leave, () => Display(Page.Leave));
            }
            else if (next == Page.Controls)
            {
                title.text = Text("help");
                var lines = new StringBuilder();
                foreach (int slot in session.Runner.Game.GetLocalPlayerSlots())
                {
                    var keys = session.GetPlayHints(slot);
                    if (lines.Length > 0) lines.AppendLine();
                    lines.Append(slot + 1).Append("P   ").AppendLine(GameLanguage.Get("play1.intro", keys.Move, keys.Jump));
                    lines.AppendLine(GameLanguage.Get("play1.actions", keys.Interact, keys.Up));
                }
                body.text = lines.AppendLine().Append(Text("goal")).ToString();
                Add("Controls Back Button", Text("back"), Page.Main, NavigateBack);
            }
            else if (next == Page.Options)
            {
                title.text = Text("options");
                Add("Hints Button", Text("hints") + (ShowHints ? "   ON" : "   OFF"), Page.Main, () =>
                {
                    ShowHints = !ShowHints;
                    PlayerPrefs.SetInt(HintsKey, ShowHints ? 1 : 0);
                    Display(Page.Options);
                });
                Add("Numbers Button", Text("numbers") + (ShowNumbers ? "   ON" : "   OFF"), Page.Options, () =>
                {
                    ShowNumbers = !ShowNumbers;
                    PlayerPrefs.SetInt(NumbersKey, ShowNumbers ? 1 : 0);
                    Display(Page.Options, Page.Options);
                });
                if (!online)
                {
                    var splitSetting = OfflineCameraModeResolver.SanitizeSetting(
                        PlayerPrefs.GetInt(OfflineCameraModeResolver.PreferenceKey, (int)OfflineCameraSetting.Auto));
                    Add("Split Mode Button", SettingsDialog.FormatSplitSettingLabel(splitSetting), Page.Controls, () =>
                    {
                        var cycled = OfflineCameraModeResolver.CycleSetting(splitSetting);
                        PlayerPrefs.SetInt(OfflineCameraModeResolver.PreferenceKey, (int)cycled);
                        PlayerPrefs.Save();
                        Display(Page.Options, Page.Controls);
                    });
                }
                Add("Options Back Button", Text("back"), Page.Closed, NavigateBack);
            }
            else
            {
                bool retry = next == Page.Restart;
                title.text = Text(retry ? "restart" : "quit");
                body.text = Text(online ? "group" : "loss");
                Add("Cancel Stage Action Button", Text("cancel"), Page.Main, NavigateBack);
                Add(retry ? "Confirm Restart Button" : "Confirm Leave Button", Text(retry ? "retry" : "leave"),
                    next, () => { Close(); if (retry) restart(); else leave(); });
            }
            for (int i = count; i < items.Length; i++) items[i].gameObject.SetActive(false);
            float bodyHeight = next == Page.Controls ? 110 + 90 * session.Runner.Game.GetLocalPlayerSlots().Count :
                body.text.Length > 0 ? 82 : 0;
            float height = 154 + bodyHeight + count * 78;
            panel.sizeDelta = new Vector2(next == Page.Controls ? 930 : 750, height);
            Place(title.rectTransform, 62, panel.sizeDelta.x - 80, 62);
            Place(body.rectTransform, 104 + bodyHeight / 2, panel.sizeDelta.x - 90, bodyHeight);
            for (int i = 0; i < count; i++)
            {
                Place((RectTransform)items[i].transform, 144 + bodyHeight + i * 78, 480, 66);
                items[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = items[(i + count - 1) % count], selectOnDown = items[(i + 1) % count] };
            }
            UIInputModeController.RequestSelection(items[selected].gameObject);
        }

        private static void Place(RectTransform rect, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, -top);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
