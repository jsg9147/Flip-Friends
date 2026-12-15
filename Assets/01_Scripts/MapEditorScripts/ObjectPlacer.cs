using System.Collections.Generic;
using FlipFriends.Network;
using UnityEngine;
using UnityEngine.InputSystem;

public class ObjectPlacer : MonoBehaviour
{
    private const float MinimumGridSize = 0.01f;
    private const string FourCellSlopeId = "terrain.slope.gentle";
    private const int GhostOrderOffset = 10;
    // 칸을 가로·세로 3등분해 부분 지형의 자리를 고른다. 가운데 구역의 반폭이다.
    private const float CenterRegionHalfWidth = 1f / 6f;

    public static ObjectPlacer instance;

    [SerializeField] private float gridSize = 1f;
    [SerializeField] private ObjectTransformEditor transformEditor;
    [SerializeField] private MapVisualTheme theme;

    private readonly List<PlacedObjectView> placedObjects = new();
    private GameObject ghost;
    private MapObjectDisplay display;
    private bool isTerrainDirty;
    private string currentPrefabID;
    private string ghostPrefabID;
    private bool isGhostMirrored;
    private float previewRotation;
    private Vector3 previewScale = Vector3.one;
    // 장치마다 마지막으로 쓴 설정을 기억해 같은 발판을 여러 개 놓을 때 다시 맞추지 않게 한다.
    private readonly Dictionary<string, MapDeviceSettings> placementSettings = new();
    private MapDeviceDefinition currentDevice;

    public event System.Action PlacementChanged;

    public MapDeviceDefinition CurrentDevice => currentDevice;
    public MapDeviceSettings CurrentDeviceSettings => currentDevice != null ? placementSettings[currentDevice.Id] : null;
    // 여러 칸짜리 장치를 드래그로 이어 놓으면 서로 겹치므로 한 칸짜리만 연속 배치한다.
    public bool CanPaintContinuously => currentDevice == null || currentDevice.Kind is MapDeviceKind.ToggleBlock or MapDeviceKind.Spike;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning($"중복 ObjectPlacer를 제거합니다: {name}");
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (theme == null)
            Debug.LogError("ObjectPlacer에 맵 그림(MapVisualTheme)이 연결되어 있지 않습니다.", this);
        display = new MapObjectDisplay(theme);
        display.CreateBackdrop(transform);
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
        display?.Dispose();
    }

    private void Update()
    {
        UpdateGhostPosition();
    }

    private void LateUpdate()
    {
        if (!isTerrainDirty) return;
        // 드래그 한 번에 여러 칸이 바뀌어도 이웃 면은 프레임마다 한 번만 다시 계산한다.
        isTerrainDirty = false;
        display.RefreshTerrainFaces(placedObjects);
    }

    public Sprite GetPaletteIcon(PaletteEntry entry) => display?.RenderIcon(entry);

    public void OnPaletteChanged(string prefabID)
    {
        transformEditor?.ExitDeleteMode();
        currentPrefabID = prefabID;
        if (MapDeviceCatalog.TryGet(prefabID, out currentDevice) && !placementSettings.ContainsKey(prefabID))
            placementSettings[prefabID] = currentDevice.CreateSettings();
        ResetPlacementTransform();
        RecreateGhost();
        PlacementChanged?.Invoke();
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
        isTerrainDirty = true;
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
            GetPlacementScale(entry, isMirrored),
            CurrentDeviceSettings?.Clone());
        RemoveObjectsAt(position, entry, data);
        SpawnDisplayObject(data);
        MapEditorManager.instance?.AddObject(data);
        if (currentDevice?.Kind == MapDeviceKind.Checkpoint) AdvanceCheckpointOrder(data.device.order);
    }

    // 체크포인트는 순서가 커야 앞 지점을 대신하므로 놓을 때마다 다음 번호를 준비한다.
    private void AdvanceCheckpointOrder(int placedOrder)
    {
        currentDevice.TryGetRange(MapDeviceParameter.Order, out MapDeviceRange range);
        CurrentDeviceSettings.order = Mathf.Min(placedOrder + 1, range.Maximum);
        RefreshPlacementPreview();
    }

    public void RefreshPlacementPreview()
    {
        bool wasVisible = ghost != null && ghost.activeSelf;
        RecreateGhost();
        SetGhostVisible(wasVisible);
        PlacementChanged?.Invoke();
    }

    // 설정이 바뀌면 크기와 부품 수까지 달라지므로 표시 오브젝트를 새로 만들어 같은 자리에 끼운다.
    public PlacedObjectView RebuildView(PlacedObjectView view)
    {
        int index = placedObjects.IndexOf(view);
        if (index < 0)
        {
            Debug.LogWarning("다시 그릴 화면 오브젝트를 배치 목록에서 찾지 못했습니다.", this);
            return null;
        }

        PlacedObjectData data = view.Data;
        placedObjects.RemoveAt(index);
        Destroy(view.gameObject);
        int countBefore = placedObjects.Count;
        SpawnDisplayObject(data);
        if (placedObjects.Count == countBefore) return null;
        PlacedObjectView rebuilt = placedObjects[countBefore];
        placedObjects.RemoveAt(countBefore);
        placedObjects.Insert(index, rebuilt);
        return rebuilt;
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
            isTerrainDirty = true;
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

        isTerrainDirty = true;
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
        // 장치 표시에는 경로 안내선과 번호가 섞여 있으므로 본체 영역으로만 고른다.
        if (view.Data != null && MapDeviceCatalog.TryGet(view.Data.prefabID, out MapDeviceDefinition device))
        {
            Rect area = MapDeviceCatalog.WorldArea(device, view.Data);
            return new Bounds(area.center, new Vector3(area.width, area.height, 1f));
        }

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

        if (entry.thumbnail == null)
        {
            Debug.LogWarning($"썸네일이 없어 오브젝트를 표시할 수 없습니다. prefabID: {data.prefabID}");
            return;
        }

        GameObject obj = display.Create(entry, data.position?.ToVector3() ?? Vector3.zero, data.rotation, data.scale?.ToVector3() ?? Vector3.one, data.device);
        PlacedObjectView view = obj.AddComponent<PlacedObjectView>();
        view.Initialize(data);
        placedObjects.Add(view);
        isTerrainDirty = true;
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

        if (entry.thumbnail == null) return;

        ghostPrefabID = entry.id;
        isGhostMirrored = isMirrored;
        ghost = display.Create(
            entry,
            GetSnappedWorldPosition(),
            entry.IsPlacementGroupMember ? 0f : previewRotation,
            GetPlacementScale(entry, isMirrored),
            CurrentDeviceSettings);
        ghost.name = "Ghost";

        foreach (var partRenderer in ghost.GetComponentsInChildren<SpriteRenderer>())
        {
            var partColor = partRenderer.color;
            partColor.a *= 0.5f;
            partRenderer.color = partColor;
            partRenderer.sortingOrder += GhostOrderOffset;
        }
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

        // 깃발은 반전해도 그림이 뒤집히지 않으므로 배율만 바꾸지 않고 다시 만든다.
        RecreateGhost();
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
