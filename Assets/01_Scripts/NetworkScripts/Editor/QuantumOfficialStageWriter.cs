using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlipFriends.Maps;
using Quantum;
using Quantum.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// 공식 스테이지 프리팹 하나를 검증·베이크해 Quantum 콘텐츠와 공식 목록 등록까지 만든다.
public static class QuantumOfficialStageWriter
{
    public const string ContentRoot = "Assets/QuantumUser/Resources/OfficialStages";
    public const string SceneRoot = "Assets/00_Scenes/QuantumOfficialStages";
    public const string CatalogPath = "Assets/QuantumUser/Resources/" + QuantumOfficialStageCatalog.ResourceName + ".asset";

    // 체험판 복사본은 본편 목록·빌드와 섞이지 않도록 프리팹 폴더로 구분해 따로 저장한다.
    public const string DemoPrefabRoot = "Assets/03_Prefabs/DemoStages";
    public const string DemoContentRoot = "Assets/QuantumUser/DemoStages";

    private static readonly HashSet<Type> AllowedComponents = new()
    {
        typeof(Transform), typeof(Grid), typeof(Tilemap), typeof(TilemapRenderer), typeof(TilemapCollider2D), typeof(CompositeCollider2D),
        typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(QuantumOfficialStage), typeof(QuantumStageSpawnPoint), typeof(QuantumStageGoal),
        typeof(QuantumStageBox), typeof(QuantumStageRope), typeof(QuantumStageReset), typeof(QuantumStageCheckpoint), typeof(QuantumStageBoxSpawner),
        typeof(QuantumStageTrap), typeof(QuantumStageLauncher), typeof(BoxCollider2D), typeof(PolygonCollider2D), typeof(CircleCollider2D),
        typeof(QuantumStageMotion), typeof(QuantumStageMotionReset),
        typeof(QuantumStageTerrainToggle), typeof(QuantumStageSwitch), typeof(QuantumStageConveyor), typeof(QuantumStageCannon), typeof(QuantumStageOneWay),
    };

    public sealed class ReadResult
    {
        public string DisplayName;
        public QuantumOfficialStageData Data;
        public QuantumTerrainSource[] Terrain;
        public Bounds TerrainBounds;
        public string TerrainSignature;
        public QuantumDeviceSource[] Devices;
    }

    [MenuItem("Tools/Flip Friends/Quantum/선택한 공식 스테이지 변환")]
    private static void WriteSelected()
    {
        var paths = Selection.objects.OfType<GameObject>().Select(AssetDatabase.GetAssetPath).Where(p => p.EndsWith(".prefab")).ToArray();
        if (paths.Length == 0) { Debug.LogWarning("공식 스테이지 프리팹을 Project 창에서 선택하세요."); return; }
        foreach (var path in paths)
        {
            try { var stage = Write(path); Debug.Log($"공식 스테이지 변환 완료: {stage.StageId} 해시={stage.ContentHash}", stage); }
            catch (Exception error) { Debug.LogError($"공식 스테이지 변환 실패: {path}\n{error.Message}", AssetDatabase.LoadAssetAtPath<GameObject>(path)); }
        }
    }

    public static QuantumOfficialStageAsset Write(string prefabPath)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("정지 상태에서만 공식 스테이지를 변환합니다.");
        var read = ReadPrefab(prefabPath);
        bool isDemo = prefabPath.StartsWith(DemoPrefabRoot + "/", StringComparison.Ordinal);
        string id = read.Data.stageId, folder = (isDemo ? DemoContentRoot : ContentRoot) + "/" + id;
        var catalog = LoadOrCreateCatalog(isDemo ? QuantumOfficialStageCatalog.DemoAssetPath : CatalogPath);
        var existing = catalog.Stages.FirstOrDefault(s => s.StageId == id);
        string stagePath = folder + "/Stage.asset";
        if (existing != null && AssetDatabase.GetAssetPath(existing) != stagePath)
            throw new InvalidOperationException($"공식 스테이지 ID {id}가 다른 콘텐츠에 이미 등록되어 있습니다.");
        // 변환 전 검증을 끝내고 나서야 자산을 만든다. 실패한 프리팹이 부분 콘텐츠를 남기지 않게 한다.
        var terrain = ScriptableObject.CreateInstance<QuantumMapTerrain>();
        terrain.Configure(read.Terrain, read.TerrainBounds, read.TerrainSignature);
        var devices = read.Devices.Length == 0 ? null : ScriptableObject.CreateInstance<QuantumMapDevices>();
        devices?.Configure(read.Devices);
        QuantumOfficialStageConverter.Convert(read.Data, terrain, devices);

        Directory.CreateDirectory(folder); Directory.CreateDirectory(SceneRoot);
        terrain = Store(terrain, folder + "/Terrain.asset");
        devices = devices == null ? Remove<QuantumMapDevices>(folder + "/Devices.asset") : Store(devices, folder + "/Devices.asset");
        var map = BakeEmptyMap(folder + "/Map.asset", SceneRoot + "/" + id + ".unity");
        var stage = AssetDatabase.LoadAssetAtPath<QuantumOfficialStageAsset>(stagePath);
        if (stage == null) { stage = ScriptableObject.CreateInstance<QuantumOfficialStageAsset>(); AssetDatabase.CreateAsset(stage, stagePath); }
        stage.Configure(read.DisplayName, read.Data, map, terrain, devices, AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
        EditorUtility.SetDirty(stage);
        if (existing == null) { catalog.Configure(catalog.Stages.Append(stage).ToArray()); EditorUtility.SetDirty(catalog); }
        AssetDatabase.SaveAssets();
        stage.ValidateAndApply(new RuntimeConfig());
        return stage;
    }

