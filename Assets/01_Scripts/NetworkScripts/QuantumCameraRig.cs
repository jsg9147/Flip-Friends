using System;
using System.Collections.Generic;
using Quantum;
using UnityEngine;
using UnityEngine.UI;

namespace FlipFriends.Network
{
    // 오프라인 로컬 2인은 좌우 분할(1P 왼쪽), 3~4인은 2x2 분할(1P 왼쪽 위~4P 오른쪽 아래, 3인 빈 칸·도착 칸은 개요 화면)이 기본이며
    // 단축키로 공유/분할을 전환하고 미도착 1명 이하에서는 전체 화면 공유로 바뀐다.
    // 온라인은 로컬 플레이어를 전체 화면으로 따라가고, 도착 후에는 남은 플레이어를 관전한다.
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
            [Header("전체 화면 · 2x2 분할 추적")]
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

        private const float CameraDepth = -20f;
        private const float FallbackAspect = 16f / 9f;
        // HUD 캔버스(기본 0)보다 먼저 그려 구분선이 HUD를 가리지 않게 한다.
        private const int DividerSortingOrder = -1;

        private readonly Transform root;
        private readonly Settings settings;
        private readonly FollowView[] views = new FollowView[OfflineCameraLayout.MaxPaneCount];
        private readonly GameObject[] extraCameraObjects = new GameObject[OfflineCameraLayout.MaxPaneCount];
        private readonly List<(int Slot, PlayerRef Player)> localTargets = new(QuantumGameContent.MaxPlayers);
        private readonly List<PlayerSnapshot> offlineSnapshots = new(QuantumGameContent.MaxPlayers);
        private readonly List<OfflinePlayerState> offlinePlayerStates = new(QuantumGameContent.MaxPlayers);
        private readonly List<OfflineCameraPaneAssignment> paneAssignments = new(OfflineCameraLayout.MaxPaneCount);
        private readonly List<SpectatorCandidate> spectatorCandidates = new(QuantumGameContent.MaxPlayers);
        private GameObject dividerCanvas;
        private GameObject verticalDivider;
        private GameObject horizontalDivider;
        private Camera boundMainCamera;
        private OfflineCameraLayoutKind activeLayout = OfflineCameraLayoutKind.Single;
        private OfflineCameraPreference offlineViewPreference = OfflineCameraPreference.Split;
        private PlayerRef? spectatedPlayer;

        public PlayerRef? SpectatedPlayer => spectatedPlayer;
        public bool IsSpectating => spectatedPlayer.HasValue;

        public QuantumCameraRig(Transform root, Settings settings)
        {
            this.root = root;
            this.settings = settings ?? new Settings();
            for (int index = 0; index < views.Length; index++)
                views[index] = new FollowView();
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
            DrawOffline(frame, main, localTargets, viewRequest);
        }

        // 로컬 대상 목록을 받아 이후 로컬 2인 온라인 등으로 확장하기 쉽게 유지한다.
        private void DrawOnline(
            Frame frame,
            Camera main,
            IReadOnlyList<(int Slot, PlayerRef Player)> targets,
            SpectatorStep spectatorStep)
        {
            ApplyLayout(OfflineCameraLayoutKind.Single, main);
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

            if (!localSnapshot.IsFinished)
            {
                spectatedPlayer = null;
                Follow(views[0], localSnapshot, settings.FullScreenTargetVisibleHeight);
                return;
            }

            // 내 캐릭터가 도착한 뒤에만 아직 도착하지 않은 다른 플레이어를 관전한다.
            CollectSpectatorCandidates(frame);
            int? currentId = spectatedPlayer.HasValue ? (int)spectatedPlayer.Value : null;
            int? nextId = SpectatorTargetSelector.SelectTarget(spectatorCandidates, (int)localPlayer, currentId, spectatorStep);
            spectatedPlayer = nextId.HasValue ? (PlayerRef)nextId.Value : null;
            if (!spectatedPlayer.HasValue) return;

            Follow(views[0], ReadPlayerSnapshot(frame, spectatedPlayer.Value), settings.FullScreenTargetVisibleHeight);
        }

