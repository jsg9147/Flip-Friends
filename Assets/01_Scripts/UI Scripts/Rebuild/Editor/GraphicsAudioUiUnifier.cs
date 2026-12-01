using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main.unity의 GraphicsAndAudioScreen을 UI_STYLE 기준(gemini_selected_frame, PixelButton, 4개 언어)으로 정리한다
public static class GraphicsAudioUiUnifier
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string TargetScreenId = "settings-graphics-audio";
    private const string SelectedFrameSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_selected_frame.png";
    private const string PixelButtonPrimaryPrefabPath = "Assets/03_Prefabs/UI/Common/PixelButton Primary.prefab";
    private const string PixelButtonPrefabPath = "Assets/03_Prefabs/UI/Common/PixelButton.prefab";
    private const string DanjoFontPath = "Assets/Font/Danjo-bold-Regular SDF.asset";

    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 DividerColor = new(8, 85, 101, 90);
    private static readonly Color32 SectionLineColor = new(8, 85, 101, 64);

    private static readonly Color32 StepperNormalColor = new(236, 242, 232, 255);
    private static readonly Color32 StepperPressedColor = new(196, 224, 206, 255);
    private static readonly Color32 StepperDisabledColor = new(204, 212, 205, 196);

    private static readonly Color ArrowNormalColor = new(0.22f, 0.52f, 0.56f, 1f);
    private static readonly Color ArrowHighlightColor = new(0.60f, 1.00f, 0.40f, 1f);
    private static readonly Color ArrowPressedColor = new(0.10f, 0.32f, 0.36f, 1f);

    private static readonly (string Key, string Ko, string En, string Zh, string Ja)[] LocalizationEntries =
    {
        ("settings.section.display", "디스플레이", "Display", "显示", "ディスプレイ"),
        ("settings.section.audio", "오디오", "Audio", "音频", "オーディオ"),
        ("settings.apply", "적용", "Apply", "应用", "適用"),
        ("settings.reset-defaults", "기본값 초기화", "Reset Defaults", "恢复默认", "初期設定に戻す"),
        ("settings.status.pending", "변경된 표시 설정이 있습니다. 적용 또는 뒤로 이동 시 반영됩니다.", "Unsaved display changes. Press Apply or Back to confirm.", "显示设置尚未应用，点击应用或返回时生效。", "未適用の表示設定があります。適用または戻るで反映されます。"),
        ("settings.status.applied", "표시 설정을 적용했습니다.", "Display settings applied.", "显示设置已应用。", "表示設定を適用しました。"),
        ("settings.status.no-changes", "변경된 표시 설정이 없습니다.", "No display changes to apply.", "没有需要应用的更改。", "変更された表示設定はありません。"),
        ("settings.status.reset-done", "그래픽/사운드 설정을 기본값으로 되돌렸습니다.", "Graphics & Audio settings reset to defaults.", "画面与声音设置已恢复默认。", "グラフィック・サウンド設定を初期値に戻しました。")
    };

    [MenuItem("Tools/Flip Friends/UI/Unify Graphics And Audio UI")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 그래픽/오디오 UI를 수정할 수 없습니다.");
            return;
        }

        UpdateLocalizationTables();
        UpdateMainScene();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[GraphicsAudioUiUnifier] 그래픽/오디오 UI 정리 및 4개 언어 테이블 갱신을 완료했습니다.");
    }

    private static void UpdateLocalizationTables()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLanguage.TableName);
        if (collection == null)
        {
            throw new InvalidOperationException("Menu StringTableCollection을 찾을 수 없습니다.");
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
            if (table != null)
            {
                EditorUtility.SetDirty(table);
            }
        }
    }

    private static void SetTableValue(StringTable table, string key, string value)
    {
        if (table == null) return;
        var existing = table.GetEntry(key);
        if (existing != null) existing.Value = value;
        else table.AddEntry(key, value);
    }

    private static void UpdateMainScene()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path != MainScenePath)
        {
            scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        UIScreen screen = FindGraphicsAudioScreen();
        if (screen == null)
        {
            throw new InvalidOperationException($"'{MainScenePath}'에서 '{TargetScreenId}' 화면을 찾지 못했습니다.");
        }

        Sprite selectedFrame = LoadRequiredAsset<Sprite>(SelectedFrameSpritePath);
        GameObject primaryPrefab = LoadRequiredAsset<GameObject>(PixelButtonPrimaryPrefabPath);
        GameObject secondaryPrefab = LoadRequiredAsset<GameObject>(PixelButtonPrefabPath);
        TMP_FontAsset danjoFont = LoadRequiredAsset<TMP_FontAsset>(DanjoFontPath);

        Transform root = screen.transform;
        Transform settingGroups = RequireChild(root, "Setting Groups");

        List<Button> rowBorders = ConfigureSettingGroups(settingGroups, selectedFrame, danjoFont);
        ConfigureFooterDivider(root);
        TMP_Text statusText = ConfigureStatusText(root, danjoFont);
        ConfigureFooterButtons(
            root,
            primaryPrefab,
            secondaryPrefab,
            out Button applyButton,
            out Button resetButton,
            out Button backButton);

        SettingManager settingManager = UnityEngine.Object.FindAnyObjectByType<SettingManager>(FindObjectsInactive.Include);
        if (settingManager == null)
        {
            throw new InvalidOperationException("Main 씬에서 SettingManager를 찾지 못했습니다.");
        }

        ConfigureActionPanel(root.gameObject, settingManager, applyButton, resetButton, statusText);
        ConfigureButtonSelectController(root.gameObject, rowBorders, applyButton, resetButton, backButton);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            throw new InvalidOperationException($"'{MainScenePath}' 저장에 실패했습니다.");
        }

        VerifyScreen(screen);
    }

    private static List<Button> ConfigureSettingGroups(Transform settingGroups, Sprite selectedFrame, TMP_FontAsset danjoFont)
    {
        RectTransform groupsRect = settingGroups.GetComponent<RectTransform>();
        groupsRect.anchorMin = new Vector2(0.5f, 0.5f);
        groupsRect.anchorMax = new Vector2(0.5f, 0.5f);
        groupsRect.pivot = new Vector2(0.5f, 0.5f);
        groupsRect.anchoredPosition = new Vector2(0f, 26f);
        groupsRect.sizeDelta = new Vector2(1120f, 444f);

        VerticalLayoutGroup vlg = GetOrAddComponent<VerticalLayoutGroup>(settingGroups.gameObject);
        vlg.padding = new RectOffset(0, 0, 0, 0);
        vlg.spacing = 10f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        Transform displayHeader = ConfigureSectionHeader(settingGroups, "Display Section Header", "settings.section.display", "디스플레이", danjoFont);
        Transform resolutionGroup = RequireChild(settingGroups, "Resolution Group");
        Transform screenModeGroup = RequireChild(settingGroups, "Screen Mode Group");
        Transform audioHeader = ConfigureSectionHeader(settingGroups, "Audio Section Header", "settings.section.audio", "오디오", danjoFont);
        Transform bgmGroup = RequireChild(settingGroups, "BGM Group");
        Transform sfxGroup = RequireChild(settingGroups, "SFX Group");

        displayHeader.SetSiblingIndex(0);
        resolutionGroup.SetSiblingIndex(1);
        screenModeGroup.SetSiblingIndex(2);
        audioHeader.SetSiblingIndex(3);
        bgmGroup.SetSiblingIndex(4);
        sfxGroup.SetSiblingIndex(5);

        return new List<Button>(4)
        {
            ConfigureSettingRow(resolutionGroup, "Resolution Title Text", "Resolution Text (TMP)", "Resolution Border", selectedFrame),
            ConfigureSettingRow(screenModeGroup, "Screen Mode Title", "Screen Mode Text (TMP)", "Screen Mode Border", selectedFrame),
            ConfigureSettingRow(bgmGroup, "BGM Title", "BGM Text (TMP)", "BGM Border", selectedFrame),
            ConfigureSettingRow(sfxGroup, "SFX Title", "SFX Text (TMP)", "SFX Border", selectedFrame)
        };
    }

    private static Transform ConfigureSectionHeader(
        Transform parent,
        string objectName,
        string locKey,
        string defaultText,
        TMP_FontAsset danjoFont)
    {
        Transform header = parent.Find(objectName);
        if (header == null)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            header = go.transform;
        }

        LayoutElement le = GetOrAddComponent<LayoutElement>(header.gameObject);
        le.minHeight = 28f;
        le.preferredHeight = 28f;
        le.flexibleHeight = 0f;

        HorizontalLayoutGroup hlg = GetOrAddComponent<HorizontalLayoutGroup>(header.gameObject);
        hlg.padding = new RectOffset(20, 12, 0, 0);
        hlg.spacing = 16f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Transform labelTransform = header.Find("Label");
        if (labelTransform == null)
        {
            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LocalizedLabel));
            labelGo.transform.SetParent(header, false);
            labelTransform = labelGo.transform;
        }

        labelTransform.SetSiblingIndex(0);
        RectTransform labelRect = labelTransform.GetComponent<RectTransform>();
        labelRect.sizeDelta = new Vector2(0f, 28f);

        LayoutElement labelLe = GetOrAddComponent<LayoutElement>(labelTransform.gameObject);
        labelLe.flexibleWidth = 0f;
        labelLe.minHeight = 28f;
        labelLe.preferredHeight = 28f;

        TextMeshProUGUI labelTmp = GetOrAddComponent<TextMeshProUGUI>(labelTransform.gameObject);
        labelTmp.text = defaultText;
        labelTmp.font = danjoFont;
        labelTmp.enableAutoSizing = false;
        labelTmp.fontSize = 22f;
        labelTmp.color = SoftInkColor;
        labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
        labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
        labelTmp.overflowMode = TextOverflowModes.Overflow;
        labelTmp.raycastTarget = false;

        LocalizedLabel loc = GetOrAddComponent<LocalizedLabel>(labelTransform.gameObject);
        SerializedObject locSo = new SerializedObject(loc);
        locSo.FindProperty("key").stringValue = locKey;
        locSo.ApplyModifiedPropertiesWithoutUndo();

        Transform lineTransform = header.Find("Divider");
        if (lineTransform == null)
        {
            GameObject lineGo = new GameObject("Divider", typeof(RectTransform), typeof(Image));
            lineGo.transform.SetParent(header, false);
            lineTransform = lineGo.transform;
        }

        lineTransform.SetSiblingIndex(1);
        RectTransform lineRect = lineTransform.GetComponent<RectTransform>();
        lineRect.sizeDelta = new Vector2(0f, 3f);

        LayoutElement lineLe = GetOrAddComponent<LayoutElement>(lineTransform.gameObject);
        lineLe.flexibleWidth = 1f;
        lineLe.minHeight = 3f;
        lineLe.preferredHeight = 3f;

        Image lineImg = GetOrAddComponent<Image>(lineTransform.gameObject);
        lineImg.sprite = null;
        lineImg.type = Image.Type.Simple;
        lineImg.color = SectionLineColor;
        lineImg.raycastTarget = false;

        return header;
    }

    private static Button ConfigureSettingRow(
        Transform row,
        string titleName,
        string valueName,
        string borderName,
        Sprite selectedFrame)
    {
        LayoutElement le = GetOrAddComponent<LayoutElement>(row.gameObject);
        le.minHeight = 84f;
        le.preferredHeight = 84f;
        le.flexibleHeight = 0f;

        Transform titleTransform = RequireChild(row, titleName);
        RectTransform titleRect = titleTransform.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.5f);
        titleRect.anchorMax = new Vector2(0f, 0.5f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.anchoredPosition = new Vector2(20f, 0f);
        titleRect.sizeDelta = new Vector2(300f, 64f);

        TMP_Text titleTmp = titleTransform.GetComponent<TMP_Text>();
        if (titleTmp != null)
        {
            titleTmp.color = InkColor;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 20f;
            titleTmp.fontSizeMax = 34f;
            titleTmp.fontSize = 34f;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            titleTmp.overflowMode = TextOverflowModes.Ellipsis;
            titleTmp.raycastTarget = false;
        }

        // 기존 구조(Value -> Border/Left/Right)를 Border -> Value/Left/Right/Focus로 재배치해
        // 불투명 크림 면을 가진 gemini_selected_frame이 값 텍스트를 가리지 않도록 한다
        Transform borderTransform = FindDescendant(row, borderName);
        Transform valueTransform = FindDescendant(row, valueName);
        Transform leftTransform = FindDescendant(row, "Left Button");
        Transform rightTransform = FindDescendant(row, "Right Button");
        if (borderTransform == null || valueTransform == null || leftTransform == null || rightTransform == null)
        {
            throw new InvalidOperationException($"'{row.name}'의 필수 자식(Border/Value/Left/Right) 중 일부를 찾지 못했습니다.");
        }

        borderTransform.SetParent(row, false);
        RectTransform borderRect = borderTransform.GetComponent<RectTransform>();
        borderRect.anchorMin = new Vector2(1f, 0.5f);
        borderRect.anchorMax = new Vector2(1f, 0.5f);
        borderRect.pivot = new Vector2(1f, 0.5f);
        borderRect.anchoredPosition = new Vector2(-12f, 0f);
        borderRect.sizeDelta = new Vector2(756f, 68f);

        Image borderImg = GetOrAddComponent<Image>(borderTransform.gameObject);
        borderImg.sprite = selectedFrame;
        borderImg.type = Image.Type.Sliced;
        borderImg.pixelsPerUnitMultiplier = 1f;
        borderImg.color = Color.white;
        borderImg.raycastTarget = true;

        Button borderButton = borderTransform.GetComponent<Button>();
        borderButton.targetGraphic = borderImg;
        borderButton.transition = Selectable.Transition.ColorTint;
        ColorBlock borderColors = borderButton.colors;
        borderColors.normalColor = StepperNormalColor;
        borderColors.highlightedColor = Color.white;
        borderColors.selectedColor = Color.white;
        borderColors.pressedColor = StepperPressedColor;
        borderColors.disabledColor = StepperDisabledColor;
        borderColors.colorMultiplier = 1f;
        borderColors.fadeDuration = 0.08f;
        borderButton.colors = borderColors;
        SetNavigationMode(borderButton, Navigation.Mode.Vertical);

        valueTransform.SetParent(borderTransform, false);
        valueTransform.SetSiblingIndex(0);
        RectTransform valueRect = valueTransform.GetComponent<RectTransform>();
        valueRect.anchorMin = Vector2.zero;
        valueRect.anchorMax = Vector2.one;
        valueRect.pivot = new Vector2(0.5f, 0.5f);
        valueRect.offsetMin = Vector2.zero;
        valueRect.offsetMax = Vector2.zero;

        TMP_Text valueTmp = valueTransform.GetComponent<TMP_Text>();
        if (valueTmp != null)
        {
            if (row.name == "Screen Mode Group")
            {
                valueTmp.text = "전체 화면";
            }

            valueTmp.color = InkColor;
            valueTmp.alignment = TextAlignmentOptions.Center;
            valueTmp.enableAutoSizing = true;
            valueTmp.fontSizeMin = 20f;
            valueTmp.fontSizeMax = 32f;
            valueTmp.fontSize = 32f;
            valueTmp.margin = new Vector4(88f, 6f, 88f, 6f);
            valueTmp.textWrappingMode = TextWrappingModes.NoWrap;
            valueTmp.overflowMode = TextOverflowModes.Ellipsis;
            valueTmp.raycastTarget = false;
        }

        // Focus Indicator 왼쪽 화살표(x=-9..21)와 겹치지 않도록 좌우 화살표를 안쪽 52px 지점에 대칭 배치한다
        leftTransform.SetParent(borderTransform, false);
        leftTransform.SetSiblingIndex(1);
        StyleArrowButton(leftTransform.GetComponent<Button>(), new Vector2(0f, 0.5f), new Vector2(52f, 0f));

        rightTransform.SetParent(borderTransform, false);
        rightTransform.SetSiblingIndex(2);
        StyleArrowButton(rightTransform.GetComponent<Button>(), new Vector2(1f, 0.5f), new Vector2(-52f, 0f));

        Transform focusTransform = borderTransform.Find("Focus Indicator");
        if (focusTransform != null)
        {
            focusTransform.SetAsLastSibling();
            if (focusTransform.TryGetComponent(out PixelFocusIndicatorPalette palette))
            {
                palette.ApplySurface(false);
            }
        }

        return borderButton;
    }

    private static void StyleArrowButton(Button arrowButton, Vector2 anchor, Vector2 anchoredPosition)
    {
        RectTransform rect = arrowButton.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(42f, 42f);

        ColorBlock colors = arrowButton.colors;
        colors.normalColor = ArrowNormalColor;
        colors.highlightedColor = ArrowHighlightColor;
        colors.selectedColor = ArrowHighlightColor;
        colors.pressedColor = ArrowPressedColor;
        colors.disabledColor = StepperDisabledColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        arrowButton.colors = colors;
        SetNavigationMode(arrowButton, Navigation.Mode.None);
    }

    private static void ConfigureFooterDivider(Transform root)
    {
        Transform divider = root.Find("FooterDivider");
        if (divider == null)
        {
            GameObject go = new GameObject("FooterDivider", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            divider = go.transform;
        }

        RectTransform rect = divider.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -212f);
        rect.sizeDelta = new Vector2(1120f, 4f);

        Image img = GetOrAddComponent<Image>(divider.gameObject);
        img.sprite = null;
        img.type = Image.Type.Simple;
        img.color = DividerColor;
        img.raycastTarget = false;
    }

    private static TMP_Text ConfigureStatusText(Transform root, TMP_FontAsset danjoFont)
    {
        Transform status = root.Find("Status Text");
        if (status == null)
        {
            GameObject go = new GameObject("Status Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(root, false);
            status = go.transform;
        }

        RectTransform rect = status.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -242f);
        rect.sizeDelta = new Vector2(1120f, 38f);

        TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(status.gameObject);
        tmp.text = string.Empty;
        tmp.font = danjoFont;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 18f;
        tmp.fontSizeMax = 24f;
        tmp.fontSize = 24f;
        tmp.color = SoftInkColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;

        return tmp;
    }

    private static void ConfigureFooterButtons(
        Transform root,
        GameObject primaryPrefab,
        GameObject secondaryPrefab,
        out Button applyButton,
        out Button resetButton,
        out Button backButton)
    {
        applyButton = ConfigurePixelFooterButton(root, "Apply Button", primaryPrefab, "settings.apply", "적용", new Vector2(-320f, -318f), new Vector2(280f, 72f));
        resetButton = ConfigurePixelFooterButton(root, "Reset Button", secondaryPrefab, "settings.reset-defaults", "기본값 초기화", new Vector2(0f, -318f), new Vector2(320f, 72f));

        Transform backTransform = RequireChild(root, "Back Button");
        RectTransform backRect = backTransform.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0.5f, 0.5f);
        backRect.anchorMax = new Vector2(0.5f, 0.5f);
        backRect.pivot = new Vector2(0.5f, 0.5f);
        backRect.anchoredPosition = new Vector2(320f, -318f);
        backRect.sizeDelta = new Vector2(280f, 72f);

        backButton = backTransform.GetComponent<Button>();
        SetNavigationMode(backButton, Navigation.Mode.Vertical);

        PixelButton backPb = backTransform.GetComponent<PixelButton>();
        if (backPb != null)
        {
            SetPixelButtonInset(backPb, new Vector2(20f, 10f));
            backPb.SetFontRange(20f, 28f);
            backPb.ApplyStandardLabelLayout();
        }
    }

    private static Button ConfigurePixelFooterButton(
        Transform root,
        string objectName,
        GameObject prefab,
        string locKey,
        string defaultText,
        Vector2 anchoredPosition,
        Vector2 sizeDelta)
    {
        Transform existing = root.Find(objectName);
        GameObject buttonGo;
        if (existing == null)
        {
            buttonGo = PrefabUtility.InstantiatePrefab(prefab, root) as GameObject;
            if (buttonGo == null)
            {
                throw new InvalidOperationException($"프리팹 인스턴스화에 실패했습니다: {prefab.name}");
            }

            buttonGo.name = objectName;
        }
        else
        {
            buttonGo = existing.gameObject;
        }

        RectTransform rect = buttonGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Button button = buttonGo.GetComponent<Button>();
        SetNavigationMode(button, Navigation.Mode.Vertical);

        PixelButton pb = buttonGo.GetComponent<PixelButton>();
        if (pb != null)
        {
            SetPixelButtonInset(pb, new Vector2(20f, 10f));
            pb.SetFontRange(20f, 28f);
            if (pb.Label != null)
            {
                pb.Label.text = defaultText;
                LocalizedLabel loc = GetOrAddComponent<LocalizedLabel>(pb.Label.gameObject);
                SerializedObject locSo = new SerializedObject(loc);
                locSo.FindProperty("key").stringValue = locKey;
                locSo.ApplyModifiedPropertiesWithoutUndo();
            }

            pb.ApplyStandardLabelLayout();
        }

        SelectionFocusIndicator fi = buttonGo.GetComponent<SelectionFocusIndicator>();
        if (fi != null)
        {
            SerializedObject fiSo = new SerializedObject(fi);
            fiSo.FindProperty("isOnDarkSurface").boolValue = false;
            fiSo.ApplyModifiedPropertiesWithoutUndo();
        }

        return button;
    }

    private static void ConfigureActionPanel(
        GameObject screenGo,
        SettingManager settingManager,
        Button applyButton,
        Button resetButton,
        TMP_Text statusText)
    {
        GraphicsAudioActionPanel panel = GetOrAddComponent<GraphicsAudioActionPanel>(screenGo);
        SerializedObject so = new SerializedObject(panel);
        so.FindProperty("settingManager").objectReferenceValue = settingManager;
        so.FindProperty("applyButton").objectReferenceValue = applyButton;
        so.FindProperty("resetButton").objectReferenceValue = resetButton;
        so.FindProperty("statusText").objectReferenceValue = statusText;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureButtonSelectController(
        GameObject screenGo,
        List<Button> rowBorders,
        Button applyButton,
        Button resetButton,
        Button backButton)
    {
        ButtonSelectController controller = screenGo.GetComponent<ButtonSelectController>();
        if (controller == null)
        {
            throw new InvalidOperationException("GraphicsAndAudioScreen에서 ButtonSelectController를 찾지 못했습니다.");
        }

        SerializedObject so = new SerializedObject(controller);
        SerializedProperty listProp = so.FindProperty("tagetButtonList");
        List<Selectable> ordered = new List<Selectable>(rowBorders.Count + 3);
        ordered.AddRange(rowBorders);
        ordered.Add(applyButton);
        ordered.Add(resetButton);
        ordered.Add(backButton);

        listProp.arraySize = ordered.Count;
        for (int i = 0; i < ordered.Count; i++)
        {
            listProp.GetArrayElementAtIndex(i).objectReferenceValue = ordered[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void VerifyScreen(UIScreen screen)
    {
        Transform root = screen.transform;
        Transform groups = RequireChild(root, "Setting Groups");
        Assert(groups.Find("Display Section Header") != null, "Display Section Header가 없습니다.");
        Assert(groups.Find("Audio Section Header") != null, "Audio Section Header가 없습니다.");

        string[] rows = { "Resolution Group", "Screen Mode Group", "BGM Group", "SFX Group" };
        foreach (string rowName in rows)
        {
            Transform row = RequireChild(groups, rowName);
            LayoutElement le = row.GetComponent<LayoutElement>();
            Assert(le != null && le.preferredHeight >= 80f, $"{rowName} LayoutElement가 설정되지 않았습니다.");

            Button border = row.GetComponentInChildren<SelectionFocusIndicator>(true)?.GetComponent<Button>();
            Assert(border != null && border.navigation.mode == Navigation.Mode.Vertical, $"{rowName} Border Navigation이 Vertical이 아닙니다.");
            Image borderImg = border.GetComponent<Image>();
            Assert(borderImg != null && borderImg.type == Image.Type.Sliced && border.colors.normalColor.a >= 0.99f,
                $"{rowName} Border가 상시 표시 Sliced 프레임이 아닙니다.");

            Transform leftBtn = border.transform.Find("Left Button");
            Transform rightBtn = border.transform.Find("Right Button");
            Assert(leftBtn != null && rightBtn != null, $"{rowName} 좌/우 버튼이 Border 아래에 없습니다.");
            Assert(leftBtn.GetComponent<RectTransform>().anchoredPosition.x >= 50f,
                $"{rowName} Left Button이 Focus Indicator 화살표와 겹칠 수 있습니다.");
            Assert(leftBtn.GetComponent<Button>().navigation.mode == Navigation.Mode.None
                && rightBtn.GetComponent<Button>().navigation.mode == Navigation.Mode.None,
                $"{rowName} 화살표 버튼 Navigation이 None이 아닙니다.");
        }

        GraphicsAudioActionPanel panel = root.GetComponent<GraphicsAudioActionPanel>();
        Assert(panel != null, "GraphicsAudioActionPanel이 없습니다.");
        ButtonSelectController controller = root.GetComponent<ButtonSelectController>();
        Assert(controller != null && controller.tagetButtonList.Count == 7,
            $"ButtonSelectController 항목 수가 7개가 아닙니다({controller?.tagetButtonList.Count}).");

        Debug.Log("[GraphicsAudioUiUnifier] GraphicsAndAudioScreen 모든 구조·입력·레이아웃·디자인 검증 통과.");
    }

    private static UIScreen FindGraphicsAudioScreen()
    {
        UIScreen[] screens = UnityEngine.Object.FindObjectsByType<UIScreen>(FindObjectsInactive.Include);
        foreach (UIScreen screen in screens)
        {
            if (screen.ScreenId == TargetScreenId)
            {
                return screen;
            }
        }

        return null;
    }

    private static Transform RequireChild(Transform parent, string childName)
    {
        Transform child = parent.Find(childName);
        if (child == null)
        {
            throw new InvalidOperationException($"'{parent.name}' 아래에서 '{childName}'을 찾지 못했습니다.");
        }

        return child;
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name) return child;
            Transform nested = FindDescendant(child, name);
            if (nested != null) return nested;
        }

        return null;
    }

    private static T LoadRequiredAsset<T>(string assetPath) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (asset == null)
        {
            throw new InvalidOperationException($"에셋을 불러오지 못했습니다: {assetPath}");
        }

        return asset;
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }

    private static void SetNavigationMode(Selectable selectable, Navigation.Mode mode)
    {
        Navigation nav = selectable.navigation;
        nav.mode = mode;
        selectable.navigation = nav;
    }

    private static void SetPixelButtonInset(PixelButton pb, Vector2 inset)
    {
        SerializedObject so = new SerializedObject(pb);
        so.FindProperty("frameInset").vector2Value = inset;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"[GraphicsAudioUiUnifier 검증 실패] {message}");
        }
    }
}
