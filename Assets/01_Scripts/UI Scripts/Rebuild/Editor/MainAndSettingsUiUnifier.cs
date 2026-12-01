using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main 메뉴의 오브젝트 이름과 공통 버튼·키 설정 행의 색을 맞춘다.
public static class MainAndSettingsUiUnifier
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string PixelPrimaryButtonPath = "Assets/03_Prefabs/UI/Common/PixelButton Primary.prefab";
    private const string KeyBindPrefabPath = "Assets/03_Prefabs/KeyBind Prefab.prefab";
    private const string KeyBindMovedPath = "Assets/03_Prefabs/UI/KeyBindingRow.prefab";

    private static readonly Color32 InkColor = new(7, 53, 56, 255);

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
        Debug.Log("[MainAndSettingsUiUnifier] Main 메뉴와 공통 설정 프리팹 정리를 완료했습니다.");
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

    private static Transform RenameChild(Transform parent, string oldName, string newName)
    {
        var child = parent.Find(oldName);
        if (child != null) child.name = newName;
        return child;
    }
}
