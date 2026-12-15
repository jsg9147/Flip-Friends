using System;
using System.Linq;
using NUnit.Framework;

public class StageChallengeTests
{
    [TestCase(7)]
    [TestCase(14)]
    public void RotationCoversEachStageOnceAndUsesUtcMidnight(int count)
    {
        var before = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero);
        int Index(DateTimeOffset time) => StageChallenge.DailyIndex(time, count);
        Assert.AreEqual(Index(before), Index(before.ToOffset(TimeSpan.FromHours(9))));
        Assert.AreEqual((Index(before) + 1) % count, Index(before.AddSeconds(1)));
        Assert.AreEqual(count, Enumerable.Range(0, count).Select(day => Index(before.AddDays(day))).Distinct().Count());
        Assert.AreEqual(Index(before), Index(before.AddDays(count)));
        Assert.AreEqual(-1, StageChallenge.DailyIndex(before, 0));
    }

    [Test]
    public void RecordsSeparateRevisionsAndPartySizes()
    {
        const string id = "official.official-stage-1";
        Assert.IsTrue(MapCompletionTarget.TryCreateOfficial(id, 1, out var stage));
        Assert.IsTrue(MapCompletionTarget.TryCreateOfficial(id, 2, out var updated));
        string key = StageChallenge.RecordKey(stage, 1);
        Assert.IsNotNull(key);
        Assert.AreNotEqual(key, StageChallenge.RecordKey(stage, 2));
        Assert.AreNotEqual(key, StageChallenge.RecordKey(updated, 1));
        Assert.IsNull(StageChallenge.RecordKey(default, 1));
        Assert.IsNull(StageChallenge.RecordKey(stage, 5));
    }

    [TestCase(1, "00:00.02")]
    [TestCase(3599, "00:59.98")]
    [TestCase(3600, "01:00.00")]
    [TestCase(216001, "60:00.02")]
    public void TimeExcludesLoading(int frames, string expected)
    {
        Assert.AreEqual(expected, StageChallenge.FormatTime(StageChallenge.ElapsedFrames(237, 237 + frames)));
    }

    [Test]
    public void InvalidOrSlowerRunsCannotOverwriteBest()
    {
        Assert.AreEqual(0, StageChallenge.ElapsedFrames(0, 100));
        Assert.AreEqual(0, StageChallenge.ElapsedFrames(100, 99));
        Assert.IsFalse(StageChallenge.IsImprovement(0, 100));
        Assert.IsTrue(StageChallenge.IsImprovement(100, 0));
        Assert.IsTrue(StageChallenge.IsImprovement(99, 100));
        Assert.IsFalse(StageChallenge.IsImprovement(100, 100));
        Assert.IsFalse(StageChallenge.IsImprovement(101, 100));
    }
}
