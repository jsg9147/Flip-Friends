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
        [Serializable]
        public sealed class Art
        {
            // 전환 지형은 발판·트랩 열거형 다음 번호를 쓴다.
            public const int ToggleTerrainKind = 4;
            [SerializeField] private Material lift;
            [SerializeField] private Material dropBlock;
            [SerializeField] private Material emberBurr;
            [SerializeField] private Material cratePad;
            [SerializeField] private Material playerPad;
            [SerializeField] private Material pressedPad;
            [SerializeField] private Sprite toggleSprite;
            [SerializeField] private Material toggleOff;
            [SerializeField] private Material toggleOn;
            [SerializeField] private Sprite[] thornSprites;
            [Tooltip("기믹 프리팹이 크기만 맞춰 임시로 쓰는 그림. 공이 아닌 장치에서는 제 그림으로 바꾼다.")]
            [SerializeField] private Sprite placeholderSprite;
            [Header("벨트 조각: 왼쪽 끝·가운데·오른쪽 끝")]
            [SerializeField] private Sprite[] conveyorSprites;
            [SerializeField] private Sprite[] counterclockwiseConveyorSprites;
            [Tooltip("원본 벨트 그림. 세 조각씩 왼쪽·가운데·오른쪽 순서")]
            [SerializeField] private Sprite[] originalConveyorSprites;
            [SerializeField] private RuntimeAnimatorController[] conveyorAnimators;

            public bool HasConveyor => conveyorSprites?.Length == 3 && conveyorAnimators?.Length == 3;

            // 맵 에디터와 사용자 맵의 벨트를 공식 스테이지 프리팹과 같은 조각으로 만든다.
            public Transform CreateConveyor(Transform parent, int length, int sortingOrder, bool isClockwise = true)
            {
                var root = new GameObject("벨트 표시").transform;
                root.SetParent(parent, false);
                for (int i = 0; i < length; i++)
                {
                    int piece = i == 0 ? 0 : i == length - 1 ? 2 : 1;
                    var part = new GameObject("벨트 조각 " + (i + 1));
                    part.transform.SetParent(root, false);
                    part.transform.localPosition = new Vector3(i - (length - 1) * 0.5f, 0f);
                    var renderer = part.AddComponent<SpriteRenderer>();
                    ShowConveyorPiece(renderer, piece, isClockwise);
                    renderer.sortingOrder = sortingOrder;
                    part.AddComponent<Animator>().runtimeAnimatorController = conveyorAnimators[piece];
                }
                return root;
            }

            // 방향 색(왼쪽 파랑, 오른쪽 빨강)은 애니메이션 그림에 들어 있다.
            public static void ShowConveyorDirection(Animator animator, bool isClockwise)
            {
                animator.SetBool("isMoving", true);
                animator.SetBool("isClockwise", isClockwise);
            }

            public bool IsPlaceholder(Sprite sprite) => placeholderSprite != null && sprite == placeholderSprite;

            // 공식 맵 프리팹의 벨트 조각에 새 그림과 애니메이션을 입힌다. 복제본에만 쓴다.
            public void ApplyConveyorPiece(SpriteRenderer renderer, Animator animator, bool isClockwise)
            {
                int index = originalConveyorSprites != null ? Array.IndexOf(originalConveyorSprites, renderer.sprite) : -1;
                if (index < 0 || !HasConveyor) return;
                ShowConveyorPiece(renderer, index % 3, isClockwise);
                if (animator != null) animator.runtimeAnimatorController = conveyorAnimators[index % 3];
            }

            // 애니메이션이 돌지 않는 편집 화면에서도 방향 색이 보이게 정지 그림을 고른다.
            private void ShowConveyorPiece(SpriteRenderer renderer, int piece, bool isClockwise) =>
                renderer.sprite = isClockwise || counterclockwiseConveyorSprites?.Length != 3
                    ? conveyorSprites[piece] : counterclockwiseConveyorSprites[piece];

            public (Material idle, Material active) SelectSwitch(FlipFriendsStageSwitchConfig config, Sprite original)
            {
                // 별도의 모양을 가진 전환 장치와 복합 감지 구역은 기존 표식을 유지한다.
                if (!config.IsDoor)
                {
                    bool isToggle = original == null || IsPlaceholder(original) || original == toggleSprite;
                    return isToggle && toggleOff != null && toggleOn != null ? (toggleOff, toggleOn) : default;
                }
                if (config.DetectPlayers == config.DetectBoxes || pressedPad == null) return default;
                return (config.DetectPlayers ? playerPad : cratePad, pressedPad);
            }

            public Material Select(QuantumMotionSource source)
            {
                // 레이저와 트램펄린은 이동 장치와 같은 경로를 쓰므로 원본 애니메이션을 유지한다.
                if (source.spriteFrames?.Length > 0) return null;
                if (source.kind == ToggleTerrainKind && IsPlaceholder(source.sprite)) return lift;
                if (source.kind == (int)QuantumMotionKind.Platform)
                    return source.disableColliderWhenFalling ? dropBlock : lift;
                if (source.sprite != null && thornSprites != null && Array.IndexOf(thornSprites, source.sprite) >= 0)
                    return emberBurr;
                return null;
            }
        }

        private readonly bool[] hasCustomArt;
        private readonly GimmickSprites sprites;
        private readonly Art art;
        private static readonly int DropAspect = Shader.PropertyToID("_DropAspect");
        private static readonly Color DropWarning = new Color32(255, 90, 60, 255);
        private readonly SpriteRenderer[] views;
        private readonly SpriteRenderer[] switches;
        private const float ToggleLiftRatio = 0.08f;
        private readonly (Material idle, Material active)[] switchArt;
        private readonly SpriteRenderer[] resetButtons;
        private readonly bool[] doors;
        private readonly Dictionary<int, TilemapRenderer> toggleTilemaps = new();
        private readonly Dictionary<int, (Transform root, Vector3 origin, Animator[] segments, SpriteRenderer[] sprites)> conveyorVisuals = new();
        private readonly List<GameObject> ownedConveyors = new();
        private readonly QuantumMapConversion content;
        public static readonly Color HazardTint = new Color32(255, 103, 79, 255);
        private static readonly Color ClockwiseColor = new(.35f, .43f, .88f, 1);
        private static readonly Color CounterclockwiseColor = new(.86f, .29f, .3f, 1);

        // 얇은 판정의 아랫면에 버튼 끝을 맞추고 그림만 가로 폭 기준 정사각형으로 표시한다.
        public static Vector2 ToggleCenter(Vector2 center, Vector2 size) =>
            center + Vector2.up * ((size.x - size.y) * 0.5f);

        public QuantumMotionViews(Transform parent, Sprite fallback, QuantumMapConversion source, MapVisualTheme theme)
        {
            art = theme.MotionArt; sprites = theme.GimmickSprites;
            content = source; views = new SpriteRenderer[source.MotionVisuals.Count];
            doors = new bool[views.Length];
            hasCustomArt = new bool[views.Length];
            switches = new SpriteRenderer[source.StageSwitches.Count];
            switchArt = new (Material, Material)[switches.Length];
            resetButtons = new SpriteRenderer[source.MotionResetVisuals.Count];
            for (int i = 0; i < resetButtons.Length; i++)
            {
                var visual = source.MotionResetVisuals[i];
                if (visual.idleSprite == null) continue;
                var go = new GameObject("발판 리셋 버튼 " + visual.id);
                go.transform.SetParent(parent, false);
                go.transform.position = visual.renderCenter;
                var renderer = go.AddComponent<SpriteRenderer>();
                sprites.Fit(renderer, visual.idleSprite, visual.renderSize);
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
                var center = new Vector2(button.Center.X.AsFloat, button.Center.Y.AsFloat);
                var size = new Vector2(2 * button.HalfSize.X.AsFloat, 2 * button.HalfSize.Y.AsFloat);
                var renderer = go.AddComponent<SpriteRenderer>();
                switchArt[i] = art?.SelectSwitch(button, visual.idleSprite) ?? default;
                bool isToggle = !button.IsDoor && switchArt[i].idle != null;
                go.transform.position = isToggle ? ToggleCenter(center, size) : center;
                go.transform.localScale = new Vector3(size.x, isToggle ? size.x : size.y, 1);
                renderer.sprite = switchArt[i].idle != null || visual.idleSprite == null ? fallback : visual.idleSprite;
                if (switchArt[i].idle != null)
                {
                    renderer.sharedMaterial = switchArt[i].idle;
                }
                else if (visual.idleSprite != null)
                {
                    go.transform.position = visual.renderCenter;
                    sprites.Fit(renderer, visual.idleSprite, visual.renderSize);
                }
                renderer.sortingOrder = 7;
                switches[i] = renderer;
            }
            var properties = new MaterialPropertyBlock();
            for (int i = 0; i < views.Length; i++)
            {
                var s = source.MotionVisuals[i];
                if (!string.IsNullOrEmpty(s.toggleTilemapPath) || !string.IsNullOrEmpty(s.conveyorVisualPath)) continue;
                if (art != null && art.HasConveyor && source.Conveyors.Exists(belt => belt.Motion == i))
                {
                    var root = art.CreateConveyor(parent, Mathf.Max(1, Mathf.RoundToInt(s.renderSize.x)), 6);
                    root.position = s.renderCenter;
                    ownedConveyors.Add(root.gameObject);
                    conveyorVisuals.Add(i, (root, root.position, root.GetComponentsInChildren<Animator>(), root.GetComponentsInChildren<SpriteRenderer>()));
                    continue;
                }
                var go = new GameObject("이동 장치 표시 " + s.id);
                go.transform.SetParent(parent, false); var r = go.AddComponent<SpriteRenderer>();
                var material = art?.Select(s);
                hasCustomArt[i] = material != null;
                if (material != null) r.sharedMaterial = material;
                r.sprite = material != null || s.sprite == null ? fallback : sprites.Get(s.sprite);
                if (material != null && s.disableColliderWhenFalling)
                {
                    properties.SetFloat(DropAspect, s.renderSize.x / Mathf.Max(0.01f, s.renderSize.y));
                    r.SetPropertyBlock(properties);
                }
                r.sortingOrder = 6;
                if (s.isTiledSprite && material == null && s.sprite != null)
                {
                    r.drawMode = SpriteDrawMode.Tiled;
                    r.size = s.renderSize;
                    views[i] = r;
                    continue;
                }
                sprites.Fit(r, material != null || s.sprite == null ? fallback : s.sprite, s.renderSize);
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
                    var pieces = new List<SpriteRenderer>();
                    foreach (var segment in segments)
                    {
                        if (segment.TryGetComponent<SpriteRenderer>(out var sprite))
                        {
                            sprite.enabled = true;
                            art?.ApplyConveyorPiece(sprite, segment, true);
                            pieces.Add(sprite);
                        }
                        segment.enabled = true;
                    }
                    conveyorVisuals.Add(i, (root, root.position, segments, pieces.ToArray()));
                    continue;
                }
                if (string.IsNullOrEmpty(source.toggleTilemapPath) || !bound.Add(source.toggleTilemapPath)) continue;
                var renderer = stage.Find(source.toggleTilemapPath)?.GetComponent<TilemapRenderer>();
                if (renderer == null) continue;
                renderer.enabled = source.initialActive;
                sprites.Apply(renderer.GetComponent<Tilemap>());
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
                // 원본 낙하 발판의 투명한 윗여백을 제외하고 새 금속 테두리를 실제 지지면에 맞춘다.
                if (hasCustomArt[s.ContentIndex] && source.disableColliderWhenFalling)
                    offset.y = (source.size.y - source.renderSize.y) * 0.5f;
                var rotated = new Vector2(offset.x * Mathf.Cos(angle) - offset.y * Mathf.Sin(angle), offset.x * Mathf.Sin(angle) + offset.y * Mathf.Cos(angle));
                if (s.Phase != 0 && !s.HasReturned && source.warningShake != null && source.warningShakeDuration > 0)
                {
                    float time = (s.ElapsedTicks / 60f + source.initialWaitTime) % source.warningShakeDuration;
                    rotated.x += source.warningShake.Evaluate(Mathf.Max(0, time));
                }
                r.transform.position = new Vector3(s.Position.X.AsFloat + rotated.x, s.Position.Y.AsFloat + rotated.y);
                r.transform.rotation = Quaternion.Euler(0, 0, source.renderAngle + angle * Mathf.Rad2Deg);
                if (source.spriteFrames?.Length > 0)
                    r.sprite = sprites.Get(source.spriteFrames[Mathf.Max(0, s.ElapsedTicks) % source.spriteFrames.Length]);
                float alpha = source.disappearAfterComplete && s.Phase == 3 ? 0 : 1;
                if (source.kind == Art.ToggleTerrainKind) alpha = s.Collidable ? 1 : doors[s.ContentIndex] ? 0 : .15f;
                if (source.disableColliderWhenFalling && s.Phase != 0 && !s.HasReturned) alpha *= 1 - Mathf.Clamp01(s.ElapsedTicks / 30f);
                var tint = !hasCustomArt[s.ContentIndex] && !sprites.Has(source.sprite) && source.kind >= (int)QuantumMotionKind.MovingTrap && source.kind <= (int)QuantumMotionKind.PathTrap
                    ? HazardTint : Color.white;
                if (source.disableColliderWhenFalling && !s.HasReturned && (s.Phase == 1 || s.Phase == 2))
                {
                    float remaining = -s.ElapsedTicks / Mathf.Max(1f, source.initialWaitTime * StageChallenge.FramesPerSecond);
                    tint = Color.Lerp(DropWarning, Color.white, remaining);
                }
                tint.a = alpha;
                r.color = tint;
            }
            // 조각이 없는 벨트에만 입히는 색. 시계(왼쪽) 파랑, 반시계(오른쪽) 빨강. 판정이 꺼진 발판의 투명도는 유지한다.
            var belts = frame.Filter<FlipFriendsConveyor>();
            while (belts.Next(out _, out var belt))
            {
                int index = content.Conveyors[belt.ContentIndex].Motion;
                if (conveyorVisuals.TryGetValue(index, out var art))
                {
                    for (int i = 0; i < art.segments.Length; i++)
                        Art.ShowConveyorDirection(art.segments[i], belt.Clockwise);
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
                var art = switchArt[button.ContentIndex];
                if (art.idle != null)
                {
                    var position = config.Center;
                    if (config.CarrierMotion != 0)
                        renderer.enabled = FlipFriendsMotionSystem.TryGetSwitchPosition(frame, config, out position);
                    var material = button.Active ? art.active : art.idle;
                    if (renderer.sharedMaterial != material)
                    {
                        renderer.sharedMaterial = material;
                        // 판 전체를 덮는 상자와 슬라임 앞에 눌린 표시등만 보이게 한다.
                        renderer.sortingOrder = config.IsDoor && button.Active ? 12 : 7;
                    }
                    if (!config.IsDoor)
                    {
                        var size = new Vector2(2 * config.HalfSize.X.AsFloat, 2 * config.HalfSize.Y.AsFloat);
                        var origin = ToggleCenter(new Vector2(position.X.AsFloat, position.Y.AsFloat), size);
                        // 그룹 상태는 다른 버튼으로도 바뀌므로 이 버튼의 마지막 작동 틱만 사용한다.
                        int elapsed = frame.Number - (button.ReadyFrame - config.CooldownTicks);
                        float progress = button.ReadyFrame > 0 ? Mathf.Clamp01(elapsed / (float)FlipFriendsMotionSystem.SwitchRecoveryTicks) : 0f;
                        float lift = 4f * progress * (1f - progress) * size.x * ToggleLiftRatio;
                        renderer.transform.position = origin + Vector2.up * lift;
                        continue;
                    }
                    // 눌린 높이가 바뀌어도 바닥과 함께 움직이며 실제 감지 영역의 중심을 유지한다.
                    float height = config.HalfSize.Y.AsFloat * (button.Active ? 1.1f : 2f);
                    renderer.transform.localScale = new Vector3(2 * config.HalfSize.X.AsFloat, height, 1);
                    renderer.transform.position = new Vector2(position.X.AsFloat, position.Y.AsFloat - config.HalfSize.Y.AsFloat + height * 0.5f);
                    continue;
                }
                if (config.CarrierMotion != 0)
                {
                    renderer.enabled = FlipFriendsMotionSystem.TryGetSwitchPosition(frame, config, out var center);
                    Vector2 offset = visual.idleSprite != null ? visual.renderCenter -
                        new Vector2(config.Center.X.AsFloat, config.Center.Y.AsFloat) : Vector2.zero;
                    renderer.transform.position = new Vector2(center.X.AsFloat, center.Y.AsFloat) + offset;
                }
                if (visual.idleSprite != null)
                    renderer.sprite = sprites.Get(button.Active ? visual.activeSprite : visual.idleSprite);
                else
                    renderer.color = button.Active ? new Color(.25f, .85f, .45f) : new Color(.95f, .55f, .15f);
            }
            var resets = frame.Filter<FlipFriendsMotionReset>();
            while (resets.Next(out _, out var button))
            {
                var renderer = resetButtons[button.ContentIndex];
                if (renderer == null) continue;
                var visual = content.MotionResetVisuals[button.ContentIndex];
                renderer.sprite = sprites.Get(button.Contacts != 0 ? visual.pressedSprite : visual.idleSprite);
            }
        }

        public void Dispose()
        {
            foreach (var r in views) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            foreach (var belt in ownedConveyors) if (belt != null) UnityEngine.Object.Destroy(belt);
            foreach (var r in switches) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            foreach (var r in resetButtons) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
        }
    }
}
