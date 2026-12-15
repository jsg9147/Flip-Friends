using System;
using System.Collections.Generic;
using UnityEngine;

// 장치 설정·연결·겹침 검사. 편집 중에 바로 알 수 있는 문제는 테스트 플레이 변환까지 미루지 않고 여기서 알린다.
internal sealed class MapDeviceValidator
{
    private const float Tolerance = 0.001f;
    private const string PlayerSpawnId = "essential.player_spawn";
    private const string BoxId = "interactive.box";
    private const string GroundId = "terrain.ground.basic";
    private const string PiecePrefix = "terrain.piece.";
    private static readonly Vector2 PlayerSize = new(0.8f, 1f);
    private static readonly Vector2 BoxSize = new(0.9f, 0.9f);

    private readonly struct Item
    {
        public readonly int Index;
        public readonly PlacedObjectData Data;
        public readonly MapDeviceDefinition Definition;
        public readonly Rect Area;

        public Item(int index, PlacedObjectData data, MapDeviceDefinition definition, Rect area)
        {
            Index = index;
            Data = data;
            Definition = definition;
            Area = area;
        }
    }

    private readonly IMapPaletteLookup palette;
    private readonly List<MapValidationIssue> issues;

    public MapDeviceValidator(IMapPaletteLookup palette, List<MapValidationIssue> issues)
    {
        this.palette = palette;
        this.issues = issues;
    }

    public void Validate(List<PlacedObjectData> objects)
    {
        var devices = new List<Item>();
        for (int index = 0; index < objects.Count; index++)
        {
            PlacedObjectData data = objects[index];
            if (data == null) continue;
            if (!MapDeviceCatalog.TryGet(data.prefabID, out MapDeviceDefinition definition)) continue;
            if (!HasValidTransform(data, definition))
            {
                AddError($"오브젝트 #{index + 1}: 장치는 칸 중심에 원본 크기로 놓고 90도 단위로만 돌릴 수 있습니다.", data.prefabID, index);
                continue;
            }

            if (!definition.HasValidSettings(data.device))
            {
                AddError($"오브젝트 #{index + 1}: 장치 설정값이 허용 범위를 벗어났습니다.", data.prefabID, index);
                continue;
            }

            devices.Add(new Item(index, data, definition, MapDeviceCatalog.WorldArea(definition, data)));
        }

        if (devices.Count == 0) return;
        ValidateLinks(devices);
        ValidateCounts(objects, devices);
        ValidateSpace(objects, devices);
    }

    private static bool HasValidTransform(PlacedObjectData data, MapDeviceDefinition definition)
    {
        if (data.position == null || data.scale == null || !float.IsFinite(data.rotation)) return false;
        Vector3 position = data.position.ToVector3();
        if (!float.IsFinite(position.x) || !float.IsFinite(position.y)) return false;
        float turns = data.rotation / 90f;
        bool hasValidRotation = definition.IsRotatable ? Mathf.Abs(turns - Mathf.Round(turns)) < Tolerance : data.rotation == 0f;
        return hasValidRotation && data.scale.ToVector3() == Vector3.one &&
               Mathf.Abs(position.x - Mathf.Round(position.x)) < Tolerance &&
               Mathf.Abs(position.y - Mathf.Round(position.y)) < Tolerance;
    }

    private void ValidateLinks(List<Item> devices)
    {
        for (int link = 1; link <= MapDeviceCatalog.MaximumLink; link++)
        {
            Item? block = null, button = null, door = null, pad = null;
            int doorCount = 0;
            foreach (Item item in devices)
            {
                if (item.Definition.Value(item.Data.device, MapDeviceParameter.Link) != link) continue;
                switch (item.Definition.Kind)
                {
                    case MapDeviceKind.ToggleBlock:
                    case MapDeviceKind.Conveyor: block ??= item; break;
                    case MapDeviceKind.ToggleButton: button ??= item; break;
                    case MapDeviceKind.Door: door ??= item; doorCount++; break;
                    case MapDeviceKind.PlayerPad:
                    case MapDeviceKind.CratePad: pad ??= item; break;
                }
            }

            if (block.HasValue && !button.HasValue)
                AddLinkError($"연결 {link}번: 블록이나 벨트를 바꿀 전환 버튼이 없습니다.", block.Value);
            if (button.HasValue && !block.HasValue)
                AddLinkError($"연결 {link}번: 전환 버튼으로 바꿀 블록이나 벨트가 없습니다.", button.Value);
            if (door.HasValue && !pad.HasValue)
                AddLinkError($"연결 {link}번: 문을 열 감지판이 없습니다.", door.Value);
            if (pad.HasValue && !door.HasValue)
                AddLinkError($"연결 {link}번: 감지판으로 열 문이 없습니다.", pad.Value);
            if (doorCount > 1)
                AddLinkError($"연결 {link}번: 문은 번호마다 하나만 놓을 수 있습니다.", door.Value);
        }
    }

