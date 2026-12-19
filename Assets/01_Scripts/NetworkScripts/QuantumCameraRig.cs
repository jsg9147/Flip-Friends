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
            [Header("공유 화면 보간")]
            [Tooltip("줌아웃은 플레이어가 화면 밖으로 나가지 않게 빠르게 따라간다.")]
            [SerializeField] private float sharedZoomOutSmoothTime = 0.2f;
            [Tooltip("착지 뒤 다시 당겨지는 줌인은 천천히 움직여 출렁임을 줄인다.")]
            [SerializeField] private float sharedZoomInSmoothTime = 0.8f;
            [Tooltip("필요 크기가 현재보다 이만큼 이상 작아져야 줌인을 시작한다.")]
            [SerializeField] private float sharedZoomInDeadZone = 1.5f;
            [SerializeField] private float sharedPositionSmoothTime = 0.2f;
            [Tooltip("공중 플레이어가 마지막 착지 높이보다 이만큼 높아질 때까지는 화면 세로 기준을 착지 높이로 유지한다. 세로 여백보다 작게 둔다.")]
            [SerializeField] private float airborneRiseAllowance = 3f;
            [Header("전체 화면 · 2x2 분할 추적")]
            [SerializeField] private float fullScreenTargetVisibleHeight = 14f;
            [Header("좌우 분할 화면")]
            [SerializeField] private float splitTargetVisibleHeight = 18.75f;
            [SerializeField] private int pixelsPerUnit = 16;
            [SerializeField] private float followSmoothTime = 0.15f;
            [Tooltip("목표와 이 거리 이상 떨어지면(복귀·첫 프레임·관전 전환) 부드럽게 따라가지 않고 바로 옮긴다.")]
            [SerializeField] private float snapDistance = 10f;
            [Header("자동 공유·분할 전환")]
            [Tooltip("분할 상태에서 다시 공유 화면으로 합쳐지려면 공유 상한보다 이만큼 더 안쪽으로 들어와야 한다.")]
            [SerializeField] private float autoMergeSizeMargin = 1.5f;
            [Tooltip("병합 범위 안에 연속으로 머물러야 하는 최소 시간(초).")]
            [SerializeField] private float autoMergeHoldSeconds = 0.85f;
            [SerializeField] private float dividerWidth = 6f;
            [SerializeField] private Color dividerColor = new(0.08f, 0.08f, 0.1f, 1f);

            public float SharedMinimumSize => sharedMinimumSize;
            public float SharedMaximumSize => sharedMaximumSize;
            public float SharedHorizontalPadding => sharedHorizontalPadding;
            public float SharedVerticalPadding => sharedVerticalPadding;
            public float SharedZoomOutSmoothTime => sharedZoomOutSmoothTime;
            public float SharedZoomInSmoothTime => sharedZoomInSmoothTime;
            public float SharedZoomInDeadZone => sharedZoomInDeadZone;
            public float SharedPositionSmoothTime => sharedPositionSmoothTime;
            public float AirborneRiseAllowance => airborneRiseAllowance;
            public float FullScreenTargetVisibleHeight => fullScreenTargetVisibleHeight;
            public float SplitTargetVisibleHeight => splitTargetVisibleHeight;
            public int PixelsPerUnit => pixelsPerUnit;
            public float FollowSmoothTime => followSmoothTime;
            public float SnapDistance => snapDistance;
            public float AutoMergeSizeMargin => autoMergeSizeMargin;
            public float AutoMergeHoldSeconds => autoMergeHoldSeconds;
            public float DividerWidth => dividerWidth;
            public Color DividerColor => dividerColor;
        }

        private struct PlayerSnapshot
        {
            public int PlayerId;
            public bool HasEntity;
            public Vector2 Position;
            public bool IsGrounded;
            public bool IsFinished;
            public bool IsRespawnPending;
        }

        private sealed class FollowView
        {
            public Camera Camera;
            public Vector2 Velocity;
            public bool HasPosition;
            public Vector2 SharedVelocity;
            public float SizeVelocity;
            public bool HasSharedFraming;
            public bool IsZoomingIn;
            public Vector2 SmoothedPosition;
            public Vector2 RenderedPosition;
            public bool HasSmoothedPosition;

            public void ResetFollow()
            {
                HasPosition = false;
                Velocity = Vector2.zero;
            }

            public void ResetSharedFraming()
            {
                HasSharedFraming = false;
                IsZoomingIn = false;
                SharedVelocity = Vector2.zero;
                SizeVelocity = 0f;
            }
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
        // 공중 플레이어의 화면 세로 기준. 분할 중에도 갱신해 공유로 바뀐 순간 오래된 높이를 쓰지 않게 한다.
        private readonly Dictionary<int, float> lastGroundedHeights = new(QuantumGameContent.MaxPlayers);
        private GameObject dividerCanvas;
        private readonly List<GameObject> verticalDividers = new(2);
        private GameObject horizontalDivider;
        private Camera boundMainCamera;
        private OfflineCameraLayoutKind activeLayout = OfflineCameraLayoutKind.Single;
        private OfflineCameraSetting appliedSetting;
        private OfflineCameraPreference offlineViewPreference;
        private float autoMergeSeconds;
        private PlayerRef? spectatedPlayer;

        public PlayerRef? SpectatedPlayer => spectatedPlayer;
        public bool IsSpectating => spectatedPlayer.HasValue;

        internal Camera CameraForSlot(int slot)
        {
            if (activeLayout == OfflineCameraLayoutKind.Single) return views[0].Camera;
            foreach (var pane in paneAssignments)
                if (pane.Slot == slot && pane.ContentKind == OfflineCameraPaneContentKind.FollowPlayer)
                    return views[pane.PaneIndex].Camera;
            return null;
        }

        public QuantumCameraRig(Transform root, Settings settings)
        {
            this.root = root;
            this.settings = settings ?? new Settings();
            for (int index = 0; index < views.Length; index++)
                views[index] = new FollowView();
            appliedSetting = ReadSavedSetting();
            offlineViewPreference = OfflineCameraModeResolver.InitialPreference(appliedSetting);
        }

        private static OfflineCameraSetting ReadSavedSetting() =>
            OfflineCameraModeResolver.SanitizeSetting(
                PlayerPrefs.GetInt(OfflineCameraModeResolver.PreferenceKey, (int)OfflineCameraSetting.Auto));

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
            var currentSetting = ReadSavedSetting();
            if (currentSetting != appliedSetting)
            {
                appliedSetting = currentSetting;
                offlineViewPreference = OfflineCameraModeResolver.InitialPreference(appliedSetting);
                autoMergeSeconds = 0f;
            }

            CollectOfflineStates(frame, targets);
            UpdateGroundedHeights(frame);
            float screenAspect = GetFullScreenAspect(main);
            EvaluateSharedDistances(screenAspect, out bool hasExceededSharedMaximum, out bool isWithinAutoMergeRange);
            var decision = OfflineCameraModeResolver.Evaluate(
                offlinePlayerStates,
                offlineViewPreference,
                viewRequest,
                hasExceededSharedMaximum,
                isWithinAutoMergeRange,
                autoMergeSeconds,
                Time.deltaTime,
                settings.AutoMergeHoldSeconds,
                screenAspect,
                appliedSetting);
            offlineViewPreference = decision.NextPreference;
            autoMergeSeconds = decision.NextAutoMergeSeconds;

            ApplyLayout(decision.LayoutKind, main);
            if (decision.Mode != OfflineCameraMode.Split)
            {
                DrawShared(frame, views[0], decision.ShouldClampSharedMaximumSize ? settings.SharedMaximumSize : null);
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
                    view.ResetSharedFraming();
                    Follow(view, ReadPlayerSnapshot(frame, (PlayerRef)assignment.PlayerId), targetVisibleHeight);
                }
                else
                {
                    view.ResetFollow();
                    DrawShared(frame, view);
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

        private void EvaluateSharedDistances(
            float screenAspect,
            out bool hasExceededSharedMaximum,
            out bool isWithinAutoMergeRange)
        {
            if (!OfflineCameraModeResolver.CanEvaluateSharedMaximum(offlinePlayerStates))
            {
                hasExceededSharedMaximum = false;
                isWithinAutoMergeRange = false;
                return;
            }

            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int index = 0; index < offlineSnapshots.Count; index++)
            {
                var snapshot = offlineSnapshots[index];
                if (snapshot.IsFinished) continue;
                // 점프만으로 상한을 넘어 분할로 튀지 않게 화면과 같은 착지 기준 높이로 판정한다.
                var point = GetFramingPoint(snapshot.PlayerId, snapshot.Position, snapshot.IsGrounded);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            float requiredSize = CalculateSharedSize(min, max, screenAspect);
            hasExceededSharedMaximum = requiredSize > settings.SharedMaximumSize;
            float mergeCeiling = Mathf.Max(settings.SharedMinimumSize, settings.SharedMaximumSize - Mathf.Max(0f, settings.AutoMergeSizeMargin));
            isWithinAutoMergeRange = requiredSize <= mergeCeiling;
        }

        private float GetTargetVisibleHeight(OfflineCameraLayoutKind layoutKind) =>
            layoutKind == OfflineCameraLayoutKind.TwoSplit || layoutKind == OfflineCameraLayoutKind.ThreeColumnSplit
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

        private void UpdateGroundedHeights(Frame frame)
        {
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (query.Next(out _, out var transform, out var player))
            {
                int playerId = (int)player.Player;
                // 복귀·도착 뒤에는 새 위치에서 다시 착지 높이를 잡아야 하므로 기록을 지운다.
                if (player.IsFinished || player.RespawnPending)
                    lastGroundedHeights.Remove(playerId);
                else if (player.IsGrounded)
                    lastGroundedHeights[playerId] = transform.Position.Y.AsFloat;
            }
        }

        private Vector2 GetFramingPoint(int playerId, Vector2 position, bool isGrounded)
        {
            float? groundY = lastGroundedHeights.TryGetValue(playerId, out float height) ? height : null;
            float y = SharedCameraFraming.ResolveFramingHeight(position.y, isGrounded, groundY, settings.AirborneRiseAllowance);
            return new Vector2(position.x, y);
        }

        private void DrawShared(Frame frame, FollowView view, float? maximumSize = null)
        {
            var camera = view.Camera;
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            int count = 0;
            while (query.Next(out _, out var transform, out var player))
            {
                if (player.IsFinished || player.RespawnPending) continue;
                var point = GetFramingPoint((int)player.Player, ToVector(transform), player.IsGrounded);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
                count++;
            }
            if (count == 0) return;
            var center = (min + max) / 2f;
            float requiredSize = CalculateSharedSize(min, max, GetCameraAspect(camera));
            if (maximumSize.HasValue) requiredSize = Mathf.Min(requiredSize, maximumSize.Value);

            Vector2 current = ReadSmoothedPosition(view);
            bool isFar = (center - current).sqrMagnitude >= settings.SnapDistance * settings.SnapDistance;
            if (!view.HasSharedFraming || isFar)
            {
                view.ResetSharedFraming();
                view.HasSharedFraming = true;
                camera.orthographicSize = requiredSize;
                WriteSnappedPosition(view, center);
                return;
            }

            var next = Vector2.SmoothDamp(current, center, ref view.SharedVelocity, settings.SharedPositionSmoothTime);
            // 격자 크기가 줌에 따라 달라지므로 크기를 먼저 정한 뒤 위치를 맞춘다.
            camera.orthographicSize = SmoothSharedSize(view, camera.orthographicSize, requiredSize);
            WriteSnappedPosition(view, next);
        }

        // 보간은 격자에 맞추기 전 위치로 이어 간다. 맞춘 위치에서 다시 출발하면 한 픽셀 미만의 이동이 반올림에 묻혀 멈춘다.
        // 다른 코드가 카메라를 옮겼으면(분할 카메라 생성 등) 그 위치를 그대로 쓴다.
        private static Vector2 ReadSmoothedPosition(FollowView view)
        {
            Vector2 actual = view.Camera.transform.position;
            return view.HasSmoothedPosition && actual == view.RenderedPosition ? view.SmoothedPosition : actual;
        }

        private static void WriteSnappedPosition(FollowView view, Vector2 position)
        {
            var camera = view.Camera;
            float unit = CameraPixelSnap.WorldUnitsPerPixel(camera.orthographicSize, camera.pixelHeight);
            float x = CameraPixelSnap.SnapAxis(position.x, unit, camera.pixelWidth);
            float y = CameraPixelSnap.SnapAxis(position.y, unit, camera.pixelHeight);
            camera.transform.position = new Vector3(x, y, CameraDepth);
            view.SmoothedPosition = position;
            view.RenderedPosition = camera.transform.position;
            view.HasSmoothedPosition = true;
        }

        private float SmoothSharedSize(FollowView view, float currentSize, float requiredSize)
        {
            var goal = SharedCameraFraming.ResolveZoomGoal(currentSize, requiredSize, settings.SharedZoomInDeadZone, view.IsZoomingIn);
            view.IsZoomingIn = goal.IsZoomingIn;
            if (goal.Direction == SharedZoomDirection.Hold)
            {
                view.SizeVelocity = 0f;
                return currentSize;
            }

            float smoothTime = goal.Direction == SharedZoomDirection.ZoomOut
                ? settings.SharedZoomOutSmoothTime
                : settings.SharedZoomInSmoothTime;
            // 줌 방향이 바뀌면 반대 방향 속도가 남아 한 번 더 출렁이지 않게 속도를 버린다.
            bool isReversing = goal.Direction == SharedZoomDirection.ZoomOut ? view.SizeVelocity < 0f : view.SizeVelocity > 0f;
            if (isReversing) view.SizeVelocity = 0f;
            return Mathf.SmoothDamp(currentSize, goal.Size, ref view.SizeVelocity, smoothTime);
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
            Vector2 current = ReadSmoothedPosition(view);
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
            WriteSnappedPosition(view, next);
        }

        private static PlayerSnapshot ReadPlayerSnapshot(Frame frame, PlayerRef owner)
        {
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (query.Next(out _, out var transform, out var player))
            {
                if (player.Player != owner) continue;
                return new PlayerSnapshot
                {
                    PlayerId = (int)owner,
                    HasEntity = true,
                    Position = ToVector(transform),
                    IsGrounded = player.IsGrounded,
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
            var previousLayout = activeLayout;
            bool hadSharedOrigin = previousLayout == OfflineCameraLayoutKind.Single && views[0].HasSharedFraming;
            Vector2 sharedOrigin = hadSharedOrigin ? views[0].SmoothedPosition : Vector2.zero;
            bool hadSplitPanes = previousLayout != OfflineCameraLayoutKind.Single && layoutKind == OfflineCameraLayoutKind.Single;
            Vector2 splitAverage = Vector2.zero;
            int splitActiveCount = 0;
            if (hadSplitPanes)
            {
                int prevPanes = OfflineCameraLayout.GetPaneCount(previousLayout);
                for (int index = 0; index < prevPanes; index++)
                {
                    if (!views[index].HasSmoothedPosition) continue;
                    splitAverage += views[index].SmoothedPosition;
                    splitActiveCount++;
                }
            }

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
                views[index].ResetFollow();
                views[index].ResetSharedFraming();
            }

            // 공유↔분할 전환 시 이전 중심에서 부드럽게 이어지도록 초기 보간 기준점을 넘긴다(snapDistance 밖이면 즉시 스냅된다).
            if (hadSharedOrigin && layoutKind != OfflineCameraLayoutKind.Single)
            {
                for (int index = 0; index < paneRects.Count; index++)
                {
                    views[index].HasPosition = true;
                    WriteSnappedPosition(views[index], sharedOrigin);
                }
            }
            else if (hadSplitPanes && splitActiveCount > 0)
            {
                views[0].HasSharedFraming = true;
                main.orthographicSize = settings.SharedMaximumSize;
                WriteSnappedPosition(views[0], splitAverage / splitActiveCount);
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
            var verticalPositions = OfflineCameraLayout.GetVerticalDividerPositions(layoutKind);
            bool hasHorizontal = OfflineCameraLayout.HasHorizontalDivider(layoutKind);
            if (verticalPositions.Count == 0 && !hasHorizontal)
            {
                if (dividerCanvas != null) dividerCanvas.SetActive(false);
                return;
            }

            EnsureDividerCanvas();
            dividerCanvas.SetActive(true);

            while (verticalDividers.Count < verticalPositions.Count)
            {
                verticalDividers.Add(CreateDividerLine(
                    $"Vertical Split Divider {verticalDividers.Count + 1}",
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 1f),
                    new Vector2(settings.DividerWidth, 0f)));
            }
            for (int index = 0; index < verticalDividers.Count; index++)
            {
                bool isActive = index < verticalPositions.Count;
                var line = verticalDividers[index];
                line.SetActive(isActive);
                if (!isActive) continue;
                var rect = (RectTransform)line.transform;
                float x = verticalPositions[index];
                rect.anchorMin = new Vector2(x, 0f);
                rect.anchorMax = new Vector2(x, 1f);
                rect.anchoredPosition = Vector2.zero;
            }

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
