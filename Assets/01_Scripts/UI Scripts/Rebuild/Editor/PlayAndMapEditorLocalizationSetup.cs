using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

// QuantumPlay HUD·결과 배너와 MapEditor 인터페이스에 LocalizedLabel을 연결하고
// Menu String Table(en/ko)에 관련 번역 키를 등록한다.
public static class PlayAndMapEditorLocalizationSetup
{
    private const string QuantumPlayScenePath = "Assets/00_Scenes/QuantumPlay.unity";
    private const string MapEditorScenePath = "Assets/00_Scenes/MapEditor.unity";
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";

    private static readonly (string Key, string Ko, string En)[] Entries =
    {
        // QuantumPlay 정적 HUD / 결과 배너
        ("play.status.playing", "플레이 중", "Playing"),
        ("play.result.title", "스테이지 완료!", "Stage Complete!"),
        ("play.result.message", "전원이 도착했어요.", "Everyone reached the goal."),
        ("play.result.retry", "다시 하기", "Play Again"),
        ("play.result.menu", "메뉴", "Menu"),
        ("play.exit_to_menu", "메뉴로 종료", "Exit to Menu"),

        // QuantumPlay 런타임 동적 문자열
        ("맵 에디터 테스트", "맵 에디터 테스트", "Map Editor Test"),
        ("온라인", "온라인", "Online"),
        ("오프라인", "오프라인", "Offline"),
        ("플레이 중 · {0}", "플레이 중 · {0}", "Playing · {0}"),
        ("{0}P 들고 있음 · ", "{0}P 들고 있음 · ", "Carrying P{0} · "),
        ("{0} 던지기 / {1}+{0} 놓기", "{0} 던지기 / {1}+{0} 놓기", "{0} Throw / {1}+{0} Drop"),
        ("들려 있음 · 잠시 후 탈출 가능", "들려 있음 · 잠시 후 탈출 가능", "Being carried · Escape ready soon"),
        ("이동 / {0} 탈출", "이동 / {0} 탈출", "Move / {0} Escape"),
        ("{0} 도착", "{0} 도착", "{0} Goal"),
        ("전원 도착! 스테이지를 완료했습니다.", "전원 도착! 스테이지를 완료했습니다.", "Everyone arrived! Stage complete."),
        ("Quantum 세션이 중단되었습니다. 준비 화면에서 다시 시작할 수 있습니다.", "Quantum 세션이 중단되었습니다. 준비 화면에서 다시 시작할 수 있습니다.", "The session ended. You can start again from the setup screen."),
        ("참가자 연결이 종료되어 준비 화면으로 돌아왔습니다. 다시 시작할 수 있습니다.", "참가자 연결이 종료되어 준비 화면으로 돌아왔습니다. 다시 시작할 수 있습니다.", "A player disconnected. Returned to the setup screen."),
        ("Quantum 플레이를 종료했습니다. 다시 시작할 수 있습니다.", "Quantum 플레이를 종료했습니다. 다시 시작할 수 있습니다.", "Exited play session. You can start again anytime."),

        // MapEditor 정적 UI 라벨
        ("editor.map_label", "맵", "Map"),
        ("editor.map_name_placeholder", "맵 이름...", "Map name..."),
        ("editor.new_map", "새 맵", "New Map"),
        ("editor.load", "불러오기", "Load"),
        ("editor.save", "저장", "Save"),
        ("editor.exit", "나가기", "Exit"),
        ("editor.play_test", "테스트 플레이", "Play Test"),
        ("editor.objects_title", "오브젝트", "Objects"),
        ("editor.tools_title", "도구", "Tools"),
        ("editor.tool.place", "배치", "Place"),
        ("editor.tool.eraser", "지우개", "Eraser"),
        ("editor.tool.rotate", "회전", "Rotate"),
        ("editor.tool.flip", "반전", "Flip"),
        ("editor.load_popup_title", "저장된 맵 불러오기", "Load Saved Map"),
        ("editor.confirm_title", "확인", "Confirm"),
        ("editor.confirm", "확인", "Confirm"),
        ("editor.cancel", "취소", "Cancel"),

        // MapEditor 팔레트 오브젝트
        ("palette.essential.player_spawn", "플레이어 시작 지점", "Player Spawn"),
        ("palette.essential.finish", "도착 지점", "Goal"),
        ("palette.terrain.ground.basic", "기본 바닥", "Basic Ground"),
        ("palette.terrain.rope", "로프", "Rope"),
        ("palette.interactive.box", "상자", "Box"),
        ("palette.obstacle.cannon", "대포", "Cannon"),
        ("플레이어 시작 지점", "플레이어 시작 지점", "Player Spawn"),
        ("도착 지점", "도착 지점", "Goal"),

        // MapEditor 런타임 HUD / 검증 / 오류 메시지
        ("오브젝트를 선택하세요", "오브젝트를 선택하세요", "Select an object"),
        ("선택됨\n{0}", "선택됨\n{0}", "Selected\n{0}"),
        ("배치 도구 · {0} 선택됨", "배치 도구 · {0} 선택됨", "Place Tool · {0}"),
        ("지우개 도구 선택됨", "지우개 도구 선택됨", "Eraser Tool Selected"),
        ("새 맵 생성: {0}", "새 맵 생성: {0}", "Created new map: {0}"),
        ("테스트 플레이를 시작합니다...", "테스트 플레이를 시작합니다...", "Starting play test..."),
        ("테스트 플레이를 시작하지 못했습니다.", "테스트 플레이를 시작하지 못했습니다.", "Could not start play test."),
        ("저장된 맵이 없습니다.", "저장된 맵이 없습니다.", "No saved maps."),
        ("삭제", "삭제", "Delete"),
        ("'{0}' 맵이 이미 존재합니다.\n덮어쓰시겠습니까?", "'{0}' 맵이 이미 존재합니다.\n덮어쓰시겠습니까?", "Map '{0}' already exists.\nOverwrite it?"),
        ("'{0}' 맵을 삭제하시겠습니까?\n이 작업은 되돌릴 수 없습니다.", "'{0}' 맵을 삭제하시겠습니까?\n이 작업은 되돌릴 수 없습니다.", "Delete map '{0}'?\nThis cannot be undone."),
        ("삭제를 취소했습니다.", "삭제를 취소했습니다.", "Deletion canceled."),
        ("저장을 취소했습니다.", "저장을 취소했습니다.", "Save canceled."),
        ("저장 완료: {0}", "저장 완료: {0}", "Saved: {0}"),
        ("삭제 완료: {0}", "삭제 완료: {0}", "Deleted: {0}"),
        ("플레이 가능성 검증 통과", "플레이 가능성 검증 통과", "Validation passed"),
        ("테스트 플레이를 실행할 수 있어요", "테스트 플레이를 실행할 수 있어요", "Ready to play test"),
        ("시작점과 도착점을 배치하면 테스트할 수 있어요", "시작점과 도착점을 배치하면 테스트할 수 있어요", "Place a spawn and a goal to play test"),
        ("플레이 가능 · 경고 {0}건", "플레이 가능 · 경고 {0}건", "Playable · {0} warning(s)"),
        ("{0} 외 {1}건", "{0} 외 {1}건", "{0} (+{1} more)"),
        ("맵 이름을 변경할 수 없습니다.", "맵 이름을 변경할 수 없습니다.", "Cannot change map name."),
        ("플레이 가능성 검증 오류를 먼저 해결하세요.", "플레이 가능성 검증 오류를 먼저 해결하세요.", "Fix validation errors first."),
        ("Main 씬에서 맵 에디터로 들어와야 테스트 플레이할 수 있습니다.", "Main 씬에서 맵 에디터로 들어와야 테스트 플레이할 수 있습니다.", "Enter Map Editor from Main to play test."),
        ("Quantum 세션을 시작하거나 정리하는 중입니다.", "Quantum 세션을 시작하거나 정리하는 중입니다.", "Session is starting or closing."),
        ("저장할 현재 맵 데이터가 없습니다.", "저장할 현재 맵 데이터가 없습니다.", "No map data to save."),
        ("맵 이름을 입력하세요.", "맵 이름을 입력하세요.", "Enter a map name."),
        ("맵 이름에는 '..'를 사용할 수 없습니다.", "맵 이름에는 '..'를 사용할 수 없습니다.", "Map name cannot contain '..'."),
        ("맵 이름에 파일명으로 사용할 수 없는 문자가 있습니다.", "맵 이름에 파일명으로 사용할 수 없는 문자가 있습니다.", "Map name contains invalid filename characters."),
        ("맵 이름은 마침표로 끝날 수 없습니다.", "맵 이름은 마침표로 끝날 수 없습니다.", "Map name cannot end with a period."),
        ("'{0}'은(는) 파일명으로 사용할 수 없는 이름입니다.", "'{0}'은(는) 파일명으로 사용할 수 없는 이름입니다.", "'{0}' cannot be used as a filename."),
        ("저장 폴더 밖의 경로에는 접근할 수 없습니다.", "저장 폴더 밖의 경로에는 접근할 수 없습니다.", "Cannot access paths outside the save folder."),
        ("맵을 저장할 수 없습니다", "맵을 저장할 수 없습니다", "Could not save map"),
        ("맵을 불러올 수 없습니다", "맵을 불러올 수 없습니다", "Could not load map"),
        ("맵을 삭제할 수 없습니다", "맵을 삭제할 수 없습니다", "Could not delete map"),
        ("맵 파일을 확인할 수 없습니다", "맵 파일을 확인할 수 없습니다", "Could not check map file"),
        ("맵 저장 중 오류가 발생했습니다", "맵 저장 중 오류가 발생했습니다", "Error while saving map"),
        ("맵 불러오기 중 오류가 발생했습니다", "맵 불러오기 중 오류가 발생했습니다", "Error while loading map"),
        ("맵 삭제 중 오류가 발생했습니다", "맵 삭제 중 오류가 발생했습니다", "Error while deleting map"),
        ("맵 파일 존재 여부 확인 중 오류가 발생했습니다", "맵 파일 존재 여부 확인 중 오류가 발생했습니다", "Error while checking map file"),
        ("맵 파일을 찾을 수 없습니다", "맵 파일을 찾을 수 없습니다", "Map file not found"),
        ("삭제할 맵 파일을 찾을 수 없습니다", "삭제할 맵 파일을 찾을 수 없습니다", "Map file to delete not found"),
        ("MapId가 없거나 정규 GUID 형식이 아닙니다.", "MapId가 없거나 정규 GUID 형식이 아닙니다.", "Map ID is missing or invalid."),
        ("팔레트가 없어 맵을 검증할 수 없습니다.", "팔레트가 없어 맵을 검증할 수 없습니다.", "Cannot validate map without palette."),
        ("맵 데이터 또는 오브젝트 목록이 없습니다.", "맵 데이터 또는 오브젝트 목록이 없습니다.", "Map data or object list is missing."),
        ("{0}은(는) 최소 {1}개가 필요하지만 현재 {2}개입니다.", "{0}은(는) 최소 {1}개가 필요하지만 현재 {2}개입니다.", "Need at least {1} {0} (current: {2})."),
        ("{0}은(는) 최대 {1}개만 배치할 수 있습니다.", "{0}은(는) 최대 {1}개만 배치할 수 있습니다.", "At most {1} {0} allowed."),
        ("오브젝트 #{0}의 팔레트 ID가 없거나 등록되지 않았습니다.", "오브젝트 #{0}의 팔레트 ID가 없거나 등록되지 않았습니다.", "Object #{0} has an unknown palette ID."),
        ("오브젝트 #{0} ({1})의 좌표가 맵 경계 밖입니다: {2}", "오브젝트 #{0} ({1})의 좌표가 맵 경계 밖입니다: {2}", "Object #{0} ({1}) is out of map bounds: {2}"),
        ("오브젝트 #{0} ({1})과 #{2} ({3})의 위치가 겹칩니다.", "오브젝트 #{0} ({1})과 #{2} ({3})의 위치가 겹칩니다.", "Objects #{0} ({1}) and #{2} ({3}) overlap."),
    };