    public static ReadResult ReadPrefab(string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) throw new InvalidOperationException($"프리팹이 없습니다: {prefabPath}");
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            // Tilemap 자식만 만들면 Grid 조상이 없어 생성 형상이 달라지므로 프리팹 전체를 인스턴스화한다.
            var instance = UnityEngine.Object.Instantiate(prefab);
            Physics2D.SyncTransforms();
            return Read(instance);
        }
        finally { SceneManager.SetActiveScene(previous); EditorSceneManager.CloseScene(scene, true); }
    }

    public static ReadResult Read(GameObject root)
    {
        var stage = root.GetComponent<QuantumOfficialStage>();
        if (stage == null || root.GetComponentsInChildren<QuantumOfficialStage>(true).Length != 1)
            throw new InvalidOperationException($"{root.name}: 루트에 QuantumOfficialStage가 정확히 하나 있어야 합니다.");
        string id = stage.StageId;
        if (!QuantumOfficialStageConverter.IsValidStageId(id)) throw new InvalidOperationException($"{root.name}: 스테이지 ID '{id}'는 소문자·숫자·하이픈(1~48자)이어야 합니다.");
        if (string.IsNullOrWhiteSpace(stage.DisplayName)) throw new InvalidOperationException($"{id}: 표시 이름이 비어 있습니다.");
        ValidateComponents(root, id);

        var colliders = root.GetComponentsInChildren<Collider2D>(true);
        var grounds = colliders.OfType<TilemapCollider2D>().Where(c => c.CompareTag("Ground") && c.GetComponent<QuantumStageTerrainToggle>() == null).ToArray();
        if (grounds.Length != 1) throw new InvalidOperationException($"{id}: Ground 태그 Tilemap 지형이 정확히 하나 있어야 합니다(현재 {grounds.Length}).");
        var ground = grounds[0];
        var resets = Authoring<QuantumStageReset>(root, id);
        foreach (var collider in colliders)
        {
            bool isGround = collider.transform == ground.transform;
            bool isReset = collider is TilemapCollider2D && collider.GetComponent<QuantumStageReset>() != null;
            bool isBoxOnly = collider is TilemapCollider2D && collider.CompareTag("OnlyObj");
            bool isTrap = collider.GetComponent<QuantumStageTrap>() != null;
            bool isLauncher = collider.GetComponent<QuantumStageLauncher>() != null;
            bool isMotion = collider.GetComponent<QuantumStageMotion>() != null || collider.GetComponent<QuantumStageTerrainToggle>() != null || collider.GetComponent<QuantumStageConveyor>() != null;
            bool isMotionReset = collider.GetComponent<QuantumStageMotionReset>() != null;
            bool isSwitch = collider.GetComponent<QuantumStageSwitch>() != null;
            bool isOneWay = collider.GetComponent<QuantumStageOneWay>() != null;
            if (isOneWay && (!(collider is TilemapCollider2D) || isGround || isReset || isTrap || isLauncher || isMotion || isMotionReset || isSwitch))
                throw new InvalidOperationException($"{id}/{PathOf(collider.transform, root)} 위치={collider.transform.position}: 일방통행은 다른 판정 역할 없는 Tilemap에만 둡니다.");
            if (isSwitch && (isGround || isReset || isTrap || isLauncher || isMotion || isMotionReset))
                throw new InvalidOperationException($"{id}/{PathOf(collider.transform, root)} 위치={collider.transform.position}: 스위치에 다른 판정 역할을 혼합할 수 없습니다.");
            if (isTrap && isLauncher) throw new InvalidOperationException($"{id}/{PathOf(collider.transform, root)}: 트랩과 스프링/바운스는 같은 오브젝트에 둘 수 없습니다.");
            if (isMotion && isMotionReset || isMotionReset && (isTrap || isLauncher) ||
                isMotion && isLauncher && collider.GetComponent<QuantumStageMotion>() == null)
                throw new InvalidOperationException($"{id}/{PathOf(collider.transform, root)} 위치={collider.transform.position}: 지원하지 않는 이동/리셋/발사 장치 조합입니다.");
            if (!isGround && !isReset && !isTrap && !isLauncher && !isMotion && !isMotionReset && !isSwitch && !isOneWay && !isBoxOnly)
                throw new InvalidOperationException($"{id}/{PathOf(collider.transform, root)}: 지원하지 않는 판정입니다. Ground/QuantumStageReset Tilemap, QuantumStageTrap의 Box/Polygon, QuantumStageLauncher의 원/Box/Polygon만 Collider를 둡니다.");
        }
        foreach (var body in root.GetComponentsInChildren<Rigidbody2D>(true))
            if (body.transform != ground.transform && body.GetComponent<QuantumStageReset>() == null &&
                (body.GetComponent<TilemapCollider2D>() == null || body.GetComponent<QuantumStageTerrainToggle>() == null))
                throw new InvalidOperationException($"{id}/{PathOf(body.transform, root)}: Rigidbody2D는 Ground·Reset·전환 Tilemap에만 둘 수 있습니다.");

        var result = new ReadResult { DisplayName = stage.DisplayName, Devices = Array.Empty<QuantumDeviceSource>() };
        string groundId = id + "/" + PathOf(ground.transform, root);
        result.Terrain = QuantumTilemapReader.ReadTerrain(ground, groundId);
        result.TerrainBounds = ground.GetComponent<TilemapRenderer>().bounds;
        result.TerrainSignature = QuantumTilemapReader.TerrainSignature(ground, groundId);

        var boxes = Authoring<QuantumStageBox>(root, id);
        if (!FallBoundary.TryCalculateStageBounds(new[] { root }, out var bounds)) throw new InvalidOperationException($"{id}: 추락 경계를 계산할 렌더러가 없습니다.");
        result.Data = new QuantumOfficialStageData
        {
            stageId = id,
            spawns = Authoring<QuantumStageSpawnPoint>(root, id).Select(s => (Vector2)s.transform.position).ToArray(),
            boxes = boxes.Select(b => (Vector2)b.transform.position).ToArray(),
            goals = Authoring<QuantumStageGoal>(root, id).Select(g => new QuantumStageArea { center = g.transform.position, size = g.Size }).ToArray(),
            ropes = Authoring<QuantumStageRope>(root, id).Select(r => new QuantumStageArea { center = r.transform.position, size = r.Size }).ToArray(),
            boxOnlyTerrain = colliders.OfType<TilemapCollider2D>().Where(c => c.CompareTag("OnlyObj"))
                .SelectMany(c => ReadBoxOnly(c, id + "/" + PathOf(c.transform, root))).ToArray(),
            traps = Authoring<QuantumStageTrap>(root, id).Select(trap => ReadTrap(trap, root, id, trap.KnockbackDirection)).ToArray(),
            launchers = Authoring<QuantumStageLauncher>(root, id).Select(launcher => ReadLauncher(launcher, root, id)).ToArray(),
            motions = Authoring<QuantumStageMotion>(root, id).Select(motion => ReadMotion(motion, root, id))
                .Concat(Authoring<QuantumStageTerrainToggle>(root, id).SelectMany(toggle => ReadToggles(toggle, root, id)))
                .Concat(Authoring<QuantumStageConveyor>(root, id).Where(belt => belt.GetComponent<QuantumStageMotion>() == null)
                    .Select(belt => ReadFixedConveyor(belt, root, id))).ToArray(),
            conveyors = Authoring<QuantumStageConveyor>(root, id).Select(belt => ReadConveyor(belt, root, id)).ToArray(),
            motionResets = Authoring<QuantumStageMotionReset>(root, id).Select(button => ReadMotionReset(button, root, id)).ToArray(),
            switches = Authoring<QuantumStageSwitch>(root, id).Select(button => ReadSwitch(button, root, id)).ToArray(),
            cannons = Authoring<QuantumStageCannon>(root, id).Select(cannon => ReadCannon(cannon, root, id)).ToArray(),
            oneWays = Authoring<QuantumStageOneWay>(root, id).SelectMany(platform => ReadOneWays(platform, root, id)).ToArray(),
            renderBounds = bounds,
        };
        foreach (var motion in result.Data.motions)
        {
            float radius = (motion.renderCenter - motion.origin).magnitude + motion.renderSize.magnitude / 2;
            foreach (var offset in motion.waypoints ?? Array.Empty<Vector2>())
            {
                var center = motion.origin + offset;
                bounds.Encapsulate(new Vector3(center.x - radius, center.y - radius));
                bounds.Encapsulate(new Vector3(center.x + radius, center.y + radius));
            }
        }
        result.Data.renderBounds = bounds;

        var devices = new List<QuantumDeviceSource>();
        foreach (var checkpoint in Authoring<QuantumStageCheckpoint>(root, id))
        {
            var source = SpriteDevice(checkpoint, root, id, allowHidden: true);
            source.kind = 0; source.checkpointId = checkpoint.CheckpointId; source.size = checkpoint.Size; source.destination = checkpoint.transform.position;
            devices.Add(source);
        }
        foreach (var reset in resets) devices.Add(ReadReset(reset, root, id));
        foreach (var spawner in Authoring<QuantumStageBoxSpawner>(root, id))
        {
            string deviceId = id + "/" + PathOf(spawner.transform, root);
            if (spawner.Target == null || !boxes.Contains(spawner.Target) || spawner.Destination == null || !spawner.Destination.IsChildOf(root.transform))
                throw new InvalidOperationException($"{deviceId}: 소환 대상 상자와 목적지는 이 스테이지 안의 QuantumStageBox·Transform이어야 합니다.");
            var source = SpriteDevice(spawner, root, id);
            source.center = spawner.transform.TransformPoint(spawner.TriggerOffset);
            source.kind = 2; source.size = spawner.Size; source.destination = spawner.Destination.position; source.targetBoxHome = spawner.Target.transform.position;
            source.cooldownSeconds = spawner.CooldownSeconds; source.pressedSprite = spawner.PressedSprite;
            devices.Add(source);
        }
        result.Devices = devices.ToArray();
        return result;
    }

    private static QuantumStageArea[] ReadBoxOnly(TilemapCollider2D tile, string id)
    {
        QuantumTilemapReader.ValidatePlane(tile.transform, id);
        if (!tile.enabled || tile.isTrigger || tile.usedByEffector || tile.attachedRigidbody != null ||
            tile.compositeOperation != Collider2D.CompositeOperation.None || !tile.gameObject.activeInHierarchy)
            throw new InvalidOperationException($"{id}: 상자 전용 타일맵은 활성 정적 고체 Tilemap이어야 합니다.");
        return QuantumTilemapReader.ReadRectangles(tile, id);
    }

    private static QuantumMotionSource ReadMotion(QuantumStageMotion motion, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(motion.transform, root);
        var c = motion.GetComponent<BoxCollider2D>();
        var s = motion.Read(id, c != null ? c.size : Vector2.zero);
        bool triggerMotion = motion.GetComponent<QuantumStageTrap>() != null || motion.GetComponent<QuantumStageLauncher>() != null;
        if ((s.kind == 0) == triggerMotion)
            throw new InvalidOperationException($"{id} 위치={s.origin}: 트리거 이동 경로에는 트랩 또는 발사 장치가 필요합니다.");
        if (s.kind == 0 && (motion.GetComponents<Collider2D>().Length != 1 || c == null || !c.enabled ||
            c.isTrigger != s.isOneWay || c.edgeRadius != 0 || c.usedByEffector || c.compositeOperation != Collider2D.CompositeOperation.None))
            throw new InvalidOperationException($"{id} 위치={s.origin}: 발판은 활성 단일 Box·Effector/Composite 없음이어야 하고, 트리거는 일방통행이어야 합니다.");
        if (s.kind == 0) s.origin = motion.transform.TransformPoint(c.offset);
        if (motion.TryGetComponent<QuantumStageConveyor>(out var belt) && ReadConveyorVisuals(belt, root, s)) return s;
        var renderer = GetDeviceRenderer(motion);
        if (renderer == null || renderer.sprite == null || !renderer.enabled) throw new InvalidOperationException($"{id} 위치={s.origin}: 활성 SpriteRenderer 필요");
        s.renderAngle = renderer.transform.eulerAngles.z;
        s.renderCenter = renderer.bounds.center;
        s.renderSize = s.renderAngle == 0 ? renderer.bounds.size : Vector2.Scale(renderer.localBounds.size, AbsScale(renderer.transform));
        s.sprite = renderer.sprite;
        if (motion.TryGetComponent<Animator>(out var animator)) ReadMotionAnimation(animator, s, id);
        return s;
    }

    private static void ReadMotionAnimation(Animator animator, QuantumMotionSource source, string id)
    {
        var controller = animator.runtimeAnimatorController;
        if (controller == null) throw new InvalidOperationException($"{id}: 이동 장치 애니메이션 컨트롤러가 없습니다.");
        if (controller.name == "Fall Platforms")
        {
            var clip = controller.animationClips.SingleOrDefault(candidate => candidate.name == "FallPlatform");
            if (clip == null)
                throw new InvalidOperationException($"{id}: 낙하 발판 경고 애니메이션이 필요합니다.");
            source.warningShake = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("Sprite", typeof(Transform), "m_LocalPosition.x"));
            if (source.warningShake == null || clip.length <= 0)
                throw new InvalidOperationException($"{id}: 낙하 발판의 좌우 흔들림 키가 없습니다.");
            source.warningShakeDuration = clip.length;
            return;
        }
        var loop = controller.animationClips.SingleOrDefault();
        int ticks = loop != null ? Mathf.RoundToInt(loop.length * 60) : 0;
        if (ticks <= 0 || ticks > 600) throw new InvalidOperationException($"{id}: 이동 장치 애니메이션의 주기가 지원 범위를 벗어납니다.");
        if (controller.name == "RotateSprite")
        {
            var binding = AnimationUtility.GetCurveBindings(loop).SingleOrDefault(b => b.path == "" &&
                b.type == typeof(Transform) && b.propertyName.EndsWith("AnglesRaw.z", StringComparison.Ordinal));
            var curve = binding.propertyName != null ? AnimationUtility.GetEditorCurve(loop, binding) : null;
            if (curve == null) throw new InvalidOperationException($"{id}: 경로 트랩의 회전 키가 없습니다.");
            source.rotationProfile = Enumerable.Range(0, ticks).Select(tick => curve.Evaluate(tick / 60f)).ToArray();
            return;
        }
        if (controller.name == "LagerBar_0")
        {
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            var keys = AnimationUtility.GetObjectReferenceCurve(loop, binding);
            if (keys == null || keys.Length == 0 || keys.Any(key => key.value is not Sprite))
                throw new InvalidOperationException($"{id}: 이동 레이저의 스프라이트 키가 없습니다.");
            source.spriteFrames = Enumerable.Range(0, ticks)
                .Select(tick => (Sprite)keys.Last(key => key.time <= tick / 60f + .00001f).value).ToArray();
            return;
        }
        throw new InvalidOperationException($"{id}: 지원하지 않는 이동 장치 애니메이션입니다.");
    }

    // 원본 벨트는 오프셋(1.5,0)인 트리거 Box였지만 플레이어 레이에는 고체였다. 작성 경로는 오프셋0 고체 Box로 판정을 명시한다.
    private static QuantumConveyorSource ReadConveyor(QuantumStageConveyor belt, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(belt.transform, root);
        string at = $"{id} 위치={belt.transform.position}";
        var c = belt.GetComponent<BoxCollider2D>();
        if (belt.GetComponent<QuantumStageTerrainToggle>() != null || belt.GetComponent<QuantumStageTrap>() != null)
            throw new InvalidOperationException($"{at}: 벨트에는 전환 지형·트랩을 함께 둘 수 없습니다.");
        if (c == null || belt.GetComponents<Collider2D>().Length != 1 || !c.enabled || c.isTrigger || c.edgeRadius != 0 || c.usedByEffector || c.compositeOperation != Collider2D.CompositeOperation.None)
            throw new InvalidOperationException($"{at}: 벨트는 활성 단일 고체 Box·Effector/Composite 없음만 지원합니다.");
        var motion = belt.GetComponent<QuantumStageMotion>();
        if (motion != null && motion.Read(id, c.size).kind != 0) throw new InvalidOperationException($"{at}: 이동 벨트의 QuantumStageMotion은 Platform 종류여야 합니다.");
        return belt.Read(id);
    }

    private static QuantumMotionSource ReadFixedConveyor(QuantumStageConveyor belt, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(belt.transform, root);
        var c = belt.GetComponent<BoxCollider2D>();
        if (c == null) throw new InvalidOperationException($"{id}: 벨트에 BoxCollider2D가 필요합니다.");
        var source = new QuantumMotionSource { id = id, kind = 0, origin = belt.transform.TransformPoint(c.offset), size = c.size,
            waypoints = new[] { Vector2.zero, Vector2.zero }, cyclic = true };
        if (ReadConveyorVisuals(belt, root, source)) return source;
        var r = belt.GetComponent<SpriteRenderer>();
        if (r == null || r.sprite == null || !r.enabled) throw new InvalidOperationException($"{id} 위치={belt.transform.position}: 활성 SpriteRenderer 필요");
        source.renderCenter = r.bounds.center; source.renderSize = r.bounds.size; source.sprite = r.sprite;
        return source;
    }

    private static bool ReadConveyorVisuals(QuantumStageConveyor belt, GameObject root, QuantumMotionSource source)
    {
        var segments = belt.GetComponentsInChildren<Animator>().Where(animator => animator.transform.parent == belt.transform).ToArray();
        if (segments.Length == 0) return false;
        var bounds = new Bounds(); bool first = true;
        foreach (var segment in segments)
        {
            var renderer = segment.GetComponent<SpriteRenderer>();
            if (segment.runtimeAnimatorController == null || renderer == null || renderer.sprite == null || !renderer.enabled)
                throw new InvalidOperationException($"{source.id}/{segment.name}: 벨트 조각의 애니메이터와 스프라이트가 필요합니다.");
            if (first) { bounds = renderer.bounds; first = false; }
            else bounds.Encapsulate(renderer.bounds);
        }
        source.renderCenter = bounds.center;
        source.renderSize = bounds.size;
        source.conveyorVisualPath = PathOf(belt.transform, root);
        return true;
    }

    private static IEnumerable<QuantumMotionSource> ReadToggles(QuantumStageTerrainToggle toggle, GameObject root, string stageId)
    {
        if (toggle.TryGetComponent<TilemapCollider2D>(out var tilemapCollider))
            return ReadToggleTiles(toggle, tilemapCollider, root, stageId);
        return new[] { ReadToggle(toggle, root, stageId) };
    }

    private static IEnumerable<QuantumMotionSource> ReadToggleTiles(QuantumStageTerrainToggle toggle, TilemapCollider2D collider, GameObject root, string stageId)
    {
        string path = PathOf(toggle.transform, root);
        string id = stageId + "/" + path;
        var map = toggle.GetComponent<Tilemap>();
        var grid = map != null ? map.layoutGrid : null;
        var renderer = toggle.GetComponent<TilemapRenderer>();
        if (grid == null || grid.cellLayout != GridLayout.CellLayout.Rectangle || grid.cellSwizzle != GridLayout.CellSwizzle.XYZ ||
            (Vector2)grid.cellSize != Vector2.one || grid.cellGap != Vector3.zero || toggle.transform.eulerAngles.z != 0 ||
            (Vector2)toggle.transform.lossyScale != Vector2.one || map.tileAnchor != new Vector3(.5f, .5f, 0) ||
            renderer == null || !renderer.enabled || !collider.enabled || collider.isTrigger || collider.usedByEffector ||
            collider.offset != Vector2.zero || toggle.GetComponent<QuantumStageMotion>() != null || toggle.GetComponent<QuantumStageTrap>() != null)
            throw new InvalidOperationException($"{id}: 전환 타일맵에는 단위 사각 Grid와 활성 고체 TilemapCollider가 필요합니다.");
        if (collider.compositeOperation != Collider2D.CompositeOperation.None &&
            (collider.compositeOperation != Collider2D.CompositeOperation.Merge || collider.composite == null ||
             collider.composite.edgeRadius != 0 || collider.composite.isTrigger || collider.composite.offset != Vector2.zero))
            throw new InvalidOperationException($"{id}: 전환 타일맵은 반경·오프셋 0인 Merge만 지원합니다.");

        var cells = new List<Vector3Int>();
        var vertices = new List<Vector2>();
        map.CompressBounds();
        foreach (var cell in map.cellBounds.allPositionsWithin)
        {
            if (!map.HasTile(cell)) continue;
            var sprite = map.GetSprite(cell);
            if (cell.z != 0 || !map.GetTransformMatrix(cell).isIdentity || sprite == null)
                throw new InvalidOperationException($"{id}/{cell}: 회전·이동 없는 z=0 스프라이트 칸이 필요합니다.");
            var shape = map.GetColliderType(cell);
            if (shape == Tile.ColliderType.None) continue;
            if (shape == Tile.ColliderType.Sprite)
            {
                vertices.Clear();
                if (sprite.GetPhysicsShapeCount() != 1 || sprite.GetPhysicsShape(0, vertices) != 4 ||
                    vertices.Distinct().Count() != 4 || vertices.Any(p => Mathf.Abs(p.x) != .5f || Mathf.Abs(p.y) != .5f))
                    throw new InvalidOperationException($"{id}/{cell}: 전환 타일은 칸 전체를 채우는 판정이 필요합니다.");
            }
            cells.Add(cell);
        }
        if (cells.Count == 0) throw new InvalidOperationException($"{id}: 전환 타일맵에 판정 칸이 없습니다.");

        foreach (var row in cells.GroupBy(cell => cell.y).OrderBy(row => row.Key))
        {
            var sorted = row.OrderBy(cell => cell.x).ToArray();
            for (int start = 0; start < sorted.Length;)
            {
                int end = start;
                while (end + 1 < sorted.Length && sorted[end + 1].x == sorted[end].x + 1) end++;
                var cell = sorted[start];
                var size = new Vector2(end - start + 1, 1);
                var part = toggle.Read(FormattableString.Invariant($"{id}/{cell.x},{cell.y}"), size);
                part.origin = (Vector2)map.CellToWorld(cell) + size / 2;
                part.renderCenter = part.origin;
                part.renderSize = size;
                part.toggleTilemapPath = path;
                yield return part;
                start = end + 1;
            }
        }
    }

    private static QuantumMotionSource ReadToggle(QuantumStageTerrainToggle toggle, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(toggle.transform, root); var c = toggle.GetComponent<BoxCollider2D>();
        if (toggle.GetComponent<QuantumStageMotion>() != null || toggle.GetComponent<QuantumStageTrap>() != null || c == null || toggle.GetComponents<Collider2D>().Length != 1 || !c.enabled || c.isTrigger || c.offset != Vector2.zero || c.edgeRadius != 0 || c.usedByEffector || c.compositeOperation != Collider2D.CompositeOperation.None)
            throw new InvalidOperationException($"{id} 위치={toggle.transform.position}: 전환 지형은 단일 고체 Box·오프셋0·다른 장치 없음 필요");
        var r = GetDeviceRenderer(toggle);
        if (r == null || r.sprite == null || !r.enabled) throw new InvalidOperationException($"{id} 위치={toggle.transform.position}: 활성 SpriteRenderer 필요");
        var s = toggle.Read(id, c.size); s.renderCenter = r.bounds.center; s.renderSize = r.bounds.size; s.sprite = r.sprite; return s;
    }

    // 원본 Cannon.prefab: 몸체 트리거 Box(Trap 태그)+CannonShooter. 탄 표시 스프라이트가 없으면 위치를 알 수 없으므로 거부한다.
    private static QuantumCannonSource ReadCannon(QuantumStageCannon cannon, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(cannon.transform, root);
        string at = $"{id} 위치={(Vector2)cannon.transform.position}";
        if (cannon.GetComponent<QuantumStageTrap>() == null || !(cannon.GetComponent<Collider2D>() is BoxCollider2D))
            throw new InvalidOperationException($"{at}: 대포에는 몸체 판정 QuantumStageTrap과 트리거 BoxCollider2D가 필요합니다.");
        if (cannon.GetComponent<QuantumStageMotion>() != null || cannon.GetComponent<QuantumStageLauncher>() != null || cannon.GetComponent<QuantumStageSwitch>() != null ||
            cannon.GetComponent<QuantumStageConveyor>() != null || cannon.GetComponent<QuantumStageTerrainToggle>() != null || cannon.GetComponent<QuantumStageMotionReset>() != null)
            throw new InvalidOperationException($"{at}: 대포는 이동·발사·스위치·벨트·전환 지형과 혼합할 수 없습니다(원본에 이동 대포 없음).");
        var source = cannon.Read(id);
        if (source.projectileSprite == null) throw new InvalidOperationException($"{at}: 탄 표시 스프라이트가 필요합니다.");
        return source;
    }

    // 같은 행에서 같은 스프라이트로 이어진 칸을 한 발판으로 묶는다. 칸 경계는 Grid 셀이며 타일 Collider 모양은 쓰지 않는다.
    private static IEnumerable<QuantumOneWaySource> ReadOneWays(QuantumStageOneWay platform, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(platform.transform, root);
        string at = $"{id} 위치={platform.transform.position}";
        var tilemap = platform.GetComponent<Tilemap>();
        var renderer = platform.GetComponent<TilemapRenderer>();
        var collider = platform.GetComponent<TilemapCollider2D>();
        if (tilemap == null || renderer == null || !renderer.enabled || tilemap.layoutGrid == null)
            throw new InvalidOperationException($"{at}: 일방통행은 Grid 아래 활성 TilemapRenderer가 있는 Tilemap이어야 합니다.");
        // 원본 OneWay Collider는 트리거였다(원본 레이가 트리거도 맞혔다). 판정에 쓰지 않으므로 트리거 여부는 묻지 않는다.
        if (collider != null && (collider.usedByEffector || collider.compositeOperation != Collider2D.CompositeOperation.None || platform.GetComponent<Rigidbody2D>() != null))
            throw new InvalidOperationException($"{at}: 일방통행 TilemapCollider2D는 Composite/Effector/Rigidbody 없음만 지원합니다.");
        var grid = tilemap.layoutGrid;
        if (grid.cellLayout != GridLayout.CellLayout.Rectangle || grid.cellSwizzle != GridLayout.CellSwizzle.XYZ || grid.cellGap != Vector3.zero ||
            platform.transform.eulerAngles.z != 0 || (Vector2)platform.transform.lossyScale != Vector2.one || grid.transform.eulerAngles.z != 0 || (Vector2)grid.transform.lossyScale != Vector2.one)
            throw new InvalidOperationException($"{at}: 일방통행은 회전0·배율1·간격0인 사각 Grid만 지원합니다.");
        var cellSize = (Vector2)grid.cellSize;
        tilemap.CompressBounds();
        var rows = new SortedDictionary<int, List<Vector3Int>>();
        foreach (var cell in tilemap.cellBounds.allPositionsWithin)
        {
            if (!tilemap.HasTile(cell)) continue;
            if (cell.z != 0) throw new InvalidOperationException($"{at} 칸={cell}: z=0 칸만 지원합니다.");
            if (tilemap.GetSprite(cell) == null) throw new InvalidOperationException($"{at} 칸={cell}: 표시 스프라이트가 없습니다.");
            if (!rows.TryGetValue(cell.y, out var row)) rows[cell.y] = row = new List<Vector3Int>();
            row.Add(cell);
        }
        if (rows.Count == 0) throw new InvalidOperationException($"{at}: 칸이 없습니다.");
        foreach (var row in rows.Values)
        {
            row.Sort((a, b) => a.x.CompareTo(b.x));
            for (int start = 0; start < row.Count;)
            {
                var sprite = tilemap.GetSprite(row[start]);
                int end = start;
                while (end + 1 < row.Count && row[end + 1].x == row[end].x + 1 && tilemap.GetSprite(row[end + 1]) == sprite) end++;
                var min = (Vector2)tilemap.CellToWorld(row[start]);
                float width = (end - start + 1) * cellSize.x;
                float top = min.y + cellSize.y;
                if (platform.UseSpriteCollisionTop)
                {
                    var vertices = new List<Vector2>();
                    if (sprite.GetPhysicsShapeCount() != 1 || sprite.GetPhysicsShape(0, vertices) != 4 ||
                        Enumerable.Range(start, end - start + 1).Any(i =>
                            tilemap.GetColliderType(row[i]) != Tile.ColliderType.Sprite || !tilemap.GetTransformMatrix(row[i]).isIdentity) ||
                        vertices.Distinct().Count() != 4 || vertices.Any(p => Mathf.Abs(p.x) != cellSize.x / 2) ||
                        vertices.Select(p => p.y).Distinct().Count() != 2)
                        throw new InvalidOperationException($"{at}/{row[start]}: 양 끝이 셀 경계에 맞는 사각 타일 판정이 필요합니다.");
                    top = tilemap.GetCellCenterWorld(row[start]).y + vertices.Max(p => p.y);
                }
                yield return new QuantumOneWaySource { id = FormattableString.Invariant($"{id}/{row[start].x},{row[start].y}"), left = min.x, right = min.x + width, top = top,
                    renderCenter = min + new Vector2(width, cellSize.y) / 2, renderSize = new Vector2(width, cellSize.y), sprite = sprite };
                start = end + 1;
            }
        }
    }

    private static QuantumMotionResetSource ReadMotionReset(QuantumStageMotionReset button, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(button.transform, root);
        var c = button.GetComponent<BoxCollider2D>();
        if (button.Target == null || !button.Target.transform.IsChildOf(root.transform) || c == null || !c.enabled || button.GetComponents<Collider2D>().Length != 1 || c.edgeRadius != 0 || c.usedByEffector || c.compositeOperation != Collider2D.CompositeOperation.None)
            throw new InvalidOperationException($"{id} 위치={button.transform.position}: 이 스테이지의 발판 참조·단일 활성 Box가 필요합니다.");
        var source = new QuantumMotionResetSource { id = id, target = stageId + "/" + PathOf(button.Target.transform, root),
            center = button.transform.TransformPoint(c.offset), size = c.size, isTrigger = c.isTrigger };
        if (button.PressedSprite == null) return source;
        var renderer = GetDeviceRenderer(button);
        if (renderer == null || renderer.sprite == null || !renderer.enabled)
            throw new InvalidOperationException($"{id}: 눌림 이미지와 함께 기본 스프라이트가 필요합니다.");
        source.renderCenter = renderer.bounds.center;
        source.renderSize = renderer.bounds.size;
        source.idleSprite = renderer.sprite;
        source.pressedSprite = button.PressedSprite;
        return source;
    }

    private static QuantumStageSwitchSource ReadSwitch(QuantumStageSwitch button, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(button.transform, root);
        string at = $"{id} 위치={button.transform.position}";
        var collider = button.GetComponent<BoxCollider2D>();
        var reference = button.Target != null ? (Component)button.Target : button.Conveyor;
        if ((button.Target == null) == (button.Conveyor == null) || !reference.transform.IsChildOf(root.transform))
            throw new InvalidOperationException($"{at}: 이 스테이지의 전환 지형 또는 그룹 벨트 중 하나만 참조해야 합니다.");
        if (button.Conveyor != null && string.IsNullOrEmpty(button.Conveyor.Group))
            throw new InvalidOperationException($"{at}: 참조한 벨트에 그룹이 없습니다.");
        if (collider == null || !collider.enabled || button.GetComponents<Collider2D>().Length != 1 ||
            collider.edgeRadius != 0 || collider.usedByEffector ||
            collider.compositeOperation != Collider2D.CompositeOperation.None)
            throw new InvalidOperationException($"{at}: 스위치는 단일 활성 Box가 필요합니다.");
        var source = button.Read(id, collider.size);
        if (button.MovingPlatform != null)
        {
            if (!button.transform.IsChildOf(button.MovingPlatform.transform))
                throw new InvalidOperationException($"{at}: 이동 스위치는 해당 발판의 자식이어야 합니다.");
            source.carrierMotion = stageId + "/" + PathOf(button.MovingPlatform.transform, root);
        }
        source.center = button.transform.TransformPoint(collider.offset);
        var renderer = GetDeviceRenderer(button);
        if (renderer != null && renderer.enabled && renderer.sprite != null && button.ActiveSprite != null)
        {
            source.renderCenter = renderer.bounds.center;
            source.renderSize = renderer.bounds.size;
            source.idleSprite = renderer.sprite;
            source.activeSprite = button.ActiveSprite;
        }
        if (source.isDoor != collider.isTrigger)
            throw new InvalidOperationException($"{at}: 문은 트리거, OnOff는 고체 Box가 필요합니다.");
        return source;
    }

    private static QuantumDeviceSource ReadReset(QuantumStageReset reset, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(reset.transform, root);
        if (reset.Destination == null || !reset.Destination.IsChildOf(root.transform))
            throw new InvalidOperationException($"{id}: Reset 목적지는 이 스테이지 안의 Transform이어야 합니다.");
        var tile = reset.GetComponent<TilemapCollider2D>();
        if (tile != null)
            return QuantumTilemapReader.ReadTilemapReset(tile, reset.Destination, id, reset.DetectPlayers, reset.DetectBoxes, reset.OnlyBoxReset,
                $"공식Reset;대상={reset.DetectPlayers}/{reset.DetectBoxes};상자만={reset.OnlyBoxReset};목적지참조=");
        var source = SpriteDevice(reset, root, stageId);
        source.kind = 1; source.size = reset.Size; source.destination = reset.Destination.position;
        source.detectPlayers = reset.DetectPlayers; source.detectBoxes = reset.DetectBoxes; source.onlyBoxReset = reset.OnlyBoxReset;
        return source;
    }

    // 원형은 원본 이동 트랩 Variant에만 허용하고 정적 트랩의 작성 규칙은 유지한다.
    private static QuantumTrapSource ReadTrap(Component trap, GameObject root, string stageId, Vector2 direction)
    {
        string id = stageId + "/" + PathOf(trap.transform, root);
        var colliders = trap.GetComponents<Collider2D>();
        if (colliders.Length != 1) throw new InvalidOperationException($"{id} 위치={(Vector2)trap.transform.position}: 트랩 판정 Collider2D가 정확히 하나여야 합니다(현재 {colliders.Length}).");
        var collider = colliders[0];
        string at = $"{id} 위치={(Vector2)trap.transform.position}";
        if (!collider.enabled || !collider.isTrigger) throw new InvalidOperationException($"{at}: 트랩 판정은 활성 트리거여야 합니다.");
        if (collider.compositeOperation != Collider2D.CompositeOperation.None || collider.usedByEffector)
            throw new InvalidOperationException($"{at}: Composite·Effector에 쓰이는 트랩 판정은 지원하지 않습니다.");
        Vector2[] local;
        float radius = 0; Vector2 center = default;
        if (collider is BoxCollider2D box)
        {
            if (box.edgeRadius != 0 || box.size.x <= 0 || box.size.y <= 0) throw new InvalidOperationException($"{at}: Box 트랩은 크기>0·edgeRadius0만 지원합니다.");
            var h = box.size / 2;
            local = new[] { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) };
        }
        else if (collider is PolygonCollider2D polygon)
        {
            if (polygon.pathCount != 1) throw new InvalidOperationException($"{at}: Polygon 트랩은 경로 하나만 지원합니다(현재 {polygon.pathCount}).");
            local = polygon.GetPath(0);
        }
        else if (collider is CircleCollider2D circle)
        {
            if (trap.GetComponent<QuantumStageMotion>() == null || circle.radius <= 0) throw new InvalidOperationException($"{at}: CircleCollider2D 트랩은 이동/회전 장치·반지름>0만 지원합니다.");
            radius = circle.radius; center = circle.transform.TransformPoint(circle.offset); local = Array.Empty<Vector2>();
        }
        else throw new InvalidOperationException($"{at}: 미지원 트랩 판정 {collider.GetType().Name}입니다. Box·볼록 Polygon·이동 원형만 지원합니다.");
        var renderer = GetDeviceRenderer(trap);
        if (renderer == null || renderer.sprite == null || !renderer.enabled)
            throw new InvalidOperationException($"{at}: 트랩 표시와 추락 경계에 쓸 활성 SpriteRenderer가 필요합니다.");
        float renderAngle = renderer.transform.eulerAngles.z;
        return new QuantumTrapSource { id = id, origin = trap.transform.position, direction = direction,
            radius = radius, center = center,
            vertices = local.Select(p => (Vector2)trap.transform.TransformPoint(p + collider.offset)).ToArray(),
            renderCenter = renderer.bounds.center, renderSize = renderAngle == 0 ? renderer.bounds.size :
                Vector2.Scale(renderer.localBounds.size, AbsScale(renderer.transform)),
            renderAngle = renderAngle, sprite = renderer.sprite, flipX = renderer.flipX };
    }

    internal static SpriteRenderer GetDeviceRenderer(Component device)
    {
        var ownRenderer = device.GetComponent<SpriteRenderer>();
        var child = (device.transform.Find("Visual") ?? device.transform.Find("Sprite"))?.GetComponent<SpriteRenderer>();
        return ownRenderer != null && ownRenderer.enabled && ownRenderer.sprite != null ? ownRenderer : child != null ? child : ownRenderer;
    }

    private static Vector2 AbsScale(Transform transform) =>
        new(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));

    private static QuantumLauncherSource ReadLauncher(QuantumStageLauncher launcher, GameObject root, string stageId)
    {
        string id = stageId + "/" + PathOf(launcher.transform, root);
        var circle = launcher.GetComponent<CircleCollider2D>();
        if (circle == null)
        {
            var shape = ReadTrap(launcher, root, stageId, default);
            return new QuantumLauncherSource { id = id, kind = (int)launcher.Kind, origin = shape.origin, vertices = shape.vertices,
                renderCenter = shape.renderCenter, renderSize = shape.renderSize, sprite = shape.sprite };
        }
        if (launcher.GetComponents<Collider2D>().Length != 1) throw new InvalidOperationException($"{id}: 스프링/바운스 판정은 정확히 하나여야 합니다.");
        if (!circle.enabled || !circle.isTrigger || circle.radius <= 0 || circle.compositeOperation != Collider2D.CompositeOperation.None || circle.usedByEffector)
            throw new InvalidOperationException($"{id}: 원형 스프링/바운스는 활성 트리거·반지름>0·Composite/Effector 없음이어야 합니다.");
        var renderer = launcher.GetComponent<SpriteRenderer>();
        if (renderer == null || renderer.sprite == null || !renderer.enabled) throw new InvalidOperationException($"{id}: 활성 SpriteRenderer가 필요합니다.");
        return new QuantumLauncherSource { id = id, kind = (int)launcher.Kind, origin = launcher.transform.position,
            center = launcher.transform.TransformPoint(circle.offset), radius = circle.radius,
            renderCenter = renderer.bounds.center, renderSize = renderer.bounds.size, sprite = renderer.sprite };
    }

    private static QuantumDeviceSource SpriteDevice(Component device, GameObject root, string stageId, bool allowHidden = false)
    {
        string id = stageId + "/" + PathOf(device.transform, root);
        var renderer = GetDeviceRenderer(device);
        if (renderer == null || renderer.sprite == null || !renderer.enabled && !allowHidden)
            throw new InvalidOperationException($"{id}: 장치 표시와 추락 경계에 쓸 활성 SpriteRenderer가 필요합니다.");
        if (!renderer.enabled)
            return new QuantumDeviceSource { id = id, center = device.transform.position, renderCenter = device.transform.position,
                renderSize = renderer.sprite.bounds.size, detectPlayers = true, hideVisual = true };
        return new QuantumDeviceSource { id = id, center = device.transform.position, renderCenter = renderer.bounds.center, renderSize = renderer.bounds.size,
            defaultSprite = renderer.sprite, detectPlayers = true };
    }

    private static T[] Authoring<T>(GameObject root, string stageId) where T : Component
    {
        var items = root.GetComponentsInChildren<T>(true);
        foreach (var item in items)
        {
            string id = stageId + "/" + PathOf(item.transform, root);
            if (!item.gameObject.activeInHierarchy) throw new InvalidOperationException($"{id}: 비활성 오브젝트의 {typeof(T).Name}는 지원하지 않습니다.");
            QuantumTilemapReader.ValidatePlane(item.transform, id);
            // Tilemap 판정은 Grid 셀 형상을 그대로 쓰므로 배율 검사는 크기를 직접 두는 작성 컴포넌트에만 적용한다.
            bool allowsRotation = item is QuantumStageTrap or QuantumStageCannon ||
                item is QuantumStageMotion && item.GetComponent<QuantumStageTrap>() != null;
            if (item.GetComponent<TilemapCollider2D>() == null &&
                (!allowsRotation && item.transform.eulerAngles.z != 0 || (Vector2)item.transform.lossyScale != Vector2.one))
                throw new InvalidOperationException($"{id}: {typeof(T).Name}는 회전0·배율1만 지원합니다. 크기는 컴포넌트 값으로 정합니다.");
        }
        return items;
    }

    internal static void ValidateComponents(GameObject root, string stageId)
    {
        foreach (var component in root.GetComponentsInChildren<Component>(true))
        {
            if (component == null)
                throw new InvalidOperationException($"{stageId}: 누락된 스크립트가 있습니다.");
            bool isWorldLabel = component is TextMeshPro ||
                component is RectTransform or MeshFilter or MeshRenderer && component.GetComponent<TextMeshPro>() != null;
            bool isPlatformAnimator = component is Animator &&
                (component.GetComponent<QuantumStageMotion>() != null ||
                 component.transform.parent != null && component.transform.parent.GetComponent<QuantumStageConveyor>() != null);
            if (!isWorldLabel && !isPlatformAnimator && !AllowedComponents.Contains(component.GetType()))
                throw new InvalidOperationException($"{stageId}/{PathOf(component.transform, root)}: 미지원 컴포넌트 {component.GetType().Name}입니다. 원본 장치 대신 Quantum 작성 컴포넌트를 쓰세요.");
        }
    }

    private static string PathOf(Transform transform, GameObject root) =>
        transform == root.transform ? root.name : AnimationUtility.CalculateTransformPath(transform, root.transform);

    private static T Store<T>(T value, string path) where T : ScriptableObject
    {
        var stored = AssetDatabase.LoadAssetAtPath<T>(path);
        if (stored == null) { AssetDatabase.CreateAsset(value, path); return value; }
        EditorUtility.CopySerialized(value, stored); UnityEngine.Object.DestroyImmediate(value); EditorUtility.SetDirty(stored);
        return stored;
    }

    private static T Remove<T>(string path) where T : ScriptableObject
    {
        if (AssetDatabase.LoadAssetAtPath<T>(path) != null) AssetDatabase.DeleteAsset(path);
        return null;
    }

    // 공식 지형은 FP 윤곽으로 전달하므로 SDK 맵에는 정적 Collider가 없다. SDK가 요구하는 맵 자산만 만든다.
    private static Quantum.Map BakeEmptyMap(string mapPath, string scenePath)
    {
        var previous = SceneManager.GetActiveScene();
        bool isNew = !File.Exists(scenePath);
        var scene = isNew ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive) : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var mapData = isNew ? QuantumEditorMenuCreateScene.SetupNewQuantumScene(mapPath, null)
                : scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<QuantumMapData>()).Single(m => m != null);
            if (isNew) EditorSceneManager.SaveScene(scene, scenePath);
            QuantumMapDataBaker.BakeMapData(mapData, true);
            EditorSceneManager.SaveScene(scene);
        }
        finally { SceneManager.SetActiveScene(previous); EditorSceneManager.CloseScene(scene, true); }
        var map = AssetDatabase.LoadAssetAtPath<Quantum.Map>(mapPath);
        if (map == null) throw new InvalidOperationException($"Quantum 맵 자산을 만들지 못했습니다: {mapPath}");
        return map;
    }

    private static QuantumOfficialStageCatalog LoadOrCreateCatalog(string path)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<QuantumOfficialStageCatalog>(path);
        if (catalog != null) return catalog;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        catalog = ScriptableObject.CreateInstance<QuantumOfficialStageCatalog>();
        AssetDatabase.CreateAsset(catalog, path);
        return catalog;
    }
}
