using System;
using System.Collections.Generic;
using FlipFriends.Maps;
using Quantum;
using TMPro;
using UnityEngine;

namespace FlipFriends.Network
{
    public sealed class QuantumDeviceViews : IDisposable
    {
        private readonly List<GameObject> roots = new();
        private readonly List<SpriteRenderer> sprites = new();
        private readonly List<TextMeshPro> labels = new();
        private readonly QuantumMapConversion content;
        // 상자를 들었을 때만 되돌리는 구간은 맨몸으로 지나갈 수 있으므로 흐리게 그린다.
        private const float BoxOnlyAlpha = 0.4f;
        private readonly GimmickSprites gimmicks;
        private readonly Sprite hazardSprite;
        public QuantumDeviceViews(Transform parent, Sprite fallback, TMP_FontAsset font, QuantumMapConversion content, GimmickSprites gimmicks)
        {
            this.gimmicks = gimmicks;
            this.content = content;
            hazardSprite = gimmicks.CreateHazardSprite();
            for (int index = 0; index < content.DeviceVisuals.Count; index++)
            {
                var source = content.DeviceVisuals[index];
                if (source.hideVisual)
                {
                    sprites.Add(null);
                    labels.Add(null);
                    continue;
                }
                var root = new GameObject("Quantum 장치 표시 " + source.id);
                root.transform.SetParent(parent, false);
                root.transform.position = source.renderCenter;
                var sprite = root.AddComponent<SpriteRenderer>();
                gimmicks.Fit(sprite, source.defaultSprite != null ? source.defaultSprite : fallback, source.renderSize);
                sprite.sortingOrder = 5;
                if (source.kind == 1) sprite.color = new Color(1, 0.25f, 0.3f);
                if (source.defaultSprite == null) sprite.color = new Color(0.8f, 0.2f, 0.4f, 0.5f);
                if (source.contactCenters != null && source.contactCenters.Length > 0)
                {
                    sprite.enabled = false;
                    for (int i = 0; i < source.contactCenters.Length; i++)
                    {
                        var piece = new GameObject("Reset 접촉 조각"); piece.transform.SetParent(root.transform, false);
                        piece.transform.position = source.contactCenters[i];
                        var part = piece.AddComponent<SpriteRenderer>(); part.sortingOrder = 5;
                        var scale = root.transform.localScale;
                        if (hazardSprite != null)
                        {
                            piece.transform.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1);
                            part.sprite = hazardSprite;
                            part.drawMode = SpriteDrawMode.Tiled;
                            part.size = source.contactSizes[i];
                            part.color = new Color(1, 1, 1, content.Devices[index].OnlyBoxReset ? BoxOnlyAlpha : 1);
                            continue;
                        }
                        piece.transform.localScale = new Vector3(source.contactSizes[i].x / scale.x, source.contactSizes[i].y / scale.y, 1);
                        part.sprite = fallback; part.color = new Color(1, 0.2f, 0.3f, 0.5f);
                    }
                }
                var labelRoot = new GameObject("장치 상태"); labelRoot.transform.SetParent(parent, false);
                labelRoot.transform.position = source.renderCenter + Vector2.up * (source.renderSize.y / 2 + 0.4f);
                var label = labelRoot.AddComponent<TextMeshPro>(); label.font = font; label.fontSize = 2;
                label.alignment = TextAlignmentOptions.Center; label.rectTransform.sizeDelta = new Vector2(5, 1);
                label.GetComponent<MeshRenderer>().sortingOrder = 15;
                roots.Add(root); roots.Add(labelRoot); sprites.Add(sprite); labels.Add(label);
            }
        }
        public void Draw(Frame frame)
        {
            var query = frame.Filter<FlipFriendsDevice>();
            while (query.Next(out _, out var state))
            {
                int i = state.ContentIndex; var config = content.Devices[i]; var source = content.DeviceVisuals[i];
                if (source.hideVisual) continue;
                int ticks = Math.Max(0, state.CooldownUntil - frame.Number);
                if (source.defaultSprite != null) sprites[i].sprite = gimmicks.Get(ticks > 0 && source.pressedSprite != null ? source.pressedSprite : source.defaultSprite);
                labels[i].text = config.Kind switch
                {
                    0 => GameLanguage.Source("체크포인트 {0}", config.CheckpointId),
                    1 => GameLanguage.Source(config.OnlyBoxReset ? "상자를 들고 구간 복귀" : "구간 복귀"),
                    _ => ticks > 0 ? GameLanguage.Source("소환 {0}초", (ticks + 59) / 60) : GameLanguage.Source("상자 소환")
                };
            }
        }
        public void Dispose() { foreach (var root in roots) if (root != null) UnityEngine.Object.Destroy(root); roots.Clear(); if (hazardSprite != null) UnityEngine.Object.Destroy(hazardSprite); }
    }
}
