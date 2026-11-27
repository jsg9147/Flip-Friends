using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main 씬의 타이틀·메인 메뉴·설정 6개 화면의 Hierarchy 이름, Center 고정 1400×960 패널,
// 헤더 구분선, 반응형 앵커와 공통 버튼 비활성 대비를 통일한다.
public static class MainAndSettingsUiUnifier
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string PixelPrimaryButtonPath = "Assets/03_Prefabs/UI/Common/PixelButton Primary.prefab";
    private const string KeyBindPrefabPath = "Assets/03_Prefabs/KeyBind Prefab.prefab";
    private const string KeyBindMovedPath = "Assets/03_Prefabs/UI/KeyBindingRow.prefab";

    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 DividerColor = new(8, 85, 101, 90);

    [MenuItem("Tools/Flip Friends/UI/Unify Main And Settings UI")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 Main·설정 UI를 정리할 수 없습니다.");
            return;
        }

        FixPrimaryDisabledContrast();
        UnifyKeyBindRowInk();
        UnifyMainScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MainAndSettingsUiUnifier] Main 및 설정 6개 화면 시각 통일과 Hierarchy 정리를 완료했습니다.");
    }

    private static void FixPrimaryDisabledContrast()
    {
        var contents = PrefabUtility.LoadPrefabContents(PixelPrimaryButtonPath);
        try
        {
            var button = contents.GetComponent<Button>();
            if (button != null)
            {
                var colors = button.colors;
                // 어두운 남색 대기실 하단 바 위에서도 비활성 주 버튼 라벨(짙은 청록)이 읽히도록 밝은 회녹 톤으로 통일한다.
                colors.disabledColor = new Color(0.64f, 0.68f, 0.63f, 0.92f);
                button.colors = colors;
            }
            PrefabUtility.SaveAsPrefabAsset(contents, PixelPrimaryButtonPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void UnifyKeyBindRowInk()
    {
        string path = AssetDatabase.LoadAssetAtPath<GameObject>(KeyBindMovedPath) != null
            ? KeyBindMovedPath
            : KeyBindPrefabPath;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;

        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (var label in contents.GetComponentsInChildren<TMP_Text>(true))
            {
                label.color = InkColor;
            }
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void UnifyMainScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MainScenePath) scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("Main 씬에서 Canvas를 찾을 수 없습니다.");
            return;
        }

        // 1. 타이틀 로고 이름 정리
        RenameChild(canvas.transform, "Background", "Title Logo");

        // 2. 메인 메뉴 정리 (정적 Offline / Map Editor 버튼은 기존 이름 유지)
        var mainMenu = RenameChild(canvas.transform, "Main UI", "MainMenuScreen")
            ?? canvas.transform.Find("MainMenuScreen");
        if (mainMenu != null)
        {
            var buttonGroup = mainMenu.Find("Button Group") as RectTransform;
            if (buttonGroup != null)
            {
                var startBtn = buttonGroup.Find("Start Button")?.GetComponent<PixelButton>();
                var settingBtn = buttonGroup.Find("Setting Button")?.GetComponent<Button>();
                if (settingBtn != null)
                {
                    EnsureStaticMenuButton(buttonGroup, settingBtn, "Offline Button", "오프라인", 1);
                    EnsureStaticMenuButton(buttonGroup, settingBtn, "Map Editor Button", "맵 에디터", 3);
                }
                if (startBtn != null)
                {
                    startBtn.SetFontRange(24f, 40f);
                }
            }
        }

        // 3. 설정 6개 화면을 Center 고정 1400×960 패널 + 통일 헤더 구분선 + 안전 앵커로 정리
        var settings = RenameChild(canvas.transform, "Setting UI", "SettingsScreen") ?? canvas.transform.Find("SettingsScreen");
        if (settings != null)
        {
            var panel = CenterSettingsPanel(settings);
            var frame = settings.Find("Frame") as RectTransform;
            if (frame != null)
            {
                RenameChild(frame, "Graphics and audio", "Graphics And Audio Button");
                RenameChild(frame, "Color Setting Button", "Player Color Button");
                RenameChild(frame, "KeySetting Button", "Key Binding Button");
                RenameChild(frame, "Close Button", "Back Button");
                CenterInParent(frame, 1080f, 680f, 0f, -52f);
            }
            EnsureHeaderDivider(panel);
        }

        var keyBinding = RenameChild(canvas.transform, "Key Rebinding UI", "KeyBindingScreen") ?? canvas.transform.Find("KeyBindingScreen");
        if (keyBinding != null)
        {
            var panel = CenterSettingsPanel(keyBinding);
            var frame = keyBinding.Find("Frame") as RectTransform;
            if (frame != null)
            {
                RenameChild(frame, "ButtonGroup", "Key Binding Actions");
                CenterInParent(frame, 1080f, 680f, 0f, -52f);
            }
            EnsureHeaderDivider(panel);
        }

        var keyboard = RenameChild(canvas.transform, "KeyboardSetting", "KeyboardBindingScreen") ?? canvas.transform.Find("KeyboardBindingScreen");
        if (keyboard != null)
        {
            var panel = CenterSettingsPanel(keyboard);
            var scroll = RenameChild(keyboard, "Key bind Scroll View", "Keyboard Binding Scroll View") as RectTransform
                ?? keyboard.Find("Keyboard Binding Scroll View") as RectTransform;
            if (scroll != null) CenterInParent(scroll, 1220f, 616f, 0f, -8f);
            var back = RenameChild(keyboard, "Close Btn", "Back Button") as RectTransform
                ?? keyboard.Find("Back Button") as RectTransform;
            if (back != null) CenterInParent(back, 280f, 72f, 0f, -386f);
            EnsureHeaderDivider(panel);
        }

        var gamepad = RenameChild(canvas.transform, "Gamepad Setting", "GamepadBindingScreen") ?? canvas.transform.Find("GamepadBindingScreen");
        if (gamepad != null)
        {
            var panel = CenterSettingsPanel(gamepad);
            var scroll = RenameChild(gamepad, "GamepadKey bind Scroll View ", "Gamepad Binding Scroll View") as RectTransform
                ?? RenameChild(gamepad, "GamepadKey bind Scroll View", "Gamepad Binding Scroll View") as RectTransform
                ?? gamepad.Find("Gamepad Binding Scroll View") as RectTransform;
            if (scroll != null) CenterInParent(scroll, 1220f, 616f, 0f, -8f);
            var back = RenameChild(gamepad, "Close Btn", "Back Button") as RectTransform
                ?? gamepad.Find("Back Button") as RectTransform;
            if (back != null) CenterInParent(back, 280f, 72f, 0f, -386f);
            EnsureHeaderDivider(panel);
        }

        var colorScreen = RenameChild(canvas.transform, "ColorChangeUI", "PlayerColorScreen") ?? canvas.transform.Find("PlayerColorScreen");
        if (colorScreen != null)
        {
            var panel = CenterSettingsPanel(colorScreen);
            var slime = colorScreen.Find("Slime Image") as RectTransform;
            if (slime != null) CenterInParent(slime, 136f, 136f, 0f, 240f);
            var group = colorScreen.Find("Color Group") as RectTransform;
            if (group != null) CenterInParent(group, 860f, 380f, 0f, -40f);
            var back = RenameChild(colorScreen, "Close Button", "Back Button") as RectTransform
                ?? colorScreen.Find("Back Button") as RectTransform;
            if (back != null) CenterInParent(back, 300f, 72f, 0f, -386f);
            EnsureHeaderDivider(panel);
        }

        var graphics = RenameChild(canvas.transform, "Graphics and Audio Window", "GraphicsAndAudioScreen") ?? canvas.transform.Find("GraphicsAndAudioScreen");
        if (graphics != null)
        {
            var panel = CenterSettingsPanel(graphics);
            var groups = graphics.Find("Setting Groups") as RectTransform;
            if (groups != null)
            {
                CenterInParent(groups, 1120f, 540f, 0f, -20f);
                if (groups.TryGetComponent<VerticalLayoutGroup>(out var vlg))
                {
                    vlg.padding = new RectOffset(40, 40, 0, 0);
                    vlg.spacing = 12f;
                }
                var bgm = groups.Find("BGM Group");
                if (bgm != null) RenameChild(bgm, "BGM Title Text (TMP)", "BGM Title");
                var sfx = groups.Find("SFX Group");
                if (sfx != null) RenameChild(sfx, "SFX Title Text (TMP)", "SFX Title");

                string[] rowNames = { "Resolution Group", "Screen Mode Group", "BGM Group", "SFX Group" };
                for (int i = 0; i < rowNames.Length; i++)
                {
                    var row = groups.Find(rowNames[i]);
                    if (row == null || row.childCount < 2) continue;
                    var titleRect = row.GetChild(0) as RectTransform;
                    var valueRect = row.GetChild(1) as RectTransform;
                    if (rowNames[i] == "Screen Mode Group" && titleRect != null)
                        titleRect.name = "Screen Mode Title";
                    if (titleRect != null)
                    {
                        titleRect.anchorMin = new Vector2(0f, 0.5f);
                        titleRect.anchorMax = new Vector2(0f, 0.5f);
                        titleRect.pivot = new Vector2(0f, 0.5f);
                        titleRect.anchoredPosition = Vector2.zero;
                        titleRect.sizeDelta = new Vector2(360f, 64f);
                        if (titleRect.TryGetComponent<TMP_Text>(out var titleTmp))
                            titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
                    }
                    if (valueRect != null)
                    {
                        valueRect.anchorMin = new Vector2(1f, 0.5f);
                        valueRect.anchorMax = new Vector2(1f, 0.5f);
                        valueRect.pivot = new Vector2(1f, 0.5f);
                        valueRect.anchoredPosition = new Vector2(-68f, 0f);
                        valueRect.sizeDelta = new Vector2(440f, 80f);
                    }
                }
            }
            var back = graphics.Find("Back Button") as RectTransform;
            if (back != null) CenterInParent(back, 300f, 72f, 0f, -386f);
            EnsureHeaderDivider(panel);
        }

        // OfflineSetupScreen을 씬 저장 시 비활성으로 유지해 에디터 Scene 뷰에서 Main UI가 깔끔히 보이게 한다.
        var offline = canvas.transform.Find("OfflineSetupScreen");
        if (offline != null) offline.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void EnsureStaticMenuButton(RectTransform container, Button template, string objectName, string label, int siblingIndex)
    {
        if (container.Find(objectName) != null) return;
        var clone = Object.Instantiate(template.gameObject, container);
        clone.name = objectName;
        clone.transform.SetSiblingIndex(Mathf.Min(siblingIndex, container.childCount - 1));
        if (clone.TryGetComponent<ScreenNavigationButton>(out var nav)) Object.DestroyImmediate(nav);
        var btn = clone.GetComponent<Button>();
        if (btn != null) btn.onClick = new Button.ButtonClickedEvent();
        var tmp = clone.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) tmp.text = label;
    }

    private static RectTransform CenterSettingsPanel(Transform screen)
    {
        var panel = screen.Find("Panel") as RectTransform;
        if (panel == null) return null;
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(1400f, 960f);
        return panel;
    }

    private static void EnsureHeaderDivider(RectTransform panel)
    {
        if (panel == null) return;
        var existing = panel.Find("HeaderDivider") as RectTransform;
        if (existing == null)
        {
            var go = new GameObject("HeaderDivider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            existing = (RectTransform)go.transform;
            existing.SetParent(panel, false);
        }
        existing.anchorMin = new Vector2(0.5f, 1f);
        existing.anchorMax = new Vector2(0.5f, 1f);
        existing.pivot = new Vector2(0.5f, 1f);
        existing.anchoredPosition = new Vector2(0f, -124f);
        existing.sizeDelta = new Vector2(1256f, 4f);
        var img = existing.GetComponent<Image>();
        img.color = DividerColor;
        img.raycastTarget = false;
    }

    private static void CenterInParent(RectTransform rect, float w, float h, float x, float y)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private static Transform RenameChild(Transform parent, string oldName, string newName)
    {
        var child = parent.Find(oldName);
        if (child != null) child.name = newName;
        return child;
    }
}
