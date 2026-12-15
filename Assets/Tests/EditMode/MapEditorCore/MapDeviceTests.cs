using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class MapDeviceTests
{
    private const string SpawnId = "essential.player_spawn";
    private const string FinishId = "essential.finish";
    private const string GroundId = "terrain.ground.basic";
    private const string PlatformId = "device.platform.moving";
    private const string BlockId = "device.toggle.block";
    private const string ButtonId = "device.toggle.button";
    private const string ConveyorId = "device.conveyor";
    private const string DoorId = "device.door";
    private const string PadId = "device.pad.player";

    private GameObject groundPrefab;

    [SetUp]
    public void SetUp()
    {
        groundPrefab = new GameObject("Ground");
        groundPrefab.AddComponent<BoxCollider2D>().size = Vector2.one;
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(groundPrefab);

    [TestCase(false)]
    [TestCase(true)]
    public void Serialize_장치가없는맵에는장치필드를적지않는다(bool prettyPrint)
    {
        MapData map = CreateMap();
        map.mapName = "x\",\"device\":{\"length\":0}";

        string json = MapDataJson.Serialize(map, prettyPrint);

        Assert.That(json, Does.Not.Contain("\"device\""));
        Assert.That(JsonUtility.FromJson<MapData>(json).mapName, Is.EqualTo(map.mapName));
    }

    // 장치 필드를 넣기 전 형식의 글자가 그대로 나와야 완료 기록과 온라인 합의 해시가 유지된다.
    [Test]
    public void Serialize_장치이전형식의글자를그대로유지한다()
    {
        const string legacy = "{\"mapId\":\"0123456789abcdef0123456789abcdef\",\"mapName\":\"a\",\"authorName\":\"b\",\"version\":\"2.2\"," +
            "\"minimumPlayersToClear\":1,\"objects\":[{\"prefabID\":\"terrain.ground.basic\",\"position\":{\"x\":1.0,\"y\":2.0,\"z\":0.0}," +
            "\"rotation\":0.0,\"scale\":{\"x\":1.0,\"y\":1.0,\"z\":1.0}}]}";

        Assert.That(MapDataJson.Serialize(JsonUtility.FromJson<MapData>(legacy)), Is.EqualTo(legacy));
    }

    [Test]
    public void Serialize_장치설정은왕복한다()
    {
        MapData map = CreateMap(Device(PlatformId, 3, 5, (MapDeviceParameter.Distance, 7), (MapDeviceParameter.Direction, MapDeviceCatalog.DirectionUp)));

        MapData restored = JsonUtility.FromJson<MapData>(MapDataJson.Serialize(map));

        Assert.That(restored.objects.Last().device.distance, Is.EqualTo(7));
        Assert.That(restored.objects.Last().device.direction, Is.EqualTo(MapDeviceCatalog.DirectionUp));
    }

    [Test]
    public void Definitions_기본값은모두허용범위안이다()
    {
        foreach (MapDeviceDefinition definition in MapDeviceCatalog.Definitions)
        {
            Assert.That(definition.HasValidSettings(definition.CreateSettings()), Is.True, definition.Id);
            Assert.That(definition.HasValidSettings(null), Is.True, definition.Id);
        }
    }

    [Test]
    public void Validate_완성된장치묶음은통과한다()
    {
        MapData map = CreateMap(
            Device(PlatformId, 3, 5), Device(BlockId, 0, 8), Device(ButtonId, 4, 9), Device(ConveyorId, 0, 12),
            Device(DoorId, -5, 5), Device(PadId, -8, 5));

        Assert.That(Messages(map), Is.Empty);
    }

    [TestCase(BlockId, "전환 버튼이 없습니다")]
    [TestCase(ButtonId, "블록이나 벨트가 없습니다")]
    [TestCase(DoorId, "감지판이 없습니다")]
    [TestCase(PadId, "문이 없습니다")]
    public void Validate_연결대상이없으면오류다(string id, string expected) =>
        Assert.That(Messages(CreateMap(Device(id, 4, 6))).Single(), Does.Contain(expected));

    [Test]
    public void Validate_연결번호가다르면서로연결되지않는다()
    {
        MapData map = CreateMap(Device(DoorId, -5, 5, (MapDeviceParameter.Link, 2)), Device(PadId, -8, 5, (MapDeviceParameter.Link, 3)));

        Assert.That(Messages(map).Count, Is.EqualTo(2));
    }

    [Test]
    public void Validate_같은번호의문이둘이면오류다()
    {
        MapData map = CreateMap(Device(DoorId, -5, 5), Device(DoorId, -3, 5), Device(PadId, -8, 5));

        Assert.That(Messages(map).Single(), Does.Contain("하나만"));
    }

    [Test]
    public void Validate_고정벨트는버튼없이도된다() =>
        Assert.That(Messages(CreateMap(Device(ConveyorId, 0, 12))), Is.Empty);

    [Test]
    public void Validate_범위밖설정과쓰지않는설정은오류다()
    {
        Assert.That(Messages(CreateMap(Device(PlatformId, 3, 5, (MapDeviceParameter.Length, 99)))).Single(), Does.Contain("허용 범위"));
        Assert.That(Messages(CreateMap(Device(PlatformId, 3, 5, (MapDeviceParameter.Link, 1)))).Single(), Does.Contain("허용 범위"));
    }

    [TestCase("obstacle.cannon", 90f, true)]
    [TestCase("obstacle.cannon", 45f, false)]
    [TestCase(PlatformId, 90f, false)]
    public void Validate_회전은지원하는장치만90도단위다(string id, float rotation, bool isValid)
    {
        PlacedObjectData device = Device(id, 3, 5);
        device.rotation = rotation;

        Assert.That(Messages(CreateMap(device)).Count == 0, Is.EqualTo(isValid));
    }

    [Test]
    public void Validate_이동경로가지형에막히면오류다()
    {
        MapData map = CreateMap(Device(PlatformId, 0, 5), Place(GroundId, 5, 5));

        Assert.That(Messages(map).Single(), Does.Contain("이동 경로"));
    }

    [Test]
    public void Validate_경로끝에맞닿은지형은허용한다()
    {
        // 폭 3칸이 오른쪽으로 4칸 움직이면 6번 칸까지 쓴다.
        Assert.That(Messages(CreateMap(Device(PlatformId, 0, 5), Place(GroundId, 7, 5))), Is.Empty);
    }

    [Test]
    public void Validate_고체장치가지형이나시작점과겹치면오류다()
    {
        Assert.That(Messages(CreateMap(Device(ConveyorId, 0, 5), Place(GroundId, 3, 5))).Single(), Does.Contain("겹칩니다"));
        Assert.That(Messages(CreateMap(Device(ConveyorId, -1, 0))).Any(message => message.Contains(SpawnId)), Is.True);
    }

    [Test]
    public void MergeToggleBlocks_나란한같은블록만합친다()
    {
        var blocks = new List<PlacedObjectData>
        {
            Device(BlockId, 2, 0), Device(BlockId, 0, 0), Device(BlockId, 1, 0), Device(BlockId, 4, 0),
            Device(BlockId, 3, 0, (MapDeviceParameter.State, MapDeviceCatalog.StateOff)), Device(BlockId, 0, 1)
        };

        List<MapDeviceCatalog.ToggleRun> runs = MapDeviceCatalog.MergeToggleBlocks(blocks);

        Assert.That(runs.Select(run => run.Length), Is.EquivalentTo(new[] { 3, 1, 1, 1 }));
        Assert.That(runs.Single(run => run.Length == 3).Start, Is.EqualTo(Vector2Int.zero));
    }

    private List<string> Messages(MapData map) =>
        new MapDataValidator(new FakePalette(groundPrefab)).Validate(map).Issues.Select(issue => issue.Message).ToList();

    private static MapData CreateMap(params PlacedObjectData[] objects)
    {
        var map = new MapData("테스트 맵", "테스터");
        map.objects.Add(Place(SpawnId, 0, 0));
        map.objects.Add(Place(FinishId, 20, 0));
        map.objects.AddRange(objects);
        return map;
    }

    private static PlacedObjectData Place(string id, float x, float y) => new(id, new Vector3(x, y, 0f), 0f, Vector3.one);

    private static PlacedObjectData Device(string id, float x, float y, params (MapDeviceParameter Parameter, int Value)[] values)
    {
        PlacedObjectData data = Place(id, x, y);
        MapDeviceCatalog.TryGet(id, out MapDeviceDefinition definition);
        data.device = definition.CreateSettings();
        foreach ((MapDeviceParameter parameter, int value) in values) data.device[parameter] = value;
        return data;
    }

    private sealed class FakePalette : IMapPaletteLookup
    {
        private readonly GameObject groundPrefab;

        public FakePalette(GameObject groundPrefab) => this.groundPrefab = groundPrefab;

        public MapValidationSettings ValidationSettings { get; } = new();

        public bool TryGetEntry(string prefabID, out PaletteEntry entry)
        {
            entry = new PaletteEntry
            {
                id = prefabID,
                prefab = prefabID == GroundId ? groundPrefab : null,
                validationRule = new MapObjectValidationRule { disallowPositionOverlap = false }
            };
            return true;
        }
    }
}
