using System;
using System.Collections.Generic;

namespace FlipFriends.Setting
{
    public readonly struct ResolutionOption : IEquatable<ResolutionOption>
    {
        public int Width { get; }
        public int Height { get; }

        public ResolutionOption(int width, int height)
        {
            Width = width;
            Height = height;
        }

        public bool Equals(ResolutionOption other)
        {
            return Width == other.Width && Height == other.Height;
        }

        public override bool Equals(object obj)
        {
            return obj is ResolutionOption other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Width * 397) ^ Height;
            }
        }
    }

    // Unity API 없이 해상도 선택과 화면 모드 정규화를 검증하기 위한 순수 로직 모음
    public static class DisplaySettingCore
    {
        public const int FullScreenWindowIndex = 0;
        public const int WindowedIndex = 1;

        public static List<ResolutionOption> DeduplicateResolutions(IReadOnlyList<ResolutionOption> rawResolutions)
        {
            List<ResolutionOption> filtered = new List<ResolutionOption>();

            if (rawResolutions == null)
            {
                return filtered;
            }

            HashSet<ResolutionOption> seen = new HashSet<ResolutionOption>();

            for (int i = 0; i < rawResolutions.Count; i++)
            {
                ResolutionOption option = rawResolutions[i];

                if (option.Width <= 0 || option.Height <= 0)
                {
                    continue;
                }

                if (seen.Add(option))
                {
                    filtered.Add(option);
                }
            }

            return filtered;
        }

        public static bool TryParseResolution(string savedValue, out int width, out int height)
        {
            width = 0;
            height = 0;

            if (string.IsNullOrWhiteSpace(savedValue))
            {
                return false;
            }

            string[] parts = savedValue.Split('x', 'X');

            if (parts.Length != 2
                || !int.TryParse(parts[0].Trim(), out width)
                || !int.TryParse(parts[1].Trim(), out height)
                || width <= 0
                || height <= 0)
            {
                width = 0;
                height = 0;
                return false;
            }

            return true;
        }

        public static int FindResolutionIndex(IReadOnlyList<ResolutionOption> resolutions, int width, int height)
        {
            if (resolutions == null)
            {
                return -1;
            }

            for (int i = 0; i < resolutions.Count; i++)
            {
                if (resolutions[i].Width == width && resolutions[i].Height == height)
                {
                    return i;
                }
            }

            return -1;
        }

        // 기본 해상도가 모니터 목록에 없을 때 최소 해상도(인덱스 0)로 떨어지지 않도록
        // 기본 해상도 -> 현재 창 해상도 -> 기본 해상도와 가장 가까운 항목 순으로 선택한다
        public static int FindFallbackResolutionIndex(
            IReadOnlyList<ResolutionOption> resolutions,
            int defaultWidth,
            int defaultHeight,
            int currentWidth,
            int currentHeight)
        {
            if (resolutions == null || resolutions.Count == 0)
            {
                return -1;
            }

            int defaultIndex = FindResolutionIndex(resolutions, defaultWidth, defaultHeight);
            if (defaultIndex >= 0)
            {
                return defaultIndex;
            }

            int currentIndex = FindResolutionIndex(resolutions, currentWidth, currentHeight);
            if (currentIndex >= 0)
            {
                return currentIndex;
            }

            int bestIndex = 0;
            long bestDistance = long.MaxValue;
            long bestArea = -1;

            for (int i = 0; i < resolutions.Count; i++)
            {
                ResolutionOption option = resolutions[i];
                long distance = (long)Math.Abs(option.Width - defaultWidth) + Math.Abs(option.Height - defaultHeight);
                long area = (long)option.Width * option.Height;

                if (distance < bestDistance || (distance == bestDistance && area > bestArea))
                {
                    bestDistance = distance;
                    bestArea = area;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        // 지원하는 두 모드(FullScreenWindow, Windowed)로 정규화한다. 미지원 문자열은 false를 돌려준다
        public static bool TryParseSupportedScreenModeIndex(string modeName, out int modeIndex)
        {
            modeIndex = FullScreenWindowIndex;

            if (string.IsNullOrWhiteSpace(modeName))
            {
                return false;
            }

            string trimmed = modeName.Trim();

            if (string.Equals(trimmed, "FullScreenWindow", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "ExclusiveFullScreen", StringComparison.OrdinalIgnoreCase))
            {
                modeIndex = FullScreenWindowIndex;
                return true;
            }

            if (string.Equals(trimmed, "Windowed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "MaximizedWindow", StringComparison.OrdinalIgnoreCase))
            {
                modeIndex = WindowedIndex;
                return true;
            }

            return false;
        }
    }
}
