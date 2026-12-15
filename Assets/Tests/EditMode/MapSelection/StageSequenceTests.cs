using NUnit.Framework;

public class StageSequenceTests
{
    private static readonly (string Id, int MinimumPlayers)[] Stages =
    {
        ("official-stage-10", 2), ("official-stage-3", 1), ("official-stage-2", 2), ("official-stage-11", 1),
        ("official-stage-12", 3), ("official-stage-13", 2)
    };

    [TestCase("official-stage-3", 1, "official-stage-11")]
    [TestCase("official-stage-11", 2, "official-stage-2")]
    [TestCase("official-stage-2", 2, "official-stage-10")]
    [TestCase("official-stage-10", 3, "official-stage-12")]
    public void NextId_탭순서와번호순으로이어진다(string current, int players, string expected) =>
        Assert.AreEqual(expected, StageSequence.NextId(Stages, current, players));

    [TestCase("official-demo-1", "official-demo-2")]
    [TestCase("official-demo-2", "official-demo-10")]
    [TestCase("official-demo-10", null)]
    public void NextId_체험판번호순으로이어진다(string current, string expected) =>
        Assert.AreEqual(expected, StageSequence.NextId(
            new[] { ("official-demo-10", 2), ("official-demo-2", 2), ("official-demo-1", 1) }, current, 2));

    [Test]
    public void NextId_인원이부족한맵은건너뛴다() =>
        Assert.AreEqual("official-stage-13", StageSequence.NextId(Stages, "official-stage-10", 2));

    [TestCase("official-stage-11", 1)]
    [TestCase("official-stage-13", 4)]
    [TestCase("official-test", 4)]
    [TestCase(null, 4)]
    public void NextId_이어갈맵이없으면비운다(string current, int players) =>
        Assert.IsNull(StageSequence.NextId(Stages, current, players));
}
