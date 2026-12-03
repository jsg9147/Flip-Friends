using FlipFriends.Network;
using NUnit.Framework;

public class CameraPixelSnapTests
{
    private const float Tolerance = 0.0001f;

    [Test]
    public void WorldUnitsPerPixel_화면높이로_세로길이를_나눈다()
    {
        Assert.AreEqual(0.025f, CameraPixelSnap.WorldUnitsPerPixel(10f, 800), Tolerance);
    }

    [Test]
    public void WorldUnitsPerPixel_잘못된값은_0이다()
    {
        Assert.AreEqual(0f, CameraPixelSnap.WorldUnitsPerPixel(0f, 800));
        Assert.AreEqual(0f, CameraPixelSnap.WorldUnitsPerPixel(5f, 0));
    }

    [Test]
    public void SnapAxis_짝수픽셀은_픽셀경계배수로_맞춘다()
    {
        Assert.AreEqual(1.25f, CameraPixelSnap.SnapAxis(1.26f, 0.25f, 900), Tolerance);
        Assert.AreEqual(1.5f, CameraPixelSnap.SnapAxis(1.40f, 0.25f, 900), Tolerance);
    }

    [Test]
    public void SnapAxis_홀수픽셀은_반픽셀밀린격자에_맞춘다()
    {
        Assert.AreEqual(1.125f, CameraPixelSnap.SnapAxis(1.1f, 0.25f, 901), Tolerance);
    }

    [Test]
    public void SnapAxis_음수좌표도_가장가까운격자로_맞춘다()
    {
        Assert.AreEqual(-1.25f, CameraPixelSnap.SnapAxis(-1.3f, 0.25f, 900), Tolerance);
    }

    [Test]
    public void SnapAxis_격자크기가0이면_그대로둔다()
    {
        Assert.AreEqual(1.234f, CameraPixelSnap.SnapAxis(1.234f, 0f, 900));
    }
}
