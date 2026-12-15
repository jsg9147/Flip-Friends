using System;
using System.Linq;
using FlipFriends.Maps;
using FlipFriends.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Brush = OfficialMapAuthoring.Brush;
using Maps = OfficialMapAuthoring;
using Palette = OfficialGimmickPalette;
using Writer = QuantumOfficialStageWriter;

public sealed class OfficialMapEditorWindow : EditorWindow
{
    private static readonly string[] Labels =
    {
        "선택 · 이동", "바닥", "경사 ↗", "경사 ↘", "일방통행", "바닥 지우기",
        "시작점", "도착점", "상자", "로프"
    };

    private string[] paths, names;
    private int index, number, minimum;
    private string titleText = "", status;
    private bool isCreating, isCopy, isError;
    private Vector2 scroll;
    private PrefabStage editing;
    private Brush brush;
    private Vector3Int? start;
    private int dragId;
    private string search = "";
    private bool showObjects;
    private string selectedPath;
    private GameObject[] gimmicks;
    private GUIContent[] gimmickLabels;
    private GameObject selectedGimmick;
    private bool showRegistration;
    private OfficialMapPreview preview;
    private bool isPreviewEnabled = true;
    private string fileName = "", displayName = "";

    [MenuItem("Tools/Flip Friends/공식 맵 에디터")]
    public static void Open() => GetWindow<OfficialMapEditorWindow>("공식 맵 에디터");

    private void OnEnable()
    {
        minSize = new Vector2(320, 410);
        SceneView.duringSceneGui += OnScene;
        Undo.undoRedoPerformed += ResetStatus;
        paths = null;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnScene;
        Undo.undoRedoPerformed -= ResetStatus;
        CancelDrag();
        ClosePreview();
    }

    private void ClosePreview()
    {
        preview?.Dispose();
        preview = null;
    }

    // Prefab Mode를 닫거나 다른 맵을 열면 이전 복제본을 정리하고 원본 그리기를 되돌린다.
    private void UpdatePreview()
    {
        var stage = isPreviewEnabled && !EditorApplication.isPlayingOrWillChangePlaymode ? Current() : null;
        if (preview != null && preview.Stage != stage) ClosePreview();
        if (stage == null) return;
        if (preview == null)
        {
            var theme = AssetDatabase.LoadAssetAtPath<MapVisualTheme>(MapVisualTheme.AssetPath);
            if (theme == null)
            {
                isPreviewEnabled = false;
                Debug.LogWarning($"맵 그림 에셋을 찾지 못해 원본 그림으로 표시합니다. {MapVisualTheme.AssetPath}");
                return;
            }
            preview = new OfficialMapPreview(stage, theme);
        }
        preview.Refresh();
    }

    private void OnProjectChange() { paths = null; Repaint(); }
    private void OnSelectionChange() => Repaint();
    private void ResetStatus() { status = null; Repaint(); SceneView.RepaintAll(); }

    private void Refresh()
    {
        gimmicks = Palette.Load();
        gimmickLabels = gimmicks.Select(p => new GUIContent(Palette.Label(p), AssetDatabase.GetAssetPath(p))).ToArray();
        if (brush == Brush.Gimmick && (!selectedGimmick || !gimmicks.Contains(selectedGimmick))) SetBrush(Brush.Select);
        paths = Maps.Paths().OrderBy(p => StageSequence.StageNumber(Maps.Info(p).StageId)).ToArray();
        names = paths.Select(p => $"{Maps.Info(p).DisplayName}   ·   {Maps.Info(p).StageId}").ToArray();
        index = Mathf.Max(0, Array.IndexOf(paths, selectedPath));
        if (!isCreating) number = paths.Select(p => StageSequence.StageNumber(Maps.Info(p).StageId))
            .Where(n => n != int.MaxValue).DefaultIfEmpty(0).Max() + 1;
    }

