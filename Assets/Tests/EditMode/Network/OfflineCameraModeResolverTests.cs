using FlipFriends.Network;
using NUnit.Framework;

public class OfflineCameraModeResolverTests
{
    [Test]
    public void Evaluate_OneOrZeroPlayers_AlwaysUsesFullScreenSharedWithoutClamp()
    {
        OfflinePlayerState[] onePlayer =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false)
        };

        var decision = OfflineCameraModeResolver.Evaluate(
            onePlayer,
            OfflineCameraPreference.Split,
            CameraViewRequest.Split,
            hasExceededSharedMaximum: true);

        Assert.AreEqual(OfflineCameraMode.FullScreenShared, decision.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, decision.LayoutKind);
        Assert.IsFalse(decision.ShouldClampSharedMaximumSize);

        var emptyDecision = OfflineCameraModeResolver.Evaluate(
            null,
            OfflineCameraPreference.Split,
            CameraViewRequest.None,
            hasExceededSharedMaximum: false);

        Assert.AreEqual(OfflineCameraMode.FullScreenShared, emptyDecision.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, emptyDecision.LayoutKind);
    }

    [Test]
    public void Evaluate_TwoPlayers_PreservesSplitSharedToggleAutoReturnAndOneFinishedRule()
    {
        OfflinePlayerState[] bothActive =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false)
        };

        // 기본 상태는 좌우 분할이다.
        var initial = OfflineCameraModeResolver.Evaluate(
            bothActive, OfflineCameraPreference.Split, CameraViewRequest.None, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Split, initial.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.TwoSplit, initial.LayoutKind);

        // 상한을 이미 넘었으면 공유 키를 눌러도 전환하지 않는다.
        var blocked = OfflineCameraModeResolver.Evaluate(
            bothActive, OfflineCameraPreference.Split, CameraViewRequest.Shared, hasExceededSharedMaximum: true);
        Assert.AreEqual(OfflineCameraMode.Split, blocked.Mode);
        Assert.AreEqual(OfflineCameraPreference.Split, blocked.NextPreference);

        // 상한 이내에서 공유 키를 누르면 공유로 전환한다.
        var shared = OfflineCameraModeResolver.Evaluate(
            bothActive, OfflineCameraPreference.Split, CameraViewRequest.Shared, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Shared, shared.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, shared.LayoutKind);
        Assert.IsTrue(shared.ShouldClampSharedMaximumSize);

        // 공유 중 상한을 넘으면 분할로 자동 복귀하고, 다시 가까워져도 역방향 자동 전환은 없다.
        var autoReturned = OfflineCameraModeResolver.Evaluate(
            bothActive, shared.NextPreference, CameraViewRequest.None, hasExceededSharedMaximum: true);
        Assert.AreEqual(OfflineCameraMode.Split, autoReturned.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.TwoSplit, autoReturned.LayoutKind);
        Assert.AreEqual(OfflineCameraPreference.Split, autoReturned.NextPreference);

        var staysSplit = OfflineCameraModeResolver.Evaluate(
            bothActive, autoReturned.NextPreference, CameraViewRequest.None, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Split, staysSplit.Mode);

        // 한 명이 도착하면 키 상태와 무관하게 전체 화면 공유로 전환한다.
        OfflinePlayerState[] oneFinished =
        {
            new(0, 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var forced = OfflineCameraModeResolver.Evaluate(
            oneFinished, OfflineCameraPreference.Split, CameraViewRequest.Split, hasExceededSharedMaximum: true);
        Assert.AreEqual(OfflineCameraMode.FullScreenShared, forced.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, forced.LayoutKind);
        Assert.IsFalse(forced.ShouldClampSharedMaximumSize);
    }

    [Test]
    public void Evaluate_ThreeAndFourPlayers_DefaultToQuadSplitAndSwitchToFullScreenAtOneUnfinished()
    {
        OfflinePlayerState[] threeActive =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var threeStart = OfflineCameraModeResolver.Evaluate(
            threeActive, OfflineCameraPreference.Split, CameraViewRequest.None, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Split, threeStart.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, threeStart.LayoutKind);

        // 3인 중 1명 도착(미도착 2명): 여전히 2x2 분할을 유지한다.
        OfflinePlayerState[] threeWithOneFinished =
        {
            new(0, 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var threeTwoLeft = OfflineCameraModeResolver.Evaluate(
            threeWithOneFinished, OfflineCameraPreference.Split, CameraViewRequest.None, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Split, threeTwoLeft.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, threeTwoLeft.LayoutKind);

        // 3인 중 2명 도착(미도착 1명): 전체 화면 공유로 전환한다.
        OfflinePlayerState[] threeWithTwoFinished =
        {
            new(0, 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var threeOneLeft = OfflineCameraModeResolver.Evaluate(
            threeWithTwoFinished, OfflineCameraPreference.Split, CameraViewRequest.Split, hasExceededSharedMaximum: true);
        Assert.AreEqual(OfflineCameraMode.FullScreenShared, threeOneLeft.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, threeOneLeft.LayoutKind);

        // 4인: 미도착 4·3·2명에서는 2x2 분할, 1명 이하에서 전체 화면 공유로 전환한다.
        OfflinePlayerState[] fourWithTwoFinished =
        {
            new(0, 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(3, 3, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var fourTwoLeft = OfflineCameraModeResolver.Evaluate(
            fourWithTwoFinished, OfflineCameraPreference.Split, CameraViewRequest.None, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Split, fourTwoLeft.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, fourTwoLeft.LayoutKind);

        OfflinePlayerState[] fourWithThreeFinished =
        {
            new(0, 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(3, 3, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        var fourOneLeft = OfflineCameraModeResolver.Evaluate(
            fourWithThreeFinished, OfflineCameraPreference.Split, CameraViewRequest.Split, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.FullScreenShared, fourOneLeft.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, fourOneLeft.LayoutKind);
    }

    [Test]
    public void Evaluate_QuadSharedExceedsLimit_ReturnsToQuadSplitUnlessRespawnPending()
    {
        OfflinePlayerState[] fourActive =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(3, 3, hasEntity: true, isFinished: false, isRespawnPending: false)
        };

        var shared = OfflineCameraModeResolver.Evaluate(
            fourActive, OfflineCameraPreference.Split, CameraViewRequest.Shared, hasExceededSharedMaximum: false);
        Assert.AreEqual(OfflineCameraMode.Shared, shared.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.Single, shared.LayoutKind);

        // 복귀 대기 중인 미도착 플레이어가 있으면 상한 초과 판정을 보류해 공유 상태를 유지한다.
        OfflinePlayerState[] withRespawnPending =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: true),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(3, 3, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        Assert.IsFalse(OfflineCameraModeResolver.CanEvaluateSharedMaximum(withRespawnPending));
        var deferred = OfflineCameraModeResolver.Evaluate(
            withRespawnPending, shared.NextPreference, CameraViewRequest.None, hasExceededSharedMaximum: true);
        Assert.AreEqual(OfflineCameraMode.Shared, deferred.Mode);
        Assert.AreEqual(OfflineCameraPreference.Shared, deferred.NextPreference);

        // 복귀 대기가 끝나고 상한을 넘으면 2x2 분할로 자동 복귀한다.
        Assert.IsTrue(OfflineCameraModeResolver.CanEvaluateSharedMaximum(fourActive));
        var returned = OfflineCameraModeResolver.Evaluate(
            fourActive, deferred.NextPreference, CameraViewRequest.None, hasExceededSharedMaximum: true);
        Assert.AreEqual(OfflineCameraMode.Split, returned.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, returned.LayoutKind);
        Assert.AreEqual(OfflineCameraPreference.Split, returned.NextPreference);
    }

    [Test]
    public void Evaluate_SplitRequestFromShared_SwitchesImmediatelyToQuadSplit()
    {
        OfflinePlayerState[] threeActive =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false)
        };

        var split = OfflineCameraModeResolver.Evaluate(
            threeActive, OfflineCameraPreference.Shared, CameraViewRequest.Split, hasExceededSharedMaximum: false);

        Assert.AreEqual(OfflineCameraMode.Split, split.Mode);
        Assert.AreEqual(OfflineCameraLayoutKind.QuadSplit, split.LayoutKind);
        Assert.AreEqual(OfflineCameraPreference.Split, split.NextPreference);
    }

    [Test]
    public void CanEvaluateSharedMaximum_RequiresAtLeastTwoUnfinishedEntitiesWithoutRespawnPending()
    {
        OfflinePlayerState[] missingEntity =
        {
            new(0, 0, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(1, 1, hasEntity: false, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        Assert.IsFalse(OfflineCameraModeResolver.CanEvaluateSharedMaximum(missingEntity));

        OfflinePlayerState[] finishedRespawnIgnored =
        {
            new(0, 0, hasEntity: false, isFinished: true, isRespawnPending: true),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: false, isRespawnPending: false)
        };
        Assert.IsTrue(OfflineCameraModeResolver.CanEvaluateSharedMaximum(finishedRespawnIgnored));

        OfflinePlayerState[] onlyOneUnfinished =
        {
            new(0, 0, hasEntity: true, isFinished: true, isRespawnPending: false),
            new(1, 1, hasEntity: true, isFinished: false, isRespawnPending: false),
            new(2, 2, hasEntity: true, isFinished: true, isRespawnPending: false)
        };
        Assert.IsFalse(OfflineCameraModeResolver.CanEvaluateSharedMaximum(onlyOneUnfinished));
    }
}