    private void ValidateCounts(List<PlacedObjectData> objects, List<Item> devices)
    {
        int motions = MapDeviceCatalog.MergeToggleBlocks(objects).Count;
        int switches = 0;
        int checkpoints = 0;
        foreach (Item item in devices)
        {
            switch (item.Definition.Kind)
            {
                case MapDeviceKind.MovingPlatform:
                case MapDeviceKind.FallingPlatform:
                case MapDeviceKind.Conveyor:
                case MapDeviceKind.Door:
                case MapDeviceKind.MovingSpike: motions++; break;
                case MapDeviceKind.ToggleButton:
                case MapDeviceKind.PlayerPad:
                case MapDeviceKind.CratePad: switches++; break;
                case MapDeviceKind.Checkpoint: checkpoints++; break;
            }
        }

        if (motions > MapDeviceCatalog.MaximumMotions)
            AddError($"움직이거나 바뀌는 장치는 최대 {MapDeviceCatalog.MaximumMotions}개입니다. 현재 {motions}개입니다.", null, -1);
        if (switches > MapDeviceCatalog.MaximumSwitches)
            AddError($"버튼과 감지판은 최대 {MapDeviceCatalog.MaximumSwitches}개입니다. 현재 {switches}개입니다.", null, -1);
        if (checkpoints > MapDeviceCatalog.MaximumCheckpoints)
            AddError($"체크포인트는 최대 {MapDeviceCatalog.MaximumCheckpoints}개입니다. 현재 {checkpoints}개입니다.", null, -1);
    }

    private void ValidateSpace(List<PlacedObjectData> objects, List<Item> devices)
    {
        var fixedSolids = new List<Item>();
        var occupants = new List<Item>();
        for (int index = 0; index < objects.Count; index++)
        {
            PlacedObjectData data = objects[index];
            if (data?.position == null) continue;
            if (data.prefabID == PlayerSpawnId) occupants.Add(new Item(index, data, null, CenteredArea(data, PlayerSize)));
            else if (data.prefabID == BoxId) occupants.Add(new Item(index, data, null, CenteredArea(data, BoxSize)));
            else if (TryGetTerrainArea(data, out Rect terrain)) fixedSolids.Add(new Item(index, data, null, terrain));
        }

        for (int first = 0; first < devices.Count; first++)
        {
            Item device = devices[first];
            // 체크포인트에서는 플레이어가 되살아나므로 몸이 들어갈 자리가 비어 있어야 한다.
            bool isCheckpoint = device.Definition.Kind == MapDeviceKind.Checkpoint;
            if (!device.Definition.IsSolid && !isCheckpoint) continue;
            Rect area = isCheckpoint ? CenteredArea(device.Data, PlayerSize) : device.Area;

            foreach (Item solid in fixedSolids)
                if (Overlaps(area, solid.Area)) AddOverlap(device, solid);
            if (device.Definition.IsSolid)
                foreach (Item occupant in occupants)
                    if (Overlaps(area, occupant.Area)) AddOverlap(device, occupant);
            for (int second = 0; second < devices.Count; second++)
            {
                Item other = devices[second];
                if (second == first || !other.Definition.IsSolid || device.Definition.IsSolid && second < first) continue;
                if (Overlaps(area, other.Area)) AddOverlap(device, other);
            }

            if (device.Definition.IsTravellingSolid) ValidateTravel(device, fixedSolids, devices);
        }
    }

    private void ValidateTravel(Item device, List<Item> fixedSolids, List<Item> devices)
    {
        Rect path = MapDeviceCatalog.SweptArea(device.Definition, device.Data);
        foreach (Item solid in fixedSolids)
            if (Blocks(solid)) return;
        foreach (Item other in devices)
            if (other.Index != device.Index && other.Definition.IsSolid && !other.Definition.IsTravellingSolid &&
                other.Definition.Kind != MapDeviceKind.FallingPlatform && Blocks(other)) return;

        bool Blocks(Item solid)
        {
            if (!Overlaps(path, solid.Area) || Overlaps(device.Area, solid.Area)) return false;
            AddError($"오브젝트 #{device.Index + 1} ({device.Data.prefabID})의 이동 경로를 " +
                     $"#{solid.Index + 1} ({solid.Data.prefabID})이 막고 있습니다.", device.Data.prefabID, device.Index);
            return true;
        }
    }

    // 경사 지형은 윤곽을 합친 뒤에만 정확한 모양을 알 수 있어 Quantum 변환 단계에서 검사한다.
    private bool TryGetTerrainArea(PlacedObjectData data, out Rect area)
    {
        area = default;
        bool isBoxTerrain = data.prefabID == GroundId || data.prefabID?.StartsWith(PiecePrefix, StringComparison.Ordinal) == true;
        if (!isBoxTerrain || !palette.TryGetEntry(data.prefabID, out PaletteEntry entry) || entry.prefab == null ||
            !entry.prefab.TryGetComponent(out BoxCollider2D box)) return false;

        Vector3 scale = data.scale?.ToVector3() ?? Vector3.one;
        Quaternion rotation = Quaternion.Euler(0f, 0f, data.rotation);
        Vector2 center = data.position.ToVector3() + rotation * Vector3.Scale(box.offset, scale);
        Vector2 size = rotation * Vector3.Scale(box.size, scale);
        size = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
        area = new Rect(center - size * 0.5f, size);
        return true;
    }

    private static Rect CenteredArea(PlacedObjectData data, Vector2 size) =>
        new((Vector2)data.position.ToVector3() - size * 0.5f, size);

    private static bool Overlaps(Rect first, Rect second) =>
        first.xMin < second.xMax - Tolerance && second.xMin < first.xMax - Tolerance &&
        first.yMin < second.yMax - Tolerance && second.yMin < first.yMax - Tolerance;

    private void AddOverlap(Item first, Item second) =>
        AddError($"오브젝트 #{first.Index + 1} ({first.Data.prefabID})과 " +
                 $"#{second.Index + 1} ({second.Data.prefabID})의 위치가 겹칩니다.", first.Data.prefabID, first.Index);

    private void AddLinkError(string message, Item item) => AddError(message, item.Data.prefabID, item.Index);

    private void AddError(string message, string prefabId, int index) =>
        issues.Add(new MapValidationIssue(MapValidationSeverity.Error, message, prefabId, index));
}