    private static PrefabStage Current()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        return stage != null && stage.assetPath.StartsWith(Maps.Folder + "/", StringComparison.Ordinal)
            && stage.prefabContentsRoot != null && stage.prefabContentsRoot.GetComponent<QuantumOfficialStage>() ? stage : null;
    }

    private void OnInspectorUpdate()
    {
        if (editing != Current()) Repaint();
        UpdatePreview();
    }

    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("플레이를 중지하면 편집할 수 있습니다.", MessageType.Info);
            return;
        }
        var stage = Current();
        if (editing != stage)
        {
            editing = stage;
            selectedPath = stage?.assetPath;
            paths = null;
            SetBrush(Brush.Select);
            status = null;
            minimum = stage == null ? 2 : Maps.Content(stage.prefabContentsRoot.GetComponent<QuantumOfficialStage>().StageId)?.MinimumPlayers ?? 2;
        }
        if (paths == null) Refresh();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("본편 공식 맵", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            index = EditorGUILayout.Popup(index, names);
            if (paths.Length > 0) selectedPath = paths[index];
            using (new EditorGUI.DisabledScope(paths.Length == 0))
                if (GUILayout.Button("열기", GUILayout.Width(56))) OpenPath(paths[index]);
        }
        isCreating = EditorGUILayout.Foldout(isCreating, "새 맵 만들기", true);
        if (isCreating)
        {
            using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            number = EditorGUILayout.IntField("스테이지 번호", number);
            titleText = EditorGUILayout.TextField("표시 이름", titleText);
            isCopy = EditorGUILayout.ToggleLeft("위 목록에서 선택한 맵의 저장본 복사", isCopy);
            using var unavailable = new EditorGUI.DisabledScope(isCopy && paths.Length == 0);
            if (GUILayout.Button(isCopy ? "복사해서 열기" : "기본 바닥 · 시작 4곳 · 도착 1곳으로 만들기"))
                Run(() =>
                {
                    if (isCopy && editing != null && editing.assetPath == paths[index] && editing.scene.isDirty)
                        throw new InvalidOperationException("복사할 맵을 Ctrl+S로 먼저 저장하세요.");
                    var path = Maps.Create(number, titleText, isCopy ? paths[index] : null);
                    isCreating = false;
                    titleText = "";
                    paths = null;
                    OpenPath(path);
                });
        }
        EditorGUILayout.Space(8);
        if (stage == null)
            EditorGUILayout.HelpBox("목록에서 맵을 열거나 새로 만드세요. Prefab Mode의 Scene 뷰에서 편집합니다.", MessageType.Info);
        else DrawEditor(stage);
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, isError ? MessageType.Error : MessageType.Info);
        EditorGUILayout.EndScrollView();
    }

    private void OpenPath(string path)
    {
        EditorApplication.delayCall += () => Run(() =>
        {
            var stage = PrefabStageUtility.OpenPrefab(path);
            if (stage == null || stage.assetPath != path) return;
            var view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                view.in2DMode = true;
                view.Frame(new Bounds(stage.prefabContentsRoot.GetComponentInChildren<QuantumStageSpawnPoint>()?.transform.position ?? Vector3.zero,
                    new Vector3(24, 16, 1)), true);
            }
            Repaint();
        });
    }

    private void DrawEditor(PrefabStage stage)
    {
        var root = stage.prefabContentsRoot;
        var info = root.GetComponent<QuantumOfficialStage>();
        EditorGUILayout.LabelField($"편집 중   {info.StageId}" + (stage.scene.isDirty ? "  •  미저장" : ""), EditorStyles.boldLabel);
        var data = new SerializedObject(info);
        EditorGUILayout.PropertyField(data.FindProperty("displayName"), new GUIContent("표시 이름"));
        if (data.ApplyModifiedProperties()) ResetStatus();
        minimum = EditorGUILayout.IntSlider("등록할 최소 인원", minimum, 1, 4);
        var spawns = root.GetComponentsInChildren<QuantumStageSpawnPoint>().OrderBy(c => c.transform.position.x)
            .ThenBy(c => c.transform.position.y).ToArray();
        var goals = root.GetComponentsInChildren<QuantumStageGoal>();
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("바로 찾기", GUILayout.Width(66));
            for (int i = 0; i < spawns.Length; i++)
                if (GUILayout.Button($"{i + 1}P")) FocusObject(spawns[i]);
            if (goals.Length > 0 && GUILayout.Button($"도착 {goals.Length}"))
                FocusObject(goals[(Array.FindIndex(goals, g => g.gameObject == Selection.activeGameObject) + 1) % goals.Length]);
        }
        if (spawns.Length == 0 || goals.Length == 0)
            EditorGUILayout.HelpBox("시작점과 도착점을 각각 하나 이상 두세요.", MessageType.Warning);

        EditorGUILayout.Space(8);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Scene 도구", EditorStyles.boldLabel);
            bool isEnabled = GUILayout.Toggle(isPreviewEnabled, "플레이 화면 그림으로 보기", GUILayout.ExpandWidth(false));
            if (isEnabled != isPreviewEnabled)
            {
                isPreviewEnabled = isEnabled;
                UpdatePreview();
                SceneView.RepaintAll();
            }
        }
        int next = GUILayout.SelectionGrid(brush == Brush.Gimmick ? -1 : (int)brush, Labels, 5, GUILayout.Height(54));
        if (next >= 0 && next != (int)brush) SetBrush((Brush)next);
        DrawPalette(root);
        EditorGUILayout.HelpBox(brush == Brush.Select
            ? "Scene에서 표식이나 장치를 선택하세요. W 이동 · Ctrl+D 복제 · Delete 삭제. 크기와 장치 설정은 Inspector에서 수정합니다."
            : brush <= Brush.Erase ? "드래그로 사각형 채우기 · Shift로 해당 지형 지우기 · Esc로 선택 복귀"
            : "클릭으로 한 칸에 배치합니다. Ctrl을 누르면 격자에 맞추지 않습니다. Esc로 선택 복귀", MessageType.None);
        showObjects = EditorGUILayout.Foldout(showObjects, "장치 찾기", true);
        if (showObjects)
        {
            search = EditorGUILayout.TextField("이름 또는 컴포넌트", search);
            foreach (var item in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!item || !item.GetType().Name.StartsWith("QuantumStage", StringComparison.Ordinal)) continue;
                string text = $"{item.name}   ·   {item.GetType().Name.Substring("QuantumStage".Length)}";
                if (text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 && GUILayout.Button(text, EditorStyles.miniButton))
                    FocusObject(item);
            }
        }
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("저장과 게임 반영", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Ctrl+S로 프리팹 저장 후 등록하세요. 최소 인원은 등록할 때 적용됩니다.", EditorStyles.wordWrappedMiniLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("현재 배치 검사", GUILayout.Height(28))) Run(() =>
            {
                Maps.CheckIdentity(info.StageId, stage.assetPath);
                string hash = Maps.Validate(root);
                status = Maps.Content(info.StageId)?.ContentHash == hash ? "검사 통과 · 등록된 판정과 일치합니다." : "검사 통과 · 게임에 반영하려면 등록하세요.";
            });
            using (new EditorGUI.DisabledScope(stage.scene.isDirty))
                if (GUILayout.Button("변환 및 등록…", GUILayout.Height(28))) Run(() => Publish(stage, info));
        }
    }

    private void DrawPalette(GameObject root)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"기믹  {gimmicks.Length}", EditorStyles.boldLabel, GUILayout.Width(80));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("폴더 보기", EditorStyles.miniButton))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<DefaultAsset>(Palette.Folder));
            if (GUILayout.Button("새로고침", EditorStyles.miniButton)) paths = null;
        }
        if (gimmicks.Length > 0)
        {
            int current = brush == Brush.Gimmick ? Array.IndexOf(gimmicks, selectedGimmick) : -1;
            int columns = Mathf.Max(2, Mathf.FloorToInt((position.width - 24) / 95));
            int rows = Mathf.CeilToInt((float)gimmicks.Length / columns);
            int next = GUILayout.SelectionGrid(current, gimmickLabels, columns, GUILayout.Height(rows * 26));
            if (next >= 0 && next != current)
            {
                selectedGimmick = gimmicks[next];
                SetBrush(Brush.Gimmick);
            }
        }
        showRegistration = EditorGUILayout.Foldout(showRegistration, "선택한 장치를 기믹으로 저장", true);
        if (!showRegistration) return;
        using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Hierarchy에서 장치와 연결 대상을 함께 선택하세요. 마지막으로 선택한 장치가 배치 기준점입니다.", EditorStyles.wordWrappedLabel);
        fileName = EditorGUILayout.TextField("파일명 (영문)", fileName);
        displayName = EditorGUILayout.TextField("버튼 이름 (선택)", displayName);
        if (GUILayout.Button("새 기믹 등록"))
            Run(() =>
            {
                var parts = Selection.transforms.OrderByDescending(t => t == Selection.activeTransform).ToArray();
                var prefab = Palette.Save(root, parts, fileName.Trim(), displayName);
                paths = null;
                fileName = displayName = "";
                showRegistration = false;
                status = $"기믹 등록 완료 · {Palette.Label(prefab)}";
                EditorGUIUtility.PingObject(prefab);
            });
    }

    private void Publish(PrefabStage stage, QuantumOfficialStage info)
    {
        string path = stage.assetPath;
        Maps.CheckIdentity(info.StageId, path);
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isDirty && string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("베이크할 씬을 추가로 열 수 있도록 이름 없는 씬을 먼저 저장하세요.");
            if (scene.path == $"{Writer.SceneRoot}/{info.StageId}.unity")
                throw new InvalidOperationException("해당 맵의 베이크 씬을 닫고 다시 등록하세요.");
        }
        if (!EditorUtility.DisplayDialog("본편 공식 맵 반영", $"{info.DisplayName} ({info.StageId})\n최소 {minimum}인으로 게임 목록과 베이크 데이터를 갱신합니다.", "등록", "취소")) return;
        var content = Writer.Write(path);
        var asset = new SerializedObject(content);
        asset.FindProperty("minimumPlayers").intValue = minimum;
        asset.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(content);
        status = $"등록 완료 · {content.DisplayName} · 최소 {content.MinimumPlayers}인";
        EditorGUIUtility.PingObject(content);
    }

    private void FocusObject(Component target)
    {
        SetBrush(Brush.Select);
        Selection.activeGameObject = target.gameObject;
        SceneView.lastActiveSceneView?.Frame(new Bounds(target.transform.position, Vector3.one * 9), true);
    }

    private void SetBrush(Brush value)
    {
        CancelDrag();
        brush = value;
        Repaint();
        SceneView.RepaintAll();
    }

    private void CancelDrag()
    {
        if (dragId != 0 && GUIUtility.hotControl == dragId) GUIUtility.hotControl = 0;
        start = null;
        dragId = 0;
    }

    private void OnScene(SceneView view)
    {
        // 창이 다른 탭에 가려 OnGUI가 돌지 않아도 방금 연 맵의 그림은 바뀌어야 한다.
        if (Event.current.type == EventType.Layout) UpdatePreview();
        if (EditorApplication.isPlayingOrWillChangePlaymode || editing == null || editing != Current()) return;
        var root = editing.prefabContentsRoot;
        var e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && brush != Brush.Select)
        {
            SetBrush(Brush.Select);
            e.Use();
            return;
        }
        if (brush == Brush.Select)
        {
            DrawMarkers(root);
            DrawLinks(root);
            return;
        }
        if (e.alt || Tools.current == Tool.View || !view.in2DMode || e.type == EventType.Ignore)
        {
            CancelDrag();
            return;
        }
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (!new Plane(Vector3.forward, 0).Raycast(ray, out float distance)) return;
        var map = (brush == Brush.Through ? Maps.Through(root) : null) ?? Maps.Ground(root);
        if (map == null) return;
        var world = ray.GetPoint(distance);
        world.z = 0;
        var cell = map.WorldToCell(world);
        cell.z = 0;
        bool isTile = brush <= Brush.Erase;
        bool isErase = brush == Brush.Erase || e.shift && isTile;
        var point = !isTile && e.control ? world : map.GetCellCenterWorld(cell);
        point.z = 0;
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
        if (e.type == EventType.Repaint && (mouseOverWindow == view || start.HasValue))
        {
            var min = map.CellToWorld(Vector3Int.Min(start ?? cell, cell));
            var max = map.CellToWorld(Vector3Int.Max(start ?? cell, cell) + new Vector3Int(1, 1, 0));
            var tint = isErase ? Color.red : Color.cyan;
            Handles.DrawSolidRectangleWithOutline(new[] { min, new Vector3(min.x, max.y), max, new Vector3(max.x, min.y) },
                tint * new Color(1, 1, 1, 0.22f), tint);
            string label = brush == Brush.Gimmick ? (selectedGimmick ? Palette.Label(selectedGimmick) : "기믹 없음") : Labels[(int)brush];
            Handles.Label(point + Vector3.up, $"{label}   {cell.x}, {cell.y}");
        }
        if (e.type == EventType.MouseDown && e.button == 0 && HandleUtility.nearestControl == id)
        {
            start = cell;
            GUIUtility.hotControl = dragId = id;
            e.Use();
        }
        else if (start.HasValue && GUIUtility.hotControl == id && e.type == EventType.MouseUp && e.button == 0)
        {
            var from = start.Value;
            CancelDrag();
            e.Use();
            Run(() =>
            {
                if (isTile) Maps.Paint(root, brush, from, cell, isErase);
                else
                {
                    Selection.activeGameObject = Maps.Place(root, brush, point, selectedGimmick);
                    SetBrush(Brush.Select);
                }
                EditorSceneManager.MarkSceneDirty(editing.scene);
            });
        }
    }

    private static void DrawLinks(GameObject root)
    {
        var selected = Selection.activeTransform;
        if (!selected || !selected.IsChildOf(root.transform)) return;
        using var color = new Handles.DrawingScope(Color.yellow);
        if (selected.TryGetComponent<QuantumStageSwitch>(out var button))
        {
            Component target = button.Target != null ? button.Target : button.Conveyor;
            if (target) Handles.DrawDottedLine(selected.position, target.transform.position, 4);
        }
        if (!selected.TryGetComponent<QuantumStageMotion>(out var motion)) return;
        var data = new SerializedObject(motion);
        if (data.FindProperty("kind").enumValueIndex == (int)QuantumMotionKind.RotatingTrap) return;
        var points = data.FindProperty("waypoints");
        Vector3 previous = selected.position;
        for (int i = 1; i < points.arraySize; i++)
        {
            var offset = points.GetArrayElementAtIndex(i);
            Vector3 point = selected.position + (Vector3)offset.vector2Value;
            Handles.DrawDottedLine(previous, point, 4);
            EditorGUI.BeginChangeCheck();
            var moved = Handles.FreeMoveHandle(point, HandleUtility.GetHandleSize(point) * 0.09f,
                Vector3.one * 0.5f, Handles.RectangleHandleCap);
            if (EditorGUI.EndChangeCheck()) offset.vector2Value = moved - selected.position;
            previous = point;
        }
        data.ApplyModifiedProperties();
    }

    private static void DrawMarkers(GameObject root)
    {
        foreach (var item in root.GetComponentsInChildren<MonoBehaviour>())
        {
            string label = item switch
            {
                QuantumStageSpawnPoint => "시작",
                QuantumStageGoal => "도착",
                QuantumStageBox => "상자",
                QuantumStageRope => "로프",
                QuantumStageCheckpoint c => $"저장 {c.CheckpointId}",
                _ => null
            };
            if (label == null) continue;
            var p = item.transform.position;
            Handles.Label(p + Vector3.up * 0.4f, label);
            if (Selection.activeGameObject == item.gameObject) continue;
            float size = HandleUtility.GetHandleSize(p) * 0.09f;
            using var color = new Handles.DrawingScope(item is QuantumStageGoal ? Color.green : Color.cyan);
            if (Handles.Button(p, Quaternion.identity, size, size, Handles.DotHandleCap)) Selection.activeGameObject = item.gameObject;
        }
    }

    private void Run(Action action)
    {
        status = null;
        isError = false;
        try { action(); }
        catch (Exception error)
        {
            isError = true;
            status = error.Message;
            Debug.LogWarning($"공식 맵 에디터 {editing?.assetPath}\n{error}");
        }
        Repaint();
    }
}
