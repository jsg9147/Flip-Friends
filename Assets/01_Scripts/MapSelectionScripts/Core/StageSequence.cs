using System;
using System.Collections.Generic;
using System.Globalization;

public static class StageSequence
{
    // 체험판 복사본은 본편 번호와 다른 순서로 진행하므로 자체 번호를 쓴다.
    private static readonly string[] NumberedStagePrefixes = { "official-stage-", "official-demo-" };

    public static int StageNumber(string stageId)
    {
        if (stageId == null) return int.MaxValue;
        foreach (string prefix in NumberedStagePrefixes)
            if (stageId.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(stageId.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                return number;
        return int.MaxValue;
    }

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
