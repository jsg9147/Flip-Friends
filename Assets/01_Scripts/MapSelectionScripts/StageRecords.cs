using System;
using UnityEngine;

internal static class StageRecords
{
    public static int Best(MapCompletionTarget target, int players)
    {
        string key = StageChallenge.RecordKey(target, players);
        return key == null ? 0 : PlayerPrefs.GetInt(key);
    }

    public static bool CompletedToday(MapCompletionTarget target, int players, DateTimeOffset instant)
    {
        string key = StageChallenge.RecordKey(target, players);
        return key != null && PlayerPrefs.GetInt(key + ".day", -1) == StageChallenge.UtcDay(instant);
    }

    public static void Record(MapCompletionTarget target, int players, int frames)
    {
        string key = StageChallenge.RecordKey(target, players);
        if (key == null || frames <= 0) return;
        try
        {
            if (StageChallenge.IsImprovement(frames, PlayerPrefs.GetInt(key)))
                PlayerPrefs.SetInt(key, frames);
            PlayerPrefs.SetInt(key + ".day", StageChallenge.UtcDay(DateTimeOffset.UtcNow));
            PlayerPrefs.Save();
        }
        catch (PlayerPrefsException error)
        {
            Debug.LogWarning($"공식 맵 기록을 저장하지 못했습니다. {key} {error.Message}");
        }
    }
}
