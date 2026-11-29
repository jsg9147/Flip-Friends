using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Main.unity의 Graphics and Audio Window 구조·입력·레이아웃·디자인을 키 설정 UI 톤에 맞춰 정리하고 검증한다
public static class GraphicsAudioUISetup
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string TargetScreenId = "settings-graphics-audio";
    private const string ArcadeFontPath = "Assets/Font/ARCADECLASSIC SDF.asset";
    private const string DanjoFontPath = "Assets/Font/Danjo-bold-Regular SDF.asset";
    private const string ControlFrameSpritePath = "Assets/02_Sprites/UI Sprites/StageControlFrame.png";

    // KeyBind Prefab / KeyRebindingManager와 통일한 팔레트
    private static readonly Color RowCardColor = new Color(0.9490196f, 0.9843137f, 0.9882353f, 1f);
    private static readonly Color DeepTealTextColor = new Color(0.11764706f, 0.32156864f, 0.35686275f, 1f);
    private static readonly Color SectionLabelColor = new Color32(49, 164, 186, 255);
    private static readonly Color DividerLineColor = new Color32(206, 234, 239, 255);
    private static readonly Color FrameNormalColor = new Color(0.34901962f, 0.7921569f, 0.8784314f, 1f);
    private static readonly Color FrameHighlightColor = new Color(0.57254905f, 0.9019608f, 0.39607844f, 1f);
    private static readonly Color FramePressedColor = new Color(0.29411766f, 0.69411767f, 0.7764706f, 1f);
    private static readonly Color FrameDisabledColor = new Color(0.75f, 0.82f, 0.84f, 0.5f);

    private static readonly Color PrimaryNormalColor = new Color32(56, 178, 201, 255);
    private static readonly Color PrimaryHighlightColor = new Color32(104, 194, 70, 255);
    private static readonly Color PrimaryPressedColor = new Color32(42, 148, 170, 255);
    private static readonly Color PrimaryOutlineColor = new Color32(36, 125, 142, 255);

    private static readonly Color ArrowHighlightColor = new Color(0.55f, 1f, 0.45f, 1f);
    private static readonly Color ArrowPressedColor = new Color(0.55f, 0.70f, 0.78f, 1f);
    private static readonly Color StatusAccentColor = new Color(0.90f, 0.50f, 0.15f, 1f);

    [MenuItem("Tools/Flip Friends/UI/Apply Graphics Audio UI Fixes")]
    public static void ApplyToMainScene()
    {
        Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        NavigableScreen screen = FindGraphicsAudioScreen();
        if (screen == null)
        {
            throw new InvalidOperationException($"'{MainScenePath}'에서 '{TargetScreenId}' 화면을 찾지 못했습니다.");
        }

        TMP_FontAsset arcadeFont = LoadRequiredAsset<TMP_FontAsset>(ArcadeFontPath);
        TMP_FontAsset danjoFont = LoadRequiredAsset<TMP_FontAsset>(DanjoFontPath);
        Sprite controlFrameSprite = LoadRequiredAsset<Sprite>(ControlFrameSpritePath);

        Transform windowRoot = screen.transform;
        Transform background = RequireChild(windowRoot, "Background");
        Transform titleTransform = RequireChild(background, "Title Text");
        Transform settingGroups = RequireChild(windowRoot, "Setting Groups");

        ConfigureTitle(titleTransform, arcadeFont, danjoFont);
        List<Button> rowBorders = ConfigureSettingGroups(settingGroups, arcadeFont, controlFrameSprite);
        TMP_Text statusText = ConfigureStatusText(windowRoot, arcadeFont);
        ConfigureActionButtons(
            windowRoot,
            arcadeFont,
            controlFrameSprite,
            out Button applyButton,
            out Button resetButton,
            out Button backButton);

        SettingManager settingManager = UnityEngine.Object.FindAnyObjectByType<SettingManager>(FindObjectsInactive.Include);
        if (settingManager == null)
        {
            throw new InvalidOperationException("Main 씬에서 SettingManager를 찾지 못했습니다.");
        }

        ConfigureActionPanel(windowRoot.gameObject, settingManager, applyButton, resetButton, statusText);
        ConfigureButtonSelectController(windowRoot.gameObject, rowBorders, applyButton, resetButton, backButton);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            throw new InvalidOperationException($"'{MainScenePath}' 저장에 실패했습니다.");
        }

        Debug.Log("[GraphicsAudioUISetup] Main.unity의 Graphics and Audio Window 디자인·구조·레이아웃 반영 및 저장을 완료했습니다.");
        VerifyLoadedScene(screen);
    }

    [MenuItem("Tools/Flip Friends/UI/Verify Graphics Audio UI")]
    public static void VerifyMainScene()
    {
        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        NavigableScreen screen = FindGraphicsAudioScreen();
        if (screen == null)
        {
            throw new InvalidOperationException($"'{MainScenePath}'에서 '{TargetScreenId}' 화면을 찾지 못했습니다.");
        }

        VerifyLoadedScene(screen);
    }

    private static void ConfigureTitle(Transform titleTransform, TMP_FontAsset arcadeFont, TMP_FontAsset danjoFont)
    {
        TMP_Text legacyTitle = titleTransform.GetComponent<TMP_Text>();
        if (legacyTitle != null)
        {
            UnityEngine.Object.DestroyImmediate(legacyTitle);
        }

        RectTransform titleRect = titleTransform.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = Vector2.zero;
        titleRect.sizeDelta = new Vector2(0f, 200f);

        HorizontalLayoutGroup layout = GetOrAddComponent<HorizontalLayoutGroup>(titleTransform.gameObject);
        layout.spacing = 28f;
        layout.padding = new RectOffset(40, 40, 0, 0);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        HashSet<string> keepNames = new HashSet<string>
        {
            "Graphic Title (TMP)",
            "Ampersand Title (TMP)",
            "Sound Title (TMP)"
        };

        for (int i = titleTransform.childCount - 1; i >= 0; i--)
        {
            Transform child = titleTransform.GetChild(i);
            if (!keepNames.Contains(child.name))
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        ConfigureTitlePart(titleTransform, "Graphic Title (TMP)", "GRAPHIC", arcadeFont, 120f, 0);
        ConfigureTitlePart(titleTransform, "Ampersand Title (TMP)", "&", danjoFont, 104f, 1);
        ConfigureTitlePart(titleTransform, "Sound Title (TMP)", "SOUND", arcadeFont, 120f, 2);
    }

    private static void ConfigureTitlePart(
        Transform parent,
        string objectName,
        string content,
        TMP_FontAsset font,
        float fontSize,
        int siblingIndex)
    {
        Transform partTransform = parent.Find(objectName);
        GameObject partGo;
        if (partTransform == null)
        {
            partGo = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            partGo.transform.SetParent(parent, false);
        }
        else
        {
            partGo = partTransform.gameObject;
        }

        partGo.transform.SetSiblingIndex(siblingIndex);
        TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(partGo);
        tmp.text = content;
        tmp.font = font;
        tmp.fontSize = fontSize;
        tmp.enableAutoSizing = false;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
    }

    private static List<Button> ConfigureSettingGroups(
        Transform settingGroups,
        TMP_FontAsset arcadeFont,
        Sprite controlFrameSprite)
    {
        RectTransform groupsRect = settingGroups.GetComponent<RectTransform>();
        groupsRect.anchorMin = new Vector2(0f, 0f);
        groupsRect.anchorMax = new Vector2(1f, 1f);
        groupsRect.pivot = new Vector2(0.5f, 0.5f);
        groupsRect.offsetMin = new Vector2(0f, 214f);
        groupsRect.offsetMax = new Vector2(0f, -210f);

        VerticalLayoutGroup layout = GetOrAddComponent<VerticalLayoutGroup>(settingGroups.gameObject);
        layout.padding = new RectOffset(400, 400, 0, 0);
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        Transform displayHeader = ConfigureSectionHeader(settingGroups, "Display Section Header", "DISPLAY", arcadeFont);
        Transform resolutionGroup = RequireChild(settingGroups, "Resolution Group");
        Transform screenModeGroup = RequireChild(settingGroups, "Screen Mode Group");
        Transform audioHeader = ConfigureSectionHeader(settingGroups, "Audio Section Header", "AUDIO", arcadeFont);
        Transform bgmGroup = RequireChild(settingGroups, "BGM Group");
        Transform sfxGroup = RequireChild(settingGroups, "SFX Group");

        displayHeader.SetSiblingIndex(0);
        resolutionGroup.SetSiblingIndex(1);
        screenModeGroup.SetSiblingIndex(2);
        audioHeader.SetSiblingIndex(3);
        bgmGroup.SetSiblingIndex(4);
        sfxGroup.SetSiblingIndex(5);

        List<Button> borders = new List<Button>(4)
        {
            ConfigureSettingRow(resolutionGroup, controlFrameSprite),
            ConfigureSettingRow(screenModeGroup, controlFrameSprite),
            ConfigureSettingRow(bgmGroup, controlFrameSprite),
            ConfigureSettingRow(sfxGroup, controlFrameSprite)
        };

        return borders;
    }

    private static Transform ConfigureSectionHeader(
        Transform settingGroups,
        string objectName,
        string labelText,
        TMP_FontAsset arcadeFont)
    {
        Transform headerTransform = settingGroups.Find(objectName);
        GameObject headerGo;
        if (headerTransform == null)
        {
            headerGo = new GameObject(objectName, typeof(RectTransform), typeof(LayoutElement));
            headerGo.transform.SetParent(settingGroups, false);
            headerTransform = headerGo.transform;
        }
        else
        {
            headerGo = headerTransform.gameObject;
        }

        LayoutElement layoutElement = GetOrAddComponent<LayoutElement>(headerGo);
        layoutElement.minHeight = 24f;
        layoutElement.preferredHeight = 34f;
        layoutElement.flexibleHeight = 0f;

        Transform labelTransform = headerTransform.Find("Label (TMP)");
        if (labelTransform == null)
        {
            GameObject labelGo = new GameObject("Label (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(headerTransform, false);
            labelTransform = labelGo.transform;
        }

        RectTransform labelRect = labelTransform.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.anchoredPosition = new Vector2(8f, 0f);
        labelRect.sizeDelta = new Vector2(220f, 0f);

        TextMeshProUGUI labelTmp = GetOrAddComponent<TextMeshProUGUI>(labelTransform.gameObject);
        labelTmp.text = labelText;
        labelTmp.font = arcadeFont;
        labelTmp.enableAutoSizing = true;
        labelTmp.fontSizeMin = 20f;
        labelTmp.fontSizeMax = 30f;
        labelTmp.fontSize = 30f;
        labelTmp.color = SectionLabelColor;
        labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
        labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
        labelTmp.overflowMode = TextOverflowModes.Overflow;
        labelTmp.raycastTarget = false;

        Transform lineTransform = headerTransform.Find("Divider Line");
        if (lineTransform == null)
        {
            GameObject lineGo = new GameObject("Divider Line", typeof(RectTransform), typeof(Image));
            lineGo.transform.SetParent(headerTransform, false);
            lineTransform = lineGo.transform;
        }

        RectTransform lineRect = lineTransform.GetComponent<RectTransform>();
        lineRect.anchorMin = new Vector2(0f, 0.5f);
        lineRect.anchorMax = new Vector2(1f, 0.5f);
        lineRect.pivot = new Vector2(0.5f, 0.5f);
        lineRect.offsetMin = new Vector2(180f, -2f);
        lineRect.offsetMax = new Vector2(-8f, 2f);

        Image lineImage = GetOrAddComponent<Image>(lineTransform.gameObject);
        lineImage.sprite = null;
        lineImage.type = Image.Type.Simple;
        lineImage.color = DividerLineColor;
        lineImage.raycastTarget = false;

        return headerTransform;
    }

    private static Button ConfigureSettingRow(Transform row, Sprite controlFrameSprite)
    {
        LayoutElement rowLayout = GetOrAddComponent<LayoutElement>(row.gameObject);
        rowLayout.minHeight = 76f;
        rowLayout.preferredHeight = 104f;
        rowLayout.flexibleHeight = 0f;

        // 행 단위 옅은 아이스 민트 카드 배경으로 항목 영역과 가독성을 분리한다
        Image cardImage = GetOrAddComponent<Image>(row.gameObject);
        cardImage.sprite = null;
        cardImage.type = Image.Type.Simple;
        cardImage.color = RowCardColor;
        cardImage.raycastTarget = false;

        if (row.childCount < 2)
        {
            throw new InvalidOperationException($"'{row.name}'의 자식 수가 예상보다 적습니다({row.childCount}).");
        }

        // 첫 번째 자식은 라벨, 두 번째 자식은 값+화살표+테두리 컨테이너다
        Transform titleTransform = row.GetChild(0);
        Transform valueTransform = row.GetChild(1);

        if (row.name == "Screen Mode Group")
        {
            titleTransform.name = "Screen Mode Title Text (TMP)";
        }

        RectTransform titleRect = titleTransform.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.5f);
        titleRect.anchorMax = new Vector2(0f, 0.5f);
        titleRect.pivot = new Vector2(0f, 0.5f);
        titleRect.anchoredPosition = new Vector2(36f, 0f);
        titleRect.sizeDelta = new Vector2(520f, 72f);

        TMP_Text titleTmp = titleTransform.GetComponent<TMP_Text>();
        if (titleTmp != null)
        {
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 42f;
            titleTmp.fontSizeMax = 72f;
            titleTmp.fontSize = 72f;
            titleTmp.color = DeepTealTextColor;
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            titleTmp.overflowMode = TextOverflowModes.Overflow;
            titleTmp.raycastTarget = false;
        }

        // 우측 화살표(+50)가 행 카드(폭 1120) 바깥으로 튀어나오지 않도록 값 컨테이너를 안쪽으로 들인다
        RectTransform valueRect = valueTransform.GetComponent<RectTransform>();
        valueRect.anchorMin = new Vector2(1f, 0.5f);
        valueRect.anchorMax = new Vector2(1f, 0.5f);
        valueRect.pivot = new Vector2(1f, 0.5f);
        valueRect.anchoredPosition = new Vector2(-76f, 0f);
        valueRect.sizeDelta = new Vector2(400f, 64f);

        TMP_Text valueTmp = valueTransform.GetComponent<TMP_Text>();
        if (valueTmp != null)
        {
            valueTmp.enableAutoSizing = true;
            valueTmp.fontSizeMin = 30f;
            valueTmp.fontSizeMax = 48f;
            valueTmp.fontSize = 48f;
            valueTmp.color = DeepTealTextColor;
            valueTmp.margin = new Vector4(36f, 6f, 36f, 6f);
            valueTmp.textWrappingMode = TextWrappingModes.NoWrap;
            valueTmp.overflowMode = TextOverflowModes.Overflow;
            valueTmp.raycastTarget = false;
        }

        Button leftButton = RequireChild(valueTransform, "Left Button").GetComponent<Button>();
        Button rightButton = RequireChild(valueTransform, "Right Button").GetComponent<Button>();
        StyleArrowButton(leftButton, new Vector2(-48f, 0f));
        StyleArrowButton(rightButton, new Vector2(48f, 0f));

        Button borderButton = null;
        for (int i = 0; i < valueTransform.childCount; i++)
        {
            Transform child = valueTransform.GetChild(i);
            if (child.name.EndsWith("Border", StringComparison.Ordinal))
            {
                borderButton = child.GetComponent<Button>();
                break;
            }
        }

        if (borderButton == null)
        {
            throw new InvalidOperationException($"'{row.name}'에서 Border 버튼을 찾지 못했습니다.");
        }

        StyleSlicedFrameButton(borderButton, controlFrameSprite, Navigation.Mode.Vertical);
        return borderButton;
    }

    private static void StyleArrowButton(Button arrowButton, Vector2 anchoredPosition)
    {
        RectTransform rect = arrowButton.GetComponent<RectTransform>();
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(54f, 54f);

        ColorBlock colors = arrowButton.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = ArrowHighlightColor;
        colors.selectedColor = ArrowHighlightColor;
        colors.pressedColor = ArrowPressedColor;
        colors.disabledColor = FrameDisabledColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0f;
        arrowButton.colors = colors;
        SetNavigationMode(arrowButton, Navigation.Mode.None);
    }

    private static void StyleSlicedFrameButton(Button button, Sprite controlFrameSprite, Navigation.Mode navigationMode)
    {
        Image frameImage = GetOrAddComponent<Image>(button.gameObject);
        frameImage.sprite = controlFrameSprite;
        frameImage.type = Image.Type.Sliced;
        frameImage.pixelsPerUnitMultiplier = 1f;
        frameImage.color = Color.white;
        frameImage.raycastTarget = true;

        ColorBlock colors = button.colors;
        colors.normalColor = FrameNormalColor;
        colors.highlightedColor = FrameHighlightColor;
        colors.selectedColor = FrameHighlightColor;
        colors.pressedColor = FramePressedColor;
        colors.disabledColor = FrameDisabledColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0f;

        button.targetGraphic = frameImage;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = colors;
        SetNavigationMode(button, navigationMode);
    }

    private static TMP_Text ConfigureStatusText(Transform windowRoot, TMP_FontAsset arcadeFont)
    {
        Transform existing = windowRoot.Find("Status Text");
        GameObject statusGo;
        if (existing == null)
        {
            statusGo = new GameObject("Status Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusGo.transform.SetParent(windowRoot, false);
        }
        else
        {
            statusGo = existing.gameObject;
        }

        RectTransform rect = statusGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 166f);
        rect.sizeDelta = new Vector2(1120f, 40f);

        TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(statusGo);
        tmp.text = string.Empty;
        tmp.font = arcadeFont;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 22f;
        tmp.fontSizeMax = 36f;
        tmp.fontSize = 36f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = StatusAccentColor;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;

        return tmp;
    }

    private static void ConfigureActionButtons(
        Transform windowRoot,
        TMP_FontAsset arcadeFont,
        Sprite controlFrameSprite,
        out Button applyButton,
        out Button resetButton,
        out Button backButton)
    {
        Transform rowTransform = windowRoot.Find("Action Button Row");
        GameObject rowGo;
        if (rowTransform == null)
        {
            rowGo = new GameObject("Action Button Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(windowRoot, false);
            rowTransform = rowGo.transform;
        }
        else
        {
            rowGo = rowTransform.gameObject;
        }

        RectTransform rowRect = rowGo.GetComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0.5f, 0f);
        rowRect.anchorMax = new Vector2(0.5f, 0f);
        rowRect.pivot = new Vector2(0.5f, 0f);
        rowRect.anchoredPosition = new Vector2(0f, 64f);
        rowRect.sizeDelta = new Vector2(1120f, 94f);

        HorizontalLayoutGroup layout = GetOrAddComponent<HorizontalLayoutGroup>(rowGo);
        layout.spacing = 40f;
        layout.padding = new RectOffset(0, 0, 0, 0);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        Transform backTransform = rowTransform.Find("Back Button") ?? windowRoot.Find("Back Button");
        if (backTransform == null)
        {
            throw new InvalidOperationException("Graphics and Audio Window에서 'Back Button'을 찾지 못했습니다.");
        }

        backTransform.SetParent(rowTransform, false);
        backButton = backTransform.GetComponent<Button>();

        applyButton = CreateOrUpdatePrimaryActionButton(rowTransform, "Apply Button", "APPLY", arcadeFont, controlFrameSprite, 0);
        resetButton = CreateOrUpdateOutlinedActionButton(rowTransform, "Reset Button", "RESET", arcadeFont, controlFrameSprite, 1);

        backTransform.SetSiblingIndex(2);
        StyleOutlinedActionButton(backButton, "BACK", arcadeFont, controlFrameSprite);
    }

    private static Button CreateOrUpdatePrimaryActionButton(
        Transform rowTransform,
        string objectName,
        string label,
        TMP_FontAsset arcadeFont,
        Sprite controlFrameSprite,
        int siblingIndex)
    {
        Button button = GetOrCreateButton(rowTransform, objectName, siblingIndex);

        // 주 액션(APPLY)은 청록 채움 + 연두 호버·선택으로 보조 버튼과 시각 위계를 구분한다
        Image fillImage = GetOrAddComponent<Image>(button.gameObject);
        fillImage.sprite = null;
        fillImage.type = Image.Type.Simple;
        fillImage.color = Color.white;
        fillImage.raycastTarget = true;

        ColorBlock colors = button.colors;
        colors.normalColor = PrimaryNormalColor;
        colors.highlightedColor = PrimaryHighlightColor;
        colors.selectedColor = PrimaryHighlightColor;
        colors.pressedColor = PrimaryPressedColor;
        colors.disabledColor = FrameDisabledColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0f;

        button.targetGraphic = fillImage;
        button.transition = Selectable.Transition.ColorTint;
        button.colors = colors;
        SetNavigationMode(button, Navigation.Mode.Vertical);

        Transform outlineTransform = button.transform.Find("Frame Overlay");
        if (outlineTransform == null)
        {
            GameObject outlineGo = new GameObject("Frame Overlay", typeof(RectTransform), typeof(Image));
            outlineGo.transform.SetParent(button.transform, false);
            outlineTransform = outlineGo.transform;
        }

        outlineTransform.SetSiblingIndex(0);
        RectTransform outlineRect = outlineTransform.GetComponent<RectTransform>();
        outlineRect.anchorMin = Vector2.zero;
        outlineRect.anchorMax = Vector2.one;
        outlineRect.pivot = new Vector2(0.5f, 0.5f);
        outlineRect.offsetMin = Vector2.zero;
        outlineRect.offsetMax = Vector2.zero;

        Image outlineImage = GetOrAddComponent<Image>(outlineTransform.gameObject);
        outlineImage.sprite = controlFrameSprite;
        outlineImage.type = Image.Type.Sliced;
        outlineImage.pixelsPerUnitMultiplier = 1f;
        outlineImage.color = PrimaryOutlineColor;
        outlineImage.raycastTarget = false;

        ConfigureActionButtonText(button.transform, label, arcadeFont, Color.white);
        return button;
    }

    private static Button CreateOrUpdateOutlinedActionButton(
        Transform rowTransform,
        string objectName,
        string label,
        TMP_FontAsset arcadeFont,
        Sprite controlFrameSprite,
        int siblingIndex)
    {
        Button button = GetOrCreateButton(rowTransform, objectName, siblingIndex);
        StyleOutlinedActionButton(button, label, arcadeFont, controlFrameSprite);
        return button;
    }

    private static void StyleOutlinedActionButton(
        Button button,
        string label,
        TMP_FontAsset arcadeFont,
        Sprite controlFrameSprite)
    {
        Transform leftoverOverlay = button.transform.Find("Frame Overlay");
        if (leftoverOverlay != null)
        {
            UnityEngine.Object.DestroyImmediate(leftoverOverlay.gameObject);
        }

        StyleSlicedFrameButton(button, controlFrameSprite, Navigation.Mode.Vertical);
        ConfigureActionButtonText(button.transform, label, arcadeFont, DeepTealTextColor);
    }

    private static Button GetOrCreateButton(Transform parent, string objectName, int siblingIndex)
    {
        Transform existing = parent.Find(objectName);
        GameObject buttonGo;
        if (existing == null)
        {
            buttonGo = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(parent, false);

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(buttonGo.transform, false);
        }
        else
        {
            buttonGo = existing.gameObject;
        }

        buttonGo.transform.SetSiblingIndex(siblingIndex);
        return GetOrAddComponent<Button>(buttonGo);
    }

    private static void ConfigureActionButtonText(Transform buttonTransform, string label, TMP_FontAsset arcadeFont, Color textColor)
    {
        Transform textTransform = buttonTransform.Find("Text (TMP)");
        if (textTransform == null)
        {
            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(buttonTransform, false);
            textTransform = textGo.transform;
        }

        textTransform.SetAsLastSibling();
        RectTransform textRect = textTransform.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(textTransform.gameObject);
        tmp.text = label;
        tmp.font = arcadeFont;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 40f;
        tmp.fontSizeMax = 64f;
        tmp.fontSize = 64f;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.margin = new Vector4(24f, 8f, 24f, 8f);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
    }

    private static void ConfigureActionPanel(
        GameObject windowGo,
        SettingManager settingManager,
        Button applyButton,
        Button resetButton,
        TMP_Text statusText)
    {
        GraphicsAudioActionPanel panel = GetOrAddComponent<GraphicsAudioActionPanel>(windowGo);
        SerializedObject serialized = new SerializedObject(panel);
        serialized.FindProperty("settingManager").objectReferenceValue = settingManager;
        serialized.FindProperty("applyButton").objectReferenceValue = applyButton;
        serialized.FindProperty("resetButton").objectReferenceValue = resetButton;
        serialized.FindProperty("statusText").objectReferenceValue = statusText;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureButtonSelectController(
        GameObject windowGo,
        List<Button> rowBorders,
        Button applyButton,
        Button resetButton,
        Button backButton)
    {
        ButtonSelectController controller = windowGo.GetComponent<ButtonSelectController>();
        if (controller == null)
        {
            throw new InvalidOperationException("Graphics and Audio Window에서 ButtonSelectController를 찾지 못했습니다.");
        }

        SerializedObject serialized = new SerializedObject(controller);
        SerializedProperty listProp = serialized.FindProperty("tagetButtonList");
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

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void VerifyLoadedScene(NavigableScreen screen)
    {
        Transform root = screen.transform;
        Transform titleTransform = RequireChild(RequireChild(root, "Background"), "Title Text");
        Assert(titleTransform.GetComponent<TMP_Text>() == null, "Title Text 루트에 기존 SETTING TMP가 남아 있습니다.");
        Assert(titleTransform.childCount == 3, $"Title Text 자식은 3개여야 합니다(현재 {titleTransform.childCount}).");

        TMP_Text[] titleParts = titleTransform.GetComponentsInChildren<TMP_Text>(true);
        Assert(titleParts[0].text == "GRAPHIC" && titleParts[1].text == "&" && titleParts[2].text == "SOUND",
            "Title Text 구성이 GRAPHIC & SOUND와 다릅니다.");

        Transform settingGroups = RequireChild(root, "Setting Groups");
        Assert(settingGroups.Find("Display Section Header") != null, "Display Section Header가 없습니다.");
        Assert(settingGroups.Find("Audio Section Header") != null, "Audio Section Header가 없습니다.");

        Transform screenModeGroup = RequireChild(settingGroups, "Screen Mode Group");
        Assert(screenModeGroup.Find("Screen Mode Title Text (TMP)") != null, "Screen Mode Title Text (TMP)가 없습니다.");
        Assert(screenModeGroup.Find("Screen Mode Text (TMP)") != null, "Screen Mode Text (TMP)가 없습니다.");

        string[] groupNames = { "Resolution Group", "Screen Mode Group", "BGM Group", "SFX Group" };
        foreach (string groupName in groupNames)
        {
            Transform row = RequireChild(settingGroups, groupName);
            Image cardImage = row.GetComponent<Image>();
            Assert(cardImage != null && cardImage.color.a > 0.9f, $"{groupName} 행 카드 배경이 없습니다.");

            RectTransform titleRect = row.GetChild(0).GetComponent<RectTransform>();
            Assert(titleRect.sizeDelta.y >= 64f, $"{groupName} 라벨 높이가 64px 미만입니다.");

            Transform valueTransform = row.GetChild(1);
            RectTransform valueRect = valueTransform.GetComponent<RectTransform>();
            Assert(valueRect.anchoredPosition.x <= -70f, $"{groupName} 우측 화살표가 카드 경계를 벗어날 수 있습니다.");

            TMP_Text valueTmp = valueTransform.GetComponent<TMP_Text>();
            Assert(valueTmp.enableAutoSizing && valueTmp.margin.x >= 36f && valueTmp.margin.z >= 36f,
                $"{groupName} 값 텍스트의 AutoSizing/좌우 여백이 부족합니다.");

            Button left = RequireChild(valueTransform, "Left Button").GetComponent<Button>();
            Button right = RequireChild(valueTransform, "Right Button").GetComponent<Button>();
            Assert(left.navigation.mode == Navigation.Mode.None, $"{groupName} Left Button Navigation이 None이 아닙니다.");
            Assert(right.navigation.mode == Navigation.Mode.None, $"{groupName} Right Button Navigation이 None이 아닙니다.");

            Button border = null;
            for (int i = 0; i < valueTransform.childCount; i++)
            {
                if (valueTransform.GetChild(i).name.EndsWith("Border", StringComparison.Ordinal))
                {
                    border = valueTransform.GetChild(i).GetComponent<Button>();
                    break;
                }
            }

            Assert(border != null && border.navigation.mode == Navigation.Mode.Vertical,
                $"{groupName} Border Navigation이 Vertical이 아닙니다.");
            Image borderImage = border.GetComponent<Image>();
            Assert(borderImage != null && borderImage.type == Image.Type.Sliced,
                $"{groupName} Border가 9-slice가 아닙니다.");
            Assert(border.colors.normalColor.a >= 0.99f,
                $"{groupName} Border 평상시 프레임이 투명합니다.");
        }

        GraphicsAudioActionPanel panel = root.GetComponent<GraphicsAudioActionPanel>();
        Assert(panel != null, "GraphicsAudioActionPanel이 연결되지 않았습니다.");
        SerializedObject panelSo = new SerializedObject(panel);
        Assert(panelSo.FindProperty("settingManager").objectReferenceValue != null, "ActionPanel.settingManager가 비어 있습니다.");
        Button applyButton = panelSo.FindProperty("applyButton").objectReferenceValue as Button;
        Button resetButton = panelSo.FindProperty("resetButton").objectReferenceValue as Button;
        Assert(applyButton != null && applyButton.onClick.GetPersistentEventCount() == 0,
            "Apply Button이 없거나 Inspector onClick이 중복 연결돼 있습니다.");
        Assert(resetButton != null && resetButton.onClick.GetPersistentEventCount() == 0,
            "Reset Button이 없거나 Inspector onClick이 중복 연결돼 있습니다.");
        Assert(applyButton.colors.normalColor.a >= 0.99f && resetButton.colors.normalColor.a >= 0.99f,
            "하단 액션 버튼의 평상시 표시가 투명합니다.");
        Assert(panelSo.FindProperty("statusText").objectReferenceValue != null, "ActionPanel.statusText가 비어 있습니다.");

        ButtonSelectController controller = root.GetComponent<ButtonSelectController>();
        Assert(controller != null && controller.tagetButtonList.Count == 7,
            $"ButtonSelectController 항목 수가 7개가 아닙니다(현재 {controller?.tagetButtonList.Count}).");
        foreach (Selectable item in controller.tagetButtonList)
        {
            Assert(item != null, "ButtonSelectController에 null 항목이 있습니다.");
        }

        // 16:9, 16:10, 21:9, 4:3에서 세로 겹침 0건 검사 (CanvasScaler MatchWidthOrHeight=0, ReferenceWidth=1920 기준)
        float[] testHeights = { 810f, 1080f, 1200f, 1440f };
        RectTransform groupsRect = settingGroups.GetComponent<RectTransform>();
        RectTransform statusRect = RequireChild(root, "Status Text").GetComponent<RectTransform>();
        RectTransform actionRect = RequireChild(root, "Action Button Row").GetComponent<RectTransform>();

        foreach (float canvasHeight in testHeights)
        {
            float topLineBottom = canvasHeight - 200f;
            float groupsTop = canvasHeight + groupsRect.offsetMax.y;
            float groupsBottom = groupsRect.offsetMin.y;
            float groupsHeight = groupsTop - groupsBottom;
            float statusTop = statusRect.anchoredPosition.y + statusRect.sizeDelta.y;
            float statusBottom = statusRect.anchoredPosition.y;
            float actionTop = actionRect.anchoredPosition.y + actionRect.sizeDelta.y;
            float actionBottom = actionRect.anchoredPosition.y;

            Assert(groupsTop < topLineBottom, $"높이 {canvasHeight}에서 Setting Groups가 TopLine과 겹칩니다.");
            Assert(groupsBottom > statusTop, $"높이 {canvasHeight}에서 Setting Groups가 Status Text와 겹칩니다.");
            Assert(statusBottom > actionTop, $"높이 {canvasHeight}에서 Status Text가 Action Button Row와 겹칩니다.");
            Assert(actionBottom > 0f, $"높이 {canvasHeight}에서 Action Button Row가 화면 밖으로 벗어납니다.");
            Assert(groupsHeight >= 2f * 24f + 4f * 76f + 5f * 6f, $"높이 {canvasHeight}에서 Setting Groups 최소 높이가 부족합니다({groupsHeight}).");
        }

        Debug.Log("[GraphicsAudioUISetup] Main.unity Graphics and Audio Window 모든 디자인·구조·입력·레이아웃 검증 통과.");
    }

    private static NavigableScreen FindGraphicsAudioScreen()
    {
        NavigableScreen[] screens = UnityEngine.Object.FindObjectsByType<NavigableScreen>(
            FindObjectsInactive.Include);

        foreach (NavigableScreen screen in screens)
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

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"[GraphicsAudioUISetup 검증 실패] {message}");
        }
    }
}
