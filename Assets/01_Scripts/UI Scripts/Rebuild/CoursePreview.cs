using FlipFriends.Maps;
using Photon.Deterministic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 로비 전송용 비트맵과 별개로 로컬 공식 코스의 지형과 이동 경로를 같은 축척으로 보여 준다.
internal static class CoursePreview
{
    private const int Width = 240;
    private const int Height = 150;
    private static readonly Color32 Background = new(21, 31, 43, 255);
    private static readonly Color32 Ground = new(38, 120, 118, 255);
    private static readonly Color32 Grass = new(130, 211, 166, 255);
    private static readonly Color32 Lime = new(183, 239, 53, 255);
    private static readonly Color32 Cream = new(246, 241, 220, 255);
    private static readonly Color32 Amber = new(255, 188, 79, 255);

    public static Texture2D CreateTexture() => new(Width, Height, TextureFormat.RGBA32, false)
    {
        filterMode = FilterMode.Point,
        wrapMode = TextureWrapMode.Clamp
    };

    private static Vector2 Point(FPVector2 point) => new(point.X.AsFloat, point.Y.AsFloat);

    public static void Paint(Texture2D texture, QuantumOfficialStageAsset stage, QuantumMapConversion map)
    {
        var tiles = stage.SourceStagePrefab.GetComponentInChildren<Tilemap>();
        var bounds = tiles.cellBounds;
        var center = (Vector2)bounds.center + Vector2.up;
        float scale = Mathf.Min(Width / (bounds.size.x + 4f), Height / (bounds.size.y + 6f));
        var pixels = new Color32[Width * Height];
        System.Array.Fill(pixels, Background);
        void Block(Vector2 position, Vector2 size, Color32 color)
        {
            var middle = (position - center) * scale + new Vector2(Width, Height) / 2;
            var half = Vector2.Max(size * scale, Vector2.one * 2) / 2;
            var start = Vector2Int.RoundToInt(middle - half);
            var end = Vector2Int.RoundToInt(middle + half);
            for (int y = Mathf.Max(0, start.y); y < Mathf.Min(Height, end.y); y++)
                for (int x = Mathf.Max(0, start.x); x < Mathf.Min(Width, end.x); x++)
                    pixels[y * Width + x] = color;
        }

        foreach (var cell in bounds.allPositionsWithin)
        {
            if (!tiles.HasTile(cell)) continue;
            var at = new Vector2(cell.x + .5f, cell.y + .5f);
            Block(at, Vector2.one, Ground);
            if (!tiles.HasTile(cell + Vector3Int.up))
                Block(at + Vector2.up * .35f, new Vector2(1, .3f), Grass);
        }
        foreach (var rope in map.Ropes)
            Block(Point(rope.Center), new Vector2(.3f, rope.Size.Y.AsFloat), Cream);
        foreach (var bridge in map.MotionVisuals)
            Block(bridge.origin, bridge.size, Amber);
        foreach (var button in map.StageSwitchVisuals)
            Block(button.center, button.size, Amber);
        foreach (var spawn in map.Spawns)
            Block(Point(spawn), new Vector2(.8f, 1), Cream);
        foreach (var goal in map.Goals)
            Block(Point(goal.Center), Point(goal.Size), Lime);
        texture.SetPixels32(pixels);
        texture.Apply(false);
    }
}
