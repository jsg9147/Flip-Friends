using System;
using System.Globalization;

public static class StageChallenge
{
    public const int FramesPerSecond = 60;

    public static int DailyIndex(DateTimeOffset instant, int count) =>
        count > 0 ? UtcDay(instant) % count : -1;

    public static int UtcDay(DateTimeOffset instant) =>
        (int)(instant.UtcTicks / TimeSpan.TicksPerDay);

    public static string RecordKey(MapCompletionTarget target, int players)
    {
        if (!target.IsValid || target.MapKey.Kind != LobbyMapKind.Official || players < 1 || players > 4)
            return null;
        return $"StageTime.v1.{target.MapKey.MapId}.{target.Revision}.{players}";
    }

    public static int ElapsedFrames(int start, int finish) => start > 0 && finish > start ? finish - start : 0;

    public static bool IsImprovement(int frames, int previous) =>
        frames > 0 && (previous <= 0 || frames < previous);

    public static string FormatTime(int frames)
    {
        long hundredths = (frames * 100L + FramesPerSecond / 2) / FramesPerSecond;
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}.{2:00}",
            hundredths / 6000, hundredths / 100 % 60, hundredths % 100);
    }
}
