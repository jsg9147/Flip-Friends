using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlipFriends.Network
{
    // 화면 좌표는 Expand 캔버스의 실제 크기로 변환한다. 분할 시에는 각 카메라 안에서 여백을 계산한다.
    internal sealed class PlayHudLayout
    {
        private const int MaxPlayers = QuantumGameContent.MaxPlayers;
        private const float Margin = 20;
        private readonly RectTransform canvas, header, menu;
        private readonly TMP_Text[] labels = new TMP_Text[MaxPlayers];
        private readonly TMP_Text[] hints = new TMP_Text[MaxPlayers];
        private readonly Camera[] cameras = new Camera[MaxPlayers];
        private Rect safe;
        private Vector2 size;

        public PlayHudLayout(RectTransform header, RectTransform menu, TMP_Text sample)
        {
            this.header = header;
            this.menu = menu;
            canvas = (RectTransform)header.parent;
            for (int i = 0; i < MaxPlayers; i++)
            {
                labels[i] = Badge("Player Number " + (i + 1), sample, 24);
                labels[i].text = (i + 1) + "P";
                labels[i].color = new Color32(193, 250, 64, 255);
                hints[i] = Badge("Play Hint " + (i + 1), sample, 25);
            }
            Refresh();
        }

        private TMP_Text Badge(string name, TMP_Text sample, int fontSize)
        {
            var plate = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.transform.SetParent(canvas, false);
            plate.sprite = header.GetComponent<Image>().sprite;
            plate.color = new Color32(5, 38, 52, 242);
            plate.type = Image.Type.Sliced;
            plate.raycastTarget = false;
            var text = Object.Instantiate(sample, plate.transform);
            text.GetComponent<LocalizedLabel>()?.SetKey(null);
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = 19;
            text.color = Color.white;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(7, 4);
            rect.offsetMax = -rect.offsetMin;
            text.gameObject.SetActive(true);
            plate.gameObject.SetActive(false);
            return text;
        }

        public void Refresh()
        {
            var area = Screen.safeArea;
            if (canvas.rect.size == size && area == safe) return;
            size = canvas.rect.size;
            safe = area;
            var scale = new Vector2(size.x / Screen.width, size.y / Screen.height);
            float inset = Mathf.Max(Margin, (size.x - size.y * 2.35f) / 2);
            float top = Margin + (Screen.height - area.yMax) * scale.y;
            header.anchoredPosition = new Vector2(Mathf.Max(inset, area.xMin * scale.x + Margin), -top);
            menu.anchorMin = menu.anchorMax = menu.pivot = Vector2.one;
            menu.sizeDelta = new Vector2(182, 58);
            menu.anchoredPosition = new Vector2(-Mathf.Max(inset, (Screen.width - area.xMax) * scale.x + Margin), -top);
        }

        public void BeginFrame()
        {
            Refresh();
            System.Array.Clear(cameras, 0, cameras.Length);
        }

        public void Track(int slot, Camera camera, Vector3 world, bool showNumber, int number)
        {
            if (camera == null) return;
            cameras[slot] = camera;
            var badge = (RectTransform)labels[slot].transform.parent;
            var point = camera.WorldToViewportPoint(world);
            bool visible = showNumber && point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1;
            badge.gameObject.SetActive(visible);
            if (!visible) return;
            labels[slot].SetText("{0}P", number);
            badge.anchorMin = badge.anchorMax = camera.rect.min;
            badge.sizeDelta = new Vector2(60, 40);
            var bounds = Vector2.Scale(camera.rect.size, size);
            badge.anchoredPosition = new Vector2(Mathf.Clamp(point.x * bounds.x, 34, bounds.x - 34),
                Mathf.Clamp(point.y * bounds.y + 34, 24, bounds.y - 24));
        }

        public void SetHint(int slot, string text) => hints[slot].text = text;

        public void Spectate(int slot, Camera camera) => cameras[slot] = camera;

        public void EndFrame()
        {
            for (int i = 0; i < hints.Length; i++)
            {
                var camera = cameras[i];
                if (camera == null) labels[i].transform.parent.gameObject.SetActive(false);
                var badge = (RectTransform)hints[i].transform.parent;
                bool visible = camera != null && !string.IsNullOrEmpty(hints[i].text);
                badge.gameObject.SetActive(visible);
                if (!visible) continue;
                var pane = camera.rect;
                int count = 0, index = 0;
                for (int j = 0; j < cameras.Length; j++)
                    if (cameras[j] == camera && !string.IsNullOrEmpty(hints[j].text))
                    {
                        if (j < i) index++;
                        count++;
                    }
                int columns = Mathf.Min(count, 2);
                float width = Mathf.Min(690, size.x * pane.width / columns - Margin * 2);
                badge.anchorMin = badge.anchorMax = new Vector2(pane.center.x, pane.yMin);
                badge.sizeDelta = new Vector2(Mathf.Min(width, hints[i].preferredWidth + 44), 66);
                badge.anchoredPosition = new Vector2((index % columns - (columns - 1) * .5f) * (width + Margin),
                    Margin + 33 + index / columns * 70);
            }
        }

        public void Hide()
        {
            BeginFrame();
            EndFrame();
        }
    }
}
