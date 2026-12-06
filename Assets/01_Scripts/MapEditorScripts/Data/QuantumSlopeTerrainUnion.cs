using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FlipFriends.Maps
{
    public static class QuantumSlopeTerrainUnion
    {
        private const double Epsilon = 0.000001;

        private readonly struct Point : IEquatable<Point>, IComparable<Point>
        {
            public readonly long X;
            public readonly long Y;

            public Point(Vector2 value)
            {
                X = (long)Math.Round((double)value.x * 65536d, MidpointRounding.AwayFromZero);
                Y = (long)Math.Round((double)value.y * 65536d, MidpointRounding.AwayFromZero);
            }

            public Vector2 Value => new((float)(X / 65536d), (float)(Y / 65536d));
            public bool Equals(Point other) => X == other.X && Y == other.Y;
            public override bool Equals(object obj) => obj is Point other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(X, Y);
            public int CompareTo(Point other) => X != other.X ? X.CompareTo(other.X) : Y.CompareTo(other.Y);
        }

        private sealed class Edge
        {
            public Vector2 A;
            public Vector2 B;
            public string Key => $"{A.x:R},{A.y:R}/{B.x:R},{B.y:R}";
        }

        private sealed class Interval
        {
            public Edge Left;
            public Edge Right;
            public double LeftMiddle;
            public double RightMiddle;
        }

        public static Vector2[][] Build(IReadOnlyList<Vector2[]> polygons)
        {
            if (polygons == null || polygons.Count == 0)
                throw new InvalidOperationException("경사 지형 합집합에 포함할 다각형이 없습니다.");

            var levels = new List<double>();
            foreach (var polygon in polygons)
            {
                if (polygon == null || polygon.Length < 3)
                    throw new InvalidOperationException("지형 조각에 유효하지 않은 다각형이 있습니다.");
                levels.AddRange(polygon.Select(point => (double)point.y));
            }

            for (int a = 0; a < polygons.Count; a++)
            for (int b = a + 1; b < polygons.Count; b++)
                AddIntersectionLevels(polygons[a], polygons[b], levels);

            levels = levels.OrderBy(value => value)
                .Aggregate(new List<double>(), (result, value) =>
                {
                    if (result.Count == 0 || Math.Abs(result[^1] - value) > Epsilon) result.Add(value);
                    return result;
                });

            var rawEdges = new List<(Point A, Point B)>();
            for (int level = 0; level < levels.Count - 1; level++)
            {
                double y0 = levels[level];
                double y1 = levels[level + 1];
                if (y1 - y0 <= Epsilon) continue;
                double middle = (y0 + y1) * 0.5d;
                var intervals = new List<Interval>();
                foreach (var polygon in polygons)
                {
                    Interval interval = GetInterval(polygon, middle);
                    if (interval != null) intervals.Add(interval);
                }
                intervals.Sort((first, second) =>
                {
                    int compare = first.LeftMiddle.CompareTo(second.LeftMiddle);
                    return compare != 0 ? compare : string.CompareOrdinal(first.Left.Key, second.Left.Key);
                });

                for (int i = 0; i < intervals.Count;)
                {
                    Interval merged = intervals[i++];
                    while (i < intervals.Count && intervals[i].LeftMiddle <= merged.RightMiddle + Epsilon)
                    {
                        Interval next = intervals[i++];
                        if (next.RightMiddle > merged.RightMiddle + Epsilon ||
                            Math.Abs(next.RightMiddle - merged.RightMiddle) <= Epsilon &&
                            string.CompareOrdinal(next.Right.Key, merged.Right.Key) < 0)
                        {
                            merged.Right = next.Right;
                            merged.RightMiddle = next.RightMiddle;
                        }
                    }

                    Vector2 leftBottom = AtY(merged.Left, y0);
                    Vector2 rightBottom = AtY(merged.Right, y0);
                    Vector2 rightTop = AtY(merged.Right, y1);
                    Vector2 leftTop = AtY(merged.Left, y1);
                    AddPolygonEdges(rawEdges, new[] { leftBottom, rightBottom, rightTop, leftTop });
                }
            }

            var boundary = BuildBoundary(rawEdges);

            var outgoing = new Dictionary<Point, List<Point>>();
            foreach (var edge in boundary.Values)
            {
                if (!outgoing.TryGetValue(edge.A, out var ends)) outgoing[edge.A] = ends = new List<Point>();
                ends.Add(edge.B);
            }
            foreach (var ends in outgoing.Values) ends.Sort();

            var remaining = new HashSet<(Point A, Point B)>(boundary.Keys);
            var contours = new List<Vector2[]>();
            while (remaining.Count > 0)
            {
                var first = remaining.OrderBy(edge => edge.A).ThenBy(edge => edge.B).First();
                var points = new List<Point> { first.A };
                Point current = first.A;
                Point next = first.B;
                remaining.Remove(first);
                int guard = boundary.Count + 1;
                while (!next.Equals(first.A) && guard-- > 0)
                {
                    points.Add(next);
                    if (!outgoing.TryGetValue(next, out var choices))
                        throw new InvalidOperationException("경사 지형 합집합 외곽선이 닫히지 않았습니다.");
                    var candidates = choices.Where(end => remaining.Contains((next, end))).ToArray();
                    if (candidates.Length != 1)
                        throw new InvalidOperationException("경사 지형이 한 점에서만 접하거나 외곽선 연결이 모호합니다.");
                    current = next;
                    next = candidates[0];
                    remaining.Remove((current, next));
                }
                if (!next.Equals(first.A) || points.Count < 3)
                    throw new InvalidOperationException("경사 지형 합집합 외곽선을 닫지 못했습니다.");
                contours.Add(Canonicalize(points));
            }

            return contours.OrderBy(contour => new Point(contour[0]))
                .ThenBy(ContourKey, StringComparer.Ordinal)
                .ToArray();
        }

        public static void ValidateLimits(IReadOnlyList<Vector2[]> contours, int maximumContours, int maximumVertices)
        {
            int vertexCount = contours == null ? 0 : contours.Sum(contour => contour == null ? 0 : contour.Length);
            if (contours == null || contours.Count > maximumContours || vertexCount > maximumVertices)
                throw new InvalidOperationException($"경사 지형 합집합 한도 초과: 외곽선 {contours?.Count ?? 0}/{maximumContours}개, 꼭짓점 {vertexCount}/{maximumVertices}개입니다.");
        }

        private static string ContourKey(Vector2[] contour) => string.Join(";", contour.Select(point =>
        {
            var quantized = new Point(point);
            return quantized.X.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," +
                   quantized.Y.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }));

        private static Interval GetInterval(Vector2[] polygon, double y)
        {
            var intersections = new List<Edge>();
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                if (Math.Abs(a.y - b.y) <= Epsilon || y <= Math.Min(a.y, b.y) || y >= Math.Max(a.y, b.y)) continue;
                intersections.Add(new Edge { A = a, B = b });
            }
            if (intersections.Count < 2) return null;
            intersections.Sort((a, b) => XAt(a, y).CompareTo(XAt(b, y)));
            Edge left = intersections[0];
            Edge right = intersections[^1];
            return new Interval { Left = left, Right = right, LeftMiddle = XAt(left, y), RightMiddle = XAt(right, y) };
        }

        private static void AddIntersectionLevels(Vector2[] first, Vector2[] second, List<double> levels)
        {
            for (int i = 0; i < first.Length; i++)
            for (int j = 0; j < second.Length; j++)
            {
                Vector2 a = first[i];
                Vector2 b = first[(i + 1) % first.Length];
                Vector2 c = second[j];
                Vector2 d = second[(j + 1) % second.Length];
                Vector2 ab = b - a;
                Vector2 cd = d - c;
                double denominator = Cross(ab, cd);
                if (Math.Abs(denominator) <= Epsilon) continue;
                Vector2 ca = c - a;
                double t = Cross(ca, cd) / denominator;
                double u = Cross(ca, ab) / denominator;
                if (t <= Epsilon || t >= 1d - Epsilon || u <= Epsilon || u >= 1d - Epsilon) continue;
                levels.Add(a.y + ab.y * t);
            }
        }

        private static void AddPolygonEdges(
            List<(Point A, Point B)> edges,
            Vector2[] polygon)
        {
            for (int i = 0; i < polygon.Length; i++)
            {
                Point a = new(polygon[i]);
                Point b = new(polygon[(i + 1) % polygon.Length]);
                if (a.Equals(b)) continue;
                edges.Add((a, b));
            }
        }

        private static Dictionary<(Point A, Point B), (Point A, Point B)> BuildBoundary(List<(Point A, Point B)> edges)
        {
            Point[] vertices = edges.SelectMany(edge => new[] { edge.A, edge.B }).Distinct().ToArray();
            var boundary = new Dictionary<(Point A, Point B), (Point A, Point B)>();
            foreach (var edge in edges)
            {
                long dx = edge.B.X - edge.A.X;
                long dy = edge.B.Y - edge.A.Y;
                double lengthSquared = (double)dx * dx + (double)dy * dy;
                var split = new List<(double T, Point Point)> { (0d, edge.A), (1d, edge.B) };
                foreach (Point point in vertices)
                {
                    if (point.Equals(edge.A) || point.Equals(edge.B)) continue;
                    long px = point.X - edge.A.X;
                    long py = point.Y - edge.A.Y;
                    if ((double)dx * py - (double)dy * px != 0d) continue;
                    double t = ((double)px * dx + (double)py * dy) / lengthSquared;
                    if (t > Epsilon && t < 1d - Epsilon) split.Add((t, point));
                }
                split.Sort((first, second) => first.T.CompareTo(second.T));
                for (int i = 0; i < split.Count - 1; i++)
                {
                    Point a = split[i].Point;
                    Point b = split[i + 1].Point;
                    if (boundary.Remove((b, a))) continue;
                    boundary[(a, b)] = (a, b);
                }
            }
            return boundary;
        }

        private static Vector2[] Canonicalize(List<Point> points)
        {
            bool changed = true;
            while (changed && points.Count > 3)
            {
                changed = false;
                for (int i = 0; i < points.Count; i++)
                {
                    Point previous = points[(i + points.Count - 1) % points.Count];
                    Point current = points[i];
                    Point next = points[(i + 1) % points.Count];
                    long cross = (current.X - previous.X) * (next.Y - current.Y) -
                                 (current.Y - previous.Y) * (next.X - current.X);
                    if (cross != 0) continue;
                    points.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
            int start = 0;
            for (int i = 1; i < points.Count; i++) if (points[i].CompareTo(points[start]) < 0) start = i;
            return Enumerable.Range(0, points.Count).Select(offset => points[(start + offset) % points.Count].Value).ToArray();
        }

        private static Vector2 AtY(Edge edge, double y) => new((float)XAt(edge, y), (float)y);

        private static double XAt(Edge edge, double y)
        {
            double t = (y - edge.A.y) / (edge.B.y - edge.A.y);
            return edge.A.x + (edge.B.x - edge.A.x) * t;
        }

        private static double Cross(Vector2 first, Vector2 second) => (double)first.x * second.y - (double)first.y * second.x;
    }
}
