using UnityEngine;
using UnityEngine.UI;

namespace FlipFriends.Network
{
    // 스테이지 완료 배너 안에서 참가 인원만큼의 슬라임이 환호 표정으로 파도타기 점프를 반복한다.
    [DisallowMultipleComponent]
    public sealed class ClearSlimeChorus : MonoBehaviour
    {
        private const float SlimeSize = 46f;
        private const float Spacing = 68f;
        private const float HopCycle = 0.72f;
        private const float HopHeight = 16f;

        private static readonly Color[] DefaultColors =
        {
            new Color32(82, 202, 242, 255),
            new Color32(255, 212, 74, 255),
            new Color32(255, 126, 138, 255),
            new Color32(116, 232, 122, 255)
        };

        private RectTransform[] bodies;
        private float baseFootY;
        private float startedAt;

        internal static ClearSlimeChorus Show(
            RectTransform banner,
            Sprite bodySprite,
            Sprite cheerFace,
            int playerCount,
            Color firstPlayerColor,
            float footY)
        {
            if (banner == null || bodySprite == null) return null;
            Transform existing = banner.Find("Clear Slimes");
            if (existing != null) Destroy(existing.gameObject);

            int count = Mathf.Clamp(playerCount, 1, DefaultColors.Length);
            var root = new GameObject("Clear Slimes", typeof(RectTransform), typeof(ClearSlimeChorus));
            var rootRect = (RectTransform)root.transform;
            rootRect.SetParent(banner, false);
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = Vector2.zero;

            var chorus = root.GetComponent<ClearSlimeChorus>();
            chorus.baseFootY = footY;
            chorus.startedAt = Time.unscaledTime;
            chorus.bodies = new RectTransform[count];

            for (int i = 0; i < count; i++)
            {
                var body = new GameObject($"Clear Slime {i + 1}P", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                body.raycastTarget = false;
                body.sprite = bodySprite;
                body.preserveAspect = true;
                body.color = i == 0 ? firstPlayerColor : DefaultColors[i % DefaultColors.Length];
                var rect = body.rectTransform;
                rect.SetParent(rootRect, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.sizeDelta = new Vector2(SlimeSize, SlimeSize);
                float x = (i - (count - 1) * 0.5f) * Spacing;
                rect.anchoredPosition = new Vector2(x, footY);
                chorus.bodies[i] = rect;

                if (cheerFace != null)
                {
                    var face = new GameObject("Cheer Face", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    face.raycastTarget = false;
                    face.sprite = cheerFace;
                    face.preserveAspect = true;
                    face.color = Color.white;
                    var faceRect = face.rectTransform;
                    faceRect.SetParent(rect, false);
                    faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.44f);
                    faceRect.pivot = new Vector2(0.5f, 0.5f);
                    faceRect.anchoredPosition = new Vector2(3f, 0f);
                    faceRect.sizeDelta = new Vector2(SlimeSize * 0.72f, SlimeSize * 0.72f);
                }
            }

            chorus.Update();
            return chorus;
        }

        private void Update()
        {
            if (bodies == null) return;
            float elapsed = Time.unscaledTime - startedAt;
            int count = bodies.Length;
            for (int i = 0; i < count; i++)
            {
                var rect = bodies[i];
                if (rect == null) continue;
                float phase = Mathf.Repeat((elapsed - i * 0.11f) / HopCycle, 1f);
                float x = (i - (count - 1) * 0.5f) * Spacing;
                float hop = phase < 0.62f ? Mathf.Sin(phase / 0.62f * Mathf.PI) : 0f;
                float squash = phase >= 0.62f && phase < 0.84f
                    ? -0.15f * Mathf.Sin((phase - 0.62f) / 0.22f * Mathf.PI)
                    : 0.12f * hop;
                float sy = 1f + squash;
                float sx = 1f - squash * 0.65f;
                rect.anchoredPosition = new Vector2(x, Mathf.Round(baseFootY + hop * HopHeight));
                rect.localScale = new Vector3(sx, sy, 1f);
            }
        }
    }
}
