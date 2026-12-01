using System;
using System.Collections.Generic;
using Quantum;
using UnityEngine;
using UnityEngine.UI;

namespace FlipFriends.Network
{
    // 오프라인 로컬 2인은 기본 좌우 분할(1P 왼쪽)에서 단축키로 공유/분할을 전환한다.
    // 온라인은 로컬 플레이어를 전체 화면으로 따라가고, 도착 후에는 남은 플레이어를 관전한다.
    // 오프라인 1인·3~4인은 카메라 하나가 남아 있는 플레이어 전원을 담는다.
    public sealed class QuantumCameraRig : IDisposable
    {
        [Serializable]
        public sealed class Settings
        {
            [Header("공유 화면")]
            [SerializeField] private float sharedMinimumSize = 6f;
            [SerializeField] private float sharedMaximumSize = 9.375f;
            [SerializeField] private float sharedHorizontalPadding = 4f;
            [SerializeField] private float sharedVerticalPadding = 4f;
            [Header("전체 화면 추적")]
            [SerializeField] private float fullScreenTargetVisibleHeight = 14f;
            [Header("좌우 분할 화면")]
            [SerializeField] private float splitTargetVisibleHeight = 18.75f;
            [SerializeField] private int pixelsPerUnit = 16;
            [SerializeField] private float followSmoothTime = 0.15f;
            [Tooltip("목표와 이 거리 이상 떨어지면(복귀·첫 프레임·관전 전환) 부드럽게 따라가지 않고 바로 옮긴다.")]
            [SerializeField] private float snapDistance = 10f;
            [SerializeField] private float dividerWidth = 6f;
            [SerializeField] private Color dividerColor = new(0.08f, 0.08f, 0.1f, 1f);

            public float SharedMinimumSize => sharedMinimumSize;
            public float SharedMaximumSize => sharedMaximumSize;
            public float SharedHorizontalPadding => sharedHorizontalPadding;
            public float SharedVerticalPadding => sharedVerticalPadding;
            public float FullScreenTargetVisibleHeight => fullScreenTargetVisibleHeight;
            public float SplitTargetVisibleHeight => splitTargetVisibleHeight;
            public int PixelsPerUnit => pixelsPerUnit;
            public float FollowSmoothTime => followSmoothTime;
            public float SnapDistance => snapDistance;
            public float DividerWidth => dividerWidth;
            public Color DividerColor => dividerColor;
        }

        private enum TwoPlayerViewMode
        {
            Split = 0,
            Shared = 1
        }

        private struct PlayerSnapshot
        {
            public bool HasEntity;
            public Vector2 Position;
            public bool IsFinished;
            public bool IsRespawnPending;
        }

        private sealed class FollowView
        {
            public Camera Camera;
            public Vector2 Velocity;
            public bool HasPosition;
        }

        private const int SplitPlayerCount = 2;
        private const float CameraDepth = -20f;
        private const float FallbackAspect = 16f / 9f;
        // HUD 캔버스(기본 0)보다 먼저 그려 구분선이 HUD를 가리지 않게 한다.
        private const int DividerSortingOrder = -1;
        private static readonly Rect FullRect = new(0f, 0f, 1f, 1f);
        private static readonly Rect LeftRect = new(0f, 0f, 0.5f, 1f);
        private static readonly Rect RightRect = new(0.5f, 0f, 0.5f, 1f);

        private readonly Transform root;
        private readonly Settings settings;
        private readonly FollowView[] views = { new(), new() };
        private readonly List<(int Slot, PlayerRef Player)> localTargets = new(QuantumGameContent.MaxPlayers);
        private readonly List<PlayerRef> activeFollowTargets = new(QuantumGameContent.MaxPlayers);
        private readonly List<SpectatorCandidate> spectatorCandidates = new(QuantumGameContent.MaxPlayers);
        private GameObject secondCameraObject;
        private GameObject divider;
        private bool isSplit;
        private TwoPlayerViewMode twoPlayerViewMode = TwoPlayerViewMode.Split;
        private PlayerRef? spectatedPlayer;

        public PlayerRef? SpectatedPlayer => spectatedPlayer;
        public bool IsSpectating => spectatedPlayer.HasValue;

        public QuantumCameraRig(Transform root, Settings settings)
        {
            this.root = root;
            this.settings = settings ?? new Settings();
        }

