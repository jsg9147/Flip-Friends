using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;

// 설정창 6개 화면(Settings, GraphicsAndAudio, PlayerColor, KeyBinding, KeyboardBinding, GamepadBinding)과
// KeyBindingRow 프리팹의 글자 크기를 4개 언어(en/ko/zh-Hans/ja) 기준으로 일관되게 통일한다.
public static class SettingsTypographyUnifier
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string KeyBindingRowPrefabPath = "Assets/03_Prefabs/UI/KeyBindingRow.prefab";

    private static readonly string[] SettingScreenIds =
    {
        "settings",
        "settings-graphics-audio",
        "settings-color",
        "key-binding",
        "key-binding-keyboard",
        "key-binding-gamepad"
    };

    [MenuItem("Tools/Flip Friends/UI/Unify Settings Typography")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 설정창 글자 크기를 수정할 수 없습니다.");
            return;
        }

        NormalizeEnglishLanguageButtonCase();
        UpdateKeyBindingRowPrefab();
        UpdateMainSettingsScreens();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SettingsTypographyUnifier] 설정창 6개 화면과 KeyBindingRow 글자 크기 통일을 완료했습니다.");
    }

    private static void NormalizeEnglishLanguageButtonCase()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.TableName);
        if (collection == null) return;
        var enTable = collection.GetTable("en") as StringTable;
        var entry = enTable?.GetEntry("settings.language");
        if (entry != null && entry.Value == "LANGUAGE  < {0} >")
        {
            entry.Value = "Language  < {0} >";
            EditorUtility.SetDirty(enTable);
        }
    }

    private static void UpdateKeyBindingRowPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(KeyBindingRowPrefabPath);
        try
        {
            var actionName = root.transform.Find("ActionName")?.GetComponent<TMP_Text>();
            if (actionName != null)
                ApplyRange(actionName, 20f, 32f);

            var keyBindText = root.transform.Find("KeyBindButton/Text (TMP)")?.GetComponent<TMP_Text>();
            if (keyBindText != null)
                ApplyRange(keyBindText, 18f, 30f);

            PrefabUtility.SaveAsPrefabAsset(root, KeyBindingRowPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateMainSettingsScreens()
    {
        var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var screens = Object.FindObjectsByType<UIScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var screen in screens)
        {
            if (System.Array.IndexOf(SettingScreenIds, screen.ScreenId) < 0) continue;

            // 1) 모든 설정 화면 제목: 36-52 (4개 언어 모두 52pt 동일)
            var title = screen.transform.Find("Panel/Title")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                ApplyRange(title, 36f, 52f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(title);
            }

            // 2) 설정 루트·키 설정 메뉴 버튼 및 하위 화면 Back 버튼: 20-28, 세로 인셋 10px (4개 언어 모두 28pt 동일)
            foreach (var pb in screen.GetComponentsInChildren<PixelButton>(true))
            {
                if (pb.name.StartsWith("Color Preset"))
                {
                    ConfigureColorPresetButton(pb);
                    continue;
                }

                SetFrameInset(pb, new Vector2(20f, 10f));
                pb.SetFontRange(20f, 28f);
                pb.ApplyStandardLabelLayout();
                if (pb.Label != null)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(pb.Label);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(pb.Label.rectTransform);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(pb);
            }

            // 3) 그래픽/사운드 행 항목명·설정 값: 20-36으로 좌우 통일
            if (screen.ScreenId == "settings-graphics-audio")
            {
                var groups = screen.transform.Find("Setting Groups");
                if (groups != null)
                {
                    foreach (var tmp in groups.GetComponentsInChildren<TMP_Text>(true))
                    {
                        ApplyRange(tmp, 20f, 36f);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);
                    }
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureColorPresetButton(PixelButton pb)
    {
        if (pb.Label == null) return;
        var rect = pb.Label.rectTransform;
        // 128px 스와치 폭에서 좌우 10px 여백(108px 라벨 폭)으로 영어 'Sky Blue'~일본어 'オレンジ' 모두 22pt 통일
        rect.sizeDelta = new Vector2(-20f, rect.sizeDelta.y);
        ApplyRange(pb.Label, 16f, 22f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        PrefabUtility.RecordPrefabInstancePropertyModifications(pb.Label);
    }

    private static void ApplyRange(TMP_Text tmp, float min, float max)
    {
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = min;
        tmp.fontSizeMax = max;
        tmp.fontSize = max;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static void SetFrameInset(PixelButton pb, Vector2 inset)
    {
        var so = new SerializedObject(pb);
        var prop = so.FindProperty("frameInset");
        if (prop != null)
        {
            prop.vector2Value = inset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
