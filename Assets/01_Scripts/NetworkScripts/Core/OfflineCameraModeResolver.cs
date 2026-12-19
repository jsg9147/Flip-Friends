using System.Collections.Generic;

namespace FlipFriends.Network
{
    public enum CameraViewRequest
    {
        None = 0,
        Shared = 1,
        Split = 2
    }

    public enum OfflineCameraSetting
    {
        Auto = 0,
        Shared = 1,
        Split = 2
    }

    public enum OfflineCameraPreference
    {
        Split = 0,
        Shared = 1,
        AutoShared = 2,
        AutoSplit = 3
    }

    public enum OfflineCameraMode
    {
        FullScreenShared = 0,
        Shared = 1,
        Split = 2
    }

    public readonly struct OfflinePlayerState
    {
        public int Slot { get; }
        public int PlayerId { get; }
        public bool HasEntity { get; }
        public bool IsFinished { get; }
        public bool IsRespawnPending { get; }

        public OfflinePlayerState(int slot, int playerId, bool hasEntity, bool isFinished, bool isRespawnPending)
        {
            Slot = slot;
            PlayerId = playerId;
            HasEntity = hasEntity;
            IsFinished = isFinished;
            IsRespawnPending = isRespawnPending;
        }
    }

    public readonly struct OfflineCameraDecision
    {
        public OfflineCameraMode Mode { get; }
        public OfflineCameraLayoutKind LayoutKind { get; }
        public OfflineCameraPreference NextPreference { get; }
        public int UnfinishedCount { get; }
        public float NextAutoMergeSeconds { get; }
        public bool ShouldClampSharedMaximumSize => Mode == OfflineCameraMode.Shared;

        public OfflineCameraDecision(
            OfflineCameraMode mode,
            OfflineCameraLayoutKind layoutKind,
            OfflineCameraPreference nextPreference,
            int unfinishedCount,
            float nextAutoMergeSeconds = 0f)
        {
            Mode = mode;
            LayoutKind = layoutKind;
            NextPreference = nextPreference;
            UnfinishedCount = unfinishedCount;
            NextAutoMergeSeconds = nextAutoMergeSeconds;
        }
    }

    // 오프라인 로컬 플레이어 상태와 전환 입력으로부터 분할/공유/전체 화면 공유 상태를 순수 규칙으로 판정한다.
    public static class OfflineCameraModeResolver
    {
        public const string PreferenceKey = "Play.SplitMode";
        public const float DefaultAutoMergeHoldSeconds = 0.85f;
        private const int MinimumSplitUnfinishedCount = 2;

        public static OfflineCameraSetting SanitizeSetting(int rawValue) =>
            rawValue >= (int)OfflineCameraSetting.Auto && rawValue <= (int)OfflineCameraSetting.Split
                ? (OfflineCameraSetting)rawValue
                : OfflineCameraSetting.Auto;

        public static OfflineCameraSetting CycleSetting(OfflineCameraSetting current) =>
            current == OfflineCameraSetting.Auto ? OfflineCameraSetting.Shared :
            current == OfflineCameraSetting.Shared ? OfflineCameraSetting.Split :
            OfflineCameraSetting.Auto;

        public static OfflineCameraPreference InitialPreference(OfflineCameraSetting setting)
        {
            switch (setting)
            {
                case OfflineCameraSetting.Auto:
                    return OfflineCameraPreference.AutoShared;
                case OfflineCameraSetting.Shared:
                    return OfflineCameraPreference.Shared;
                default:
                    return OfflineCameraPreference.Split;
            }
        }

        // 복귀 대기 중이거나 엔티티가 아직 없는 미도착 플레이어가 있으면 거리가 일시적으로 어긋나므로 상한 판정을 보류한다.
        public static bool CanEvaluateSharedMaximum(IReadOnlyList<OfflinePlayerState> players)
        {
            if (players == null || players.Count < MinimumSplitUnfinishedCount)
                return false;

            int unfinishedCount = 0;
            for (int index = 0; index < players.Count; index++)
            {
                var player = players[index];
                if (player.IsFinished) continue;
                if (player.IsRespawnPending || !player.HasEntity) return false;
                unfinishedCount++;
            }

            return unfinishedCount >= MinimumSplitUnfinishedCount;
        }

