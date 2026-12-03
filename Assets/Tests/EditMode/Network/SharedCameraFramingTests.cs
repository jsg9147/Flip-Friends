using FlipFriends.Network;
using NUnit.Framework;

public class SharedCameraFramingTests
{
    private const float DeadZone = 1.5f;
    private const float RiseAllowance = 3f;

    [Test]
    public void ResolveZoomGoal_RequiredLarger_ZoomsOutImmediately()
    {
        var goal = SharedCameraFraming.ResolveZoomGoal(6f, 7f, DeadZone, wasZoomingIn: true);

        Assert.AreEqual(SharedZoomDirection.ZoomOut, goal.Direction);
        Assert.AreEqual(7f, goal.Size);
        Assert.IsFalse(goal.IsZoomingIn);
    }

    [Test]
    public void ResolveZoomGoal_SmallShrinkInsideDeadZone_HoldsCurrentSize()
    {
        var goal = SharedCameraFraming.ResolveZoomGoal(8f, 7f, DeadZone, wasZoomingIn: false);

        Assert.AreEqual(SharedZoomDirection.Hold, goal.Direction);
        Assert.AreEqual(8f, goal.Size);
        Assert.IsFalse(goal.IsZoomingIn);
    }

    [Test]
    public void ResolveZoomGoal_ShrinkBeyondDeadZone_StartsZoomIn()
    {
        var goal = SharedCameraFraming.ResolveZoomGoal(9f, 7f, DeadZone, wasZoomingIn: false);

        Assert.AreEqual(SharedZoomDirection.ZoomIn, goal.Direction);
        Assert.AreEqual(7f, goal.Size);
        Assert.IsTrue(goal.IsZoomingIn);
    }

    [Test]
    public void ResolveZoomGoal_ZoomInStarted_ContinuesInsideDeadZoneUntilSettled()
    {
        var continuing = SharedCameraFraming.ResolveZoomGoal(7.5f, 7f, DeadZone, wasZoomingIn: true);
        Assert.AreEqual(SharedZoomDirection.ZoomIn, continuing.Direction);
        Assert.IsTrue(continuing.IsZoomingIn);

        var settled = SharedCameraFraming.ResolveZoomGoal(7.001f, 7f, DeadZone, wasZoomingIn: true);
        Assert.AreEqual(SharedZoomDirection.Hold, settled.Direction);
        Assert.IsFalse(settled.IsZoomingIn);
    }

    [Test]
    public void ResolveFramingHeight_GroundedOrUnknownGround_UsesActualHeight()
    {
        Assert.AreEqual(5f, SharedCameraFraming.ResolveFramingHeight(5f, isGrounded: true, 2f, RiseAllowance));
        Assert.AreEqual(5f, SharedCameraFraming.ResolveFramingHeight(5f, isGrounded: false, null, RiseAllowance));
    }

    [Test]
    public void ResolveFramingHeight_JumpWithinAllowance_KeepsGroundHeight()
    {
        Assert.AreEqual(2f, SharedCameraFraming.ResolveFramingHeight(4.5f, isGrounded: false, 2f, RiseAllowance));
    }

    [Test]
    public void ResolveFramingHeight_RiseBeyondAllowance_FollowsOnlyExcess()
    {
        Assert.AreEqual(4f, SharedCameraFraming.ResolveFramingHeight(7f, isGrounded: false, 2f, RiseAllowance), 1e-5f);
    }

    [Test]
    public void ResolveFramingHeight_FallBelowGround_FollowsActualHeight()
    {
        Assert.AreEqual(-3f, SharedCameraFraming.ResolveFramingHeight(-3f, isGrounded: false, 2f, RiseAllowance));
    }
}
