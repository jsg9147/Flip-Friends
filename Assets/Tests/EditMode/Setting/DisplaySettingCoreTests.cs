using System.Collections.Generic;
using FlipFriends.Setting;
using NUnit.Framework;

public class DisplaySettingCoreTests
{
    [Test]
    public void DeduplicateResolutions_RemovesDuplicatesAndInvalidEntries()
    {
        ResolutionOption[] raw =
        {
            new ResolutionOption(0, 720),
            new ResolutionOption(1280, 720),
            new ResolutionOption(1280, 720),
            new ResolutionOption(1920, 1080),
            new ResolutionOption(-1600, 900),
            new ResolutionOption(1920, 1080)
        };

        List<ResolutionOption> result = DisplaySettingCore.DeduplicateResolutions(raw);

        Assert.AreEqual(2, result.Count);
        Assert.AreEqual(new ResolutionOption(1280, 720), result[0]);
        Assert.AreEqual(new ResolutionOption(1920, 1080), result[1]);
    }

    [Test]
    public void TryParseResolution_ParsesValidStringsAndRejectsInvalidOnes()
    {
        Assert.IsTrue(DisplaySettingCore.TryParseResolution("1600x900", out int w1, out int h1));
        Assert.AreEqual(1600, w1);
        Assert.AreEqual(900, h1);

        Assert.IsTrue(DisplaySettingCore.TryParseResolution(" 1920 X 1080 ", out int w2, out int h2));
        Assert.AreEqual(1920, w2);
        Assert.AreEqual(1080, h2);

        Assert.IsFalse(DisplaySettingCore.TryParseResolution("", out _, out _));
        Assert.IsFalse(DisplaySettingCore.TryParseResolution("1920", out _, out _));
        Assert.IsFalse(DisplaySettingCore.TryParseResolution("0x900", out _, out _));
        Assert.IsFalse(DisplaySettingCore.TryParseResolution("abcxdef", out _, out _));
    }

    [Test]
    public void FindFallbackResolutionIndex_PrefersDefault1600x900WhenPresent()
    {
        ResolutionOption[] list =
        {
            new ResolutionOption(640, 480),
            new ResolutionOption(1280, 720),
            new ResolutionOption(1600, 900),
            new ResolutionOption(1920, 1080)
        };

        int index = DisplaySettingCore.FindFallbackResolutionIndex(list, 1600, 900, 1920, 1080);

        Assert.AreEqual(2, index);
    }

    [Test]
    public void FindFallbackResolutionIndex_UsesCurrentResolutionWhenDefaultMissing()
    {
        ResolutionOption[] list =
        {
            new ResolutionOption(640, 480),
            new ResolutionOption(1280, 800),
            new ResolutionOption(1920, 1200)
        };

        int index = DisplaySettingCore.FindFallbackResolutionIndex(list, 1600, 900, 1920, 1200);

        Assert.AreEqual(2, index);
    }

    [Test]
    public void FindFallbackResolutionIndex_PicksClosestToDefaultInsteadOfSmallest()
    {
        ResolutionOption[] list =
        {
            new ResolutionOption(640, 480),
            new ResolutionOption(800, 600),
            new ResolutionOption(1440, 900),
            new ResolutionOption(2560, 1440)
        };

        int index = DisplaySettingCore.FindFallbackResolutionIndex(list, 1600, 900, 1234, 567);

        Assert.AreEqual(2, index);
    }

    [Test]
    public void TryParseSupportedScreenModeIndex_MapsAllModesAndRejectsUnknown()
    {
        Assert.IsTrue(DisplaySettingCore.TryParseSupportedScreenModeIndex("FullScreenWindow", out int fullIdx));
        Assert.AreEqual(DisplaySettingCore.FullScreenWindowIndex, fullIdx);

        Assert.IsTrue(DisplaySettingCore.TryParseSupportedScreenModeIndex("ExclusiveFullScreen", out int exclIdx));
        Assert.AreEqual(DisplaySettingCore.FullScreenWindowIndex, exclIdx);

        Assert.IsTrue(DisplaySettingCore.TryParseSupportedScreenModeIndex("Windowed", out int winIdx));
        Assert.AreEqual(DisplaySettingCore.WindowedIndex, winIdx);

        Assert.IsTrue(DisplaySettingCore.TryParseSupportedScreenModeIndex("MaximizedWindow", out int maxIdx));
        Assert.AreEqual(DisplaySettingCore.WindowedIndex, maxIdx);

        Assert.IsFalse(DisplaySettingCore.TryParseSupportedScreenModeIndex("UnknownMode", out _));
        Assert.IsFalse(DisplaySettingCore.TryParseSupportedScreenModeIndex("", out _));
    }
}
