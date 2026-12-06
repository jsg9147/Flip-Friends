using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

// MapEditor 인터페이스(정적 LocalizedLabel + 런타임 팔레트/HUD/검증 메시지)를
// Menu String Table의 4개 언어(en, ko, zh-Hans, ja)에 모두 등록하고 씬을 연결한다.
public static class PlayAndMapEditorLocalizationSetup
{
    private const string MapEditorScenePath = "Assets/00_Scenes/MapEditor.unity";
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";

    private static readonly (string Key, string Ko, string En, string Zh, string Ja)[] Entries =
    {
        // MapEditor 정적 UI 라벨
        ("editor.map_label", "맵", "Map", "地图", "マップ"),
        ("editor.map_name_placeholder", "맵 이름...", "Map name...", "地图名称...", "マップ名..."),
        ("editor.new_map", "새 맵", "New Map", "新建地图", "新規マップ"),
        ("editor.load", "불러오기", "Load", "加载", "読み込む"),
        ("editor.save", "저장", "Save", "保存", "保存"),
        ("editor.exit", "나가기", "Exit", "退出", "終了"),
        ("editor.play_test", "테스트 플레이", "Play Test", "测试游玩", "テストプレイ"),
        ("editor.objects_title", "오브젝트", "Objects", "物体", "オブジェクト"),
        ("editor.tools_title", "도구", "Tools", "工具", "ツール"),
        ("editor.tool.place", "배치", "Place", "放置", "配置"),
        ("editor.tool.eraser", "지우개", "Eraser", "橡皮擦", "消しゴム"),
        ("editor.tool.rotate", "회전", "Rotate", "旋转", "回転"),
        ("editor.tool.flip", "반전", "Flip", "翻转", "反転"),
        ("editor.load_popup_title", "저장된 맵 불러오기", "Load Saved Map", "加载已保存的地图", "保存済みマップを読み込む"),
        ("editor.confirm_title", "확인", "Confirm", "确认", "確認"),
        ("editor.confirm", "확인", "Confirm", "确认", "確認"),
        ("editor.cancel", "취소", "Cancel", "取消", "キャンセル"),

        // MapEditor 팔레트 오브젝트
        ("palette.essential.player_spawn", "플레이어 시작 지점", "Player Spawn", "玩家出生点", "プレイヤー開始地点"),
        ("palette.essential.finish", "도착 지점", "Goal", "终点", "ゴール地点"),
        ("palette.terrain.ground.basic", "기본 바닥", "Basic Ground", "基础地面", "基本の床"),
        ("palette.terrain.rope", "로프", "Rope", "绳索", "ロープ"),
        ("palette.interactive.box", "상자", "Box", "箱子", "箱"),
        ("palette.obstacle.cannon", "대포", "Cannon", "大炮", "大砲"),
        ("palette.terrain.slope.gentle", "완만한 경사", "Gentle Slope", "缓坡", "緩やかな坂"),
        ("palette.terrain.slope.45", "급경사", "Steep Slope", "陡坡", "急な坂"),
        ("palette.terrain.piece.half.center", "세로 반 블록", "Vertical Half Block", "竖向半块", "縦ハーフブロック"),
        ("palette.terrain.piece.plate.middle", "얇은 판", "Thin Plate", "薄板", "薄い板"),
        ("palette.terrain.piece.small.center", "작은 블록", "Small Block", "小方块", "小さなブロック"),
        ("editor.palette_tab.essential", "필수", "Basics", "必需", "必須"),
        ("editor.palette_tab.terrain", "지형", "Terrain", "地形", "地形"),
        ("editor.palette_tab.device", "장치", "Devices", "装置", "装置"),
        ("플레이어 시작 지점", "플레이어 시작 지점", "Player Spawn", "玩家出生点", "プレイヤー開始地点"),
        ("도착 지점", "도착 지점", "Goal", "终点", "ゴール地点"),

        // MapEditor 런타임 HUD / 검증 / 오류 메시지
        ("오브젝트를 선택하세요", "오브젝트를 선택하세요", "Select an object", "请选择物体", "オブジェクトを選択してください"),
        ("선택됨\n{0}", "선택됨\n{0}", "Selected\n{0}", "已选择\n{0}", "選択中\n{0}"),
        ("배치 도구 · {0} 선택됨", "배치 도구 · {0} 선택됨", "Place Tool · {0}", "放置工具 · {0}", "配置ツール · {0}"),
        ("지우개 도구 선택됨", "지우개 도구 선택됨", "Eraser Tool Selected", "已选择橡皮擦工具", "消しゴムツール選択中"),
        ("새 맵 생성: {0}", "새 맵 생성: {0}", "Created new map: {0}", "已创建新地图: {0}", "新規マップを作成しました: {0}"),
        ("테스트 플레이를 시작합니다...", "테스트 플레이를 시작합니다...", "Starting play test...", "正在开始测试游玩...", "テストプレイを開始します..."),
        ("테스트 플레이를 시작하지 못했습니다.", "테스트 플레이를 시작하지 못했습니다.", "Could not start play test.", "无法开始测试游玩。", "テストプレイを開始できませんでした。"),
        ("저장된 맵이 없습니다.", "저장된 맵이 없습니다.", "No saved maps.", "没有已保存的地图。", "保存されたマップがありません。"),
        ("삭제", "삭제", "Delete", "删除", "削除"),
        ("'{0}' 맵이 이미 존재합니다.\n덮어쓰시겠습니까?", "'{0}' 맵이 이미 존재합니다.\n덮어쓰시겠습니까?", "Map '{0}' already exists.\nOverwrite it?", "地图 '{0}' 已存在。\n要覆盖吗？", "マップ「{0}」は既に存在します。\n上書きしますか？"),
        ("'{0}' 맵을 삭제하시겠습니까?\n이 작업은 되돌릴 수 없습니다.", "'{0}' 맵을 삭제하시겠습니까?\n이 작업은 되돌릴 수 없습니다.", "Delete map '{0}'?\nThis cannot be undone.", "确定要删除地图 '{0}' 吗？\n此操作无法撤销。", "マップ「{0}」を削除しますか？\nこの操作は取り消せません。"),
        ("삭제를 취소했습니다.", "삭제를 취소했습니다.", "Deletion canceled.", "已取消删除。", "削除をキャンセルしました。"),
        ("저장을 취소했습니다.", "저장을 취소했습니다.", "Save canceled.", "已取消保存。", "保存をキャンセルしました。"),
        ("저장 완료: {0}", "저장 완료: {0}", "Saved: {0}", "保存完成: {0}", "保存完了: {0}"),
        ("삭제 완료: {0}", "삭제 완료: {0}", "Deleted: {0}", "删除完成: {0}", "削除完了: {0}"),
        ("플레이 가능성 검증 통과", "플레이 가능성 검증 통과", "Validation passed", "可玩性验证通过", "プレイ可能検証に合格"),
        ("테스트 플레이를 실행할 수 있어요", "테스트 플레이를 실행할 수 있어요", "Ready to play test", "可以开始测试游玩", "テストプレイを実行できます"),
        ("시작점과 도착점을 배치하면 테스트할 수 있어요", "시작점과 도착점을 배치하면 테스트할 수 있어요", "Place a spawn and a goal to play test", "放置出生点和终点后即可测试", "開始地点とゴールを配置するとテストできます"),
        ("플레이 가능 · 경고 {0}건", "플레이 가능 · 경고 {0}건", "Playable · {0} warning(s)", "可游玩 · {0} 条警告", "プレイ可能 · 警告 {0} 件"),
        ("{0} 외 {1}건", "{0} 외 {1}건", "{0} (+{1} more)", "{0} 等 {1} 项", "{0} ほか {1} 件"),
        ("맵 이름을 변경할 수 없습니다.", "맵 이름을 변경할 수 없습니다.", "Cannot change map name.", "无法更改地图名称。", "マップ名を変更できません。"),
        ("플레이 가능성 검증 오류를 먼저 해결하세요.", "플레이 가능성 검증 오류를 먼저 해결하세요.", "Fix validation errors first.", "请先解决验证错误。", "先に検証エラーを解決してください。"),
        ("Main 씬에서 맵 에디터로 들어와야 테스트 플레이할 수 있습니다.", "Main 씬에서 맵 에디터로 들어와야 테스트 플레이할 수 있습니다.", "Enter Map Editor from Main to play test.", "请从主菜单进入地图编辑器后再测试。", "メイン画面からマップエディタに入るとテストできます。"),
        ("Quantum 세션을 시작하거나 정리하는 중입니다.", "Quantum 세션을 시작하거나 정리하는 중입니다.", "Session is starting or closing.", "正在启动或结束会话。", "セッションを開始または終了しています。"),
        ("저장할 현재 맵 데이터가 없습니다.", "저장할 현재 맵 데이터가 없습니다.", "No map data to save.", "没有可保存的地图数据。", "保存するマップデータがありません。"),
        ("맵 이름을 입력하세요.", "맵 이름을 입력하세요.", "Enter a map name.", "请输入地图名称。", "マップ名を入力してください。"),
        ("맵 이름에는 '..'를 사용할 수 없습니다.", "맵 이름에는 '..'를 사용할 수 없습니다.", "Map name cannot contain '..'.", "地图名称不能包含 '..'。", "マップ名に「..」は使用できません。"),
        ("맵 이름에 파일명으로 사용할 수 없는 문자가 있습니다.", "맵 이름에 파일명으로 사용할 수 없는 문자가 있습니다.", "Map name contains invalid filename characters.", "地图名称包含无效字符。", "マップ名に使用できない文字が含まれています。"),
        ("맵 이름은 마침표로 끝날 수 없습니다.", "맵 이름은 마침표로 끝날 수 없습니다.", "Map name cannot end with a period.", "地图名称不能以句点结尾。", "マップ名はピリオドで終われません。"),
        ("'{0}'은(는) 파일명으로 사용할 수 없는 이름입니다.", "'{0}'은(는) 파일명으로 사용할 수 없는 이름입니다.", "'{0}' cannot be used as a filename.", "'{0}' 不能作为文件名使用。", "「{0}」はファイル名として使用できません。"),
        ("저장 폴더 밖의 경로에는 접근할 수 없습니다.", "저장 폴더 밖의 경로에는 접근할 수 없습니다.", "Cannot access paths outside the save folder.", "无法访问保存文件夹之外的路径。", "保存フォルダ外のパスにはアクセスできません。"),
        ("맵을 저장할 수 없습니다", "맵을 저장할 수 없습니다", "Could not save map", "无法保存地图", "マップを保存できません"),
        ("맵을 불러올 수 없습니다", "맵을 불러올 수 없습니다", "Could not load map", "无法加载地图", "マップを読み込めません"),
        ("맵을 삭제할 수 없습니다", "맵을 삭제할 수 없습니다", "Could not delete map", "无法删除地图", "マップを削除できません"),
        ("맵 파일을 확인할 수 없습니다", "맵 파일을 확인할 수 없습니다", "Could not check map file", "无法检查地图文件", "マップファイルを確認できません"),
        ("맵 저장 중 오류가 발생했습니다", "맵 저장 중 오류가 발생했습니다", "Error while saving map", "保存地图时出错", "マップ保存中にエラーが発生しました"),
        ("맵 불러오기 중 오류가 발생했습니다", "맵 불러오기 중 오류가 발생했습니다", "Error while loading map", "加载地图时出错", "マップ読み込み中にエラーが発生しました"),
        ("맵 삭제 중 오류가 발생했습니다", "맵 삭제 중 오류가 발생했습니다", "Error while deleting map", "删除地图时出错", "マップ削除中にエラーが発生しました"),
        ("맵 파일 존재 여부 확인 중 오류가 발생했습니다", "맵 파일 존재 여부 확인 중 오류가 발생했습니다", "Error while checking map file", "检查地图文件时出错", "マップファイル確認中にエラーが発生しました"),
        ("맵 파일을 찾을 수 없습니다", "맵 파일을 찾을 수 없습니다", "Map file not found", "找不到地图文件", "マップファイルが見つかりません"),
        ("삭제할 맵 파일을 찾을 수 없습니다", "삭제할 맵 파일을 찾을 수 없습니다", "Map file to delete not found", "找不到要删除的地图文件", "削除対象のマップファイルが見つかりません"),
        ("MapId가 없거나 정규 GUID 형식이 아닙니다.", "MapId가 없거나 정규 GUID 형식이 아닙니다.", "Map ID is missing or invalid.", "缺少 MapId 或格式无效。", "MapId がないか無効な形式です。"),
        ("팔레트가 없어 맵을 검증할 수 없습니다.", "팔레트가 없어 맵을 검증할 수 없습니다.", "Cannot validate map without palette.", "缺少调色板，无法验证地图。", "パレットがないため検証できません。"),
        ("맵 데이터 또는 오브젝트 목록이 없습니다.", "맵 데이터 또는 오브젝트 목록이 없습니다.", "Map data or object list is missing.", "缺少地图数据或物体列表。", "マップデータまたはオブジェクト一覧がありません。"),
        ("{0}은(는) 최소 {1}개가 필요하지만 현재 {2}개입니다.", "{0}은(는) 최소 {1}개가 필요하지만 현재 {2}개입니다.", "Need at least {1} {0} (current: {2}).", "至少需要 {1} 个{0}（当前: {2}）。", "{0}は最低 {1} 個必要です（現在: {2}）。"),
        ("{0}은(는) 최대 {1}개만 배치할 수 있습니다.", "{0}은(는) 최대 {1}개만 배치할 수 있습니다.", "At most {1} {0} allowed.", "{0}最多只能放置 {1} 个。", "{0}は最大 {1} 個まで配置できます。"),
        ("오브젝트 #{0}의 팔레트 ID가 없거나 등록되지 않았습니다.", "오브젝트 #{0}의 팔레트 ID가 없거나 등록되지 않았습니다.", "Object #{0} has an unknown palette ID.", "物体 #{0} 的调色板 ID 无效。", "オブジェクト #{0} のパレット ID が無効です。"),
        ("오브젝트 #{0} ({1})의 좌표가 맵 경계 밖입니다: {2}", "오브젝트 #{0} ({1})의 좌표가 맵 경계 밖입니다: {2}", "Object #{0} ({1}) is out of map bounds: {2}", "物体 #{0} ({1}) 超出地图边界: {2}", "オブジェクト #{0} ({1}) がマップ範囲外です: {2}"),
        ("오브젝트 #{0} ({1})과 #{2} ({3})의 위치가 겹칩니다.", "오브젝트 #{0} ({1})과 #{2} ({3})의 위치가 겹칩니다.", "Objects #{0} ({1}) and #{2} ({3}) overlap.", "物体 #{0} ({1}) 与 #{2} ({3}) 位置重叠。", "オブジェクト #{0} ({1}) と #{2} ({3}) が重なっています。"),

        // QuantumPlay 관전 HUD
        ("관전 중 · {0}P · {1}/{2} 전환", "관전 중 · {0}P · {1}/{2} 전환", "Spectating · P{0} · {1}/{2} Switch", "观战中 · {0}P · {1}/{2} 切换", "観戦中 · {0}P · {1}/{2} 切替"),
    };

