using System;
using System.Linq;
using FlipFriends.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Brush = OfficialMapAuthoring.Brush;
using Palette = OfficialGimmickPalette;

public static class OfficialMapEditorChecks
{
    [MenuItem("Tools/Flip Friends/Quantum/공식 맵 편집기 검사")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("정지 상태에서 검사하세요.");
        int number = UnityEngine.Random.Range(1000000, 2000000);
        string path = OfficialMapAuthoring.Create(number, "편집기 검사", null);
        string copy = null;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            string hash = OfficialMapAuthoring.Validate(prefab);
            bool isRejected = false;
            try { OfficialMapAuthoring.CheckIdentity($"official-stage-{number}", null); }
            catch (InvalidOperationException error) { Debug.Log($"예상한 중복 거부 {error.Message}"); isRejected = true; }
            if (!isRejected) throw new InvalidOperationException("중복 ID 허용");
            copy = OfficialMapAuthoring.Create(number + 1, "복사 검사", path);
            var root = PrefabUtility.LoadPrefabContents(copy);
            try
            {
                var start = new Vector3Int(-5, 7, 0);
                var end = new Vector3Int(5, 7, 0);
                OfficialMapAuthoring.Paint(root, Brush.Ground, start, end, false);
                if (!OfficialMapAuthoring.Ground(root).HasTile(end)) throw new InvalidOperationException("지형 그리기 실패");
                OfficialMapAuthoring.Paint(root, Brush.Ground, end, start, true);
                if (OfficialMapAuthoring.Ground(root).HasTile(start)) throw new InvalidOperationException("지형 지우기 실패");
                OfficialMapAuthoring.Paint(root, Brush.Through, start, end, false);
                OfficialMapAuthoring.Place(root, Brush.Box, new Vector3(-6, 3.5f));
                OfficialMapAuthoring.Place(root, Brush.Rope, new Vector3(-4, 3.5f));
                CheckPalette(root, number);
                var data = QuantumOfficialStageWriter.Read(root).Data;
                if (data.spawns.Length != 4 || data.goals.Length != 1 || data.boxes.Length != 1 || data.ropes.Length != 1 ||
                    data.traps.Length != 3 || data.launchers.Length != 2 || data.cannons.Length != 1 || data.oneWays.Length != 1 ||
                    data.switches.Length != 3 || data.conveyors.Length != 1 || data.motions.Length != 6)
                    throw new InvalidOperationException("배치한 장치와 변환 결과가 다릅니다.");
                var edited = OfficialMapAuthoring.Validate(root);
                PrefabUtility.SaveAsPrefabAsset(root, copy);
                if (edited != OfficialMapAuthoring.Validate(AssetDatabase.LoadAssetAtPath<GameObject>(copy)))
                    throw new InvalidOperationException("저장 후 해시 변경");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            if (OfficialMapAuthoring.Validate(prefab) != hash) throw new InvalidOperationException("원본 변경");
            if (Application.isBatchMode) CheckPrefabMode(path, hash);
            Debug.Log("공식 맵 편집기 검사 통과");
        }
        finally
        {
            if (copy != null) AssetDatabase.DeleteAsset(copy);
            AssetDatabase.DeleteAsset(path);
        }
    }

