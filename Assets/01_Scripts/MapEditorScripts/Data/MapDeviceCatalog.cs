using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MapDeviceKind
{
    MovingPlatform,
    FallingPlatform,
    ToggleBlock,
    ToggleButton,
    Conveyor,
    Door,
    PlayerPad,
    CratePad,
    Cannon,
    Spike,
    MovingSpike,
    Bounce,
    Checkpoint
}

public readonly struct MapDeviceRange
{
    public readonly MapDeviceParameter Parameter;
    public readonly int Minimum;
    public readonly int Maximum;
    public readonly int Default;

    public MapDeviceRange(MapDeviceParameter parameter, int minimum, int maximum, int defaultValue)
    {
        Parameter = parameter;
        Minimum = minimum;
        Maximum = maximum;
        Default = defaultValue;
    }
}

public sealed class MapDeviceDefinition
{
    public string Id { get; }
    public MapDeviceKind Kind { get; }
    public IReadOnlyList<MapDeviceRange> Ranges { get; }

    public MapDeviceDefinition(string id, MapDeviceKind kind, params MapDeviceRange[] ranges)
    {
        Id = id;
        Kind = kind;
        Ranges = ranges;
    }

    // 90도 회전으로 방향을 정하는 장치. 나머지는 방향 설정값을 쓰거나 방향이 없다.
    public bool IsRotatable => Kind is MapDeviceKind.Cannon or MapDeviceKind.Spike;

    // 이동하는 구간을 다른 고체가 막으면 안 되는 장치.
    public bool IsTravellingSolid => Kind == MapDeviceKind.MovingPlatform;

    public bool IsSolid => Kind is MapDeviceKind.MovingPlatform or MapDeviceKind.FallingPlatform or
        MapDeviceKind.ToggleBlock or MapDeviceKind.ToggleButton or MapDeviceKind.Conveyor or MapDeviceKind.Door;

    public bool TryGetRange(MapDeviceParameter parameter, out MapDeviceRange range)
    {
        foreach (MapDeviceRange candidate in Ranges)
        {
            if (candidate.Parameter != parameter) continue;
            range = candidate;
            return true;
        }

        range = default;
        return false;
    }

    public int Value(MapDeviceSettings settings, MapDeviceParameter parameter)
    {
        if (!TryGetRange(parameter, out MapDeviceRange range)) return 0;
        int stored = settings?[parameter] ?? 0;
        return stored == 0 ? range.Default : stored;
    }

    // 기본값이 나중에 바뀌어도 이미 만든 맵이 달라지지 않도록 배치할 때 값을 모두 적어 둔다.
    public MapDeviceSettings CreateSettings()
    {
        var settings = new MapDeviceSettings();
        foreach (MapDeviceRange range in Ranges) settings[range.Parameter] = range.Default;
        return settings;
    }

    public bool HasValidSettings(MapDeviceSettings settings)
    {
        if (settings == null) return true;
        foreach (MapDeviceParameter parameter in MapDeviceCatalog.Parameters)
        {
            int stored = settings[parameter];
            if (stored == 0) continue;
            if (!TryGetRange(parameter, out MapDeviceRange range) || stored < range.Minimum || stored > range.Maximum)
                return false;
        }

        return true;
    }

    // 배치 칸 중심을 원점으로 한 판정 영역. 길이가 있는 장치는 배치 칸에서 오른쪽(문은 위쪽)으로 늘어난다.
    public Rect GetArea(MapDeviceSettings settings)
    {
        int length = Mathf.Max(1, Value(settings, MapDeviceParameter.Length));
        return Kind switch
        {
            MapDeviceKind.MovingPlatform => new Rect(-0.5f, 0.5f - MapDeviceCatalog.PlatformThickness, length, MapDeviceCatalog.PlatformThickness),
            MapDeviceKind.FallingPlatform => new Rect(-0.5f, 0.5f - MapDeviceCatalog.FallingThickness, length, MapDeviceCatalog.FallingThickness),
            MapDeviceKind.Conveyor => new Rect(-0.5f, -0.5f, length, 1f),
            MapDeviceKind.Door => new Rect(-0.5f, -0.5f, 1f, length),
            MapDeviceKind.PlayerPad or MapDeviceKind.CratePad => new Rect(
                -MapDeviceCatalog.PadSize.x * 0.5f, -0.5f, MapDeviceCatalog.PadSize.x, MapDeviceCatalog.PadSize.y),
            MapDeviceKind.Bounce => new Rect(-0.5f, -0.5f, MapDeviceCatalog.BounceRadius * 2f, MapDeviceCatalog.BounceRadius * 2f),
            _ => new Rect(-0.5f, -0.5f, 1f, 1f)
        };
    }