        public static OfflineCameraDecision Evaluate(
            IReadOnlyList<OfflinePlayerState> players,
            OfflineCameraPreference currentPreference,
            CameraViewRequest viewRequest,
            bool hasExceededSharedMaximum) =>
            Evaluate(
                players,
                currentPreference,
                viewRequest,
                hasExceededSharedMaximum,
                isWithinAutoMergeRange: false,
                currentAutoMergeSeconds: 0f,
                deltaTime: 0f,
                autoMergeHoldSeconds: DefaultAutoMergeHoldSeconds,
                screenAspect: 16f / 9f,
                setting: OfflineCameraSetting.Split);

        public static OfflineCameraDecision Evaluate(
            IReadOnlyList<OfflinePlayerState> players,
            OfflineCameraPreference currentPreference,
            CameraViewRequest viewRequest,
            bool hasExceededSharedMaximum,
            bool isWithinAutoMergeRange,
            float currentAutoMergeSeconds,
            float deltaTime,
            float autoMergeHoldSeconds = DefaultAutoMergeHoldSeconds,
            float screenAspect = 16f / 9f,
            OfflineCameraSetting setting = OfflineCameraSetting.Auto)
        {
            int totalCount = players?.Count ?? 0;
            int unfinishedCount = 0;
            bool isAnyUnfinishedRespawnPending = false;

            for (int index = 0; index < totalCount; index++)
            {
                var player = players[index];
                if (player.IsFinished) continue;
                unfinishedCount++;
                if (player.IsRespawnPending) isAnyUnfinishedRespawnPending = true;
            }

            // 로컬 1명 이하이거나 미도착 플레이어가 1명 이하가 되면 키 상태와 무관하게 전체 화면 공유로 전환한다.
            if (totalCount < MinimumSplitUnfinishedCount || unfinishedCount < MinimumSplitUnfinishedCount)
            {
                return new OfflineCameraDecision(
                    OfflineCameraMode.FullScreenShared,
                    OfflineCameraLayoutKind.Single,
                    currentPreference,
                    unfinishedCount,
                    0f);
            }

            // 복귀 대기 중인 미도착 플레이어가 있으면 상한 초과·병합 판정을 모두 보류한다.
            bool canEvaluateDistance = CanEvaluateSharedMaximum(players) && !isAnyUnfinishedRespawnPending;
            bool effectiveExceeded = canEvaluateDistance && hasExceededSharedMaximum;

            var nextPreference = currentPreference;
            float nextMergeSeconds = currentAutoMergeSeconds > 0f ? currentAutoMergeSeconds : 0f;

            if (viewRequest == CameraViewRequest.Shared)
            {
                if (!effectiveExceeded)
                {
                    nextPreference = setting == OfflineCameraSetting.Auto
                        ? OfflineCameraPreference.AutoShared
                        : OfflineCameraPreference.Shared;
                    nextMergeSeconds = 0f;
                }
            }
            else if (viewRequest == CameraViewRequest.Split)
            {
                nextPreference = OfflineCameraPreference.Split;
                nextMergeSeconds = 0f;
            }

            if (nextPreference == OfflineCameraPreference.Shared && effectiveExceeded)
            {
                nextPreference = OfflineCameraPreference.Split;
                nextMergeSeconds = 0f;
            }
            else if (nextPreference == OfflineCameraPreference.AutoShared)
            {
                nextMergeSeconds = 0f;
                if (effectiveExceeded)
                    nextPreference = OfflineCameraPreference.AutoSplit;
            }
            else if (nextPreference == OfflineCameraPreference.AutoSplit)
            {
                if (canEvaluateDistance && !effectiveExceeded && isWithinAutoMergeRange)
                {
                    float step = deltaTime > 0f ? deltaTime : 0f;
                    float required = autoMergeHoldSeconds > 0f ? autoMergeHoldSeconds : 0f;
                    nextMergeSeconds += step;
                    if (nextMergeSeconds >= required)
                    {
                        nextPreference = OfflineCameraPreference.AutoShared;
                        nextMergeSeconds = 0f;
                    }
                }
                else
                {
                    nextMergeSeconds = 0f;
                }
            }
            else
            {
                nextMergeSeconds = 0f;
            }

            bool isSplit = nextPreference == OfflineCameraPreference.Split ||
                nextPreference == OfflineCameraPreference.AutoSplit;
            var mode = isSplit ? OfflineCameraMode.Split : OfflineCameraMode.Shared;
            var layoutKind = isSplit
                ? OfflineCameraLayout.GetSplitLayout(totalCount, screenAspect)
                : OfflineCameraLayoutKind.Single;

            return new OfflineCameraDecision(mode, layoutKind, nextPreference, unfinishedCount, nextMergeSeconds);
        }
    }
}