        public void Draw(
            Frame frame,
            QuantumGame game,
            bool isOnline,
            CameraViewRequest viewRequest = CameraViewRequest.None,
            SpectatorStep spectatorStep = SpectatorStep.None)
        {
            var main = Camera.main;
            if (main == null) return;
            views[0].Camera = main;
            CollectLocalTargets(game);
            if (isOnline)
            {
                DrawOnline(frame, main, localTargets, spectatorStep);
                return;
            }

            spectatedPlayer = null;
            if (localTargets.Count != SplitPlayerCount)
            {
                SetSplit(false, main);
                DrawShared(frame, main);
                return;
            }

            DrawOfflineTwoPlayer(frame, main, localTargets, viewRequest);
        }

        // 로컬 대상 목록을 받아 이후 로컬 2인 온라인 등으로 확장하기 쉽게 유지한다.
        private void DrawOnline(
            Frame frame,
            Camera main,
            IReadOnlyList<(int Slot, PlayerRef Player)> targets,
            SpectatorStep spectatorStep)
        {
            SetSplit(false, main);
            main.orthographicSize = CalculatePixelPerfectOrthographicSize(main, settings.FullScreenTargetVisibleHeight);
            if (targets.Count == 0)
            {
                spectatedPlayer = null;
                return;
            }

            var localPlayer = targets[0].Player;
            var localSnapshot = ReadPlayerSnapshot(frame, localPlayer);
            if (!localSnapshot.HasEntity)
            {
                spectatedPlayer = null;
                return;
            }

            activeFollowTargets.Clear();
            if (!localSnapshot.IsFinished)
            {
                spectatedPlayer = null;
                activeFollowTargets.Add(localPlayer);
                FollowTargets(frame, activeFollowTargets, settings.FullScreenTargetVisibleHeight);
                return;
            }

            // 내 캐릭터가 도착한 뒤에만 아직 도착하지 않은 다른 플레이어를 관전한다.
            CollectSpectatorCandidates(frame);
            int? currentId = spectatedPlayer.HasValue ? (int)spectatedPlayer.Value : null;
            int? nextId = SpectatorTargetSelector.SelectTarget(spectatorCandidates, (int)localPlayer, currentId, spectatorStep);
            spectatedPlayer = nextId.HasValue ? (PlayerRef)nextId.Value : null;
            if (!spectatedPlayer.HasValue) return;

            activeFollowTargets.Add(spectatedPlayer.Value);
            FollowTargets(frame, activeFollowTargets, settings.FullScreenTargetVisibleHeight);
        }

        private void DrawOfflineTwoPlayer(
            Frame frame,
            Camera main,
            IReadOnlyList<(int Slot, PlayerRef Player)> targets,
            CameraViewRequest viewRequest)
        {
            var first = ReadPlayerSnapshot(frame, targets[0].Player);
            var second = ReadPlayerSnapshot(frame, targets[1].Player);

            // 한 명이라도 도착하면 키 상태와 무관하게 남은 플레이어를 따라가는 전체 화면 공유로 전환한다.
            if (first.IsFinished || second.IsFinished)
            {
                SetSplit(false, main);
                DrawShared(frame, main);
                return;
            }

            bool isAnyRespawnPending = first.IsRespawnPending || second.IsRespawnPending;
            bool hasExceededSharedMaximum = false;
            // 복귀 대기 중에는 두 사람의 거리가 일시적으로 어긋나므로 상한 초과 판정을 보류한다.
            if (!isAnyRespawnPending && first.HasEntity && second.HasEntity)
            {
                var min = Vector2.Min(first.Position, second.Position);
                var max = Vector2.Max(first.Position, second.Position);
                float requiredSize = CalculateSharedSize(min, max, GetFullScreenAspect(main));
                hasExceededSharedMaximum = requiredSize > settings.SharedMaximumSize;
            }

            if (viewRequest == CameraViewRequest.Shared)
            {
                if (!hasExceededSharedMaximum) twoPlayerViewMode = TwoPlayerViewMode.Shared;
            }
            else if (viewRequest == CameraViewRequest.Split)
            {
                twoPlayerViewMode = TwoPlayerViewMode.Split;
            }

            // 공유 상태에서 두 사람이 상한보다 멀어지면 자동으로 분할로 돌아간다(역방향 자동 전환은 없다).
            if (twoPlayerViewMode == TwoPlayerViewMode.Shared && hasExceededSharedMaximum)
                twoPlayerViewMode = TwoPlayerViewMode.Split;

            SetSplit(twoPlayerViewMode == TwoPlayerViewMode.Split, main);
            if (isSplit)
            {
                activeFollowTargets.Clear();
                for (int index = 0; index < targets.Count; index++)
                    activeFollowTargets.Add(targets[index].Player);
                FollowTargets(frame, activeFollowTargets, settings.SplitTargetVisibleHeight);
            }
            else
            {
                DrawShared(frame, main, settings.SharedMaximumSize);
            }
        }

