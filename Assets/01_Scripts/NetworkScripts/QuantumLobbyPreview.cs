using System;
using System.Collections.Generic;
using FlipFriends.Maps;
using Photon.Deterministic;
using UnityEngine;

namespace FlipFriends.Network
{
    internal static class QuantumLobbyPreview
    {
        public const int Width = 32;
        public const int Height = 20;
        private const int ByteCount = Width * Height / 8;

        public static string Encode(QuantumMapConversion map)
        {
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var rectangles = new List<(Vector2 Min, Vector2 Max)>();
            var edges = new List<(Vector2 A, Vector2 B)>();
            void Include(Vector2 point)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            foreach (var box in map.Boxes)
            {
                var low = Point(box.Center - box.Size / 2);
                var high = Point(box.Center + box.Size / 2);
                Include(low);
                Include(high);
                rectangles.Add((low, high));
            }
            if (map.TerrainContours != null)
                foreach (var contour in map.TerrainContours)
                    for (int i = 0; i < contour.Vertices.Length; i++)
                    {
                        var a = Point(contour.Vertices[i]);
                        var b = Point(contour.Vertices[(i + 1) % contour.Vertices.Length]);
                        Include(a);
                        edges.Add((a, b));
                    }
            var bytes = new byte[ByteCount];
            if (rectangles.Count == 0 && edges.Count == 0) return Convert.ToBase64String(bytes);
            var size = max - min;
            float scale = Mathf.Min((Width - 3) / Mathf.Max(size.x, 1), (Height - 3) / Mathf.Max(size.y, 1));
            var center = (max + min) / 2;
            Vector2 Project(Vector2 point) => (point - center) * scale + new Vector2((Width - 1) * 0.5f, (Height - 1) * 0.5f);
            void Put(int x, int y)
            {
                if (x < 0 || x >= Width || y < 0 || y >= Height) return;
                int bit = y * Width + x;
                bytes[bit / 8] |= (byte)(1 << (bit % 8));
            }
            foreach (var rect in rectangles)
            {
                var low = Project(rect.Min);
                var high = Project(rect.Max);
                for (int y = Mathf.RoundToInt(low.y); y <= Mathf.RoundToInt(high.y); y++)
                    for (int x = Mathf.RoundToInt(low.x); x <= Mathf.RoundToInt(high.x); x++) Put(x, y);
            }
            foreach (var edge in edges)
            {
                var a = Project(edge.A);
                var b = Project(edge.B);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
                for (int i = 0; i <= steps; i++)
                {
                    var point = Vector2.Lerp(a, b, (float)i / steps);
                    Put(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y));
                }
            }
            return Convert.ToBase64String(bytes);
        }

        public static bool TryDecode(string preview, out byte[] bytes)
        {
            bytes = new byte[ByteCount];
            return preview?.Length == (ByteCount + 2) / 3 * 4 &&
                Convert.TryFromBase64String(preview, bytes, out int written) && written == ByteCount;
        }

        public static bool TryPaint(Texture2D texture, string encoded, Color32 terrain, Color32 background)
        {
            if (!TryDecode(encoded, out var bytes)) return false;
            var pixels = new Color32[Width * Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = (bytes[i / 8] & (1 << (i % 8))) != 0 ? terrain : background;
            texture.SetPixels32(pixels);
            texture.Apply();
            return true;
        }

        private static Vector2 Point(FPVector2 point) => new(point.X.AsFloat, point.Y.AsFloat);
    }
}
