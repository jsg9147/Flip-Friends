using System;
using System.Collections.Generic;
using Quantum;
using UnityEngine;
using UnityEngine.UI;

namespace FlipFriends.Network
{
    // 오프라인 로컬 2인은 좌우 분할 화면에서 각자 자기 캐릭터를 따라간다(1P 왼쪽).
    // 그 밖의 경우(1인·3~4인 오프라인, 온라인)는 카메라 하나가 남아 있는 플레이어 전원을 담는다.
    public sealed class QuantumCameraRig : IDisposable
    {
        [Serializable]
        public sealed class Settings
        {
            [Header("공유 화면")]
            [SerializeField] private float sharedMinimumSize = 6f;
            [SerializeField] private float sharedHorizontalPadding = 4f;
            [SerializeField] private float sharedVerticalPadding = 4f;
            [Header("좌우 분할 화면")]
            [SerializeField] private float splitOrthographicSize = 7f;
            [SerializeField] private float followSmoothTime = 0.15f;
            [Tooltip("목표와 이 거리 이상 떨어지면(복귀·첫 프레임) 부드럽게 따라가지 않고 바로 옮긴다.")]
            [SerializeField] private float snapDistance = 10f;
            [SerializeField] private float dividerWidth = 6f;
            [SerializeField] private Color dividerColor = new(0.08f, 0.08f, 0.1f, 1f);

            public float SharedMinimumSize => sharedMinimumSize;
            public float SharedHorizontalPadding => sharedHorizontalPadding;
            public float SharedVerticalPadding => sharedVerticalPadding;
            public float SplitOrthographicSize => splitOrthographicSize;
            public float FollowSmoothTime => followSmoothTime;
            public float SnapDistance => snapDistance;
            public float DividerWidth => dividerWidth;
            public Color DividerColor => dividerColor;
        }

        private sealed class FollowView
        {
            public Camera Camera;
            public Vector2 Velocity;
            public bool HasPosition;
        }

        private const int SplitPlayerCount = 2;
        private const float CameraDepth = -20f;
        // HUD 캔버스(기본 0)보다 먼저 그려 구분선이 HUD를 가리지 않게 한다.
        private const int DividerSortingOrder = -1;
        private static readonly Rect FullRect = new(0f, 0f, 1f, 1f);
        private static readonly Rect LeftRect = new(0f, 0f, 0.5f, 1f);
        private static readonly Rect RightRect = new(0.5f, 0f, 0.5f, 1f);

        private readonly Transform root;
        private readonly Settings settings;
        private readonly FollowView[] views = { new(), new() };
        private readonly List<(int Slot, PlayerRef Player)> splitTargets = new(SplitPlayerCount);
        private GameObject secondCameraObject;
        private GameObject divider;
        private bool isSplit;

        public QuantumCameraRig(Transform root, Settings settings)
        {
            this.root = root;
            this.settings = settings ?? new Settings();
        }

        public void Draw(Frame frame, QuantumGame game, bool isOnline)
        {
            var main = Camera.main;
            if (main == null) return;
            views[0].Camera = main;
            CollectSplitTargets(game, isOnline);
            SetSplit(splitTargets.Count == SplitPlayerCount, main);
            if (isSplit)
            {
                for (int index = 0; index < SplitPlayerCount; index++) Follow(views[index], frame, splitTargets[index].Player);
            }
            else
            {
                DrawShared(frame, main);
            }
        }

        // 분할 화면은 오프라인 로컬 2인에만 쓴다. 온라인 1인 추적과 로컬 2인 온라인은 다음 단계에서 이 판정을 넓힌다.
        private void CollectSplitTargets(QuantumGame game, bool isOnline)
        {
            splitTargets.Clear();
            if (isOnline) return;
            var players = game.GetLocalPlayers();
            var slots = game.GetLocalPlayerSlots();
            if (players.Count != SplitPlayerCount || slots.Count != SplitPlayerCount) return;
            for (int index = 0; index < SplitPlayerCount; index++) splitTargets.Add((slots[index], players[index]));
            if (splitTargets[0].Slot > splitTargets[1].Slot) (splitTargets[0], splitTargets[1]) = (splitTargets[1], splitTargets[0]);
        }

