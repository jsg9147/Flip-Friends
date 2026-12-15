using System;
using System.IO;
using System.Linq;
using FlipFriends.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;
using Writer = QuantumOfficialStageWriter;

internal static class OfficialMapAuthoring
{
    internal const string Folder = "Assets/03_Prefabs/OfficialStages";
    private const string Tiles = "Assets/02_Sprites/TileMap/Tilemap/TilemapSprite_";
    internal enum Brush
    {
        Select, Ground, Up, Down, Through, Erase, Spawn, Goal, Box, Rope, Gimmick
    }

    internal static string[] Paths() => AssetDatabase.FindAssets("t:Prefab", new[] { Folder })
        .Select(AssetDatabase.GUIDToAssetPath).Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path)
            .TryGetComponent<QuantumOfficialStage>(out _)).ToArray();

    internal static QuantumOfficialStage Info(string path) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<QuantumOfficialStage>();

    internal static QuantumOfficialStageAsset Content(string id) =>
        AssetDatabase.LoadAssetAtPath<QuantumOfficialStageAsset>($"{Writer.ContentRoot}/{id}/Stage.asset");

    internal static void CheckIdentity(string id, string path)
    {
        if (!QuantumOfficialStageConverter.IsValidStageId(id) || id.StartsWith("official-demo-", StringComparison.Ordinal))
            throw new InvalidOperationException("본편용 스테이지 ID를 확인하세요.");
        if (Paths().Any(p => p != path && Info(p).StageId == id))
            throw new InvalidOperationException($"{id}를 이미 다른 프리팹이 사용합니다.");
        var existing = Content(id);
        if (existing != null && (path == null || AssetDatabase.GetAssetPath(existing.SourceStagePrefab) != path))
            throw new InvalidOperationException($"{id}의 등록 원본이 다릅니다. 다른 번호를 사용하세요.");
        if (existing == null && (Directory.Exists($"{Writer.ContentRoot}/{id}") || File.Exists($"{Writer.SceneRoot}/{id}.unity")))
            throw new InvalidOperationException($"{id}의 기존 베이크 파일을 확인하세요.");
        var catalog = AssetDatabase.LoadAssetAtPath<QuantumOfficialStageCatalog>(Writer.CatalogPath);
        if (path != null && catalog != null && catalog.Stages.Any(s => s != null &&
            AssetDatabase.GetAssetPath(s.SourceStagePrefab) == path && s.StageId != id))
            throw new InvalidOperationException("등록한 맵의 ID는 변경할 수 없습니다. 새 번호로 복사하세요.");
    }

    internal static string Create(int number, string title, string template)
    {
        if (number < 1 || string.IsNullOrWhiteSpace(title)) throw new InvalidOperationException("양의 번호와 맵 이름을 입력하세요.");
        string id = $"official-stage-{number}";
        string path = $"{Folder}/Official Stage {number}.prefab";
        CheckIdentity(id, null);
        if (File.Exists(path)) throw new InvalidOperationException($"이미 존재합니다. {path}");

        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = template == null ? Starter(scene) :
                (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(template), scene);
            root.name = Path.GetFileNameWithoutExtension(path);
            var stage = new SerializedObject(root.GetComponent<QuantumOfficialStage>());
            stage.FindProperty("stageId").stringValue = id;
            stage.FindProperty("displayName").stringValue = title.Trim();
            stage.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new IOException($"프리팹 저장 실패 {path}");
            return path;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static GameObject Starter(Scene scene)
    {
        var root = new GameObject("Stage", typeof(Grid), typeof(QuantumOfficialStage));
        SceneManager.MoveGameObjectToScene(root, scene);
        var ground = Child(root.transform, "Ground");
        ground.tag = "Ground";
        ground.layer = LayerMask.NameToLayer("Ground");
        var map = ground.AddComponent<Tilemap>();
        ground.AddComponent<TilemapRenderer>();
        ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        ground.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Outlines;
        ground.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
        var tile = Tile(Brush.Ground);
        for (int x = -8; x < 8; x++) map.SetTile(new Vector3Int(x, -1, 0), tile);
        for (int i = 0; i < 4; i++)
            Child(root.transform, $"Spawn {i + 1}").AddComponent<QuantumStageSpawnPoint>().transform.position = new Vector3(-6.5f + 1.5f * i, 0.6f);
        Child(root.transform, "Goal").AddComponent<QuantumStageGoal>().transform.position = new Vector3(6.5f, 0.5f);
        return root;
    }

    private static GameObject Child(Transform parent, string name)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }

    internal static Tilemap Ground(GameObject root) => root.GetComponentsInChildren<Tilemap>()
        .FirstOrDefault(m => m.CompareTag("Ground") && !m.GetComponent<QuantumStageTerrainToggle>());

    private static TileBase Tile(Brush brush)
    {
        string path = brush switch
        {
            Brush.Up => Folder + "/SlopeUp.asset",
            Brush.Down => Folder + "/SlopeDown.asset",
            Brush.Through => Tiles + "13.asset",
            _ => Tiles + "0.asset"
        };
        var tile = AssetDatabase.LoadAssetAtPath<TileBase>(path);
        return tile != null ? tile : throw new InvalidOperationException($"타일을 찾을 수 없습니다. {path}");
    }

    internal static Tilemap Through(GameObject root) => root.GetComponentInChildren<QuantumStageOneWay>()?.GetComponent<Tilemap>();

    internal static void Paint(GameObject root, Brush brush, Vector3Int start, Vector3Int end, bool isErase)
    {
        var min = Vector3Int.Min(start, end);
        var size = Vector3Int.Max(start, end) - min + Vector3Int.one;
        long count = (long)size.x * size.y;
        if (count > 4096) throw new InvalidOperationException("한 번에 4096칸까지 그릴 수 있습니다.");
        var tile = isErase ? null : Tile(brush);
        var ground = Ground(root);
        var map = brush == Brush.Through ? Through(root) : ground;
        if (map == null)
        {
            if (isErase) return;
            var obj = Child(ground.transform.parent, "OneWay");
            obj.transform.localPosition = ground.transform.localPosition;
            obj.tag = "Through";
            obj.layer = LayerMask.NameToLayer("Through");
            map = obj.AddComponent<Tilemap>();
            obj.AddComponent<TilemapRenderer>();
            obj.AddComponent<TilemapCollider2D>().isTrigger = true;
            obj.AddComponent<QuantumStageOneWay>();
            Undo.RegisterCreatedObjectUndo(obj, "일방통행 만들기");
        }
        Undo.RegisterCompleteObjectUndo(map, "공식맵 타일 편집");
        map.SetTilesBlock(new BoundsInt(min, size), Enumerable.Repeat(tile, (int)count).ToArray());
        map.CompressBounds();
        if (brush == Brush.Through && map.GetUsedTilesCount() == 0 && map.name == "OneWay" &&
            map.transform.childCount == 0 && map.GetComponents<Component>().Length == 5)
            Undo.DestroyObjectImmediate(map.gameObject);
    }

    internal static GameObject Place(GameObject root, Brush brush, Vector3 point, GameObject gimmick = null)
    {
        if (brush == Brush.Gimmick) return OfficialGimmickPalette.Place(root, gimmick, point);
        if (brush == Brush.Spawn && root.GetComponentsInChildren<QuantumStageSpawnPoint>().Length >= 4)
            throw new InvalidOperationException("시작점은 4개까지입니다. 기존 시작점을 선택해 옮기세요.");
        var type = brush switch
        {
            Brush.Spawn => typeof(QuantumStageSpawnPoint),
            Brush.Box => typeof(QuantumStageBox),
            Brush.Rope => typeof(QuantumStageRope),
            Brush.Goal => typeof(QuantumStageGoal),
            _ => throw new ArgumentOutOfRangeException(nameof(brush))
        };
        var obj = Child(root.transform, GameObjectUtility.GetUniqueNameForSibling(root.transform, brush.ToString()));
        obj.transform.position = point;
        obj.AddComponent(type);
        Undo.RegisterCreatedObjectUndo(obj, "공식맵 배치");
        return obj;
    }

    internal static string Validate(GameObject root)
    {
        // 작성기가 Tilemap 경계를 압축하므로 사용자의 편집본 대신 사본을 검사한다.
        var scene = EditorSceneManager.NewPreviewScene();
        var terrain = ScriptableObject.CreateInstance<QuantumMapTerrain>();
        var devices = ScriptableObject.CreateInstance<QuantumMapDevices>();
        try
        {
            var copy = (GameObject)Object.Instantiate(root, scene);
            Physics2D.SyncTransforms();
            var read = Writer.Read(copy);
            terrain.Configure(read.Terrain, read.TerrainBounds, read.TerrainSignature);
            devices.Configure(read.Devices);
            return QuantumOfficialStageConverter.Convert(read.Data, terrain, read.Devices.Length > 0 ? devices : null).ContentHash;
        }
        finally
        {
            Object.DestroyImmediate(terrain);
            Object.DestroyImmediate(devices);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
