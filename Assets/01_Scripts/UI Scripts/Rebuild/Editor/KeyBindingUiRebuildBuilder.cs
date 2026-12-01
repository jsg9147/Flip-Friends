using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

// 키 설정 UI를 상단 3탭(키보드 1P · 키보드 2P · 게임패드) 단일 통합 화면으로 재구성하고
// KeyBindingRow 프리팹과 Menu 4개 언어 테이블을 함께 갱신한다.
public static class KeyBindingUiRebuildBuilder
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string KeyBindingRowPrefabPath = "Assets/03_Prefabs/UI/KeyBindingRow.prefab";
    private const string PixelButtonPrefabPath = "Assets/03_Prefabs/UI/Common/PixelButton.prefab";
    private const string PixelBackButtonPrefabPath = "Assets/03_Prefabs/UI/Common/PixelButton Back.prefab";
    private const string PixelFocusPrefabPath = "Assets/03_Prefabs/UI/Common/PixelFocusIndicator.prefab";
    private const string PopupPanelSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_popup_panel.png";
    private const string HudFrameSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_hud_bar_frame.png";
    private const string SelectedFrameSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_selected_frame.png";
    private const string PrimaryButtonSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_button_primary.png";
    private const string DanjoFontPath = "Assets/Font/Danjo-bold-Regular SDF.asset";
    private const string KenneyFontPath = "Assets/Font/Kenney Mini UI SDF.asset";
    private const string GamepadSpriteAssetPath = "Assets/02_Sprites/Generated/Gemini/gemini_gamepad_buttons.asset";
    private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 DividerColor = new(8, 85, 101, 90);
    private static readonly Color32 SectionLineColor = new(8, 85, 101, 64);

    private static readonly (string Key, string Ko, string En, string Zh, string Ja)[] LocalizationEntries =
    {
        ("keys.tab.keyboard1p", "키보드 1P", "Keyboard 1P", "键盘 1P", "キーボード 1P"),
        ("keys.tab.keyboard2p", "키보드 2P", "Keyboard 2P", "键盘 2P", "キーボード 2P"),
        ("keys.tab.solo-keyboard", "1P 키보드", "1P Keyboard", "1P 键盘", "1P キーボード"),
        ("keys.tab.shared-keyboard", "1·2P 키보드", "1·2P Keyboard", "1·2P 键盘", "1·2P キーボード"),
        ("keys.tab.pad", "패드", "Gamepad", "手柄", "パッド"),
        ("keys.tab.gamepad", "게임패드", "Gamepad", "手柄", "ゲームパッド"),
        ("keys.section.movement", "이동", "Movement", "移动", "移動"),
        ("keys.section.actions", "행동", "Actions", "动作", "アクション"),
        ("keys.section.camera-system", "카메라 · 시스템", "Camera & System", "镜头与系统", "カメラ・システム"),
        ("keys.section.shared-p1", "1P (좌측)", "1P (Left)", "1P (左侧)", "1P (左)"),
        ("keys.section.shared-p2", "2P (우측)", "2P (Right)", "2P (右侧)", "2P (右)"),
        ("keys.subtitle.keyboard1p", "기본 플레이어(1P) 키보드 조작입니다.", "Primary player (1P) keyboard controls.", "主玩家 (1P) 键盘操作。", "メインプレイヤー(1P)のキーボード操作です。"),
        ("keys.subtitle.keyboard2p", "로컬 2인 공유 키보드(2P) 조작입니다. 1P와 중복할 수 없습니다.", "Local 2P shared keyboard controls. Cannot overlap with 1P.", "本地双人共享键盘 (2P) 操作，不可与 1P 冲突。", "ローカル2人共有キーボード(2P)操作です。1Pと重複できません。"),
        ("keys.subtitle.solo-keyboard", "1인 플레이 · 온라인용 키보드 조작입니다.", "Solo & online keyboard controls.", "单人及联机键盘操作。", "1人プレイ・オンライン用のキーボード操作です。"),
        ("keys.subtitle.shared-keyboard", "로컬 2인 공유 키보드 조작입니다. 1P와 2P 키는 중복할 수 없습니다.", "Local 2P shared keyboard. 1P and 2P keys cannot overlap.", "本地双人共享键盘操作，1P 与 2P 按键不可冲突。", "ローカル2人共有キーボード操作です。1Pと2Pは重複できません。"),
        ("keys.subtitle.gamepad-connected", "연결된 컨트롤러: {0} · 메뉴 확인/뒤로는 기본 고정", "Connected: {0} · Menu confirm/back stay default", "已连接手柄: {0} · 菜单确认/返回保持默认", "接続中: {0} · メニュー決定/戻るは固定"),
        ("keys.subtitle.gamepad-none", "게임패드가 연결되지 않았습니다 · 메뉴 확인/뒤로는 기본 고정", "No gamepad connected · Menu confirm/back stay default", "未连接手柄 · 菜单确认/返回保持默认", "ゲームパッド未接続 · メニュー決定/戻るは固定"),
        ("keys.reset-tab", "기본값 초기화", "Reset Defaults", "恢复默认", "初期設定に戻す"),
        ("keys.reset-confirm", "한 번 더 눌러 초기화", "Press Again to Reset", "再次点击确认重置", "もう一度押して初期化"),
        ("keys.status.idle", "항목을 선택해 키를 변경하세요 · 패드 LB/RB로 탭 전환", "Select an action to rebind · LB/RB to switch tabs", "选择项目修改按键 · 手柄 LB/RB 切换标签", "項目を選んで変更 · LB/RBでタブ切替"),
        ("keys.status.idle-keyboard", "항목을 선택해 키를 변경하세요", "Select an action to rebind", "选择项目修改按键", "項目を選んでキーを変更してください"),
        ("keys.status.listening-keyboard", "원하는 키를 누르세요 · Esc로 취소", "Press any key · Esc to cancel", "请按下任意按键 · 按 Esc 取消", "割り当てるキーを押してください · Escでキャンセル"),
        ("keys.status.listening-gamepad", "원하는 버튼을 누르세요 · Esc / 메뉴 버튼으로 취소", "Press any button · Esc or Start to cancel", "请按下任意手柄按钮 · 按 Esc / 菜单键取消", "割り当てるボタンを押してください · Esc / メニューでキャンセル"),
        ("keys.status.updated", "키 설정을 저장했습니다.", "Binding updated.", "按键设置已保存。", "キー設定を保存しました。"),
        ("keys.status.swapped", "'{0}'과(와) 키를 서로 바꿨습니다.", "Swapped key with '{0}'.", "已与「{0}」互换按键。", "「{0}」とキーを入れ替えました。"),
        ("keys.status.conflict", "{0}의 '{1}'에서 이미 사용 중인 키입니다.", "Already used by {0} ({1}).", "该按键已被 {0} 的「{1}」占用。", "{0}の「{1}」で既に使用されています。"),
        ("keys.status.canceled", "키 변경을 취소했습니다.", "Rebinding canceled.", "已取消更改按键。", "キー変更をキャンセルしました。"),
        ("keys.status.reset-confirm", "한 번 더 누르면 '{0}' 설정이 기본값으로 돌아갑니다.", "Press again to reset '{0}' to defaults.", "再次点击将「{0}」恢复为默认设置。", "もう一度押すと「{0}」が初期化されます。"),
        ("keys.status.reset-done", "'{0}' 설정을 기본값으로 되돌렸습니다.", "Reset '{0}' to defaults.", "已将「{0}」恢复为默认设置。", "「{0}」を初期設定に戻しました。"),
        ("keys.shared-view", "공유 화면", "Shared View", "共享画面", "共有画面"),
        ("keys.split-view", "분할 화면", "Split View", "分屏画面", "分割画面"),
        ("방향키", "방향키", "Arrows", "方向键", "方向キー")
    };

    [MenuItem("Tools/Flip Friends/UI/Rebuild Unified KeyBinding UI")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 키 설정 UI를 재구성할 수 없습니다.");
            return;
        }

        UpdateLocalizationTables();
        RebuildKeyBindingRowPrefab();
        RebuildMainSceneKeyBindingScreen();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[KeyBindingUiRebuildBuilder] 통합 탭 키 설정 UI·프리팹·4개 언어 테이블 갱신을 완료했습니다.");
    }

    private static void UpdateLocalizationTables()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.TableName);
        if (collection == null)
        {
            Debug.LogError("Menu StringTableCollection을 찾을 수 없습니다.");
            return;
        }

        var tables = new Dictionary<string, StringTable>
        {
            ["ko"] = collection.GetTable("ko") as StringTable,
            ["en"] = collection.GetTable("en") as StringTable,
            ["zh-Hans"] = collection.GetTable("zh-Hans") as StringTable,
            ["ja"] = collection.GetTable("ja") as StringTable
        };

        foreach (var entry in LocalizationEntries)
        {
            SetTableValue(tables["ko"], entry.Key, entry.Ko);
            SetTableValue(tables["en"], entry.Key, entry.En);
            SetTableValue(tables["zh-Hans"], entry.Key, entry.Zh);
            SetTableValue(tables["ja"], entry.Key, entry.Ja);
        }

        EditorUtility.SetDirty(collection.SharedData);
        foreach (var table in tables.Values)
        {
            if (table != null) EditorUtility.SetDirty(table);
        }
    }

    private static void SetTableValue(StringTable table, string key, string value)
    {
        if (table == null) return;
        var existing = table.GetEntry(key);
        if (existing != null) existing.Value = value;
        else table.AddEntry(key, value);
    }

    private static void RebuildKeyBindingRowPrefab()
    {
        var danjo = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DanjoFontPath);
        var kenney = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KenneyFontPath);
        var gamepadSprites = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(GamepadSpriteAssetPath);
        var selectedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SelectedFrameSpritePath);
        var primarySprite = AssetDatabase.LoadAssetAtPath<Sprite>(PrimaryButtonSpritePath);
        var focusPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PixelFocusPrefabPath);

        var root = PrefabUtility.LoadPrefabContents(KeyBindingRowPrefabPath);
        try
        {
            var rootRt = root.GetComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(1140f, 84f);

            var le = root.GetComponent<LayoutElement>() ?? root.AddComponent<LayoutElement>();
            le.preferredHeight = 84f;
            le.minHeight = 84f;

            // 기존 HorizontalLayoutGroup이 있으면 제거하고 앵커 기반으로 정밀 고정한다.
            var hlg = root.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) Object.DestroyImmediate(hlg);

            var rowBg = root.GetComponent<Image>() ?? root.AddComponent<Image>();
            rowBg.sprite = null;
            rowBg.type = Image.Type.Simple;
            rowBg.color = new Color32(246, 241, 220, 255);
            rowBg.raycastTarget = false;

            var actionTransform = root.transform.Find("ActionName") as RectTransform;
            if (actionTransform != null)
            {
                actionTransform.anchorMin = Vector2.zero;
                actionTransform.anchorMax = Vector2.one;
                actionTransform.pivot = new Vector2(0.5f, 0.5f);
                actionTransform.offsetMin = new Vector2(28f, 6f);
                actionTransform.offsetMax = new Vector2(-416f, -6f);

                var actionTmp = actionTransform.GetComponent<TMP_Text>();
                if (actionTmp != null)
                {
                    if (danjo != null) actionTmp.font = danjo;
                    actionTmp.color = InkColor;
                    actionTmp.alignment = TextAlignmentOptions.MidlineLeft;
                    actionTmp.enableAutoSizing = true;
                    actionTmp.fontSizeMin = 20f;
                    actionTmp.fontSizeMax = 28f;
                    actionTmp.fontSize = 28f;
                    actionTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    actionTmp.overflowMode = TextOverflowModes.Ellipsis;
                }
            }

            var btnTransform = root.transform.Find("KeyBindButton") as RectTransform;
            if (btnTransform != null)
            {
                btnTransform.anchorMin = new Vector2(1f, 0.5f);
                btnTransform.anchorMax = new Vector2(1f, 0.5f);
                btnTransform.pivot = new Vector2(1f, 0.5f);
                btnTransform.anchoredPosition = new Vector2(-20f, 0f);
                btnTransform.sizeDelta = new Vector2(360f, 58f);

                var btnImage = btnTransform.GetComponent<Image>();
                if (btnImage != null && selectedSprite != null)
                {
                    btnImage.sprite = selectedSprite;
                    btnImage.type = Image.Type.Sliced;
                    btnImage.color = Color.white;
                }

                var btn = btnTransform.GetComponent<Button>();
                if (btn != null)
                {
                    var colors = btn.colors;
                    colors.normalColor = new Color32(236, 242, 232, 255);
                    colors.highlightedColor = Color.white;
                    colors.selectedColor = Color.white;
                    colors.pressedColor = new Color32(196, 224, 206, 255);
                    colors.disabledColor = new Color32(204, 212, 205, 196);
                    colors.fadeDuration = 0.08f;
                    btn.colors = colors;
                }

                // 기존 포커스 인디케이터를 새 버튼 크기에 맞게 유지/재확인
                var existingFocus = btnTransform.Find("Focus Indicator");
                if (existingFocus == null && focusPrefab != null)
                {
                    var spawned = PrefabUtility.InstantiatePrefab(focusPrefab, btnTransform) as GameObject;
                    if (spawned != null)
                    {
                        spawned.name = "Focus Indicator";
                        var fi = btnTransform.GetComponent<SelectionFocusIndicator>() ?? btnTransform.gameObject.AddComponent<SelectionFocusIndicator>();
                        var soFi = new SerializedObject(fi);
                        soFi.FindProperty("indicator").objectReferenceValue = spawned;
                        soFi.FindProperty("isOnDarkSurface").boolValue = false;
                        soFi.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                var keyTmpTransform = btnTransform.Find("Text (TMP)") as RectTransform;
                if (keyTmpTransform != null)
                {
                    keyTmpTransform.anchorMin = Vector2.zero;
                    keyTmpTransform.anchorMax = Vector2.one;
                    keyTmpTransform.pivot = new Vector2(0.5f, 0.5f);
                    keyTmpTransform.offsetMin = new Vector2(18f, 6f);
                    keyTmpTransform.offsetMax = new Vector2(-18f, -6f);

                    var keyTmp = keyTmpTransform.GetComponent<TMP_Text>();
                    if (keyTmp != null)
                    {
                        if (kenney != null) keyTmp.font = kenney;
                        if (gamepadSprites != null) keyTmp.spriteAsset = gamepadSprites;
                        keyTmp.color = InkColor;
                        keyTmp.alignment = TextAlignmentOptions.Center;
                        keyTmp.enableAutoSizing = true;
                        keyTmp.fontSizeMin = 16f;
                        keyTmp.fontSizeMax = 26f;
                        keyTmp.fontSize = 26f;
                        keyTmp.textWrappingMode = TextWrappingModes.NoWrap;
                        keyTmp.overflowMode = TextOverflowModes.Ellipsis;
                    }
                }
            }

            var item = root.GetComponent<KeyBindItem>();
            if (item != null)
            {
                var so = new SerializedObject(item);
                so.FindProperty("rowBackground").objectReferenceValue = rowBg;
                so.FindProperty("normalButtonFrame").objectReferenceValue = selectedSprite;
                so.FindProperty("listeningButtonFrame").objectReferenceValue = primarySprite;
                so.FindProperty("valueFont").objectReferenceValue = kenney;
                so.FindProperty("listeningFont").objectReferenceValue = danjo;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, KeyBindingRowPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void RebuildMainSceneKeyBindingScreen()
    {
        var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        var navigator = Object.FindAnyObjectByType<ScreenNavigator>(FindObjectsInactive.Include);
        var rebindingManager = Object.FindAnyObjectByType<KeyRebindingManager>(FindObjectsInactive.Include);
        var keyBindingScreen = Object.FindAnyObjectByType<KeyBindingScreen>(FindObjectsInactive.Include);

        if (canvas == null || navigator == null || rebindingManager == null || keyBindingScreen == null)
        {
            Debug.LogError("Main 씬에서 Canvas, ScreenNavigator, KeyRebindingManager, KeyBindingScreen 중 일부를 찾을 수 없습니다.");
            return;
        }

        // 구형 하위 창 2개(KeyboardBindingScreen, GamepadBindingScreen) 제거
        RemoveLegacyScreen(canvas.transform, "KeyboardBindingScreen");
        RemoveLegacyScreen(canvas.transform, "GamepadBindingScreen");

        // KeyRebindingManager InputActions 연결 확인
        if (rebindingManager.inputActions == null)
            rebindingManager.inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

        // KeyBindingScreen의 구형 ButtonSelectController 제거 (Explicit Navigation으로 통합)
        var oldSelectCtrl = keyBindingScreen.GetComponent<ButtonSelectController>();
        if (oldSelectCtrl != null) Object.DestroyImmediate(oldSelectCtrl);

        // 기존 자식 정리 후 새 통합 탭 UI 생성
        for (int i = keyBindingScreen.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(keyBindingScreen.transform.GetChild(i).gameObject);

        var popupSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PopupPanelSpritePath);
        var hudFrameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HudFrameSpritePath);
        var danjo = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DanjoFontPath);
        var pixelButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PixelButtonPrefabPath);
        var backButtonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PixelBackButtonPrefabPath);
        var rowPrefab = AssetDatabase.LoadAssetAtPath<KeyBindItem>(KeyBindingRowPrefabPath);

        // 1) 1400×960 중앙 패널
        var panelGo = CreateUiObject("Panel", keyBindingScreen.transform);
        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.anchoredPosition = Vector2.zero;
        panelRt.sizeDelta = new Vector2(1400f, 960f);

        var panelImg = panelGo.AddComponent<Image>();
        panelImg.sprite = popupSprite;
        panelImg.type = Image.Type.Sliced;
        panelImg.color = Color.white;

        // 2) 상단 제목 + 4px 구분선
        var titleTmp = CreateLabel("Title", panelGo.transform, danjo, "키 설정", 36f, 52f, InkColor, TextAlignmentOptions.Center);
        var titleRt = titleTmp.rectTransform;
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 0.5f);
        titleRt.anchoredPosition = new Vector2(0f, -72f);
        titleRt.sizeDelta = new Vector2(1180f, 64f);

        var localizedTitle = titleTmp.gameObject.AddComponent<LocalizedLabel>();
        var soTitle = new SerializedObject(localizedTitle);
        soTitle.FindProperty("key").stringValue = "settings.controls";
        soTitle.ApplyModifiedPropertiesWithoutUndo();

        var dividerGo = CreateUiObject("HeaderDivider", panelGo.transform);
        var dividerRt = dividerGo.GetComponent<RectTransform>();
        dividerRt.anchorMin = new Vector2(0.5f, 1f);
        dividerRt.anchorMax = new Vector2(0.5f, 1f);
        dividerRt.pivot = new Vector2(0.5f, 0.5f);
        dividerRt.anchoredPosition = new Vector2(0f, -118f);
        dividerRt.sizeDelta = new Vector2(1220f, 4f);
        var dividerImg = dividerGo.AddComponent<Image>();
        dividerImg.color = DividerColor;
        dividerImg.raycastTarget = false;

        // 3) 상단 3탭 바 (키보드 1P · 키보드 2P · 게임패드)
        var tabBarGo = CreateUiObject("TabBar", panelGo.transform);
        var tabBarRt = tabBarGo.GetComponent<RectTransform>();
        tabBarRt.anchorMin = new Vector2(0.5f, 1f);
        tabBarRt.anchorMax = new Vector2(0.5f, 1f);
        tabBarRt.pivot = new Vector2(0.5f, 0.5f);
        tabBarRt.anchoredPosition = new Vector2(0f, -172f);
        tabBarRt.sizeDelta = new Vector2(1220f, 64f);

        var tab1P = InstantiatePixelButton(pixelButtonPrefab, tabBarGo.transform, "Tab Keyboard 1P", "1P 키보드", new Vector2(-415f, 0f), new Vector2(390f, 64f));
        var tab2P = InstantiatePixelButton(pixelButtonPrefab, tabBarGo.transform, "Tab Keyboard 2P", "1·2P 키보드", new Vector2(0f, 0f), new Vector2(390f, 64f));
        var tabGamepad = InstantiatePixelButton(pixelButtonPrefab, tabBarGo.transform, "Tab Gamepad", "패드", new Vector2(415f, 0f), new Vector2(390f, 64f));

        // 4) 탭 부제 안내
        var subtitleTmp = CreateLabel("Subtitle", panelGo.transform, danjo, "기본 플레이어(1P) 키보드 조작입니다.", 16f, 22f, SoftInkColor, TextAlignmentOptions.Center);
        var subtitleRt = subtitleTmp.rectTransform;
        subtitleRt.anchorMin = new Vector2(0.5f, 1f);
        subtitleRt.anchorMax = new Vector2(0.5f, 1f);
        subtitleRt.pivot = new Vector2(0.5f, 0.5f);
        subtitleRt.anchoredPosition = new Vector2(0f, -226f);
        subtitleRt.sizeDelta = new Vector2(1220f, 32f);

        // 5) 스크롤 영역 프레임 (gemini_hud_bar_frame)
        var listFrameGo = CreateUiObject("ListFrame", panelGo.transform);
        var listFrameRt = listFrameGo.GetComponent<RectTransform>();
        listFrameRt.anchorMin = new Vector2(0.5f, 0.5f);
        listFrameRt.anchorMax = new Vector2(0.5f, 0.5f);
        listFrameRt.pivot = new Vector2(0.5f, 0.5f);
        listFrameRt.anchoredPosition = new Vector2(0f, -44f);
        listFrameRt.sizeDelta = new Vector2(1220f, 526f);

        var listFrameImg = listFrameGo.AddComponent<Image>();
        listFrameImg.sprite = hudFrameSprite;
        listFrameImg.type = Image.Type.Sliced;
        listFrameImg.color = Color.white;

        var scrollGo = CreateUiObject("ScrollView", listFrameGo.transform);
        var scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(16f, 14f);
        scrollRt.offsetMax = new Vector2(-16f, -14f);

        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 40f;

        var viewportGo = CreateUiObject("Viewport", scrollGo.transform);
        var viewportRt = viewportGo.GetComponent<RectTransform>();
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = Vector2.zero;
        viewportRt.offsetMax = new Vector2(-30f, 0f);
        viewportGo.AddComponent<RectMask2D>();
        var vpImg = viewportGo.AddComponent<Image>();
        vpImg.color = new Color(1f, 1f, 1f, 0f);

        var contentGo = CreateUiObject("Content", viewportGo.transform);
        var contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0f, 0f);

        var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(8, 8, 8, 8);
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = contentGo.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 섹션 헤더 템플릿 (비활성 보관)
        var sectionTemplateGo = CreateSectionHeaderTemplate(contentGo.transform, danjo);

        // 우측 스크롤바
        var scrollbar = CreateVerticalScrollbar(scrollGo.transform);
        scrollRect.viewport = viewportRt;
        scrollRect.content = contentRt;
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        var scrollCtrl = keyBindingScreen.GetComponent<ScrollViewController>() ?? keyBindingScreen.gameObject.AddComponent<ScrollViewController>();
        var soScrollCtrl = new SerializedObject(scrollCtrl);
        soScrollCtrl.FindProperty("scrollRect").objectReferenceValue = scrollRect;
        soScrollCtrl.FindProperty("content").objectReferenceValue = contentRt;
        soScrollCtrl.FindProperty("edgePadding").floatValue = 14f;
        soScrollCtrl.ApplyModifiedPropertiesWithoutUndo();

        // 6) 하단 상태 피드백 문구
        var statusTmp = CreateLabel("StatusLabel", panelGo.transform, danjo, "항목을 선택해 키를 변경하세요 · 패드 LB/RB로 탭 전환", 16f, 22f, SoftInkColor, TextAlignmentOptions.Center);
        var statusRt = statusTmp.rectTransform;
        statusRt.anchorMin = new Vector2(0.5f, 0f);
        statusRt.anchorMax = new Vector2(0.5f, 0f);
        statusRt.pivot = new Vector2(0.5f, 0.5f);
        statusRt.anchoredPosition = new Vector2(0f, 144f);
        statusRt.sizeDelta = new Vector2(1220f, 32f);

        // 7) 하단 푸터 버튼 (초기화 / 뒤로)
        var footerGo = CreateUiObject("Footer", panelGo.transform);
        var footerRt = footerGo.GetComponent<RectTransform>();
        footerRt.anchorMin = new Vector2(0.5f, 0f);
        footerRt.anchorMax = new Vector2(0.5f, 0f);
        footerRt.pivot = new Vector2(0.5f, 0.5f);
        footerRt.anchoredPosition = new Vector2(0f, 76f);
        footerRt.sizeDelta = new Vector2(1220f, 72f);

        var resetBtn = InstantiatePixelButton(pixelButtonPrefab, footerGo.transform, "Reset Button", "기본값 초기화", new Vector2(-190f, 0f), new Vector2(340f, 72f));
        var backBtn = InstantiatePixelButton(backButtonPrefab, footerGo.transform, "Back Button", "뒤로", new Vector2(190f, 0f), new Vector2(280f, 72f));

        // 8) KeyBindingScreen 직렬화 참조 연결
        var soScreen = new SerializedObject(keyBindingScreen);
        soScreen.FindProperty("navigator").objectReferenceValue = navigator;
        soScreen.FindProperty("rebindingManager").objectReferenceValue = rebindingManager;
        soScreen.FindProperty("rowPrefab").objectReferenceValue = rowPrefab;
        soScreen.FindProperty("sectionHeaderTemplate").objectReferenceValue = sectionTemplateGo;
        soScreen.FindProperty("tabKeyboard1P").objectReferenceValue = tab1P;
        soScreen.FindProperty("tabKeyboard2P").objectReferenceValue = tab2P;
        soScreen.FindProperty("tabGamepad").objectReferenceValue = tabGamepad;
        soScreen.FindProperty("subtitleLabel").objectReferenceValue = subtitleTmp;
        soScreen.FindProperty("scrollRect").objectReferenceValue = scrollRect;
        soScreen.FindProperty("content").objectReferenceValue = contentRt;
        soScreen.FindProperty("statusLabel").objectReferenceValue = statusTmp;
        soScreen.FindProperty("resetButton").objectReferenceValue = resetBtn;
        soScreen.FindProperty("backButton").objectReferenceValue = backBtn;
        soScreen.ApplyModifiedPropertiesWithoutUndo();

        // ScreenNavigator의 screens 목록에서 null 항목 정리
        var soNav = new SerializedObject(navigator);
        var screensProp = soNav.FindProperty("screens");
        if (screensProp != null && screensProp.isArray)
        {
            for (int i = screensProp.arraySize - 1; i >= 0; i--)
            {
                if (screensProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    screensProp.DeleteArrayElementAtIndex(i);
            }
            soNav.ApplyModifiedPropertiesWithoutUndo();
        }

        // 저장 시 KeyBindingScreen은 비활성 상태 유지
        keyBindingScreen.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void RemoveLegacyScreen(Transform canvasTransform, string objectName)
    {
        Transform legacy = canvasTransform.Find(objectName);
        if (legacy != null) Object.DestroyImmediate(legacy.gameObject);
    }

    private static PixelButton InstantiatePixelButton(GameObject prefab, Transform parent, string name, string text, Vector2 pos, Vector2 size)
    {
        var go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        go.name = name;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        // 코드에서 onClick을 AddListener로 연결하므로 기존 ScreenNavigationButton·persistent onClick을 제거해 중복 호출을 막는다.
        var oldNavBtn = go.GetComponent<ScreenNavigationButton>();
        if (oldNavBtn != null) Object.DestroyImmediate(oldNavBtn);
        var btn = go.GetComponent<Button>();
        if (btn != null) btn.onClick = new Button.ButtonClickedEvent();

        var pb = go.GetComponent<PixelButton>();
        if (pb != null)
        {
            pb.Text = text;
            var soPb = new SerializedObject(pb);
            var insetProp = soPb.FindProperty("frameInset");
            if (insetProp != null)
            {
                insetProp.vector2Value = new Vector2(20f, 10f);
                soPb.ApplyModifiedPropertiesWithoutUndo();
            }
            pb.SetFontRange(20f, 28f);
            pb.ApplyStandardLabelLayout();
        }

        var fi = go.GetComponent<SelectionFocusIndicator>();
        if (fi != null)
        {
            var soFi = new SerializedObject(fi);
            soFi.FindProperty("isOnDarkSurface").boolValue = false;
            soFi.ApplyModifiedPropertiesWithoutUndo();
        }

        return pb;
    }

    private static GameObject CreateSectionHeaderTemplate(Transform parent, TMP_FontAsset danjo)
    {
        var go = CreateUiObject("SectionHeaderTemplate", parent);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0f, 38f);

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = 38f;
        le.minHeight = 38f;

        var label = CreateLabel("Label", go.transform, danjo, "이동", 16f, 22f, SoftInkColor, TextAlignmentOptions.MidlineLeft);
        var lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(0.45f, 1f);
        lrt.offsetMin = new Vector2(12f, 2f);
        lrt.offsetMax = new Vector2(0f, -2f);

        var lineGo = CreateUiObject("Line", go.transform);
        var lineRt = lineGo.GetComponent<RectTransform>();
        lineRt.anchorMin = new Vector2(0f, 0f);
        lineRt.anchorMax = new Vector2(1f, 0f);
        lineRt.pivot = new Vector2(0.5f, 0f);
        lineRt.anchoredPosition = new Vector2(0f, 2f);
        lineRt.sizeDelta = new Vector2(-24f, 2f);
        var lineImg = lineGo.AddComponent<Image>();
        lineImg.color = SectionLineColor;
        lineImg.raycastTarget = false;

        go.SetActive(false);
        return go;
    }

    private static Scrollbar CreateVerticalScrollbar(Transform parent)
    {
        var sbGo = CreateUiObject("Scrollbar Vertical", parent);
        var sbRt = sbGo.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.anchoredPosition = Vector2.zero;
        sbRt.sizeDelta = new Vector2(20f, 0f);

        var trackImg = sbGo.AddComponent<Image>();
        trackImg.color = new Color32(223, 215, 184, 255);

        var slideAreaGo = CreateUiObject("Sliding Area", sbGo.transform);
        var slideRt = slideAreaGo.GetComponent<RectTransform>();
        slideRt.anchorMin = Vector2.zero;
        slideRt.anchorMax = Vector2.one;
        slideRt.offsetMin = new Vector2(2f, 2f);
        slideRt.offsetMax = new Vector2(-2f, -2f);

        var handleGo = CreateUiObject("Handle", slideAreaGo.transform);
        var handleRt = handleGo.GetComponent<RectTransform>();
        handleRt.anchorMin = Vector2.zero;
        handleRt.anchorMax = Vector2.one;
        handleRt.offsetMin = Vector2.zero;
        handleRt.offsetMax = Vector2.zero;
        var handleImg = handleGo.AddComponent<Image>();
        handleImg.color = Color.white;

        var scrollbar = sbGo.AddComponent<Scrollbar>();
        scrollbar.handleRect = handleRt;
        scrollbar.targetGraphic = handleImg;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

        return scrollbar;
    }

    private static TMP_Text CreateLabel(string name, Transform parent, TMP_FontAsset font, string text,
        float minSize, float maxSize, Color32 color, TextAlignmentOptions alignment)
    {
        var go = CreateUiObject(name, parent);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.fontSize = maxSize;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }
}