    public Vector2 GetTravel(MapDeviceSettings settings)
    {
        if (Kind != MapDeviceKind.MovingPlatform && Kind != MapDeviceKind.MovingSpike) return Vector2.zero;
        return MapDeviceCatalog.DirectionVector(Value(settings, MapDeviceParameter.Direction)) *
               Value(settings, MapDeviceParameter.Distance);
    }
}

// 게임 내 맵 에디터가 지원하는 장치와 설정 범위. 판정 크기는 프리팹이 아니라 여기서 정해 모든 참가자가 같은 값을 쓴다.
public static class MapDeviceCatalog
{
    public const int DirectionRight = 1;
    public const int DirectionLeft = 2;
    public const int DirectionUp = 3;
    public const int DirectionDown = 4;
    public const int StateOn = 1;
    public const int StateOff = 2;
    public const int MaximumLink = 9;
    public const int MaximumMotions = 64;
    public const int MaximumSwitches = 64;
    public const int MaximumCheckpoints = 32;
    public const float PlatformThickness = 0.5f;
    public const float FallingThickness = 0.2f;
    public const float BounceRadius = 1f;
    public static readonly Vector2 PadSize = new(0.8f, 0.25f);

    public static readonly MapDeviceParameter[] Parameters =
        (MapDeviceParameter[])Enum.GetValues(typeof(MapDeviceParameter));

    public static readonly IReadOnlyList<MapDeviceDefinition> Definitions = new[]
    {
        new MapDeviceDefinition("device.platform.moving", MapDeviceKind.MovingPlatform,
            new MapDeviceRange(MapDeviceParameter.Length, 1, 8, 3), new MapDeviceRange(MapDeviceParameter.Direction, 1, 4, DirectionRight),
            new MapDeviceRange(MapDeviceParameter.Distance, 1, 20, 4), new MapDeviceRange(MapDeviceParameter.Speed, 1, 10, 2)),
        new MapDeviceDefinition("device.platform.falling", MapDeviceKind.FallingPlatform,
            new MapDeviceRange(MapDeviceParameter.Length, 1, 8, 3)),
        new MapDeviceDefinition("device.toggle.block", MapDeviceKind.ToggleBlock,
            new MapDeviceRange(MapDeviceParameter.Link, 1, MaximumLink, 1), new MapDeviceRange(MapDeviceParameter.State, 1, 2, StateOn)),
        new MapDeviceDefinition("device.toggle.button", MapDeviceKind.ToggleButton,
            new MapDeviceRange(MapDeviceParameter.Link, 1, MaximumLink, 1)),
        // 연결 0은 버튼으로 바뀌지 않는 고정 벨트다.
        new MapDeviceDefinition("device.conveyor", MapDeviceKind.Conveyor,
            new MapDeviceRange(MapDeviceParameter.Length, 1, 12, 4), new MapDeviceRange(MapDeviceParameter.Direction, 1, 2, DirectionRight),
            new MapDeviceRange(MapDeviceParameter.Link, 0, MaximumLink, 0)),
        new MapDeviceDefinition("device.door", MapDeviceKind.Door,
            new MapDeviceRange(MapDeviceParameter.Length, 1, 8, 3), new MapDeviceRange(MapDeviceParameter.Link, 1, MaximumLink, 1)),
        new MapDeviceDefinition("device.pad.player", MapDeviceKind.PlayerPad,
            new MapDeviceRange(MapDeviceParameter.Link, 1, MaximumLink, 1)),
        new MapDeviceDefinition("device.pad.crate", MapDeviceKind.CratePad,
            new MapDeviceRange(MapDeviceParameter.Link, 1, MaximumLink, 1)),
        // 발사 간격은 0.5초 단위다.
        new MapDeviceDefinition("obstacle.cannon", MapDeviceKind.Cannon,
            new MapDeviceRange(MapDeviceParameter.Interval, 1, 20, 4), new MapDeviceRange(MapDeviceParameter.Distance, 2, 40, 20),
            new MapDeviceRange(MapDeviceParameter.Speed, 2, 20, 10)),
        new MapDeviceDefinition("device.spike", MapDeviceKind.Spike),
        new MapDeviceDefinition("device.spike.moving", MapDeviceKind.MovingSpike,
            new MapDeviceRange(MapDeviceParameter.Direction, 1, 4, DirectionUp), new MapDeviceRange(MapDeviceParameter.Distance, 1, 20, 3),
            new MapDeviceRange(MapDeviceParameter.Speed, 1, 10, 2)),
        new MapDeviceDefinition("device.bounce", MapDeviceKind.Bounce),
        new MapDeviceDefinition("device.checkpoint", MapDeviceKind.Checkpoint,
            new MapDeviceRange(MapDeviceParameter.Order, 1, MaximumCheckpoints, 1))
    };

