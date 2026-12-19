using System;
using System.Collections.Generic;

namespace FlipFriends.Network
{
    public readonly struct CameraViewportRect : IEquatable<CameraViewportRect>
    {
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }

        public CameraViewportRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Equals(CameraViewportRect other) =>
            X.Equals(other.X) && Y.Equals(other.Y) && Width.Equals(other.Width) && Height.Equals(other.Height);

        public override bool Equals(object obj) => obj is CameraViewportRect other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X.GetHashCode();
                hash = (hash * 397) ^ Y.GetHashCode();
                hash = (hash * 397) ^ Width.GetHashCode();
                hash = (hash * 397) ^ Height.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(CameraViewportRect left, CameraViewportRect right) => left.Equals(right);

        public static bool operator !=(CameraViewportRect left, CameraViewportRect right) => !left.Equals(right);

        public override string ToString() => $"({X}, {Y}, {Width}, {Height})";
    }

    public enum OfflineCameraLayoutKind
    {
        Single = 0,
        TwoSplit = 1,
        QuadSplit = 2,
        ThreeColumnSplit = 3
    }

    public enum OfflineCameraPaneContentKind
    {
        FollowPlayer = 0,
        Overview = 1
    }

    public readonly struct OfflineCameraPaneAssignment : IEquatable<OfflineCameraPaneAssignment>
    {
        public int PaneIndex { get; }
        public CameraViewportRect Rect { get; }
        public OfflineCameraPaneContentKind ContentKind { get; }
        public int Slot { get; }
        public int PlayerId { get; }

        public OfflineCameraPaneAssignment(
            int paneIndex,
            CameraViewportRect rect,
            OfflineCameraPaneContentKind contentKind,
            int slot,
            int playerId)
        {
            PaneIndex = paneIndex;
            Rect = rect;
            ContentKind = contentKind;
            Slot = slot;
            PlayerId = playerId;
        }

        public bool Equals(OfflineCameraPaneAssignment other) =>
            PaneIndex == other.PaneIndex &&
            Rect.Equals(other.Rect) &&
            ContentKind == other.ContentKind &&
            Slot == other.Slot &&
            PlayerId == other.PlayerId;

        public override bool Equals(object obj) => obj is OfflineCameraPaneAssignment other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = PaneIndex;
                hash = (hash * 397) ^ Rect.GetHashCode();
                hash = (hash * 397) ^ (int)ContentKind;
                hash = (hash * 397) ^ Slot;
                hash = (hash * 397) ^ PlayerId;
                return hash;
            }
        }
    }

    // 오프라인 화면 배치(1·2·4칸 rect와 슬롯→칸 매핑)를 Unity 카메라·Quantum 프레임과 분리해 계산한다.
    public static class OfflineCameraLayout
    {
        public const int MaxPaneCount = 4;
        public const float UltraWideThreeColumnAspect = 2.1f;
        private const int TwoSplitPlayerCount = 2;
        private const int ThreeSplitPlayerCount = 3;
        private const int UnassignedSlot = -1;
        private const int UnassignedPlayerId = -1;

        public static readonly CameraViewportRect FullRect = new(0f, 0f, 1f, 1f);

        private static readonly CameraViewportRect[] SingleRects =
        {
            FullRect
        };

        private static readonly CameraViewportRect[] TwoSplitRects =
        {
            new(0f, 0f, 0.5f, 1f),
            new(0.5f, 0f, 0.5f, 1f)
        };

        private static readonly CameraViewportRect[] ThreeColumnRects =
        {
            new(0f, 0f, 1f / 3f, 1f),
            new(1f / 3f, 0f, 1f / 3f, 1f),
            new(2f / 3f, 0f, 1f / 3f, 1f)
        };

        // Unity viewport는 왼쪽 아래가 원점이므로 1P(왼쪽 위)·2P(오른쪽 위)·3P(왼쪽 아래)·4P(오른쪽 아래) 순으로 배치한다.
        private static readonly CameraViewportRect[] QuadSplitRects =
        {
            new(0f, 0.5f, 0.5f, 0.5f),
            new(0.5f, 0.5f, 0.5f, 0.5f),
            new(0f, 0f, 0.5f, 0.5f),
            new(0.5f, 0f, 0.5f, 0.5f)
        };

        private static readonly float[] NoDividers = Array.Empty<float>();
        private static readonly float[] CenterVerticalDivider = { 0.5f };
        private static readonly float[] ThreeColumnVerticalDividers = { 1f / 3f, 2f / 3f };

        public static OfflineCameraLayoutKind GetSplitLayout(int localPlayerCount, float screenAspect = 16f / 9f)
        {
            if (localPlayerCount <= 1) return OfflineCameraLayoutKind.Single;
            if (localPlayerCount == TwoSplitPlayerCount) return OfflineCameraLayoutKind.TwoSplit;
            if (localPlayerCount == ThreeSplitPlayerCount && screenAspect >= UltraWideThreeColumnAspect)
                return OfflineCameraLayoutKind.ThreeColumnSplit;
            return OfflineCameraLayoutKind.QuadSplit;
        }

        public static int GetPaneCount(OfflineCameraLayoutKind layoutKind) => GetPaneRects(layoutKind).Count;

        public static IReadOnlyList<CameraViewportRect> GetPaneRects(OfflineCameraLayoutKind layoutKind)
        {
            switch (layoutKind)
            {
                case OfflineCameraLayoutKind.TwoSplit:
                    return TwoSplitRects;
                case OfflineCameraLayoutKind.ThreeColumnSplit:
                    return ThreeColumnRects;
                case OfflineCameraLayoutKind.QuadSplit:
                    return QuadSplitRects;
                default:
                    return SingleRects;
            }
        }

        public static IReadOnlyList<float> GetVerticalDividerPositions(OfflineCameraLayoutKind layoutKind)
        {
            switch (layoutKind)
            {
                case OfflineCameraLayoutKind.TwoSplit:
                case OfflineCameraLayoutKind.QuadSplit:
                    return CenterVerticalDivider;
                case OfflineCameraLayoutKind.ThreeColumnSplit:
                    return ThreeColumnVerticalDividers;
                default:
                    return NoDividers;
            }
        }

        public static bool HasVerticalDivider(OfflineCameraLayoutKind layoutKind) =>
            layoutKind != OfflineCameraLayoutKind.Single;

        public static bool HasHorizontalDivider(OfflineCameraLayoutKind layoutKind) =>
            layoutKind == OfflineCameraLayoutKind.QuadSplit;

        public static void BuildPaneAssignments(
            IReadOnlyList<OfflinePlayerState> players,
            OfflineCameraLayoutKind layoutKind,
            List<OfflineCameraPaneAssignment> destination)
        {
            if (destination == null) throw new ArgumentNullException(nameof(destination));
            destination.Clear();

            var rects = GetPaneRects(layoutKind);
            if (layoutKind == OfflineCameraLayoutKind.Single)
            {
                destination.Add(new OfflineCameraPaneAssignment(
                    0,
                    rects[0],
                    OfflineCameraPaneContentKind.Overview,
                    UnassignedSlot,
                    UnassignedPlayerId));
                return;
            }

            IReadOnlyList<OfflinePlayerState> ordered = GetSlotOrderedPlayers(players);
            int playerCount = ordered?.Count ?? 0;

            for (int paneIndex = 0; paneIndex < rects.Count; paneIndex++)
            {
                if (paneIndex < playerCount)
                {
                    var player = ordered[paneIndex];
                    // 도착·복귀 시에도 슬롯별 칸 위치는 고정하고, 도착한 칸만 남은 전원 개요 화면으로 바꾼다.
                    var contentKind = player.IsFinished
                        ? OfflineCameraPaneContentKind.Overview
                        : OfflineCameraPaneContentKind.FollowPlayer;
                    destination.Add(new OfflineCameraPaneAssignment(
                        paneIndex,
                        rects[paneIndex],
                        contentKind,
                        player.Slot,
                        player.PlayerId));
                }
                else
                {
                    destination.Add(new OfflineCameraPaneAssignment(
                        paneIndex,
                        rects[paneIndex],
                        OfflineCameraPaneContentKind.Overview,
                        UnassignedSlot,
                        UnassignedPlayerId));
                }
            }
        }

        private static IReadOnlyList<OfflinePlayerState> GetSlotOrderedPlayers(IReadOnlyList<OfflinePlayerState> players)
        {
            if (players == null || players.Count <= 1) return players;

            bool isSorted = true;
            for (int index = 1; index < players.Count; index++)
            {
                if (players[index - 1].Slot > players[index].Slot)
                {
                    isSorted = false;
                    break;
                }
            }
            if (isSorted) return players;

            var sorted = new List<OfflinePlayerState>(players.Count);
            for (int index = 0; index < players.Count; index++)
                sorted.Add(players[index]);
            sorted.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            return sorted;
        }
    }
}
