using System;
using System.Collections.Generic;
using FlipFriends.Maps;
using FlipFriends.Network;
using Quantum;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

// Prefab Mode에서 편집 중인 공식 맵을 플레이 화면과 같은 그림으로 보여 준다.
// 저장되지 않는 복제본에만 새 재질을 쓰고 원본 렌더러는 화면을 그리는 동안만 숨기므로 프리팹 내용은 바뀌지 않는다.
internal sealed class OfficialMapPreview : IDisposable
{
    private static readonly int DropAspect = Shader.PropertyToID("_DropAspect");

    private readonly PrefabStage stage;
    private readonly MapVisualTheme theme;
    private readonly Sprite whiteSprite;
    private readonly Material unlitMaterial;
    private readonly GameObject previewRoot;
    private readonly List<Renderer> hiddenTerrain = new();
    private readonly List<Renderer> hiddenDevices = new();
    private GameObject terrain;
    private GameObject devices;
    private bool isTerrainDirty = true;
    private bool areDevicesDirty = true;

    internal PrefabStage Stage => stage;

    internal OfficialMapPreview(PrefabStage stage, MapVisualTheme theme)
    {
        this.stage = stage;
        this.theme = theme;
        whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2, 1);
        whiteSprite.hideFlags = HideFlags.HideAndDontSave;
        // Prefab Mode에는 2D 조명이 없어 Lit 재질이 검게 나온다. 전용 그림이 없는 원본은 조명 없는 재질로 보여 준다.
        unlitMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")) { hideFlags = HideFlags.HideAndDontSave };
        previewRoot = new GameObject("Official Map Preview") { hideFlags = HideFlags.HideAndDontSave };
        SceneManager.MoveGameObjectToScene(previewRoot, stage.scene);
        ObjectChangeEvents.changesPublished += OnObjectsChanged;
        Tilemap.tilemapTileChanged += OnTilesChanged;
        Undo.undoRedoPerformed += MarkDirty;
        RenderPipelineManager.beginCameraRendering += HideOriginals;
        RenderPipelineManager.endCameraRendering += ShowOriginals;
    }

    internal void MarkDirty()
    {
        isTerrainDirty = true;
        areDevicesDirty = true;
    }

    private void OnObjectsChanged(ref ObjectChangeEventStream stream)
    {
        // 변경 알림은 Scene 뷰가 이미 그려진 뒤에 올 수 있어 다시 그리게 해야 바로 반영된다.
        areDevicesDirty = true;
        SceneView.RepaintAll();
    }

    private void OnTilesChanged(Tilemap map, Tilemap.SyncTile[] tiles)
    {
        // 로프 끝 장식은 위아래 지형에 따라 달라지므로 장치도 다시 그린다.
        if (map != null && map.gameObject.scene == stage.scene && !IsPreview(map.transform)) isTerrainDirty = areDevicesDirty = true;
        if (isTerrainDirty) SceneView.RepaintAll();
    }

    private bool IsPreview(Transform target) => previewRoot != null && target.IsChildOf(previewRoot.transform);

    internal void Refresh()
    {
        if (previewRoot == null || stage.prefabContentsRoot == null) return;
        if (isTerrainDirty)
        {
            isTerrainDirty = false;
            RebuildTerrain();
        }
        if (!areDevicesDirty) return;
        areDevicesDirty = false;
        RebuildDevices();
    }

    private GameObject NewGroup(string name, GameObject previous, List<Renderer> hidden)
    {
        hidden.Clear();
        if (previous != null) Object.DestroyImmediate(previous);
        var group = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        group.transform.SetParent(previewRoot.transform, false);
        return group;
    }

    private void RebuildTerrain()
    {
        terrain = NewGroup("Terrain", terrain, hiddenTerrain);
        foreach (var renderer in stage.prefabContentsRoot.GetComponentsInChildren<TilemapRenderer>())
        {
            var map = renderer.GetComponent<Tilemap>();
            if (!renderer.enabled || map == null || map.layoutGrid == null) continue;
            // 플레이 화면처럼 전환 지형과 판정 없는 장식 타일은 원본 그림을 유지한다.
            bool hasThemeArt = renderer.GetComponent<QuantumStageTerrainToggle>() == null &&
                renderer.GetComponent<TilemapCollider2D>() != null;

            var gridObject = new GameObject("Grid") { hideFlags = HideFlags.HideAndDontSave };
            gridObject.transform.SetParent(terrain.transform, false);
            CopyPose(map.layoutGrid.transform, gridObject.transform);
            EditorUtility.CopySerialized(map.layoutGrid, gridObject.AddComponent<Grid>());
            var copy = new GameObject(renderer.name) { hideFlags = HideFlags.HideAndDontSave };
            copy.transform.SetParent(gridObject.transform, false);
            CopyPose(map.transform, copy.transform);
            var copyMap = copy.AddComponent<Tilemap>();
            EditorUtility.CopySerialized(map, copyMap);
            var copyRenderer = copy.AddComponent<TilemapRenderer>();
            EditorUtility.CopySerialized(renderer, copyRenderer);
            if (hasThemeArt && renderer.CompareTag("Ground")) theme.ApplyCliff(copyMap, copyRenderer);
            else if (hasThemeArt && renderer.CompareTag("Through")) theme.ApplyOneWay(copyRenderer);
            else copyRenderer.sharedMaterial = unlitMaterial;
            theme.GimmickSprites.Apply(copyMap);
            hiddenTerrain.Add(renderer);
        }
    }

    private static void CopyPose(Transform source, Transform target)
    {
        target.SetPositionAndRotation(source.position, source.rotation);
        target.localScale = source.lossyScale;
        if (target.parent != null && target.parent.lossyScale != Vector3.one)
            target.localScale = source.localScale;
    }

    private void RebuildDevices()
    {
        devices = NewGroup("Devices", devices, hiddenDevices);
        var ropes = stage.prefabContentsRoot.GetComponentsInChildren<QuantumStageRope>();
        var solidMaps = Array.FindAll(stage.prefabContentsRoot.GetComponentsInChildren<Tilemap>(), IsSolidMap);
        foreach (var item in stage.prefabContentsRoot.GetComponentsInChildren<MonoBehaviour>())
        {
            if (item == null || !item.enabled) continue;
            Vector2 position = item.transform.position;
            switch (item)
            {
                case QuantumStageSpawnPoint when theme.PlayerSprite != null && theme.SlimeGel != null:
                    theme.ApplySpawnSlime(Add(item, position, Vector2.one, theme.SlimeGel, 10));
                    break;
                case QuantumStageGoal goal when theme.FinishFlag != null:
                    float side = goal.Size.y;
                    Add(item, MapVisualTheme.FlagCenter(position, side), Vector2.one * side, theme.FinishFlag, 6);
                    break;
                case QuantumStageRope rope when theme.CanopyRope != null:
                    Add(item, position, MapVisualTheme.RopeSize(rope.Size), theme.CanopyRope, 1).color = MapVisualTheme.RopeTint;
                    foreach (var part in theme.AddRopeEnds(devices.transform, whiteSprite, position, rope.Size,
                        point => Array.Exists(solidMaps, map => map.HasTile(map.WorldToCell(point))),
                        point => Array.Exists(ropes, other => other.enabled && new Rect((Vector2)other.transform.position - other.Size * 0.5f, other.Size).Contains(point))))
                        part.gameObject.hideFlags = HideFlags.HideAndDontSave;
                    break;
                case QuantumStageBox when theme.ForestCrate != null:
                    Add(item, position, Vector2.one * QuantumStageBox.Size, theme.ForestCrate, 11);
                    break;
                case QuantumStageSwitch button:
                    AddSwitch(button);
                    break;
                case QuantumStageConveyor belt:
                    AddConveyor(belt);
                    break;
                case QuantumStageTerrainToggle toggle:
                    AddToggle(toggle);
                    break;
                case QuantumStageMotion motion:
                    AddMotion(motion);
                    break;
                case QuantumStageTrap when !item.TryGetComponent<QuantumStageMotion>(out _) && !item.TryGetComponent<QuantumStageCannon>(out _):
                    AddTinted(item);
                    break;
            }
        }

        foreach (var original in stage.prefabContentsRoot.GetComponentsInChildren<SpriteRenderer>())
            if (original.enabled && original.sprite != null && !hiddenDevices.Contains(original)) AddCopy(original, original.color);
    }

    // 플레이 화면과 같이 판정이 있는 고정 지형과 일방통행만 로프를 거는 곳으로 본다.
    private static bool IsSolidMap(Tilemap map) =>
        map.TryGetComponent<TilemapRenderer>(out var renderer) && renderer.enabled &&
        map.GetComponent<TilemapCollider2D>() != null && map.GetComponent<QuantumStageTerrainToggle>() == null &&
        (map.CompareTag("Ground") || map.CompareTag("Through"));

    private void AddSwitch(QuantumStageSwitch button)
    {
        if (button.Target == null && button.Conveyor == null || !button.TryGetComponent<BoxCollider2D>(out var area)) return;
        var source = button.Read(button.name, area.size);
        var original = QuantumOfficialStageWriter.GetDeviceRenderer(button);
        var idleSprite = original != null && button.ActiveSprite != null ? original.sprite : null;
        var material = theme.MotionArt.SelectSwitch(new FlipFriendsStageSwitchConfig
        {
            IsDoor = source.isDoor, DetectPlayers = source.detectPlayers, DetectBoxes = source.detectBoxes,
        }, idleSprite).idle;
        if (material == null) return;
        Vector2 center = button.transform.TransformPoint(area.offset);
        if (source.isDoor) Add(button, center, area.size, material, 7);
        else Add(button, QuantumMotionViews.ToggleCenter(center, area.size), Vector2.one * area.size.x, material, 7);
    }

    private void AddConveyor(QuantumStageConveyor belt)
    {
        bool isClockwise = belt.Read(belt.name).initialClockwise;
        if (belt.TryGetComponent<SpriteRenderer>(out var placeholder) && theme.MotionArt.IsPlaceholder(placeholder.sprite))
        {
            Bounds bounds = placeholder.bounds;
            var root = theme.MotionArt.CreateConveyor(devices.transform, Mathf.Max(1, Mathf.RoundToInt(bounds.size.x)), 6, isClockwise);
            root.position = bounds.center;
            foreach (var part in root.GetComponentsInChildren<Transform>()) part.gameObject.hideFlags = HideFlags.HideAndDontSave;
            foreach (var part in root.GetComponentsInChildren<SpriteRenderer>()) part.sharedMaterial = unlitMaterial;
            hiddenDevices.Add(placeholder);
            return;
        }
        foreach (Transform child in belt.transform)
            if (child.TryGetComponent<SpriteRenderer>(out var piece) && piece.enabled && piece.sprite != null)
                theme.MotionArt.ApplyConveyorPiece(AddCopy(piece, piece.color), null, isClockwise);
    }

    private void AddToggle(QuantumStageTerrainToggle toggle)
    {
        if (!toggle.TryGetComponent<SpriteRenderer>(out var original) || !original.enabled || !theme.MotionArt.IsPlaceholder(original.sprite)) return;
        var material = theme.MotionArt.Select(new QuantumMotionSource { kind = QuantumMotionViews.Art.ToggleTerrainKind, sprite = original.sprite });
        if (material != null) Add(toggle, original.bounds.center, original.bounds.size, material, 6);
    }

    private void AddMotion(QuantumStageMotion motion)
    {
        if (motion.TryGetComponent<QuantumStageConveyor>(out _)) return;
        var original = QuantumOfficialStageWriter.GetDeviceRenderer(motion);
        if (original == null || original.sprite == null || !original.enabled) return;
        motion.TryGetComponent<BoxCollider2D>(out var area);
        var source = motion.Read(motion.name, area != null ? area.size : Vector2.zero);
        source.sprite = original.sprite;
        // 레이저와 트램펄린은 프레임 애니메이션 원본을 그대로 쓴다.
        bool hasFrames = motion.TryGetComponent<Animator>(out var animator) && animator.runtimeAnimatorController != null &&
            animator.runtimeAnimatorController.name == "LagerBar_0";
        var material = hasFrames ? null : theme.MotionArt.Select(source);
        if (material == null)
        {
            if (source.kind != (int)QuantumMotionKind.Platform) AddTinted(motion);
            return;
        }

        float angle = original.transform.eulerAngles.z;
        Vector3 scale = original.transform.lossyScale;
        Vector2 size = angle == 0 ? original.bounds.size : Vector2.Scale(original.localBounds.size,
            new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        Vector2 center = original.bounds.center;
        if (source.disableColliderWhenFalling && area != null)
        {
            // 원본 낙하 발판의 투명한 윗여백을 제외하고 플레이 화면처럼 윗면을 실제 지지면에 맞춘다.
            float top = motion.transform.TransformPoint(area.offset).y + area.size.y * 0.5f;
            center.y = top - size.y * 0.5f;
        }
        var view = Add(motion, center, size, material, 6);
        view.transform.rotation = Quaternion.Euler(0, 0, angle);
        if (!source.disableColliderWhenFalling) return;
        var properties = new MaterialPropertyBlock();
        view.GetPropertyBlock(properties);
        properties.SetFloat(DropAspect, size.x / Mathf.Max(0.01f, size.y));
        view.SetPropertyBlock(properties);
    }

    // 전용 그림이 없는 위험물은 원본 그림에 플레이 화면의 경고색만 입힌다.
    private void AddTinted(Component device)
    {
        var original = QuantumOfficialStageWriter.GetDeviceRenderer(device);
        if (original == null || original.sprite == null || !original.enabled) return;
        AddCopy(original, theme.GimmickSprites.Has(original.sprite) ? original.color : QuantumMotionViews.HazardTint);
    }

    private SpriteRenderer AddCopy(SpriteRenderer original, Color color)
    {
        var copy = NewRenderer(original.name);
        EditorUtility.CopySerialized(original, copy);
        copy.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
        Vector3 scale = original.transform.lossyScale;
        copy.transform.localScale = scale;
        if (original.drawMode == SpriteDrawMode.Simple && theme.GimmickSprites.Has(original.sprite))
        {
            theme.GimmickSprites.Fit(copy, original.sprite, Vector2.Scale(original.sprite.bounds.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y))));
            copy.flipX ^= scale.x < 0;
            copy.flipY ^= scale.y < 0;
        }
        copy.sharedMaterial = unlitMaterial;
        copy.color = color;
        hiddenDevices.Add(original);
        return copy;
    }

    private SpriteRenderer Add(Component device, Vector2 center, Vector2 size, Material material, int order)
    {
        var view = NewRenderer(device.name);
        view.transform.position = center;
        view.transform.localScale = new Vector3(size.x, size.y, 1);
        view.sprite = whiteSprite;
        view.sharedMaterial = material;
        view.sortingOrder = order;
        var original = QuantumOfficialStageWriter.GetDeviceRenderer(device);
        if (original != null) hiddenDevices.Add(original);
        return view;
    }

    private SpriteRenderer NewRenderer(string name)
    {
        var view = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
        view.transform.SetParent(devices.transform, false);
        return view.AddComponent<SpriteRenderer>();
    }

    // 계속 숨겨 두면 Scene 뷰에서 클릭·드래그로 원본을 선택할 수 없으므로 카메라가 그리는 동안만 숨긴다.
    private void HideOriginals(ScriptableRenderContext context, Camera camera) => SetOriginalsHidden(true);

    private void ShowOriginals(ScriptableRenderContext context, Camera camera) => SetOriginalsHidden(false);

    private void SetOriginalsHidden(bool isHidden)
    {
        // forceRenderingOff는 직렬화되지 않아 편집 중인 프리팹을 변경된 상태로 만들지 않는다.
        foreach (var renderer in hiddenTerrain)
            if (renderer != null) renderer.forceRenderingOff = isHidden;
        foreach (var renderer in hiddenDevices)
            if (renderer != null) renderer.forceRenderingOff = isHidden;
    }

    public void Dispose()
    {
        ObjectChangeEvents.changesPublished -= OnObjectsChanged;
        Tilemap.tilemapTileChanged -= OnTilesChanged;
        Undo.undoRedoPerformed -= MarkDirty;
        RenderPipelineManager.beginCameraRendering -= HideOriginals;
        RenderPipelineManager.endCameraRendering -= ShowOriginals;
        SetOriginalsHidden(false);
        if (previewRoot != null) Object.DestroyImmediate(previewRoot);
        if (whiteSprite != null) Object.DestroyImmediate(whiteSprite);
        if (unlitMaterial != null) Object.DestroyImmediate(unlitMaterial);
    }
}