        private void DrawOffline(
            Frame frame,
            Camera main,
            IReadOnlyList<(int Slot, PlayerRef Player)> targets,
            CameraViewRequest viewRequest)
        {
            CollectOfflineStates(frame, targets);
            bool hasExceededSharedMaximum = HasExceededSharedMaximum(main);
            var decision = OfflineCameraModeResolver.Evaluate(
                offlinePlayerStates,
                offlineViewPreference,
                viewRequest,
                hasExceededSharedMaximum);
            offlineViewPreference = decision.NextPreference;

            ApplyLayout(decision.LayoutKind, main);
            if (decision.Mode != OfflineCameraMode.Split)
            {
                DrawShared(frame, main, decision.ShouldClampSharedMaximumSize ? settings.SharedMaximumSize : null);
                return;
            }

            OfflineCameraLayout.BuildPaneAssignments(offlinePlayerStates, decision.LayoutKind, paneAssignments);
            float targetVisibleHeight = GetTargetVisibleHeight(decision.LayoutKind);
            for (int index = 0; index < paneAssignments.Count; index++)
            {
                var assignment = paneAssignments[index];
                var view = views[assignment.PaneIndex];
                if (assignment.ContentKind == OfflineCameraPaneContentKind.FollowPlayer)
                {
                    Follow(view, ReadPlayerSnapshot(frame, (PlayerRef)assignment.PlayerId), targetVisibleHeight);
                }
                else
                {
                    view.HasPosition = false;
                    view.Velocity = Vector2.zero;
                    DrawShared(frame, view.Camera);
                }
            }
        }

        private void CollectOfflineStates(Frame frame, IReadOnlyList<(int Slot, PlayerRef Player)> targets)
        {
            offlineSnapshots.Clear();
            offlinePlayerStates.Clear();
            for (int index = 0; index < targets.Count; index++)
            {
                var (slot, player) = targets[index];
                var snapshot = ReadPlayerSnapshot(frame, player);
                offlineSnapshots.Add(snapshot);
                offlinePlayerStates.Add(new OfflinePlayerState(
                    slot,
                    (int)player,
                    snapshot.HasEntity,
                    snapshot.IsFinished,
                    snapshot.IsRespawnPending));
            }
        }

        private bool HasExceededSharedMaximum(Camera main)
        {
            if (!OfflineCameraModeResolver.CanEvaluateSharedMaximum(offlinePlayerStates))
                return false;

            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int index = 0; index < offlineSnapshots.Count; index++)
            {
                var snapshot = offlineSnapshots[index];
                if (snapshot.IsFinished) continue;
                min = Vector2.Min(min, snapshot.Position);
                max = Vector2.Max(max, snapshot.Position);
            }

