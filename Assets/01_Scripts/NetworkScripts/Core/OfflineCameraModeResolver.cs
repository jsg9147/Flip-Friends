using System.Collections.Generic;

namespace FlipFriends.Network
{
    public enum CameraViewRequest
    {
        None = 0,
        Shared = 1,
        Split = 2
    }

    public enum OfflineCameraPreference
    {
        Split = 0,
        Shared = 1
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
        public bool ShouldClampSharedMaximumSize => Mode == OfflineCameraMode.Shared;

        public OfflineCameraDecision(
            OfflineCameraMode mode,
            OfflineCameraLayoutKind layoutKind,
            OfflineCameraPreference nextPreference,
            int unfinishedCount)
        {
            Mode = mode;
            LayoutKind = layoutKind;
            NextPreference = nextPreference;
            UnfinishedCount = unfinishedCount;
        }
    }

    // 오프라인 로컬 플레이어 상태와 전환 입력으로부터 분할/공유/전체 화면 공유 상태를 순수 규칙으로 판정한다.
    public static class OfflineCameraModeResolver
    {
        private const int MinimumSplitUnfinishedCount = 2;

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
            bool hasExceededSharedMaximum)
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
                    unfinishedCount);
            }

            // 복귀 대기 중인 미도착 플레이어가 있으면 상한 초과 판정을 보류한다.
            bool effectiveExceeded = !isAnyUnfinishedRespawnPending && hasExceededSharedMaximum;

            var nextPreference = currentPreference;
            if (viewRequest == CameraViewRequest.Shared)
            {
                if (!effectiveExceeded)
                    nextPreference = OfflineCameraPreference.Shared;
            }
            else if (viewRequest == CameraViewRequest.Split)
            {
                nextPreference = OfflineCameraPreference.Split;
            }

            // 공유 상태에서 미도착 전원이 상한보다 멀어지면 자동으로 분할로 돌아간다(역방향 자동 전환은 없다).
            if (nextPreference == OfflineCameraPreference.Shared && effectiveExceeded)
                nextPreference = OfflineCameraPreference.Split;

            var mode = nextPreference == OfflineCameraPreference.Split
                ? OfflineCameraMode.Split
                : OfflineCameraMode.Shared;
            var layoutKind = mode == OfflineCameraMode.Split
                ? OfflineCameraLayout.GetSplitLayout(totalCount)
                : OfflineCameraLayoutKind.Single;

            return new OfflineCameraDecision(mode, layoutKind, nextPreference, unfinishedCount);
        }
    }
}