    public static void RunAllAndFrames()
    {
        UiFrameFamilyApplier.Run();
        Run();
    }

    [MenuItem("Tools/Flip Friends/UI/Setup Play And MapEditor Localization")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 다국어 테이블과 씬을 갱신할 수 없습니다.");
            return;
        }

        UpdateMenuStringTable();
        WireQuantumPlayScene();
        WireMapEditorScene();

        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PlayAndMapEditorLocalizationSetup] QuantumPlay 및 MapEditor 다국어 테이블·씬 연결을 완료했습니다.");
    }

    private static void UpdateMenuStringTable()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.TableName);
        if (collection == null)
        {
            Debug.LogError($"StringTableCollection '{GameLanguage.TableName}'을 찾을 수 없습니다.");
            return;
        }

        StringTable koTable = collection.GetTable(GameLanguage.Korean) as StringTable;
        StringTable enTable = collection.GetTable(GameLanguage.English) as StringTable;
        if (koTable == null || enTable == null)
        {
            Debug.LogError("Menu 테이블의 ko/en 로케일 테이블을 찾을 수 없습니다.");
            return;
        }

        int added = 0;
        foreach (var (key, ko, en) in Entries)
        {
            if (koTable.GetEntry(key) == null)
            {
                koTable.AddEntry(key, ko);
                added++;
            }
            if (enTable.GetEntry(key) == null)
            {
                enTable.AddEntry(key, en);
            }
        }

        EditorUtility.SetDirty(collection.SharedData);
        EditorUtility.SetDirty(koTable);
        EditorUtility.SetDirty(enTable);
        Debug.Log($"[PlayAndMapEditorLocalizationSetup] Menu 테이블 업데이트 완료 (신규 키 {added}건 추가).");
    }

    private static void WireQuantumPlayScene()
    {
        var scene = EditorSceneManager.OpenScene(QuantumPlayScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;
        var root = canvas.transform;

        AttachLocalized(FindDescendant(root, "HudMapTitle"), "play.status.playing");
        AttachLocalized(FindDescendant(root, "ResultTitle"), "play.result.title");
        AttachLocalized(FindDescendant(root, "ResultMessage"), "play.result.message");
        AttachButtonLocalized(FindDescendant(root, "Result Retry Button"), "play.result.retry");
        AttachButtonLocalized(FindDescendant(root, "Result Menu Button"), "play.result.menu");
        AttachButtonLocalized(FindDescendant(root, "Exit Play Button"), "play.exit_to_menu");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void WireMapEditorScene()
    {
        var scene = EditorSceneManager.OpenScene(MapEditorScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;
        var root = canvas.transform;

        AttachLocalized(FindDescendant(root, "MapNameLabel"), "editor.map_label");
        var mapNameInput = FindDescendant(root, "MapNameInput")?.GetComponent<TMP_InputField>();
        if (mapNameInput != null && mapNameInput.placeholder != null)
            AttachLocalized(mapNameInput.placeholder.transform, "editor.map_name_placeholder");

        AttachButtonLocalized(FindDescendant(root, "NewMapButton"), "editor.new_map");
        AttachButtonLocalized(FindDescendant(root, "LoadButton"), "editor.load");
        AttachButtonLocalized(FindDescendant(root, "SaveButton"), "editor.save");
        AttachButtonLocalized(FindDescendant(root, "ReturnButton"), "editor.exit");
        AttachButtonLocalized(FindDescendant(root, "TestPlayButton"), "editor.play_test");

        AttachLocalized(FindDescendant(root, "PaletteTitle"), "editor.objects_title");
        var toolRail = FindDescendant(root, "ToolRail");
        if (toolRail != null)
            AttachLocalized(toolRail.Find("Title"), "editor.tools_title");

        AttachButtonLocalized(FindDescendant(root, "PlaceButton"), "editor.tool.place");
        AttachButtonLocalized(FindDescendant(root, "DeleteButton"), "editor.tool.eraser");
        AttachButtonLocalized(FindDescendant(root, "RotateButton"), "editor.tool.rotate");
        AttachButtonLocalized(FindDescendant(root, "FlipButton"), "editor.tool.flip");

        var loadPopup = FindDescendant(root, "LoadPopup");
        if (loadPopup != null)
            AttachLocalized(loadPopup.Find("Title"), "editor.load_popup_title");

        var overwriteDialog = FindDescendant(root, "OverwritePopup")?.Find("Dialog");
        if (overwriteDialog != null)
        {
            AttachLocalized(overwriteDialog.Find("Title"), "editor.confirm_title");
            AttachButtonLocalized(overwriteDialog.Find("ConfirmButton"), "editor.confirm");
            AttachButtonLocalized(overwriteDialog.Find("CancelButton"), "editor.cancel");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void AttachButtonLocalized(Transform buttonRoot, string key)
    {
        if (buttonRoot == null) return;
        var pb = buttonRoot.GetComponent<PixelButton>();
        Transform labelTransform = pb != null && pb.Label != null
            ? pb.Label.transform
            : buttonRoot.GetComponentInChildren<TMP_Text>(true)?.transform;
        AttachLocalized(labelTransform, key);
    }

    private static void AttachLocalized(Transform target, string key)
    {
        if (target == null) return;
        if (!target.TryGetComponent<TMP_Text>(out _)) return;

        var localized = target.GetComponent<LocalizedLabel>();
        if (localized == null)
            localized = target.gameObject.AddComponent<LocalizedLabel>();

        var so = new SerializedObject(localized);
        so.FindProperty("key").stringValue = key;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(localized);
        PrefabUtility.RecordPrefabInstancePropertyModifications(localized);
    }

    private static Transform FindDescendant(Transform root, string targetName)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == targetName) return child;
        }
        return null;
    }
}
