using System;

namespace FlipFriends.Network
{
    // 카메라 위치를 화면 픽셀 격자에 맞춘다. 격자에서 벗어난 위치로 그리면
    // 정지한 지형의 픽셀이 카메라 이동에 따라 한 칸씩 굵어졌다 얇아지며 흔들려 보인다.
    public static class CameraPixelSnap
    {
        // 화면 픽셀 하나가 덮는 월드 길이. 픽셀은 정사각형이므로 세로 기준 하나로 두 축을 모두 계산한다.
        public static float WorldUnitsPerPixel(float orthographicSize, int pixelHeight)
        {
            if (orthographicSize <= 0f || pixelHeight <= 0) return 0f;
            return 2f * orthographicSize / pixelHeight;
        }

        // 화면 픽셀 수가 홀수면 화면 중심이 픽셀 한가운데에 오므로 반 픽셀 밀린 격자에 맞춘다.
        public static float SnapAxis(float value, float unitsPerPixel, int pixelCount)
        {
            if (unitsPerPixel <= 0f || float.IsNaN(value) || float.IsInfinity(value)) return value;
            float offset = (pixelCount & 1) == 1 ? unitsPerPixel * 0.5f : 0f;
            return (float)Math.Round((value - offset) / unitsPerPixel, MidpointRounding.AwayFromZero) * unitsPerPixel + offset;
        }
    }
}