    public static void RunAllAndFrames()
    {
        UiFrameFamilyApplier.Run();
        Run();
    }

    [MenuItem("Tools/Flip Friends/UI/Setup MapEditor 4-Language Localization")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 다국어 테이블과 씬을 갱신할 수 없습니다.");
            return;
        }

        UpdateMenuStringTable();
        WireMapEditorScene();

        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PlayAndMapEditorLocalizationSetup] 4개 언어(en/ko/zh-Hans/ja) MapEditor 다국어 테이블·씬 연결을 완료했습니다.");
    }

    [MenuItem("Tools/Flip Friends/UI/Update Play & MapEditor Menu Table")]
    public static void UpdateMenuTableOnly()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 다국어 테이블을 갱신할 수 없습니다.");
            return;
        }

        UpdateMenuStringTable();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void UpdateMenuStringTable()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.TableName);
        if (collection == null)
        {
            Debug.LogError($"StringTableCollection '{GameLanguage.TableName}'을 찾을 수 없습니다.");
            return;
        }

        var koTable = collection.GetTable("ko") as StringTable;
        var enTable = collection.GetTable("en") as StringTable;
        var zhTable = collection.GetTable("zh-Hans") as StringTable;
        var jaTable = collection.GetTable("ja") as StringTable;

        int added = 0;
        foreach (var (key, ko, en, zh, ja) in Entries)
        {
            if (EnsureEntry(koTable, key, ko)) added++;
            EnsureEntry(enTable, key, en);
            EnsureEntry(zhTable, key, zh);
            EnsureEntry(jaTable, key, ja);
        }

        EditorUtility.SetDirty(collection.SharedData);
        if (koTable != null) EditorUtility.SetDirty(koTable);
        if (enTable != null) EditorUtility.SetDirty(enTable);
        if (zhTable != null) EditorUtility.SetDirty(zhTable);
        if (jaTable != null) EditorUtility.SetDirty(jaTable);
        Debug.Log($"[PlayAndMapEditorLocalizationSetup] Menu 4개 언어 테이블 업데이트 완료 (신규 키 {added}건 추가).");
    }

    private static bool EnsureEntry(StringTable table, string key, string value)
    {
        if (table == null) return false;
        var entry = table.GetEntry(key);
        if (entry == null)
        {
            table.AddEntry(key, value);
            return true;
        }
        if (string.IsNullOrEmpty(entry.Value))
            entry.Value = value;
        return false;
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