    private static void CheckPalette(GameObject root, int number)
    {
        var items = Palette.Load();
        GameObject Place(string name, float x, float y) => OfficialMapAuthoring.Place(root, Brush.Gimmick,
            new Vector3(x, y), items.Single(p => p.name == name));
        Place("Spike", 0, 3.5f);
        Place("Spring", 2, 3.5f);
        Place("Bounce", 4, 3.5f);
        Place("Cannon", 6, 3.5f);
        Place("Platform", -12, 10);
        Place("Conveyor", 8, 10);
        Place("MovingTrap", 12, 6);
        var first = Place("Checkpoint", -2, 3.5f).GetComponent<QuantumStageCheckpoint>();
        var second = Place("Checkpoint", -8, 3.5f).GetComponent<QuantumStageCheckpoint>();
        if (second.CheckpointId != first.CheckpointId + 1) throw new InvalidOperationException("저장 지점 번호 충돌");
        var button = Place("Switch", -1, 12).GetComponentInChildren<QuantumStageSwitch>();
        string file = $"CheckGimmick{number}";
        string path = $"{Palette.Folder}/{file}.prefab";
        if (AssetDatabase.LoadMainAssetAtPath(path)) throw new InvalidOperationException("검사용 파일명 충돌");
        try
        {
            bool isRejected = false;
            try { Palette.Save(root, new[] { button.transform }, file, "연결 누락"); }
            catch (InvalidOperationException error) { Debug.Log($"예상한 외부 참조 거부 {error.Message}"); isRejected = true; }
            if (!isRejected) throw new InvalidOperationException("연결 대상 누락 허용");
            var template = Palette.Save(root, new[] { button.transform, button.Target.transform }, file, "기믹 검사");
            var loaded = Palette.Load().Single(p => AssetDatabase.GetAssetPath(p) == path);
            if (loaded != template || Palette.Label(loaded) != "기믹 검사")
                throw new InvalidOperationException("기믹 자동 등록 실패");
            foreach (int x in new[] { -9, 7 })
            {
                var copy = OfficialMapAuthoring.Place(root, Brush.Gimmick, new Vector3(x, 14), loaded);
                var linked = copy.GetComponentInChildren<QuantumStageSwitch>();
                if (!linked.Target.transform.IsChildOf(copy.transform) || linked.transform.position != new Vector3(x, 14) ||
                    linked.Target.transform.position != new Vector3(x + 3, 14))
                    throw new InvalidOperationException("기믹 내부 연결이나 상대 위치 변경");
            }
            if (root.GetComponentsInChildren<QuantumStageTerrainToggle>().Select(t => t.Group).Distinct().Count() != 3)
                throw new InvalidOperationException("스위치 그룹 충돌");
        }
        finally
        {
            if (AssetDatabase.LoadMainAssetAtPath(path)) AssetDatabase.DeleteAsset(path);
        }
        if (Palette.Load().Any(p => p.name == file)) throw new InvalidOperationException("삭제한 기믹이 팔레트에 남았습니다.");
        Debug.Log($"기믹 {items.Length}종 목록 확인 및 묶음 등록·복제·분리·삭제 통과");
    }

    private static void CheckPrefabMode(string path, string hash)
    {
        EditorSceneManager.OpenScene("Assets/00_Scenes/Main.unity");
        var stage = PrefabStageUtility.OpenPrefab(path);
        try
        {
            var root = stage.prefabContentsRoot;
            var cell = new Vector3Int(10, 3, 0);
            Undo.IncrementCurrentGroup();
            OfficialMapAuthoring.Paint(root, Brush.Ground, cell, cell, false);
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            if (OfficialMapAuthoring.Ground(root).HasTile(cell)) throw new InvalidOperationException("실행 취소 실패");
            Undo.PerformRedo();
            if (!OfficialMapAuthoring.Ground(root).HasTile(cell)) throw new InvalidOperationException("다시 실행 실패");
            Undo.PerformUndo();
            if (OfficialMapAuthoring.Validate(root) != hash) throw new InvalidOperationException("실행 취소 후 해시 변경");
            Undo.IncrementCurrentGroup();
            OfficialMapAuthoring.Place(root, Brush.Gimmick, new Vector3(1, 5), Palette.Load().Single(p => p.name == "Switch"));
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            if (OfficialMapAuthoring.Validate(root) != hash) throw new InvalidOperationException("기믹 실행 취소 실패");
            Undo.PerformRedo();
            if (!root.GetComponentInChildren<QuantumStageSwitch>().Target) throw new InvalidOperationException("기믹 연결 복구 실패");
            Undo.PerformUndo();
            if (QuantumOfficialStageWriter.ReadPrefab(path).Data.spawns.Length != 4)
                throw new InvalidOperationException("Prefab Mode에서 등록 원본 읽기 실패");
            Debug.Log("Prefab Mode 실행 취소 및 다시 실행 통과");
        }
        finally
        {
            stage.ClearDirtiness();
            StageUtility.GoToMainStage();
        }
    }

    public static void CheckPublished()
    {
        int count = 0;
        foreach (var path in OfficialMapAuthoring.Paths())
        {
            var info = OfficialMapAuthoring.Info(path);
            var content = OfficialMapAuthoring.Content(info.StageId);
            if (content == null) continue;
            OfficialMapAuthoring.CheckIdentity(info.StageId, path);
            if (OfficialMapAuthoring.Validate(info.gameObject) != content.ContentHash)
                throw new InvalidOperationException($"등록된 해시와 다릅니다. {path}");
            count++;
        }
        Debug.Log($"공식 맵 {count}개 해시 일치");
        Run();
    }
}