            float requiredSize = CalculateSharedSize(min, max, GetFullScreenAspect(main));
            return requiredSize > settings.SharedMaximumSize;
        }

        private float GetTargetVisibleHeight(OfflineCameraLayoutKind layoutKind) =>
            layoutKind == OfflineCameraLayoutKind.TwoSplit
                ? settings.SplitTargetVisibleHeight
                : settings.FullScreenTargetVisibleHeight;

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
            var center = (min + max) / 2f;
            camera.transform.position = new Vector3(center.x, center.y, CameraDepth);
            float size = CalculateSharedSize(min, max, GetCameraAspect(camera));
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

        private static float GetCameraAspect(Camera camera)
        {
            if (camera != null)
            {
                if (camera.pixelWidth > 0 && camera.pixelHeight > 0)
                    return camera.pixelWidth / (float)camera.pixelHeight;
                if (Screen.width > 0 && Screen.height > 0 && camera.rect.width > 0f && camera.rect.height > 0f)
                    return (Screen.width * camera.rect.width) / (Screen.height * camera.rect.height);
                if (camera.aspect > 0f)
                    return camera.aspect;
            }
            return GetFullScreenAspect(camera);
        }

        private static float GetFullScreenAspect(Camera camera)
        {
            if (Screen.width > 0 && Screen.height > 0)
                return Screen.width / (float)Screen.height;
            return camera != null && camera.aspect > 0f ? camera.aspect : FallbackAspect;
        }

        private void Follow(FollowView view, PlayerSnapshot snapshot, float targetVisibleHeight)
        {
            var camera = view.Camera;
            camera.orthographicSize = CalculatePixelPerfectOrthographicSize(camera, targetVisibleHeight);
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

        private static Rect ToUnityRect(CameraViewportRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

        private void ApplyLayout(OfflineCameraLayoutKind layoutKind, Camera main)
        {
            if (layoutKind == activeLayout && boundMainCamera == main) return;
            activeLayout = layoutKind;
            boundMainCamera = main;

            var paneRects = OfflineCameraLayout.GetPaneRects(layoutKind);
            main.rect = ToUnityRect(paneRects[0]);

            for (int index = 1; index < views.Length; index++)
            {
                bool isPaneActive = index < paneRects.Count;
                if (isPaneActive)
                {
                    EnsureExtraCamera(index, main);
                    extraCameraObjects[index].SetActive(true);
                    views[index].Camera.rect = ToUnityRect(paneRects[index]);
                }
                else if (extraCameraObjects[index] != null)
                {
                    extraCameraObjects[index].SetActive(false);
                }
            }

            for (int index = 0; index < views.Length; index++)
            {
                views[index].HasPosition = false;
                views[index].Velocity = Vector2.zero;
            }

            ApplyDividers(layoutKind);
        }

        private void EnsureExtraCamera(int index, Camera main)
        {
            if (extraCameraObjects[index] != null) return;
            var cameraObject = new GameObject($"Split Camera {index + 1}P");
            cameraObject.transform.SetParent(root, false);
            cameraObject.transform.position = main.transform.position;
            var camera = cameraObject.AddComponent<Camera>();
            // 배경색·컬링·투영을 주 카메라와 같게 맞춘다. AudioListener는 주 카메라에만 둔다.
            camera.CopyFrom(main);
            extraCameraObjects[index] = cameraObject;
            views[index].Camera = camera;
        }

        private void ApplyDividers(OfflineCameraLayoutKind layoutKind)
        {
            bool hasVertical = OfflineCameraLayout.HasVerticalDivider(layoutKind);
            bool hasHorizontal = OfflineCameraLayout.HasHorizontalDivider(layoutKind);
            if (!hasVertical && !hasHorizontal)
            {
                if (dividerCanvas != null) dividerCanvas.SetActive(false);
                return;
            }

            EnsureDividerCanvas();
            dividerCanvas.SetActive(true);

            if (hasVertical && verticalDivider == null)
            {
                verticalDivider = CreateDividerLine(
                    "Vertical Split Divider",
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 1f),
                    new Vector2(settings.DividerWidth, 0f));
            }
            if (verticalDivider != null) verticalDivider.SetActive(hasVertical);

            if (hasHorizontal && horizontalDivider == null)
            {
                horizontalDivider = CreateDividerLine(
                    "Horizontal Split Divider",
                    new Vector2(0f, 0.5f),
                    new Vector2(1f, 0.5f),
                    new Vector2(0f, settings.DividerWidth));
            }
            if (horizontalDivider != null) horizontalDivider.SetActive(hasHorizontal);
        }

        private void EnsureDividerCanvas()
        {
            if (dividerCanvas != null) return;
            dividerCanvas = new GameObject("Split Divider Canvas");
            dividerCanvas.transform.SetParent(root, false);
            var canvas = dividerCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = DividerSortingOrder;
        }

        private GameObject CreateDividerLine(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta)
        {
            var line = new GameObject(name);
            line.transform.SetParent(dividerCanvas.transform, false);
            var image = line.AddComponent<Image>();
            image.color = settings.DividerColor;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;
            return line;
        }

        public void Dispose()
        {
            if (views[0].Camera != null) views[0].Camera.rect = ToUnityRect(OfflineCameraLayout.FullRect);
            for (int index = 1; index < extraCameraObjects.Length; index++)
            {
                if (extraCameraObjects[index] != null) UnityEngine.Object.Destroy(extraCameraObjects[index]);
            }
            if (dividerCanvas != null) UnityEngine.Object.Destroy(dividerCanvas);
        }
    }
}
