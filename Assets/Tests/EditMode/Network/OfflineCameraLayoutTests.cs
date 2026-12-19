using System.Collections.Generic;
using FlipFriends.Network;
using NUnit.Framework;

public class OfflineCameraLayoutTests
{
    [Test]
    public void GetSplitLayout_MapsPlayerCountAndAspectToSingleTwoThreeColumnOrQuad()
    {
        Assert.AreEqual(OfflineCameraLayoutKind.Single, OfflineCameraLayout.GetSplitLayout(0));
        Assert.AreEqual(OfflineCameraLayoutKind.Single, OfflineCameraLayout.GetSplitLayout(1));
        Assert.AreEqual(OfflineCameraLayoutKind.TwoSplit, OfflineCameraLayout.GetSplitLayout(2, 4f / 3f));
        Assert.AreEqual(OfflineCameraLayoutKind.TwoSplit, OfflineCameraLayout.GetSplitLayout(2, 16f / 9f));
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, OfflineCameraLayout.GetSplitLayout(3, 4f / 3f));
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, OfflineCameraLayout.GetSplitLayout(3, 16f / 9f));
        Assert.AreEqual(OfflineCameraLayoutKind.ThreeColumnSplit, OfflineCameraLayout.GetSplitLayout(3, 2560f / 1080f));
        Assert.AreEqual(OfflineCameraLayoutKind.ThreeColumnSplit, OfflineCameraLayout.GetSplitLayout(3, 5120f / 1440f));
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, OfflineCameraLayout.GetSplitLayout(4, 2560f / 1080f));
    }

    [Test]
    public void BuildPaneAssignments_ThreeColumnSplit_AssignsThreeFullHeightColumnsInSlotOrder()
    {
        OfflinePlayerState[] players =
        {
            new(slot: 2, playerId: 2, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(slot: 0, playerId: 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(slot: 1, playerId: 1, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var panes = new List<OfflineCameraPaneAssignment>();

        OfflineCameraLayout.BuildPaneAssignments(players, OfflineCameraLayoutKind.ThreeColumnSplit, panes);

        Assert.AreEqual(3, panes.Count);
        Assert.AreEqual(0, panes[0].Slot);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 1f / 3f, 1f), panes[0].Rect);
        Assert.AreEqual(1, panes[1].Slot);
        Assert.AreEqual(new CameraViewportRect(1f / 3f, 0f, 1f / 3f, 1f), panes[1].Rect);
        Assert.AreEqual(2, panes[2].Slot);
        Assert.AreEqual(new CameraViewportRect(2f / 3f, 0f, 1f / 3f, 1f), panes[2].Rect);
        var dividers = OfflineCameraLayout.GetVerticalDividerPositions(OfflineCameraLayoutKind.ThreeColumnSplit);
        Assert.AreEqual(2, dividers.Count);
        Assert.IsFalse(OfflineCameraLayout.HasHorizontalDivider(OfflineCameraLayoutKind.ThreeColumnSplit));
    }

    [Test]
    public void GetPaneRects_ReturnsExpectedRectsForSingleTwoAndQuad()
    {
        var single = OfflineCameraLayout.GetPaneRects(OfflineCameraLayoutKind.Single);
        Assert.AreEqual(1, single.Count);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 1f, 1f), single[0]);

        var two = OfflineCameraLayout.GetPaneRects(OfflineCameraLayoutKind.TwoSplit);
        Assert.AreEqual(2, two.Count);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 0.5f, 1f), two[0]);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0f, 0.5f, 1f), two[1]);

        var quad = OfflineCameraLayout.GetPaneRects(OfflineCameraLayoutKind.QuadSplit);
        Assert.AreEqual(4, quad.Count);
        Assert.AreEqual(new CameraViewportRect(0f, 0.5f, 0.5f, 0.5f), quad[0]);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0.5f, 0.5f, 0.5f), quad[1]);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 0.5f, 0.5f), quad[2]);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0f, 0.5f, 0.5f), quad[3]);
    }

    [Test]
    public void Dividers_MatchEachLayoutKind()
    {
        Assert.IsFalse(OfflineCameraLayout.HasVerticalDivider(OfflineCameraLayoutKind.Single));
        Assert.IsFalse(OfflineCameraLayout.HasHorizontalDivider(OfflineCameraLayoutKind.Single));

        Assert.IsTrue(OfflineCameraLayout.HasVerticalDivider(OfflineCameraLayoutKind.TwoSplit));
        Assert.IsFalse(OfflineCameraLayout.HasHorizontalDivider(OfflineCameraLayoutKind.TwoSplit));

        Assert.IsTrue(OfflineCameraLayout.HasVerticalDivider(OfflineCameraLayoutKind.QuadSplit));
        Assert.IsTrue(OfflineCameraLayout.HasHorizontalDivider(OfflineCameraLayoutKind.QuadSplit));
    }

    [Test]
    public void BuildPaneAssignments_TwoPlayer_OrdersBySlotAndKeepsLeftRight()
    {
        OfflinePlayerState[] unsorted =
        {
            new(slot: 1, playerId: 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(slot: 0, playerId: 0, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var panes = new List<OfflineCameraPaneAssignment>();

        OfflineCameraLayout.BuildPaneAssignments(unsorted, OfflineCameraLayoutKind.TwoSplit, panes);

        Assert.AreEqual(2, panes.Count);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 0.5f, 1f), panes[0].Rect);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[0].ContentKind);
        Assert.AreEqual(0, panes[0].Slot);
        Assert.AreEqual(0, panes[0].PlayerId);

        Assert.AreEqual(new CameraViewportRect(0.5f, 0f, 0.5f, 1f), panes[1].Rect);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[1].ContentKind);
        Assert.AreEqual(1, panes[1].Slot);
        Assert.AreEqual(1, panes[1].PlayerId);
    }

    [Test]
    public void BuildPaneAssignments_ThreePlayer_AssignsBottomRightAsOverview()
    {
        OfflinePlayerState[] players =
        {
            new(slot: 2, playerId: 2, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(slot: 0, playerId: 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(slot: 1, playerId: 1, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var panes = new List<OfflineCameraPaneAssignment>();

        OfflineCameraLayout.BuildPaneAssignments(players, OfflineCameraLayoutKind.QuadSplit, panes);

        Assert.AreEqual(4, panes.Count);
        Assert.AreEqual(0, panes[0].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[0].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0f, 0.5f, 0.5f, 0.5f), panes[0].Rect);

        Assert.AreEqual(1, panes[1].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[1].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0.5f, 0.5f, 0.5f), panes[1].Rect);

        Assert.AreEqual(2, panes[2].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[2].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 0.5f, 0.5f), panes[2].Rect);

        Assert.AreEqual(-1, panes[3].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.Overview, panes[3].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0f, 0.5f, 0.5f), panes[3].Rect);
    }

    [Test]
    public void BuildPaneAssignments_FinishedAndRespawningPlayers_KeepFixedPanesAndTurnFinishedIntoOverview()
    {
        OfflinePlayerState[] players =
        {
            new(slot: 0, playerId: 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(slot: 1, playerId: 1, hasEntity: true, isFinished: false, isRespawnPending: true),
            new(slot: 2, playerId: 2, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(slot: 3, playerId: 3, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var panes = new List<OfflineCameraPaneAssignment>();

        OfflineCameraLayout.BuildPaneAssignments(players, OfflineCameraLayoutKind.QuadSplit, panes);

        Assert.AreEqual(4, panes.Count);
        // 1P·3P는 도착해도 원래 칸(0, 2)을 유지하며 개요 화면으로만 바뀐다.
        Assert.AreEqual(0, panes[0].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.Overview, panes[0].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0f, 0.5f, 0.5f, 0.5f), panes[0].Rect);

        // 2P는 복귀 대기 중에도 원래 칸(1)을 유지한다.
        Assert.AreEqual(1, panes[1].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[1].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0.5f, 0.5f, 0.5f), panes[1].Rect);

        Assert.AreEqual(2, panes[2].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.Overview, panes[2].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0f, 0f, 0.5f, 0.5f), panes[2].Rect);

        Assert.AreEqual(3, panes[3].Slot);
        Assert.AreEqual(OfflineCameraPaneContentKind.FollowPlayer, panes[3].ContentKind);
        Assert.AreEqual(new CameraViewportRect(0.5f, 0f, 0.5f, 0.5f), panes[3].Rect);
    }

    [Test]
    public void BuildPaneAssignments_SingleLayout_ReturnsOneFullOverviewPane()
    {
        OfflinePlayerState[] players =
        {
            new(slot: 0, playerId: 0, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var panes = new List<OfflineCameraPaneAssignment>();

        OfflineCameraLayout.BuildPaneAssignments(players, OfflineCameraLayoutKind.Single, panes);

        Assert.AreEqual(1, panes.Count);
        Assert.AreEqual(OfflineCameraLayout.FullRect, panes[0].Rect);
        Assert.AreEqual(OfflineCameraPaneContentKind.Overview, panes[0].ContentKind);
    }
}