    private static readonly Dictionary<string, MapDeviceDefinition> definitionsById =
        Definitions.ToDictionary(definition => definition.Id, StringComparer.Ordinal);

    public static bool IsDevice(string id) => id != null && definitionsById.ContainsKey(id);

    public static bool TryGet(string id, out MapDeviceDefinition definition)
    {
        definition = null;
        return id != null && definitionsById.TryGetValue(id, out definition);
    }

    public static Vector2 DirectionVector(int direction) => direction switch
    {
        DirectionLeft => Vector2.left,
        DirectionUp => Vector2.up,
        DirectionDown => Vector2.down,
        _ => Vector2.right
    };

    public static Rect WorldArea(MapDeviceDefinition definition, PlacedObjectData data)
    {
        Rect area = definition.GetArea(data.device);
        area.position += (Vector2)data.position.ToVector3();
        return area;
    }

    // 장치가 직선으로만 움직이므로 시작과 끝을 감싼 사각형이 곧 지나가는 전체 영역이다.
    public static Rect SweptArea(MapDeviceDefinition definition, PlacedObjectData data)
    {
        Rect start = WorldArea(definition, data);
        Rect end = start;
        end.position += definition.GetTravel(data.device);
        return Rect.MinMaxRect(Mathf.Min(start.xMin, end.xMin), Mathf.Min(start.yMin, end.yMin),
            Mathf.Max(start.xMax, end.xMax), Mathf.Max(start.yMax, end.yMax));
    }

    public readonly struct ToggleRun
    {
        public readonly Vector2Int Start;
        public readonly int Length;
        public readonly int Link;
        public readonly int State;

        public ToggleRun(Vector2Int start, int length, int link, int state)
        {
            Start = start;
            Length = length;
            Link = link;
            State = state;
        }
    }

    // 전환 블록을 칸마다 하나씩 만들면 금방 상한에 닿으므로 같은 설정으로 나란히 붙은 칸을 한 덩어리로 센다.
    public static List<ToggleRun> MergeToggleBlocks(IEnumerable<PlacedObjectData> objects)
    {
        var cells = new List<(int Link, int State, int Y, int X)>();
        foreach (PlacedObjectData data in objects)
        {
            if (data?.position == null || !TryGet(data.prefabID, out MapDeviceDefinition definition) ||
                definition.Kind != MapDeviceKind.ToggleBlock) continue;
            cells.Add((definition.Value(data.device, MapDeviceParameter.Link), definition.Value(data.device, MapDeviceParameter.State),
                Mathf.RoundToInt(data.position.y), Mathf.RoundToInt(data.position.x)));
        }

        cells.Sort();
        var runs = new List<ToggleRun>();
        for (int first = 0; first < cells.Count;)
        {
            int last = first;
            while (last + 1 < cells.Count && cells[last + 1] == (cells[first].Link, cells[first].State, cells[first].Y, cells[last].X + 1)) last++;
            runs.Add(new ToggleRun(new Vector2Int(cells[first].X, cells[first].Y), last - first + 1, cells[first].Link, cells[first].State));
            first = last + 1;
        }

        return runs;
    }
}
