using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ObjectPlacer : MonoBehaviour
{
    private const float MinimumGridSize = 0.01f;
    private const string FourCellSlopeId = "terrain.slope.gentle";
    // 칸을 가로·세로 3등분해 부분 지형의 자리를 고른다. 가운데 구역의 반폭이다.
    private const float CenterRegionHalfWidth = 1f / 6f;

    public static ObjectPlacer instance;

    [SerializeField] private float gridSize = 1f;
    [SerializeField] private ObjectTransformEditor transformEditor;

    private readonly List<PlacedObjectView> placedObjects = new();
    private GameObject ghost;
    private Sprite clippedSlopeUpperSprite;
    private string currentPrefabID;
    private string ghostPrefabID;
    private bool isGhostMirrored;
    private float previewRotation;
    private Vector3 previewScale = Vector3.one;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning($"중복 ObjectPlacer를 제거합니다: {name}");
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void Start()
    {
        if (Camera.main == null)
        {
            Debug.LogError("ObjectPlacer가 사용할 MainCamera를 찾지 못했습니다.", this);
            enabled = false;
            return;
        }

        if (transformEditor == null)
            transformEditor = GetComponent<ObjectTransformEditor>();
        if (transformEditor == null)
            Debug.LogError("ObjectPlacer와 함께 사용할 ObjectTransformEditor가 없습니다.", this);

        MapEditorPalette palette = MapEditorManager.instance?.palette;
        // PaletteUI가 먼저 시작해 고른 항목이 있으면 덮어쓰지 않는다.
        if (string.IsNullOrEmpty(currentPrefabID) && palette != null && palette.entries.Count > 0)
            OnPaletteChanged(palette.entries[0].id);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        if (clippedSlopeUpperSprite != null)
            Destroy(clippedSlopeUpperSprite);
    }

    private void Update()
    {
        UpdateGhostPosition();
    }

    public void OnPaletteChanged(string prefabID)
    {
        transformEditor?.ExitDeleteMode();
        currentPrefabID = prefabID;
        ResetPlacementTransform();
        RecreateGhost();
    }

    public void RebuildFromMapData(MapData mapData)
    {
        ResetTransientState();
        ClearDisplayObjects();
        if (mapData?.objects == null)
        {
            Debug.LogWarning("복원할 맵 오브젝트 데이터가 없습니다.");
            return;
        }

        foreach (PlacedObjectData data in mapData.objects)
            SpawnDisplayObject(data);
    }

    public void ClearDisplayObjects()
    {
        transformEditor?.ClearSelection();
        foreach (PlacedObjectView view in placedObjects)
        {
            if (view != null)
                Destroy(view.gameObject);
        }

        placedObjects.Clear();
    }

    public void ResetTransientState()
    {
        transformEditor?.ClearSelection();
        ResetPlacementTransform();
        RecreateGhost();
    }

    public void SetGhostVisible(bool isVisible)
    {
        if (ghost != null)
            ghost.SetActive(isVisible);
    }

    public void TryPlaceCurrent()
    {
        TryPlaceCurrent(GetSnappedWorldPosition());
    }

    public void TryPlaceCurrent(Vector3 position)
    {
        if (string.IsNullOrWhiteSpace(currentPrefabID)) return;
        if (!TryResolvePlacement(GetWorldMousePosition(), out PaletteEntry entry, out bool isMirrored)) return;

        PlacedObjectData data = new PlacedObjectData(
            entry.id,
            position,
            entry.IsPlacementGroupMember ? 0f : previewRotation,
            GetPlacementScale(entry, isMirrored));
        RemoveObjectsAt(position, entry, data);
        SpawnDisplayObject(data);
        MapEditorManager.instance?.AddObject(data);
    }

    // 드래그 연속 배치가 같은 칸의 다른 자리를 건너뛰지 않도록 칸 위치에 고른 항목까지 묶어 구분한다.
    public string GetPlacementKey()
    {
        Vector3 position = GetSnappedWorldPosition();
        TryResolvePlacement(GetWorldMousePosition(), out PaletteEntry entry, out bool isMirrored);
        return $"{position.x:R},{position.y:R}/{entry?.id}/{isMirrored}";
    }

    // 묶음 항목을 골랐으면 마우스가 칸의 어느 자리에 있는지로 실제 배치할 항목과 좌우 반전을 정한다.
    private bool TryResolvePlacement(Vector3 worldPosition, out PaletteEntry resolved, out bool isMirrored)
    {
        resolved = null;
        isMirrored = false;
        MapEditorPalette palette = MapEditorManager.instance?.palette;
        if (palette == null || string.IsNullOrEmpty(currentPrefabID) ||
            !palette.TryGetEntry(currentPrefabID, out PaletteEntry selected)) return false;

        resolved = selected;
        if (!selected.IsPlacementGroupMember) return true;

        float validGridSize = Mathf.Max(gridSize, MinimumGridSize);
        var region = new Vector2Int(
            GetRegion(worldPosition.x / validGridSize - Mathf.Round(worldPosition.x / validGridSize)),
            GetRegion(worldPosition.y / validGridSize - Mathf.Round(worldPosition.y / validGridSize)));
        int bestDistance = int.MaxValue;
        foreach (PaletteEntry candidate in palette.entries)
        {
            if (candidate == null || candidate.PlacementGroup != selected.PlacementGroup) continue;
            Vector2Int slot = candidate.PlacementSlot;
            int distance = (slot - region).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                resolved = candidate;
                isMirrored = false;
            }

            if (!candidate.MirrorsToOppositeSlot) continue;
            int mirroredDistance = (new Vector2Int(-slot.x, slot.y) - region).sqrMagnitude;
            if (mirroredDistance < bestDistance)
            {
                bestDistance = mirroredDistance;
                resolved = candidate;
                isMirrored = true;
            }
        }

        return true;
    }

    private static int GetRegion(float offsetInCell)
    {
        if (offsetInCell < -CenterRegionHalfWidth) return -1;
        return offsetInCell > CenterRegionHalfWidth ? 1 : 0;
    }

    // 묶음 항목은 자리가 곧 모양이라 회전·반전 미리보기를 따르지 않는다.
    private Vector3 GetPlacementScale(PaletteEntry entry, bool isMirrored)
    {
        if (!entry.IsPlacementGroupMember) return previewScale;
        return new Vector3(isMirrored ? -1f : 1f, 1f, 1f);
    }

    private static bool IsSameSlot(PlacedObjectData existing, PlacedObjectData placing)
    {
        float existingScaleX = existing.scale?.x ?? 1f;
        float placingScaleX = placing.scale?.x ?? 1f;
        return existing.prefabID == placing.prefabID &&
               Mathf.Approximately(Mathf.Sign(existingScaleX), Mathf.Sign(placingScaleX)) &&
               Mathf.Approximately(Mathf.DeltaAngle(existing.rotation, placing.rotation), 0f);
    }

    private void RemoveObjectsAt(Vector3 position, PaletteEntry placingEntry, PlacedObjectData placing)
    {
        MapEditorPalette palette = MapEditorManager.instance?.palette;
        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            PlacedObjectView view = placedObjects[i];
            if (view == null)
            {
                placedObjects.RemoveAt(i);
                continue;
            }

            Vector3 placedPosition = view.Data?.position?.ToVector3() ?? view.transform.position;
            if (!IsSameGridPosition(view.Data, placedPosition, position)) continue;
            // 같은 칸이라도 서로 다른 자리의 부분 지형은 함께 둔다. 같은 자리에 다시 놓을 때만 바꾼다.
            if (placingEntry.IsPlacementGroupMember && view.Data != null && palette != null &&
                palette.TryGetEntry(view.Data.prefabID, out PaletteEntry existingEntry) &&
                existingEntry.IsPlacementGroupMember && !IsSameSlot(view.Data, placing)) continue;

            transformEditor?.ClearSelection();
            placedObjects.RemoveAt(i);
            MapEditorManager.instance?.RemoveObject(view.Data);
            Destroy(view.gameObject);
        }
    }

    private bool IsSameGridPosition(PlacedObjectData existing, Vector3 first, Vector3 second)
    {
        if (existing?.prefabID == FourCellSlopeId || currentPrefabID == FourCellSlopeId)
            return (first - second).sqrMagnitude <= 0.0001f;
        float validGridSize = Mathf.Max(gridSize, MinimumGridSize);
        return Mathf.RoundToInt(first.x / validGridSize) ==
               Mathf.RoundToInt(second.x / validGridSize) &&
               Mathf.RoundToInt(first.y / validGridSize) ==
               Mathf.RoundToInt(second.y / validGridSize);
    }

    public void RotatePreview(float rotationStep)
    {
        if (IsCurrentPlacementGroup() || FlipFriends.Maps.QuantumMapConverter.IsSlopePiece(currentPrefabID)) return;
        previewRotation = Mathf.Repeat(previewRotation + rotationStep, 360f);
        ApplyPreviewTransform();
    }

    public void FlipPreview()
    {
        if (IsCurrentPlacementGroup()) return;
        previewScale.x *= -1f;
        ApplyPreviewTransform();
    }

    private bool IsCurrentPlacementGroup()
    {
        MapEditorPalette palette = MapEditorManager.instance?.palette;
        return palette != null && !string.IsNullOrEmpty(currentPrefabID) &&
               palette.TryGetEntry(currentPrefabID, out PaletteEntry entry) && entry.IsPlacementGroupMember;
    }

    public void Remove(PlacedObjectView view)
    {
        if (view == null || !placedObjects.Remove(view))
        {
            Debug.LogWarning("삭제할 화면 오브젝트를 배치 목록에서 찾지 못했습니다.", this);
            return;
        }

        MapEditorManager.instance?.RemoveObject(view.Data);
        Destroy(view.gameObject);
    }

    public PlacedObjectView FindTopViewAt(Vector3 worldPosition)
    {
        for (int i = placedObjects.Count - 1; i >= 0; i--)
        {
            PlacedObjectView view = placedObjects[i];
            if (view != null && view.SpriteRenderer != null &&
                GetDisplayBounds(view).Contains(worldPosition))
                return view;
        }

        return null;
    }

    private static Bounds GetDisplayBounds(PlacedObjectView view)
    {
        // 부분 지형은 스프라이트가 칸 전체 크기라 같은 칸의 다른 조각과 구분되도록 실제 판정 영역으로 고른다.
        MapEditorPalette palette = MapEditorManager.instance?.palette;
        if (palette != null && view.Data != null && palette.TryGetEntry(view.Data.prefabID, out PaletteEntry entry) &&
            entry.IsPlacementGroupMember && entry.prefab != null && entry.prefab.TryGetComponent(out BoxCollider2D box))
        {
            Vector3 center = view.transform.TransformPoint(box.offset);
            Vector3 size = view.transform.TransformVector(box.size);
            return new Bounds(center, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1f));
        }

        var bounds = view.SpriteRenderer.bounds;
        foreach (var renderer in view.GetComponentsInChildren<SpriteRenderer>(true))
            if (renderer != view.SpriteRenderer && renderer.sprite != null)
                bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    public Vector3 GetSnappedWorldPosition()
    {
        Vector3 worldPos = GetWorldMousePosition();
        float validGridSize = Mathf.Max(gridSize, MinimumGridSize);
        float snappedX = Mathf.Round(worldPos.x / validGridSize);
        if (currentPrefabID == FourCellSlopeId)
            snappedX = Mathf.Round(worldPos.x / validGridSize - 0.5f) + 0.5f;
        return new Vector3(
            snappedX * validGridSize,
            Mathf.Round(worldPos.y / validGridSize) * validGridSize,
            0f
        );
    }

    public Vector3 GetWorldMousePosition()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("마우스 월드 좌표 변환에 필요한 MainCamera가 없습니다.", this);
            return Vector3.zero;
        }

        Vector3 pos = mainCamera.ScreenToWorldPoint(Pointer.current?.position.ReadValue() ?? Vector2.zero);
        pos.z = 0f;
        return pos;
    }

    private void SpawnDisplayObject(PlacedObjectData data)
    {
        MapEditorPalette palette = MapEditorManager.instance?.palette;
        if (!CanDisplay(data, palette, out PaletteEntry entry)) return;

        Sprite thumbnail = entry.thumbnail;
        if (thumbnail == null)
        {
            Debug.LogWarning($"썸네일이 없어 오브젝트를 표시할 수 없습니다. prefabID: {data.prefabID}");
            return;
        }

        GameObject obj = CreateSpriteObject(entry, thumbnail, data.position?.ToVector3() ?? Vector3.zero, data.rotation, data.scale?.ToVector3() ?? Vector3.one);
        PlacedObjectView view = obj.AddComponent<PlacedObjectView>();
        view.Initialize(data);
        placedObjects.Add(view);
    }

    private bool CanDisplay(
        PlacedObjectData data,
        MapEditorPalette palette,
        out PaletteEntry entry)
    {
        entry = null;
        if (data == null || palette == null)
        {
            Debug.LogWarning("오브젝트 데이터 또는 팔레트가 없어 표시할 수 없습니다.");
            return false;
        }

        return palette.TryGetEntry(data.prefabID, out entry);
    }

    private void RecreateGhost()
    {
        if (ghost != null) Destroy(ghost);
        ghostPrefabID = null;
        if (string.IsNullOrEmpty(currentPrefabID)) return;
        if (!TryResolvePlacement(GetWorldMousePosition(), out PaletteEntry entry, out bool isMirrored)) return;

        Sprite thumbnail = entry.thumbnail;
        if (thumbnail == null) return;

        ghostPrefabID = entry.id;
        isGhostMirrored = isMirrored;
        ghost = CreateSpriteObject(
            entry,
            thumbnail,
            GetSnappedWorldPosition(),
            entry.IsPlacementGroupMember ? 0f : previewRotation,
            GetPlacementScale(entry, isMirrored));
        ghost.name = "Ghost";

        SpriteRenderer sr = ghost.GetComponent<SpriteRenderer>();
        Color c = sr.color;
        c.a = 0.5f;
        sr.color = c;
        sr.sortingOrder = 10;
        foreach (var partRenderer in ghost.GetComponentsInChildren<SpriteRenderer>())
        {
            var partColor = partRenderer.color;
            partColor.a = 0.5f;
            partRenderer.color = partColor;
            partRenderer.sortingOrder = 10;
        }
    }

    private GameObject CreateSpriteObject(
        PaletteEntry entry,
        Sprite sprite,
        Vector3 position,
        float rotation,
        Vector3 scale)
    {
        GameObject obj = new GameObject("PlacedObject");
        obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
        obj.transform.localScale = scale;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;

        Sprite[] composite = entry?.CompositeDisplaySprites;
        Vector2[] offsets = entry?.CompositeDisplayOffsets;
        if (composite != null && composite.Length > 0)
        {
            sr.enabled = false;
            for (int index = 0; index < composite.Length; index++)
            {
                if (composite[index] == null) continue;
                var part = new GameObject($"Display Part {index + 1}");
                part.transform.SetParent(obj.transform, false);
                if (offsets != null && index < offsets.Length)
                    part.transform.localPosition = offsets[index];
                Sprite partSprite = composite[index];
                if (partSprite.name == "gemini_gentle_slope_upper")
                    partSprite = GetSlopeUpperSpriteWithoutFootEdge(partSprite);
                part.AddComponent<SpriteRenderer>().sprite = partSprite;
            }
        }

        return obj;
    }

    private Sprite GetSlopeUpperSpriteWithoutFootEdge(Sprite source)
    {
        if (clippedSlopeUpperSprite != null) return clippedSlopeUpperSprite;
        Rect rect = source.rect;
        if (rect.width <= 1f) return source;
        Vector2 pivot = new(
            (source.pivot.x - 1f) / (rect.width - 1f),
            source.pivot.y / rect.height);
        clippedSlopeUpperSprite = Sprite.Create(
            source.texture,
            new Rect(rect.x + 1f, rect.y, rect.width - 1f, rect.height),
            pivot,
            source.pixelsPerUnit);
        clippedSlopeUpperSprite.name = source.name + "_발치선제거";
        return clippedSlopeUpperSprite;
    }

    private void UpdateGhostPosition()
    {
        if (ghost == null) return;
        if (TryResolvePlacement(GetWorldMousePosition(), out PaletteEntry entry, out bool isMirrored) &&
            (entry.id != ghostPrefabID || isMirrored != isGhostMirrored))
        {
            bool wasVisible = ghost.activeSelf;
            RecreateGhost();
            if (ghost == null) return;
            ghost.SetActive(wasVisible);
        }

        ghost.transform.position = GetSnappedWorldPosition();
    }

    private void ApplyPreviewTransform()
    {
        if (ghost == null)
        {
            Debug.LogWarning("회전 또는 반전을 표시할 배치 고스트가 없습니다.", this);
            return;
        }

        ghost.transform.SetPositionAndRotation(
            ghost.transform.position,
            Quaternion.Euler(0f, 0f, previewRotation));
        ghost.transform.localScale = previewScale;
    }

    private void ResetPlacementTransform()
    {
        previewRotation = 0f;
        previewScale = Vector3.one;
        MapEditorPalette palette = MapEditorManager.instance?.palette;
        // 선택 해제 상태에서 빈 ID로 조회하면 팔레트가 오류를 남기므로 선택이 있을 때만 기본 배율을 읽는다.
        if (palette != null && !string.IsNullOrEmpty(currentPrefabID) &&
            palette.TryGetEntry(currentPrefabID, out PaletteEntry entry) &&
            entry.DefaultScale.sqrMagnitude > 0.0001f)
            previewScale = entry.DefaultScale;
    }

    private void OnValidate()
    {
        if (gridSize < MinimumGridSize)
            gridSize = 1f;
    }
}
