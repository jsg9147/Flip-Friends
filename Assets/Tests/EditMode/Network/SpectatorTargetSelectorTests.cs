using FlipFriends.Network;
using NUnit.Framework;

public class SpectatorTargetSelectorTests
{
    [Test]
    public void SelectTarget_FirstEntry_StartsFromNextPlayerAfterLocal()
    {
        SpectatorCandidate[] candidates =
        {
            new(0, false),
            new(1, true),
            new(2, false),
            new(3, false)
        };

        int? target = SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 1, currentTargetId: null, SpectatorStep.None);

        Assert.AreEqual(2, target);
    }

    [Test]
    public void SelectTarget_FirstEntry_WrapsAroundWhenLocalIsLast()
    {
        SpectatorCandidate[] candidates =
        {
            new(3, true),
            new(1, false),
            new(0, false),
            new(2, false)
        };

        int? target = SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 3, currentTargetId: null, SpectatorStep.None);

        Assert.AreEqual(0, target);
    }

    [Test]
    public void SelectTarget_FirstEntry_SkipsFinishedPlayersAndWraps()
    {
        SpectatorCandidate[] candidates =
        {
            new(0, false),
            new(1, true),
            new(2, true),
            new(3, true)
        };

        int? target = SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 1, currentTargetId: null, SpectatorStep.None);

        Assert.AreEqual(0, target);
    }

    [Test]
    public void SelectTarget_NextAndPrevious_CycleInPlayerOrderSkippingFinished()
    {
        SpectatorCandidate[] candidates =
        {
            new(3, false),
            new(0, false),
            new(1, true),
            new(2, true)
        };

        // 남은 미도착자는 0, 3뿐이다(1은 로컬, 2는 도착 완료).
        Assert.AreEqual(3, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 1, currentTargetId: 0, SpectatorStep.Next));
        Assert.AreEqual(0, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 1, currentTargetId: 3, SpectatorStep.Next));
        Assert.AreEqual(3, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 1, currentTargetId: 0, SpectatorStep.Previous));
        Assert.AreEqual(0, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 1, currentTargetId: 3, SpectatorStep.Previous));
    }

    [Test]
    public void SelectTarget_NextAndPrevious_CycleAcrossThreeUnfinishedPlayers()
    {
        SpectatorCandidate[] candidates =
        {
            new(0, true),
            new(1, false),
            new(2, false),
            new(3, false)
        };

        Assert.AreEqual(2, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 1, SpectatorStep.Next));
        Assert.AreEqual(3, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 2, SpectatorStep.Next));
        Assert.AreEqual(1, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 3, SpectatorStep.Next));

        Assert.AreEqual(3, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 1, SpectatorStep.Previous));
        Assert.AreEqual(1, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 2, SpectatorStep.Previous));
        Assert.AreEqual(2, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 3, SpectatorStep.Previous));
    }

    [Test]
    public void SelectTarget_WhenCurrentTargetFinishes_AdvancesAutomaticallyToNextUnfinished()
    {
        SpectatorCandidate[] candidates =
        {
            new(0, true),
            new(1, false),
            new(2, true),
            new(3, false)
        };

        // 2P를 관전하던 중 2P가 도착하면 다음 미도착자 3P로 자동 이동한다.
        Assert.AreEqual(3, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 2, SpectatorStep.None));

        // 마지막 번호 3P가 도착하면 순환해 1P로 자동 이동한다.
        SpectatorCandidate[] wrappedCandidates =
        {
            new(0, true),
            new(1, false),
            new(2, false),
            new(3, true)
        };
        Assert.AreEqual(1, SpectatorTargetSelector.SelectTarget(wrappedCandidates, localPlayerId: 0, currentTargetId: 3, SpectatorStep.None));
    }

    [Test]
    public void SelectTarget_WhenOnlyOneUnfinishedRemains_StaysOnSameTarget()
    {
        SpectatorCandidate[] candidates =
        {
            new(0, true),
            new(1, true),
            new(2, false)
        };

        Assert.AreEqual(2, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 2, SpectatorStep.None));
        Assert.AreEqual(2, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 2, SpectatorStep.Next));
        Assert.AreEqual(2, SpectatorTargetSelector.SelectTarget(candidates, localPlayerId: 0, currentTargetId: 2, SpectatorStep.Previous));
    }

    [Test]
    public void SelectTarget_WhenNoUnfinishedOthersExist_ReturnsNull()
    {
        SpectatorCandidate[] allFinished =
        {
            new(0, true),
            new(1, true)
        };

        SpectatorCandidate[] onlyLocalUnfinished =
        {
            new(0, false)
        };

        Assert.IsNull(SpectatorTargetSelector.SelectTarget(allFinished, localPlayerId: 0, currentTargetId: 1, SpectatorStep.None));
        Assert.IsNull(SpectatorTargetSelector.SelectTarget(onlyLocalUnfinished, localPlayerId: 0, currentTargetId: null, SpectatorStep.None));
        Assert.IsNull(SpectatorTargetSelector.SelectTarget(null, localPlayerId: 0, currentTargetId: null, SpectatorStep.None));
    }
}
