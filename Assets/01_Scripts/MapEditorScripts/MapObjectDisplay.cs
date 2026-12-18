using System;
using System.Collections.Generic;
using FlipFriends.Maps;
using FlipFriends.Network;
using UnityEngine;
using Object = UnityEngine.Object;

// 맵 에디터의 배치물·고스트·팔레트 아이콘을 플레이 화면과 같은 그림으로 만든다.
public sealed class MapObjectDisplay : IDisposable
{
    private const string OneWayPrefix = "terrain.oneway.";
    private const string TerrainPrefix = "terrain.";
    private const string RopeArtName = "Canopy Rope";
    private const string SlopeUpperSpriteName = "gemini_gentle_slope_upper";
    private const int IconPixels = 96;
    private const int IconDeviceLength = 2;
    // 아이콘 촬영에만 쓰는 빈 레이어. 화면의 배치물과 배경이 아이콘에 섞이지 않게 한다.
    private const int IconLayer = 31;
    private const string LitSpriteShader = "Universal Render Pipeline/2D/Sprite-Lit-Default";
    private const string UnlitSpriteShader = "Sprites/Default";
    private static readonly Vector3 IconPosition = new(0f, -500f, 0f);

    private readonly MapVisualTheme theme;
    private readonly Sprite whiteSprite;
    private readonly List<Object> ownedObjects = new();
    private readonly MapDeviceDisplay devices;
    private Sprite clippedSlopeUpperSprite;
    private Material iconMaterial;
    private GameObject ropeEnds;

