using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace FlipFriends.Network
{
    // 플레이 화면, 게임 내 맵 에디터, 공식 맵 에디터가 함께 쓰는 맵 그림 한 벌.
    // 그림을 바꿀 때 한 화면만 옛 그림으로 남지 않도록 재질과 표시 규칙을 여기에만 둔다.
    [CreateAssetMenu(fileName = "MapVisualTheme", menuName = "Flip Friends/Map Visual Theme")]
    public sealed class MapVisualTheme : ScriptableObject
    {
        public const string AssetPath = "Assets/07_ScriptableObject/ForestVisualTheme.asset";

        private static readonly int GridOrigin = Shader.PropertyToID("_GridOrigin");
        private static readonly int OneWay = Shader.PropertyToID("_OneWay");
        // 나란한 두 줄 사이의 장치 안내와 매달린 슬라임이 잘 보이도록 굵기를 제한한다.
        private const float MaxRopeWidth = 0.25f;
        // 원화의 48도트 중 깃대 중심은 왼쪽에서 38.5도트 위치다.
        private const float FlagPoleOffset = 14.5f / 48;

        private static readonly Color SpawnTint = new(0f, 1f, 1f, 0.85f);

        // 정사각 칸의 중심이 정수 좌표인 사용자 맵의 격자 원점.
        public static readonly Vector3 CellGridOrigin = new(-0.5f, -0.5f, 0f);
        public static readonly Color RopeTint = new Color32(205, 217, 212, 255);
        // 로프 끝 장식 원화 한 픽셀의 월드 크기. 매듭이 줄 굵기(0.25)보다 조금 넓어지는 배율이다.
        private const float RopeEndPixelSize = 0.003f;
        // 매듭이 줄 끝을 덮도록 판정 끝에서 안쪽으로 겹치는 길이.
        private const float RopeTopOverlap = 0.16f;
        private const float RopeTailOverlap = 0.12f;
        // 로프 끝에서 이만큼 밖을 지형·다른 로프인지 검사한다. 한 칸보다 짧아 옆 칸을 잘못 보지 않는다.
        private const float RopeProbeDistance = 0.2f;
        private const int RopeEndOrder = 2;

        [SerializeField] private Sprite playerSprite;
        [SerializeField] private Material slimeGel;
        [SerializeField] private SlimeExpressions expressions = new();
        [SerializeField] private Material finishFlag;
        [SerializeField] private Material canopyRope;
        [SerializeField] private Material ropeCeilingAnchor;
        [SerializeField] private Material ropeBranchAnchor;
        [SerializeField] private Material ropeEndTassel;
        [SerializeField] private Material forestCrate;
        [SerializeField] private QuantumMotionViews.Art motionArt;
        [SerializeField] private GimmickSprites gimmickSprites = new();
        [SerializeField] private Sprite terrainSprite;
        [SerializeField] private Sprite[] legacyFullTiles;
        [SerializeField] private Material cliffMaterial;
        [SerializeField] private Material backdropMaterial;

        public Sprite PlayerSprite => playerSprite;
        public Material SlimeGel => slimeGel;
        public SlimeExpressions Expressions => expressions;
        public Material FinishFlag => finishFlag;
        public Material CanopyRope => canopyRope;
        public Material ForestCrate => forestCrate;
        public QuantumMotionViews.Art MotionArt => motionArt;
        public GimmickSprites GimmickSprites => gimmickSprites;
        public Sprite TerrainSprite => terrainSprite;

        public static Vector2 RopeSize(Vector2 area) => new(Mathf.Min(area.x, MaxRopeWidth), area.y);

        // 로프가 허공에 떠 보이지 않도록 끝에 판정 없는 장식을 단다. 위가 지형이면 천장 고리, 허공이면 나뭇가지에 묶고,
        // 아래가 허공이면 술을 단다. 다른 로프와 이어진 끝은 한 줄로 보이도록 비운다. 세 화면이 같은 규칙을 쓴다.
        public List<SpriteRenderer> AddRopeEnds(Transform parent, Sprite whiteSprite, Vector2 center, Vector2 area,
            Func<Vector2, bool> isSolid, Func<Vector2, bool> isRope)
        {
            var parts = new List<SpriteRenderer>();
            float top = center.y + area.y * 0.5f;
            float bottom = center.y - area.y * 0.5f;
            var above = new Vector2(center.x, top + RopeProbeDistance);
            var below = new Vector2(center.x, bottom - RopeProbeDistance);
            if (!isRope(above))
            {
                var art = isSolid(above) ? ropeCeilingAnchor : ropeBranchAnchor;
                Vector2 size = RopeEndSize(art);
                AddRopeEnd(parts, parent, whiteSprite, "Rope Anchor", art,
                    new Vector2(center.x, top - RopeTopOverlap + size.y * 0.5f), size);
            }
            if (!isRope(below) && !isSolid(below))
            {
                Vector2 size = RopeEndSize(ropeEndTassel);
                AddRopeEnd(parts, parent, whiteSprite, "Rope Tassel", ropeEndTassel,
                    new Vector2(center.x, bottom + RopeTailOverlap - size.y * 0.5f), size);
            }
            return parts;
        }

        // 원화에서 잘라 쓰는 영역(_Region)의 픽셀 수로 크기를 정해 그림 비율이 늘어나지 않게 한다.
        private static Vector2 RopeEndSize(Material art)
        {
            if (art == null || art.GetTexture("_Art") is not Texture texture) return Vector2.zero;
            Vector4 region = art.GetVector("_Region");
            return new Vector2(region.x * texture.width, region.y * texture.height) * RopeEndPixelSize;
        }

        private static void AddRopeEnd(List<SpriteRenderer> parts, Transform parent, Sprite whiteSprite, string name,
            Material art, Vector2 center, Vector2 size)
        {
            if (art == null || size == Vector2.zero) return;
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.position = center;
            renderer.transform.localScale = new Vector3(size.x, size.y, 1);
            renderer.sprite = whiteSprite;
            renderer.sharedMaterial = art;
            renderer.sortingOrder = RopeEndOrder;
            parts.Add(renderer);
        }

        // 깃발은 판정 높이를 한 변으로 하는 정사각형이며 깃대가 판정 중심에 온다.
        public static Vector2 FlagCenter(Vector2 goalCenter, float side) => goalCenter - Vector2.right * (side * FlagPoleOffset);

        public SpriteRenderer CreateBackdrop(Transform parent, Sprite whiteSprite)
        {
            if (backdropMaterial == null) return null;
            var backdrop = new GameObject("Hollow Backdrop").AddComponent<SpriteRenderer>();
            backdrop.transform.SetParent(parent, false);
            backdrop.sprite = whiteSprite;
            backdrop.sharedMaterial = backdropMaterial;
            backdrop.sortingOrder = short.MinValue;
            // 셰이더가 각 분할 카메라의 화면 전체로 펼치는 배경은 시작점에서 멀어져도 컬링하지 않는다.
            backdrop.localBounds = new Bounds(Vector3.zero, new Vector3(100000, 100000, 1));
            return backdrop;
        }

        // 두 에디터가 시작점을 실제 슬라임 크기와 모습으로 보여 준다.
        public void ApplySpawnSlime(SpriteRenderer renderer)
        {
            renderer.sprite = playerSprite;
            renderer.sharedMaterial = slimeGel;
            renderer.color = SpawnTint;
            expressions.Attach(renderer);
        }

        public void ApplyOneWay(Renderer renderer)
        {
            if (cliffMaterial == null) return;
            renderer.sharedMaterial = cliffMaterial;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetFloat(OneWay, 1);
            renderer.SetPropertyBlock(properties);
        }

        // 속성 없이 재질만 바꾼 SpriteRenderer 여러 개는 서로 다른 조각의 모양이 섞여 그려지므로 항상 이 메서드를 쓴다.
        public void ApplyCliff(Renderer renderer, Vector3 gridOrigin)
        {
            if (cliffMaterial == null) return;
            renderer.sharedMaterial = cliffMaterial;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetVector(GridOrigin, gridOrigin);
            renderer.SetPropertyBlock(properties);
        }

        // 타일 색을 바꾸므로 원본 에셋이 아니라 표시용 복제본에만 쓴다.
        public void ApplyCliff(Tilemap map, TilemapRenderer renderer)
        {
            if (cliffMaterial == null || terrainSprite == null) return;
            ApplyCliff(renderer, map.CellToWorld(Vector3Int.zero));
            foreach (var cell in map.cellBounds.allPositionsWithin)
            {
                if (!IsFullTile(map.GetSprite(cell))) continue;
                bool hasTop = !IsFullTile(map.GetSprite(cell + Vector3Int.up));
                bool hasBottom = !IsFullTile(map.GetSprite(cell + Vector3Int.down));
                map.RemoveTileFlags(cell, TileFlags.LockColor);
                map.SetColor(cell, CliffFaces(hasTop, hasBottom));
            }
        }

        // 정사각형 칸의 노출된 위·아래 면을 R/G로 전달한다.
        // 경사와 부분 타일은 원래 알파와 가장자리를 쓰도록 흰색(B=1)을 그대로 둔다.
        public static Color CliffFaces(bool hasTop, bool hasBottom) => new(hasTop ? 1 : 0, hasBottom ? 1 : 0, 0, 1);

        private bool IsFullTile(Sprite sprite) => sprite != null &&
            (sprite == terrainSprite || legacyFullTiles != null && Array.IndexOf(legacyFullTiles, sprite) >= 0);
    }
}
