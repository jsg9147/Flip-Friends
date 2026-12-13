using System;
using System.Collections.Generic;
using FlipFriends.Maps;
using Quantum;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FlipFriends.Network
{
    public sealed class QuantumMotionViews : IDisposable
    {
        private readonly SpriteRenderer[] views;
        private readonly SpriteRenderer[] switches;
        private readonly SpriteRenderer[] resetButtons;
        private readonly bool[] doors;
        private readonly Dictionary<int, TilemapRenderer> toggleTilemaps = new();
        private readonly Dictionary<int, (Transform root, Vector3 origin, Animator[] segments, SpriteRenderer[] sprites)> conveyorVisuals = new();
        private readonly QuantumMapConversion content;
        private static readonly Color ClockwiseColor = new(.35f, .43f, .88f, 1);
        private static readonly Color CounterclockwiseColor = new(.86f, .29f, .3f, 1);

        public QuantumMotionViews(Transform parent, Sprite fallback, QuantumMapConversion source)
        {
            content = source; views = new SpriteRenderer[source.MotionVisuals.Count];
            doors = new bool[views.Length];
            switches = new SpriteRenderer[source.StageSwitches.Count];
            resetButtons = new SpriteRenderer[source.MotionResetVisuals.Count];
            for (int i = 0; i < resetButtons.Length; i++)
            {
                var visual = source.MotionResetVisuals[i];
                if (visual.idleSprite == null) continue;
                var go = new GameObject("발판 리셋 버튼 " + visual.id);
                go.transform.SetParent(parent, false);
                go.transform.position = visual.renderCenter;
                var size = visual.idleSprite.bounds.size;
                go.transform.localScale = new Vector3(visual.renderSize.x / size.x, visual.renderSize.y / size.y, 1);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = visual.idleSprite;
                renderer.sortingOrder = 7;
                resetButtons[i] = renderer;
            }
            for (int i = 0; i < switches.Length; i++)
            {
                var button = source.StageSwitches[i];
                var visual = source.StageSwitchVisuals[i];
                if (button.IsDoor && button.Target >= 0) doors[button.Target] = true;
                var go = new GameObject("스위치 표시 " + button.Id);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(button.Center.X.AsFloat, button.Center.Y.AsFloat);
                go.transform.localScale = new Vector3(2 * button.HalfSize.X.AsFloat, 2 * button.HalfSize.Y.AsFloat, 1);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = visual.idleSprite != null ? visual.idleSprite : fallback;
                if (visual.idleSprite != null)
                {
                    go.transform.position = visual.renderCenter;
                    var size = renderer.sprite.bounds.size;
                    go.transform.localScale = new Vector3(visual.renderSize.x / size.x, visual.renderSize.y / size.y, 1);
                }
                renderer.sortingOrder = 7;
                switches[i] = renderer;
            }
            for (int i = 0; i < views.Length; i++)
            {
                var s = source.MotionVisuals[i];
                if (!string.IsNullOrEmpty(s.toggleTilemapPath) || !string.IsNullOrEmpty(s.conveyorVisualPath)) continue;
                var go = new GameObject("이동 장치 표시 " + s.id);
                go.transform.SetParent(parent, false); var r = go.AddComponent<SpriteRenderer>();
                r.sprite = s.sprite != null ? s.sprite : fallback; r.sortingOrder = 6;
                var size = r.sprite.bounds.size; go.transform.localScale = new Vector3(s.renderSize.x / size.x, s.renderSize.y / size.y, 1);
                views[i] = r;
            }
        }

        public void BindStageVisuals(Transform stage)
        {
            var bound = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < content.MotionVisuals.Count; i++)
            {
                var source = content.MotionVisuals[i];
                if (!string.IsNullOrEmpty(source.conveyorVisualPath))
                {
                    var root = stage.Find(source.conveyorVisualPath);
                    if (root == null) continue;
                    var segments = Array.FindAll(root.GetComponentsInChildren<Animator>(), animator => animator.transform.parent == root);
                    var sprites = new List<SpriteRenderer>();
                    foreach (var segment in segments)
                    {
                        if (segment.TryGetComponent<SpriteRenderer>(out var sprite)) { sprite.enabled = true; sprites.Add(sprite); }
                        segment.enabled = true;
                    }
                    conveyorVisuals.Add(i, (root, root.position, segments, sprites.ToArray()));
                    continue;
                }
                if (string.IsNullOrEmpty(source.toggleTilemapPath) || !bound.Add(source.toggleTilemapPath)) continue;
                var renderer = stage.Find(source.toggleTilemapPath)?.GetComponent<TilemapRenderer>();
                if (renderer == null) continue;
                renderer.enabled = source.initialActive;
                toggleTilemaps.Add(i, renderer);
            }
        }

        public void Draw(Frame frame)
        {
            var q = frame.Filter<FlipFriendsMotion>();
            while (q.Next(out _, out var s))
            {
                var r = views[s.ContentIndex]; var source = content.MotionVisuals[s.ContentIndex];
                if (r == null)
                {
                    if (toggleTilemaps.TryGetValue(s.ContentIndex, out var tilemap)) tilemap.enabled = s.Collidable;
                    if (conveyorVisuals.TryGetValue(s.ContentIndex, out var art))
                        art.root.position = art.origin + new Vector3(s.Position.X.AsFloat - source.origin.x, s.Position.Y.AsFloat - source.origin.y);
                    continue;
                }
                float angle = s.Angle.AsFloat; var offset = source.renderCenter - source.origin;
                var rotated = new Vector2(offset.x * Mathf.Cos(angle) - offset.y * Mathf.Sin(angle), offset.x * Mathf.Sin(angle) + offset.y * Mathf.Cos(angle));
                if (s.Phase != 0 && !s.HasReturned && source.warningShake != null && source.warningShakeDuration > 0)
                {
                    float time = (s.ElapsedTicks / 60f + source.initialWaitTime) % source.warningShakeDuration;
                    rotated.x += source.warningShake.Evaluate(Mathf.Max(0, time));
                }
                r.transform.position = new Vector3(s.Position.X.AsFloat + rotated.x, s.Position.Y.AsFloat + rotated.y);
                r.transform.rotation = Quaternion.Euler(0, 0, source.renderAngle + angle * Mathf.Rad2Deg);
                if (source.spriteFrames?.Length > 0)
                    r.sprite = source.spriteFrames[Mathf.Max(0, s.ElapsedTicks) % source.spriteFrames.Length];
                float alpha = source.disappearAfterComplete && s.Phase == 3 ? 0 : 1;
                if (source.kind == 4) alpha = s.Collidable ? 1 : doors[s.ContentIndex] ? 0 : .15f;
                if (source.disableColliderWhenFalling && s.Phase != 0 && !s.HasReturned) alpha *= 1 - Mathf.Clamp01(s.ElapsedTicks / 30f);
                r.color = new Color(1, 1, 1, alpha);
            }
            // 원본 Conveyor 색: 시계(왼쪽) 파랑, 반시계(오른쪽) 빨강. 판정이 꺼진 발판의 투명도는 유지한다.
            var belts = frame.Filter<FlipFriendsConveyor>();
            while (belts.Next(out _, out var belt))
            {
                int index = content.Conveyors[belt.ContentIndex].Motion;
                if (conveyorVisuals.TryGetValue(index, out var art))
                {
                    foreach (var segment in art.segments)
                    {
                        segment.SetBool("isMoving", true);
                        segment.SetBool("isClockwise", belt.Clockwise);
                    }
                    // 원본 Conveyor처럼 벨트 조각마다 방향 색을 입혀 반전 시점을 보이게 한다.
                    var tint = belt.Clockwise ? ClockwiseColor : CounterclockwiseColor;
                    foreach (var sprite in art.sprites)
                    {
                        tint.a = sprite.color.a; sprite.color = tint;
                    }
                    continue;
                }
                var r = views[index];
                if (r == null) continue;
                var color = belt.Clockwise ? ClockwiseColor : CounterclockwiseColor;
                color.a = r.color.a; r.color = color;
            }
            var buttons = frame.Filter<FlipFriendsStageSwitch>();
            while (buttons.Next(out _, out var button))
            {
                var renderer = switches[button.ContentIndex];
                var visual = content.StageSwitchVisuals[button.ContentIndex];
                var config = content.StageSwitches[button.ContentIndex];
                if (config.CarrierMotion != 0)
                {
                    renderer.enabled = FlipFriendsMotionSystem.TryGetSwitchPosition(frame, config, out var center);
                    Vector2 offset = visual.idleSprite != null ? visual.renderCenter -
                        new Vector2(config.Center.X.AsFloat, config.Center.Y.AsFloat) : Vector2.zero;
                    renderer.transform.position = new Vector2(center.X.AsFloat, center.Y.AsFloat) + offset;
                }
                if (visual.idleSprite != null)
                    renderer.sprite = button.Active ? visual.activeSprite : visual.idleSprite;
                else
                    renderer.color = button.Active ? new Color(.25f, .85f, .45f) : new Color(.95f, .55f, .15f);
            }
            var resets = frame.Filter<FlipFriendsMotionReset>();
            while (resets.Next(out _, out var button))
            {
                var renderer = resetButtons[button.ContentIndex];
                if (renderer == null) continue;
                var visual = content.MotionResetVisuals[button.ContentIndex];
                renderer.sprite = button.Contacts != 0 ? visual.pressedSprite : visual.idleSprite;
            }
        }

        public void Dispose()
        {
            foreach (var r in views) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            foreach (var r in switches) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            foreach (var r in resetButtons) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
        }
    }
}