    public MapObjectDisplay(MapVisualTheme theme)
    {
        this.theme = theme;
        whiteSprite = Own(Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2, 1));
        devices = new MapDeviceDisplay(theme, whiteSprite);
    }

    public void CreateBackdrop(Transform parent)
    {
        if (theme != null) theme.CreateBackdrop(parent, whiteSprite);
    }

    public GameObject Create(PaletteEntry entry, Vector3 position, float rotation, Vector3 scale, MapDeviceSettings device = null, bool hasGuides = true)
    {
        var obj = new GameObject("PlacedObject");
        obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
        obj.transform.localScale = scale;
        // 루트 렌더러는 마우스 선택 영역도 정하므로 새 그림을 자식에 그릴 때도 남겨 둔다.
        var root = obj.AddComponent<SpriteRenderer>();
        root.sprite = entry.thumbnail;

        if (MapDeviceCatalog.TryGet(entry.id, out MapDeviceDefinition definition))
        {
            devices.Build(obj.transform, definition, entry, device, rotation, hasGuides);
            root.enabled = false;
            return obj;
        }

        if (theme != null && TryAddThemeArt(entry, obj.transform, scale))
        {
            root.enabled = false;
            return obj;
        }

        Sprite[] composite = entry.CompositeDisplaySprites;
        if (composite == null || composite.Length == 0)
        {
            ApplyTerrain(entry.id, root);
            return obj;
        }

        root.enabled = false;
        Vector2[] offsets = entry.CompositeDisplayOffsets;
        for (int index = 0; index < composite.Length; index++)
        {
            if (composite[index] == null) continue;
            Sprite sprite = composite[index].name == SlopeUpperSpriteName
                ? GetSlopeUpperSpriteWithoutFootEdge(composite[index])
                : composite[index];
            Vector2 offset = offsets != null && index < offsets.Length ? offsets[index] : Vector2.zero;
            ApplyTerrain(entry.id, AddPart(obj.transform, $"Display Part {index + 1}", offset, Vector2.one, sprite));
        }

        return obj;
    }

    // 붙어 있는 기본 바닥이 한 덩어리로 보이도록 위·아래가 드러난 칸에만 이끼와 그늘을 준다.
    public void RefreshTerrainFaces(IReadOnlyList<PlacedObjectView> views)
    {
        var occupied = new HashSet<Vector2Int>();
        foreach (PlacedObjectView view in views)
            if (IsGround(view)) occupied.Add(CellOf(view));
        foreach (PlacedObjectView view in views)
        {
            if (!IsGround(view)) continue;
            Vector2Int cell = CellOf(view);
            view.SpriteRenderer.color = MapVisualTheme.CliffFaces(
                !occupied.Contains(cell + Vector2Int.up), !occupied.Contains(cell + Vector2Int.down));
        }
        RefreshRopeEnds(views);
    }

    // 로프 끝 장식은 위아래 이웃에 따라 달라지므로 배치가 바뀔 때마다 전부 다시 만든다.
    private void RefreshRopeEnds(IReadOnlyList<PlacedObjectView> views)
    {
        if (theme == null) return;
        if (ropeEnds == null) ropeEnds = Own(new GameObject("Rope Ends"));
        foreach (Transform previous in ropeEnds.transform) Object.Destroy(previous.gameObject);

        var solid = new HashSet<Vector2Int>();
        var ropes = new List<Bounds>();
        foreach (PlacedObjectView view in views)
        {
            if (view == null || view.Data == null) continue;
            if (view.Data.prefabID == QuantumMapConverter.Rope)
            {
                Transform art = view.transform.Find(RopeArtName);
                if (art != null && art.TryGetComponent(out SpriteRenderer rope)) ropes.Add(rope.bounds);
            }
            else if (view.Data.prefabID.StartsWith(TerrainPrefix, StringComparison.Ordinal))
            {
                solid.Add(CellOf(view));
            }
        }

        foreach (Bounds rope in ropes)
            theme.AddRopeEnds(ropeEnds.transform, whiteSprite, rope.center, rope.size,
                point => solid.Contains(Vector2Int.RoundToInt(point)),
                point => ropes.Exists(other => other.Contains(new Vector3(point.x, point.y, other.center.z))));
    }

    // 아이콘 카메라에는 씬의 2D 조명이 닿지 않아 기본 스프라이트 재질이 검게 찍힌다.
    private Material IconMaterial => iconMaterial != null ? iconMaterial : iconMaterial = Own(new Material(Shader.Find(UnlitSpriteShader)));

    // 전용 그림이 없는 항목은 null을 돌려 기존 아이콘을 쓰게 한다.
    public Sprite RenderIcon(PaletteEntry entry)
    {
        if (theme == null || entry?.thumbnail == null || !HasThemeArt(entry.id)) return null;

        MapDeviceSettings device = null;
        if (MapDeviceCatalog.TryGet(entry.id, out MapDeviceDefinition definition))
        {
            // 긴 장치는 기본 길이로 찍으면 납작한 줄이 되므로 아이콘은 짧게 만든다.
            device = definition.CreateSettings();
            device.length = Mathf.Min(device.length, IconDeviceLength);
        }

        GameObject subject = Create(entry, IconPosition, 0f, Vector3.one, device, hasGuides: false);
        var cameraObject = new GameObject("Palette Icon Camera");
        var target = RenderTexture.GetTemporary(IconPixels, IconPixels, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        try
        {
            bool hasBounds = false;
            Bounds bounds = default;
            foreach (SpriteRenderer renderer in subject.GetComponentsInChildren<SpriteRenderer>())
            {
                renderer.gameObject.layer = IconLayer;
                if (!renderer.enabled) continue;
                if (renderer.sharedMaterial.shader.name == LitSpriteShader) renderer.sharedMaterial = IconMaterial;
                if (hasBounds) bounds.Encapsulate(renderer.bounds);
                else bounds = renderer.bounds;
                hasBounds = true;
            }

            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y);
            camera.transform.position = bounds.center + Vector3.back * 10f;
            camera.cullingMask = 1 << IconLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.targetTexture = target;
            camera.Render();

            RenderTexture.active = target;
            var texture = Own(new Texture2D(IconPixels, IconPixels, TextureFormat.RGBA32, false));
            texture.filterMode = FilterMode.Point;
            texture.ReadPixels(new Rect(0, 0, IconPixels, IconPixels), 0, 0);
            texture.Apply(false, true);
            return Own(Sprite.Create(texture, new Rect(0, 0, IconPixels, IconPixels), Vector2.one / 2, IconPixels));
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(subject);
        }
    }

    public void Dispose()
    {
        foreach (Object owned in ownedObjects)
            if (owned != null) Object.Destroy(owned);
        ownedObjects.Clear();
    }

    private static bool HasThemeArt(string id) => id == QuantumMapConverter.Spawn || id == QuantumMapConverter.Finish ||
        id == QuantumMapConverter.Box || MapDeviceCatalog.IsDevice(id) || id.StartsWith(TerrainPrefix, StringComparison.Ordinal);

    private bool TryAddThemeArt(PaletteEntry entry, Transform parent, Vector3 scale)
    {
        if (entry.id == QuantumMapConverter.Spawn)
        {
            if (theme.PlayerSprite == null || theme.SlimeGel == null) return false;
            SpriteRenderer slime = AddPart(parent, "Slime", Vector2.zero, Vector2.one, theme.PlayerSprite);
            slime.sortingOrder = 2;
            theme.ApplySpawnSlime(slime);
            return true;
        }

        if (entry.prefab == null || !entry.prefab.TryGetComponent(out BoxCollider2D area)) return false;
        if (entry.id == QuantumMapConverter.Finish && theme.FinishFlag != null)
        {
            // 플레이 화면의 깃발은 판정만 반전되고 그림은 뒤집히지 않는다. 부모의 좌우 반전을 되돌린다.
            float side = area.size.y;
            float mirror = scale.x < 0f ? -1f : 1f;
            Vector2 center = MapVisualTheme.FlagCenter(new Vector2(area.offset.x * mirror, area.offset.y), side);
            center.x *= mirror;
            AddPart(parent, "Star Flag", center, new Vector2(side * mirror, side), whiteSprite).sharedMaterial = theme.FinishFlag;
            return true;
        }

        if (entry.id == QuantumMapConverter.Rope && theme.CanopyRope != null)
        {
            SpriteRenderer rope = AddPart(parent, RopeArtName, area.offset, MapVisualTheme.RopeSize(area.size), whiteSprite);
            rope.sharedMaterial = theme.CanopyRope;
            rope.color = MapVisualTheme.RopeTint;
            rope.sortingOrder = 1;
            return true;
        }

        if (entry.id == QuantumMapConverter.Box && theme.ForestCrate != null)
        {
            SpriteRenderer crate = AddPart(parent, "Forest Crate", area.offset, area.size, whiteSprite);
            crate.sharedMaterial = theme.ForestCrate;
            crate.sortingOrder = 2;
            return true;
        }

        return false;
    }

    private void ApplyTerrain(string id, SpriteRenderer renderer)
    {
        if (theme == null || !id.StartsWith(TerrainPrefix, StringComparison.Ordinal)) return;
        if (id.StartsWith(OneWayPrefix, StringComparison.Ordinal)) theme.ApplyOneWay(renderer);
        else theme.ApplyCliff(renderer, MapVisualTheme.CellGridOrigin);
        if (id == QuantumMapConverter.Ground) renderer.color = MapVisualTheme.CliffFaces(true, true);
    }

    private static SpriteRenderer AddPart(Transform parent, string name, Vector2 position, Vector2 size, Sprite sprite)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        return renderer;
    }

    private static bool IsGround(PlacedObjectView view) =>
        view != null && view.Data != null && view.Data.prefabID == QuantumMapConverter.Ground;

    private static Vector2Int CellOf(PlacedObjectView view) => Vector2Int.RoundToInt(view.transform.position);

    private Sprite GetSlopeUpperSpriteWithoutFootEdge(Sprite source)
    {
        if (clippedSlopeUpperSprite != null) return clippedSlopeUpperSprite;
        Rect rect = source.rect;
        if (rect.width <= 1f) return source;
        Vector2 pivot = new((source.pivot.x - 1f) / (rect.width - 1f), source.pivot.y / rect.height);
        clippedSlopeUpperSprite = Own(Sprite.Create(source.texture,
            new Rect(rect.x + 1f, rect.y, rect.width - 1f, rect.height), pivot, source.pixelsPerUnit));
        clippedSlopeUpperSprite.name = source.name + "_발치선제거";
        return clippedSlopeUpperSprite;
    }

    private T Own<T>(T created) where T : Object
    {
        ownedObjects.Add(created);
        return created;
    }
}
