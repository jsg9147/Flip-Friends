namespace Quantum
{
    using Photon.Deterministic;

    [System.Serializable]
    public sealed class FlipFriendsTerrainContour
    {
        public string Id;
        public FPVector2[] Vertices;
    }

    public static class FlipFriendsTerrain
    {
        public static readonly FP MicroStep = FP.FromRaw(8);
        private static readonly FP PlayerSlopeTangent = FPMath.Tan(FP.Pi / 6);

        // 수평/수직과 Composite 양자화 오차는 종전 경로에 남긴다. 최대각 45도는 tan 비교로 정확히 포함한다.
        public static bool IsSlope(FPVector2 edge) => FPMath.Min(FPMath.Abs(edge.X), FPMath.Abs(edge.Y)) > MicroStep;
        // Composite 모서리가 좌표 양자화로 최대 한 미세 단차만큼 45도를 넘을 수 있다.
        public static bool IsWalkable(FPVector2 edge) => edge.X != 0 && FPMath.Abs(edge.Y) <= FPMath.Abs(edge.X) + MicroStep;
        public static bool IsPlayerWalkable(FPVector2 edge) => edge.X != 0 && FPMath.Abs(edge.Y / edge.X) <= PlayerSlopeTangent;

        public static bool Support(FlipFriendsTerrainContour[] contours, FPVector2 center, FPVector2 half,
            FP minHeight, FP maxHeight, out FP height, out FPVector2 edge)
        {
            height = minHeight; edge = default;
            bool found = false;
            if (contours == null) return false;
            foreach (var contour in contours)
            for (int i = 0; i < contour.Vertices.Length; i++)
            {
                var a = contour.Vertices[i]; var b = contour.Vertices[(i + 1) % contour.Vertices.Length];
                var d = b - a;
                if (!IsWalkable(d) || !Range(a.X, b.X, center.X - half.X, center.X + half.X, a.Y, b.Y, out _, out var top)) continue;
                if (top < minHeight || top > maxHeight || found && top <= height) continue;
                // 윤곽의 방향에 의존하지 않아 구멍 바닥은 지지하고 천장/섬 밑면은 제외한다.
                var middle = (a + b) / 2;
                if (Overlaps(contours, middle + new FPVector2(0, FP.FromRaw(4)), default) ||
                    !Overlaps(contours, middle - new FPVector2(0, FP.FromRaw(4)), default)) continue;
                height = top; edge = d; found = true;
            }
            return found;
        }

        public static bool Overlaps(FlipFriendsTerrainContour[] contours, FPVector2 center, FPVector2 half)
        {
            if (contours == null) return false;
            bool inside = false;
            foreach (var contour in contours)
            {
                var v = contour.Vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    var a = v[i]; var b = v[(i + 1) % v.Length];
                    long dx = b.X.RawValue - a.X.RawValue, dy = b.Y.RawValue - a.Y.RawValue;
                    long cx = center.X.RawValue - a.X.RawValue, cy = center.Y.RawValue - a.Y.RawValue;
                    if ((a.Y > center.Y) != (b.Y > center.Y) && (dy > 0 ? cx * dy < cy * dx : cx * dy > cy * dx)) inside = !inside;
                    if (FPMath.Min(a.X, b.X) < center.X + half.X && FPMath.Max(a.X, b.X) > center.X - half.X &&
                        FPMath.Min(a.Y, b.Y) < center.Y + half.Y && FPMath.Max(a.Y, b.Y) > center.Y - half.Y &&
                        System.Math.Abs(dx * cy - dy * cx) < System.Math.Abs(dx) * half.Y.RawValue + System.Math.Abs(dy) * half.X.RawValue) return true;
                }
            }
            return inside;
        }

        public static FP Limit(FlipFriendsTerrainContour[] contours, FPVector2 center, FPVector2 half, FP amount, bool horizontal)
        {
            if (contours == null || amount == 0) return amount;
            FP along = horizontal ? center.X : center.Y, across = horizontal ? center.Y : center.X;
            FP extent = horizontal ? half.X : half.Y, width = horizontal ? half.Y : half.X;
            FP result = amount;
            foreach (var contour in contours)
            {
                var v = contour.Vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    var a = v[i]; var b = v[(i + 1) % v.Length];
                    // Composite 양자화로 벽이 미세 단차만큼 기운다. 그대로 두면 벽을 민 채 낙하할 때 발 높이의 기울기를 바닥으로 잡아
                    // 공중에 걸리고, 내려오며 1raw 파고든 몸은 수평 판정이 벽을 무시해 통과한다. 두 축 모두 가운데 x의 수직 벽으로 본다.
                    if (a.X != b.X && FPMath.Abs(a.X - b.X) <= MicroStep && FPMath.Abs(a.Y - b.Y) > MicroStep) a.X = b.X = (a.X + b.X) / 2;
                    if (!Range(horizontal ? a.Y : a.X, horizontal ? b.Y : b.X, across - width, across + width,
                        horizontal ? a.X : a.Y, horizontal ? b.X : b.Y, out var min, out var max)) continue;
                    FP near = amount > 0 ? min : max;
                    FP distance = near - along - (amount > 0 ? extent : -extent);
                    if (amount > 0 && distance >= 0) result = FPMath.Min(result, distance);
                    if (amount < 0 && distance <= 0) result = FPMath.Max(result, distance);
                }
            }
            return result;
        }

        // 원본 Controller2D는 아래로 향하는 수직 레이만 Through에 막혔다. 이동 전 발이 윗변 이상일 때만 막아,
        // 아래에서 뚫고 올라오다 겹친 채 떨어지는 경우는 원본(겹친 위치에서 정지)과 달리 그대로 통과시킨다.
        public static FP LimitOneWay(FlipFriendsOneWayConfig[] platforms, FPVector2 center, FPVector2 half, FP amount)
        {
            if (platforms == null || amount >= 0) return amount;
            var foot = center.Y - half.Y;
            var result = amount;
            foreach (var platform in platforms)
            {
                if (platform.Left >= center.X + half.X || platform.Right <= center.X - half.X || foot < platform.Top) continue;
                result = FPMath.Max(result, platform.Top - foot);
            }
            return result;
        }

        // 매개변수를 FP로 먼저 반올림하면 미세 기울기의 천장에서 1raw를 관통할 수 있어 정수 유리수로 자른다.
        private static bool Range(FP a, FP b, FP min, FP max, FP x, FP y, out FP low, out FP high)
        {
            low = high = 0;
            if (a == b) { low = FPMath.Min(x, y); high = FPMath.Max(x, y); return a > min && a < max; }
            if (a > b) { var swap = a; a = b; b = swap; swap = x; x = y; y = swap; }
            if (b <= min || a >= max) return false;
            long start = FPMath.Max(a, min).RawValue - a.RawValue, end = FPMath.Min(b, max).RawValue - a.RawValue;
            long delta = y.RawValue - x.RawValue, denominator = b.RawValue - a.RawValue;
            long n0 = delta * start, n1 = delta * end;
            low = FP.FromRaw(x.RawValue + Floor(System.Math.Min(n0, n1), denominator));
            high = FP.FromRaw(x.RawValue - Floor(-System.Math.Max(n0, n1), denominator));
            return true;
        }
        private static long Floor(long numerator, long denominator) => numerator / denominator - (numerator < 0 && numerator % denominator != 0 ? 1 : 0);
    }
}
