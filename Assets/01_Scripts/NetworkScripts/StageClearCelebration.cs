using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace FlipFriends.Network
{
    internal static class StageClearCelebration
    {
        private const float Duration = 1.65f;
        private const float PopDuration = 0.32f;
        private const int Count = 40;
        private const int FinalStageCount = 64;
        private static readonly Color32[] Colors =
        {
            new(183, 239, 53, 255), new(24, 196, 180, 255), new(255, 190, 64, 255),
            new(246, 241, 220, 255), new(255, 127, 142, 255)
        };

        public static IEnumerator Play(RectTransform banner, bool isFinalStage = false)
        {
            int pieceCount = isFinalStage ? FinalStageCount : Count;
            // 종이 조각은 결과창 뒤에 놓아 기록·포커스 표시와 버튼 입력을 가리지 않는다.
            var root = new GameObject("Clear Confetti", typeof(RectTransform), typeof(CanvasGroup));
            var layer = (RectTransform)root.transform;
            layer.SetParent(banner.parent, false);
            layer.SetSiblingIndex(banner.GetSiblingIndex());
            layer.anchoredPosition = banner.anchoredPosition;
            var fade = root.GetComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            fade.interactable = false;
            var pieces = new RectTransform[pieceCount];
            for (int i = 0; i < pieceCount; i++)
            {
                var image = new GameObject("Confetti", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.raycastTarget = false;
                image.color = Colors[i % Colors.Length];
                var rect = pieces[i] = image.rectTransform;
                rect.SetParent(layer, false);
                rect.sizeDelta = new Vector2(12, i % 3 == 0 ? 12 : 24);
            }

            var scale = banner.localScale;
            float edge = banner.rect.width * 0.45f;
            for (float time = 0; time < Duration; time += Time.unscaledDeltaTime)
            {
                // 완료 후 러너의 틱이 멈추거나 메뉴가 열려도 UI 연출은 독립적으로 끝난다.
                float u = Mathf.Clamp01(time / PopDuration) - 1;
                banner.localScale = scale * (1 + 0.18f * u * u * (3.7f * u + 2.7f));
                fade.alpha = Mathf.Clamp01((Duration - time) * 2.5f);
                for (int i = 0; i < pieceCount; i++)
                {
                    float delay = (i >= Count ? 0.28f : 0f) + i % 7 * 0.025f;
                    float age = Mathf.Max(0, time - delay);
                    float side = i % 2 == 0 ? -1 : 1;
                    float speed = 720 + i * 83 % 460;
                    float drift = 40 + i * 73 % 315;
                    pieces[i].anchoredPosition = new Vector2(side * (edge + drift * age),
                        -80 + speed * age - 870 * age * age);
                    pieces[i].localRotation = Quaternion.Euler(0, 0, i * 47 + side * age * 320);
                    pieces[i].localScale = new Vector3(0.25f + 0.75f * Mathf.Abs(Mathf.Cos(age * 8 + i)), 1, 1);
                }
                yield return null;
            }
            banner.localScale = scale;
            Object.Destroy(root);
        }
    }
}