        private void DrawShared(Frame frame, Camera camera)
        {
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            int count = 0;
            while (query.Next(out _, out var transform, out var player))
            {
                if (player.IsFinished || player.RespawnPending) continue;
                var point = ToVector(transform);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
                count++;
            }
            if (count == 0) return;
            var center = (min + max) / 2;
            camera.transform.position = new Vector3(center.x, center.y, CameraDepth);
            camera.orthographicSize = Mathf.Max(settings.SharedMinimumSize,
                (max.x - min.x + settings.SharedHorizontalPadding) / (2 * camera.aspect),
                (max.y - min.y) / 2 + settings.SharedVerticalPadding);
        }

        private void Follow(FollowView view, Frame frame, PlayerRef player)
        {
            var camera = view.Camera;
            camera.orthographicSize = settings.SplitOrthographicSize;
            // 도착했거나 복귀 대기 중이면 마지막 위치에 머문다. 복귀 지점으로 크게 이동하면 아래에서 바로 옮긴다.
            if (!TryGetPlayerPosition(frame, player, out var target)) return;
            Vector2 current = camera.transform.position;
            bool isFar = (target - current).sqrMagnitude > settings.SnapDistance * settings.SnapDistance;
            Vector2 next;
            if (!view.HasPosition || isFar)
            {
                next = target;
                view.Velocity = Vector2.zero;
                view.HasPosition = true;
            }
            else
            {
                next = Vector2.SmoothDamp(current, target, ref view.Velocity, settings.FollowSmoothTime);
            }
            camera.transform.position = new Vector3(next.x, next.y, CameraDepth);
        }

        private static bool TryGetPlayerPosition(Frame frame, PlayerRef owner, out Vector2 position)
        {
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (query.Next(out _, out var transform, out var player))
            {
                if (player.Player != owner) continue;
                position = ToVector(transform);
                return !player.IsFinished && !player.RespawnPending;
            }
            position = default;
            return false;
        }

        private static Vector2 ToVector(Transform2D transform) => new(transform.Position.X.AsFloat, transform.Position.Y.AsFloat);

        private void SetSplit(bool value, Camera main)
        {
            if (value == isSplit) return;
            isSplit = value;
            if (value)
            {
                EnsureSplitObjects(main);
                main.rect = LeftRect;
                views[1].Camera.rect = RightRect;
                foreach (var view in views) view.HasPosition = false;
            }
            else
            {
                main.rect = FullRect;
            }
            if (secondCameraObject != null) secondCameraObject.SetActive(value);
            if (divider != null) divider.SetActive(value);
        }

        private void EnsureSplitObjects(Camera main)
        {
            if (secondCameraObject == null)
            {
                secondCameraObject = new GameObject("Split Camera 2P");
                secondCameraObject.transform.SetParent(root, false);
                var second = secondCameraObject.AddComponent<Camera>();
                // 배경색·컬링·투영을 주 카메라와 같게 맞춘다. AudioListener는 주 카메라에만 둔다.
                second.CopyFrom(main);
                views[1].Camera = second;
            }
            if (divider == null) divider = CreateDivider();
        }

        private GameObject CreateDivider()
        {
            var canvasObject = new GameObject("Split Divider Canvas");
            canvasObject.transform.SetParent(root, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = DividerSortingOrder;
            var line = new GameObject("Split Divider");
            line.transform.SetParent(canvasObject.transform, false);
            var image = line.AddComponent<Image>();
            image.color = settings.DividerColor;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(settings.DividerWidth, 0f);
            return canvasObject;
        }

        public void Dispose()
        {
            if (views[0].Camera != null) views[0].Camera.rect = FullRect;
            if (secondCameraObject != null) UnityEngine.Object.Destroy(secondCameraObject);
            if (divider != null) UnityEngine.Object.Destroy(divider);
        }
    }
}
