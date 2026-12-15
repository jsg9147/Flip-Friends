using System;
using System.Collections.Generic;
using System.Globalization;

public static class StageSequence
{
    private const string NumberedStagePrefix = "official-stage-";

    public static int StageNumber(string stageId) =>
        stageId != null && stageId.StartsWith(NumberedStagePrefix, StringComparison.Ordinal) &&
        int.TryParse(stageId.Substring(NumberedStagePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            ? number : int.MaxValue;

    // 맵 선택 창의 탭 순서와 같게 1인맵을 모두 지난 뒤 2인 이상 맵으로 넘어간다.
    public static int Compare((string Id, int MinimumPlayers) left, (string Id, int MinimumPlayers) right)
    {
        int tab = (left.MinimumPlayers > 1).CompareTo(right.MinimumPlayers > 1);
        return tab != 0 ? tab : StageNumber(left.Id).CompareTo(StageNumber(right.Id));
    }

    public static string NextId(IEnumerable<(string Id, int MinimumPlayers)> stages, string currentId, int players)
    {
        var ordered = new List<(string Id, int MinimumPlayers)>(stages);
        ordered.Sort(Compare);
        int current = ordered.FindIndex(stage => stage.Id == currentId);
        if (current < 0) return null;
        int next = ordered.FindIndex(current + 1, stage => stage.MinimumPlayers <= players);
        return next < 0 ? null : ordered[next].Id;
    }
}