        private void CollectLocalTargets(QuantumGame game)
        {
            localTargets.Clear();
            var players = game.GetLocalPlayers();
            var slots = game.GetLocalPlayerSlots();
            for (int index = 0; index < players.Count; index++)
            {
                int slot = index < slots.Count ? slots[index] : index;
                localTargets.Add((slot, players[index]));
            }
            localTargets.Sort((left, right) => left.Slot.CompareTo(right.Slot));
        }

        private void CollectSpectatorCandidates(Frame frame)
        {
            spectatorCandidates.Clear();
            var query = frame.Filter<FlipFriendsPlayer>();
            while (query.Next(out _, out var player))
                spectatorCandidates.Add(new SpectatorCandidate((int)player.Player, player.IsFinished));
        }

        private void DrawShared(Frame frame, Camera camera, float? maximumSize = null)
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
            float size = CalculateSharedSize(min, max, GetFullScreenAspect(camera));
            if (maximumSize.HasValue) size = Mathf.Min(size, maximumSize.Value);
            camera.orthographicSize = size;
        }

        private float CalculateSharedSize(Vector2 min, Vector2 max, float aspect)
        {
            float safeAspect = aspect > 0f ? aspect : FallbackAspect;
            return Mathf.Max(
                settings.SharedMinimumSize,
                (max.x - min.x + settings.SharedHorizontalPadding) / (2f * safeAspect),
                (max.y - min.y) / 2f + settings.SharedVerticalPadding);
        }

        private float CalculatePixelPerfectOrthographicSize(Camera camera, float targetVisibleHeight)
        {
            float ppu = Mathf.Max(1, settings.PixelsPerUnit);
            float targetHeight = Mathf.Max(1f, targetVisibleHeight);
            int pixelHeight = camera != null && camera.pixelHeight > 0 ? camera.pixelHeight : Screen.height;
            if (pixelHeight <= 0) return targetHeight * 0.5f;
            int scale = Mathf.Max(1, Mathf.RoundToInt(pixelHeight / (ppu * targetHeight)));
            return pixelHeight / (2f * ppu * scale);
        }

        private static float GetFullScreenAspect(Camera camera)
        {
            if (Screen.width > 0 && Screen.height > 0)
                return Screen.width / (float)Screen.height;
            return camera != null && camera.aspect > 0f ? camera.aspect : FallbackAspect;
        }

        private void FollowTargets(Frame frame, IReadOnlyList<PlayerRef> targets, float targetVisibleHeight)
        {
            int count = Mathf.Min(targets.Count, views.Length);
            for (int index = 0; index < count; index++)
                Follow(views[index], frame, targets[index], targetVisibleHeight);
        }

        private void Follow(FollowView view, Frame frame, PlayerRef player, float targetVisibleHeight)
        {
            var camera = view.Camera;
            camera.orthographicSize = CalculatePixelPerfectOrthographicSize(camera, targetVisibleHeight);
            var snapshot = ReadPlayerSnapshot(frame, player);
            // 도착했거나 복귀 대기 중이면 마지막 위치에 머문다. 복귀 지점으로 크게 이동하면 아래에서 바로 옮긴다.
            if (!snapshot.HasEntity || snapshot.IsFinished || snapshot.IsRespawnPending) return;
            var target = snapshot.Position;
            Vector2 current = camera.transform.position;
            bool isFar = (target - current).sqrMagnitude >= settings.SnapDistance * settings.SnapDistance;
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

        private static PlayerSnapshot ReadPlayerSnapshot(Frame frame, PlayerRef owner)
        {
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (query.Next(out _, out var transform, out var player))
            {
                if (player.Player != owner) continue;
                return new PlayerSnapshot
                {
                    HasEntity = true,
                    Position = ToVector(transform),
                    IsFinished = player.IsFinished,
                    IsRespawnPending = player.RespawnPending
                };
            }
            return default;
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
