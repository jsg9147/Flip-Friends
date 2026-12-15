using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FlipFriends.Network
{
    // 맵 데이터와 프리팹은 옛 그림을 계속 가리키고, 화면에 그릴 때만 숲 그림으로 바꾼다.
    // 원본 참조를 고치면 공식 맵을 다시 변환해야 하므로 표시 단계에서만 바꾼다.
    [Serializable]
    public sealed class GimmickSprites
    {
        [Serializable]
        private struct Entry
        {
            public Sprite original;
            public Sprite replacement;
            [Tooltip("문처럼 길이가 달라지는 그림은 늘리지 않고 한 칸씩 반복한다.")]
            public bool isRepeating;
        }

        private const int HazardPatternCells = 2;

        [SerializeField] private Entry[] entries;
        [Header("추락 구간 타일: 2x2칸 무늬의 왼쪽 아래·오른쪽 아래·왼쪽 위·오른쪽 위")]
        [SerializeField] private Sprite[] hazardOriginals;
        [SerializeField] private Sprite[] hazardPattern;

        private readonly Dictionary<Sprite, Tile> tiles = new();

        public Sprite Get(Sprite original) => TryFind(original, out Entry entry) ? entry.replacement : original;

        public bool Has(Sprite original) => TryFind(original, out _);

        // 그림을 정하고 월드 크기에 맞춘다. 부모의 배율은 1이어야 한다.
        public void Fit(SpriteRenderer renderer, Sprite original, Vector2 size)
        {
            bool isFound = TryFind(original, out Entry entry);
            renderer.sprite = isFound ? entry.replacement : original;
            Vector2 bounds = renderer.sprite.bounds.size;
            if (!isFound || !entry.isRepeating)
            {
                renderer.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
                return;
            }

            float thickness = Mathf.Max(0.01f, Mathf.Min(size.x, size.y));
            var count = new Vector2(Mathf.Max(1, Mathf.Round(size.x / thickness)), Mathf.Max(1, Mathf.Round(size.y / thickness)));
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = Vector2.Scale(count, bounds);
            renderer.transform.localScale = new Vector3(size.x / renderer.size.x, size.y / renderer.size.y, 1f);
        }

        // 판정 모양대로 늘이지 않고 반복해 깔 수 있게 나뉜 무늬를 한 장으로 합친 그림. 만든 쪽이 지운다.
        public Sprite CreateHazardSprite()
        {
            if (hazardPattern?.Length != HazardPatternCells * HazardPatternCells || hazardPattern[0] == null) return null;
            Texture2D texture = hazardPattern[0].texture;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one / 2,
                hazardPattern[0].pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name + "_전체";
            return sprite;
        }

        // 타일을 바꾸므로 원본 에셋이 아니라 표시용 복제본에만 쓴다.
        public void Apply(Tilemap map)
        {
            foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
            {
                Sprite original = map.GetSprite(cell);
                Sprite replacement = GetTileSprite(original, cell);
                if (replacement == null || replacement == original) continue;
                Matrix4x4 matrix = map.GetTransformMatrix(cell);
                Color color = map.GetColor(cell);
                map.SetTile(cell, GetTile(replacement));
                map.SetTransformMatrix(cell, matrix);
                map.SetColor(cell, color);
            }
        }

        private Sprite GetTileSprite(Sprite original, Vector3Int cell)
        {
            if (original == null) return null;
            bool isHazard = hazardPattern?.Length == HazardPatternCells * HazardPatternCells &&
                hazardOriginals != null && Array.IndexOf(hazardOriginals, original) >= 0;
            return isHazard ? hazardPattern[(cell.x & 1) + (cell.y & 1) * HazardPatternCells] : Get(original);
        }

        private Tile GetTile(Sprite sprite)
        {
            if (tiles.TryGetValue(sprite, out Tile tile) && tile != null) return tile;
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.hideFlags = HideFlags.HideAndDontSave;
            tile.sprite = sprite;
            tile.flags = TileFlags.None;
            tile.colliderType = Tile.ColliderType.None;
            tiles[sprite] = tile;
            return tile;
        }

        private bool TryFind(Sprite original, out Entry found)
        {
            if (original != null && entries != null)
                foreach (Entry entry in entries)
                    if (entry.original == original && entry.replacement != null)
                    {
                        found = entry;
                        return true;
                    }
            found = default;
            return false;
        }
    }
}
