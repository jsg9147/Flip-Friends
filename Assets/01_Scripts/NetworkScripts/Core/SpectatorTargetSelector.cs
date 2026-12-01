using System.Collections.Generic;

namespace FlipFriends.Network
{
    public enum SpectatorStep
    {
        None = 0,
        Next = 1,
        Previous = -1
    }

    public readonly struct SpectatorCandidate
    {
        public int PlayerId { get; }
        public bool IsFinished { get; }

        public SpectatorCandidate(int playerId, bool isFinished)
        {
            PlayerId = playerId;
            IsFinished = isFinished;
        }
    }

    // 온라인 도착 후 관전 대상을 Unity·Quantum 프레임과 분리해 순수 규칙으로 고른다.
    public static class SpectatorTargetSelector
    {
        public static int? SelectTarget(
            IReadOnlyList<SpectatorCandidate> candidates,
            int localPlayerId,
            int? currentTargetId,
            SpectatorStep step)
        {
            if (candidates == null || candidates.Count == 0)
                return null;

            bool hasEligible = false;
            bool isCurrentEligible = false;
            int minEligible = int.MaxValue;
            int maxEligible = int.MinValue;

            for (int index = 0; index < candidates.Count; index++)
            {
                var candidate = candidates[index];
                if (candidate.PlayerId == localPlayerId || candidate.IsFinished)
                    continue;

                hasEligible = true;
                if (candidate.PlayerId < minEligible) minEligible = candidate.PlayerId;
                if (candidate.PlayerId > maxEligible) maxEligible = candidate.PlayerId;
                if (currentTargetId.HasValue && candidate.PlayerId == currentTargetId.Value)
                    isCurrentEligible = true;
            }

            if (!hasEligible)
                return null;

            if (currentTargetId.HasValue && isCurrentEligible && step == SpectatorStep.None)
                return currentTargetId.Value;

            // 첫 진입은 내 다음 번호부터 순환해 찾는다.
            if (!currentTargetId.HasValue)
                return FindFirstAfter(candidates, localPlayerId, localPlayerId, minEligible);

            if (step == SpectatorStep.Previous)
                return FindFirstBefore(candidates, localPlayerId, currentTargetId.Value, maxEligible);

            return FindFirstAfter(candidates, localPlayerId, currentTargetId.Value, minEligible);
        }

        private static int FindFirstAfter(
            IReadOnlyList<SpectatorCandidate> candidates,
            int localPlayerId,
            int anchorId,
            int minEligible)
        {
            bool hasAfter = false;
            int bestAfter = int.MaxValue;

            for (int index = 0; index < candidates.Count; index++)
            {
                var candidate = candidates[index];
                if (candidate.PlayerId == localPlayerId || candidate.IsFinished)
                    continue;

                if (candidate.PlayerId > anchorId && candidate.PlayerId < bestAfter)
                {
                    bestAfter = candidate.PlayerId;
                    hasAfter = true;
                }
            }

            return hasAfter ? bestAfter : minEligible;
        }

        private static int FindFirstBefore(
            IReadOnlyList<SpectatorCandidate> candidates,
            int localPlayerId,
            int anchorId,
            int maxEligible)
        {
            bool hasBefore = false;
            int bestBefore = int.MinValue;

            for (int index = 0; index < candidates.Count; index++)
            {
                var candidate = candidates[index];
                if (candidate.PlayerId == localPlayerId || candidate.IsFinished)
                    continue;

                if (candidate.PlayerId < anchorId && candidate.PlayerId > bestBefore)
                {
                    bestBefore = candidate.PlayerId;
                    hasBefore = true;
                }
            }

            return hasBefore ? bestBefore : maxEligible;
        }
    }
}
