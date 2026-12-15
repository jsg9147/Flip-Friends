using System;
using System.Collections.Generic;
using FlipFriends.Maps;
using Quantum;
using UnityEngine;

namespace FlipFriends.Network
{
    // 반전 벨트(그룹이 있는 벨트) 가운데에 반전 표식을 띄운다. 방향은 벨트 색이 알려 주므로 표식은 반전 여부만 보인다.
    public sealed class QuantumConveyorToggleIcons : IDisposable
    {
        private const float IconScale = 0.75f;
        private const int IconSortingOrder = 7;
        // 자동 반전 직전 깜빡임: 30틱(0.5초) 동안 5틱마다 켜고 끈다.
        private const int WarningTicks = 30;
        private const int BlinkTicks = 5;

        private readonly List<(int Conveyor, SpriteRenderer Renderer)> icons = new();
        private readonly QuantumMapConversion content;

        public QuantumConveyorToggleIcons(Transform parent, Sprite icon, QuantumMapConversion source)
        {
            content = source;
            if (icon == null) return;
            for (int i = 0; i < source.Conveyors.Count; i++)
            {
                if (string.IsNullOrEmpty(source.Conveyors[i].Group)) continue;
                var go = new GameObject("반전 벨트 표식 " + source.Conveyors[i].Id);
                go.transform.SetParent(parent, false);
                go.transform.localScale = Vector3.one * IconScale;
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = icon; renderer.sortingOrder = IconSortingOrder; renderer.enabled = false;
                icons.Add((i, renderer));
            }
        }

        public void Draw(Frame frame)
        {
            foreach (var (index, renderer) in icons)
            {
                var config = content.Conveyors[index];
                if (!TryGetMotion(frame, config.Motion, out var motion) || !motion.Collidable)
                {
                    renderer.enabled = false;
                    continue;
                }
                renderer.transform.position = new Vector3(motion.Position.X.AsFloat, motion.Position.Y.AsFloat);
                int left = TicksUntilAutoToggle(frame, config);
                renderer.enabled = left < 0 || left > WarningTicks || left / BlinkTicks % 2 == 0;
            }
        }

        // 자동 반전 주기가 없거나(스위치 전용) 아직 장치가 시작하지 않았으면 -1이다.
        private int TicksUntilAutoToggle(Frame frame, FlipFriendsConveyorConfig config)
        {
            int period = config.TerrainAnchor >= 0 ? content.Motions[config.TerrainAnchor].ToggleTicks : config.GroupTicks;
            int started = frame.FlipFriendsMotionStartedFrame;
            if (period <= 0 || started == 0) return -1;
            return period - (frame.Number - started) % period;
        }

        private static bool TryGetMotion(Frame frame, int index, out FlipFriendsMotion motion)
        {
            var motions = frame.Filter<FlipFriendsMotion>();
            while (motions.Next(out _, out motion))
                if (motion.ContentIndex == index) return true;
            motion = default;
            return false;
        }

        public void Dispose()
        {
            foreach (var (_, renderer) in icons) if (renderer != null) UnityEngine.Object.Destroy(renderer.gameObject);
            icons.Clear();
        }
    }
}
