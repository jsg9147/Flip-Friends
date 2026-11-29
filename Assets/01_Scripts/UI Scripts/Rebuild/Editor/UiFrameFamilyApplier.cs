using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 신규 Gemini 공통 UI 프레임 4종을 Unity Sprite로 임포트·9-slice 설정하고
// 공통 프리팹·화면 프리팹·3개 씬에 일괄 적용하며 PixelButton 정렬/다국어 규칙을 통일한다.
public static class UiFrameFamilyApplier
{
    private const string PrimaryFramePath = "Assets/02_Sprites/Generated/Gemini/gemini_button_primary.png";
    private const string SecondaryFramePath = "Assets/02_Sprites/Generated/Gemini/gemini_button_secondary.png";
    private const string PopupPanelPath = "Assets/02_Sprites/Generated/Gemini/gemini_popup_panel.png";
    private const string HudBarFramePath = "Assets/02_Sprites/Generated/Gemini/gemini_hud_bar_frame.png";

    private const string PixelButtonPath = "Assets/03_Prefabs/UI/Common/PixelButton.prefab";
    private const string PixelButtonPrimaryPath = "Assets/03_Prefabs/UI/Common/PixelButton Primary.prefab";
    private const string PixelButtonBackPath = "Assets/03_Prefabs/UI/Common/PixelButton Back.prefab";
    private const string PixelPanelPath = "Assets/03_Prefabs/UI/Common/PixelPanel.prefab";
    private const string MapEditorLoadRowPath = "Assets/03_Prefabs/UI/MapEditorLoadRow.prefab";

    private const string OnlineEntryPrefabPath = "Assets/03_Prefabs/UI/OnlineEntryScreen.prefab";
    private const string OnlineLobbyPrefabPath = "Assets/03_Prefabs/UI/OnlineLobbyScreen.prefab";
    private const string JoinCodePrefabPath = "Assets/03_Prefabs/UI/JoinCodeDialog.prefab";
    private const string LeaveRoomPrefabPath = "Assets/03_Prefabs/UI/LeaveRoomDialog.prefab";
    private const string MapSelectionPrefabPath = "Assets/03_Prefabs/UI/MapSelectionDialog.prefab";
    private const string OfflineSetupPrefabPath = "Assets/03_Prefabs/UI/OfflineSetupScreen.prefab";

    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string MapEditorScenePath = "Assets/00_Scenes/MapEditor.unity";
    private const string QuantumPlayScenePath = "Assets/00_Scenes/QuantumPlay.unity";

    [MenuItem("Tools/Flip Friends/UI/Apply Gemini Frame Family")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 UI 프레임 패밀리를 일괄 적용할 수 없습니다.");
            return;
        }

        // 1. 신규 4종 PNG Sprite 임포트 및 9-slice Border 설정
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        ConfigureSpriteImporter(PrimaryFramePath, 16);
        ConfigureSpriteImporter(SecondaryFramePath, 16);
        ConfigureSpriteImporter(PopupPanelPath, 32);
        ConfigureSpriteImporter(HudBarFramePath, 16);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var primarySprite = AssetDatabase.LoadAssetAtPath<Sprite>(PrimaryFramePath);
        var secondarySprite = AssetDatabase.LoadAssetAtPath<Sprite>(SecondaryFramePath);
        var popupSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PopupPanelPath);
        var hudBarSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HudBarFramePath);

        if (primarySprite == null || secondarySprite == null || popupSprite == null || hudBarSprite == null)
        {
            Debug.LogError("[UiFrameFamilyApplier] 신규 Gemini 스프라이트 4종 로드에 실패했습니다.");
            return;
        }

        // 2. 공통 프리팹 업데이트
        UpdatePixelButtonPrefab(secondarySprite);
        UpdatePixelButtonPrimaryPrefab(primarySprite);
        UpdatePixelButtonBackPrefab();
        UpdatePixelPanelPrefab(popupSprite);
        UpdateMapEditorLoadRowPrefab(secondarySprite);

        // 3. 화면/모달 프리팹 업데이트
        UpdateOnlineEntryPrefab(popupSprite, primarySprite);
        UpdateOnlineLobbyPrefab(hudBarSprite, primarySprite);
        UpdateSimplePopupPrefab(JoinCodePrefabPath, "Panel", popupSprite);
        UpdateSimplePopupPrefab(LeaveRoomPrefabPath, "Panel", popupSprite);
        UpdateSimplePopupPrefab(MapSelectionPrefabPath, "MapSelectionPanel", popupSprite);
        UpdateOfflineSetupPrefab(popupSprite);

        // 4. 3개 씬 업데이트
        UpdateMainScene(secondarySprite);
        UpdateMapEditorScene(hudBarSprite, popupSprite, primarySprite);
        UpdateQuantumPlayScene(popupSprite);

        // Main 씬으로 복귀 후 저장
        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[UiFrameFamilyApplier] 신규 Gemini UI 프레임 4종 및 PixelButton 공통 규칙 적용을 완료했습니다.");
    }

    private static void ConfigureSpriteImporter(string assetPath, int border)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[UiFrameFamilyApplier] TextureImporter를 찾을 수 없습니다: {assetPath}");
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.spriteBorder = new Vector4(border, border, border, border);
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);

        importer.SaveAndReimport();
        Debug.Log($"[UiFrameFamilyApplier] Sprite 임포트 완료: {assetPath} (border={border})");
    }

    private static void UpdatePixelButtonPrefab(Sprite secondarySprite)
    {
        var root = PrefabUtility.LoadPrefabContents(PixelButtonPath);
        try
        {
            if (root.TryGetComponent<Image>(out var img))
            {
                img.sprite = secondarySprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            if (root.TryGetComponent<PixelButton>(out var pb))
            {
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }
            PrefabUtility.SaveAsPrefabAsset(root, PixelButtonPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdatePixelButtonPrimaryPrefab(Sprite primarySprite)
    {
        var root = PrefabUtility.LoadPrefabContents(PixelButtonPrimaryPath);
        try
        {
            if (root.TryGetComponent<Image>(out var img))
            {
                img.sprite = primarySprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PixelButtonPrimaryPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdatePixelButtonBackPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(PixelButtonBackPath);
        try
        {
            if (root.TryGetComponent<PixelButton>(out var pb))
            {
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }
            PrefabUtility.SaveAsPrefabAsset(root, PixelButtonBackPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdatePixelPanelPrefab(Sprite popupSprite)
    {
        var root = PrefabUtility.LoadPrefabContents(PixelPanelPath);
        try
        {
            if (root.TryGetComponent<Image>(out var img))
            {
                img.sprite = popupSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PixelPanelPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateMapEditorLoadRowPrefab(Sprite secondarySprite)
    {
        var root = PrefabUtility.LoadPrefabContents(MapEditorLoadRowPath);
        try
        {
            if (root.TryGetComponent<Image>(out var img))
            {
                img.sprite = secondarySprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            if (root.TryGetComponent<Button>(out var btn))
            {
                var colors = btn.colors;
                colors.normalColor = new Color(0.65882355f, 0.7607843f, 0.7058824f, 1f);
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(0.5294118f, 0.74509805f, 0.627451f, 1f);
                colors.selectedColor = Color.white;
                btn.colors = colors;
            }
            var labelRect = root.transform.Find("Label") as RectTransform;
            if (labelRect != null)
            {
                labelRect.offsetMin = new Vector2(20f, 10f);
                labelRect.offsetMax = new Vector2(-20f, -10f);
            }
            PrefabUtility.SaveAsPrefabAsset(root, MapEditorLoadRowPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateOnlineEntryPrefab(Sprite popupSprite, Sprite primarySprite)
    {
        var root = PrefabUtility.LoadPrefabContents(OnlineEntryPrefabPath);
        try
        {
            var panel = root.transform.Find("Panel");
            if (panel != null && panel.TryGetComponent<Image>(out var panelImg))
            {
                panelImg.sprite = popupSprite;
                panelImg.type = Image.Type.Sliced;
                panelImg.pixelsPerUnitMultiplier = 1f;
            }

            foreach (var pb in root.GetComponentsInChildren<PixelButton>(true))
            {
                if (pb.name == "Host Lobby Button")
                    RestoreDirectPrimaryFrame(pb.Button, primarySprite);
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }

            PrefabUtility.SaveAsPrefabAsset(root, OnlineEntryPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateOnlineLobbyPrefab(Sprite hudBarSprite, Sprite primarySprite)
    {
        var root = PrefabUtility.LoadPrefabContents(OnlineLobbyPrefabPath);
        try
        {
            var mapPreview = FindDescendant(root.transform, "Selected Map Preview");
            if (mapPreview != null && mapPreview.TryGetComponent<Image>(out var mapImg))
            {
                mapImg.sprite = hudBarSprite;
                mapImg.type = Image.Type.Sliced;
                mapImg.pixelsPerUnitMultiplier = 1f;
            }

            foreach (var pb in root.GetComponentsInChildren<PixelButton>(true))
            {
                if (pb.name == "Start Match Button")
                    RestoreDirectPrimaryFrame(pb.Button, primarySprite);
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }

            PrefabUtility.SaveAsPrefabAsset(root, OnlineLobbyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateSimplePopupPrefab(string prefabPath, string panelName, Sprite popupSprite)
    {
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var panel = FindDescendant(root.transform, panelName);
            if (panel != null && panel.TryGetComponent<Image>(out var panelImg))
            {
                panelImg.sprite = popupSprite;
                panelImg.type = Image.Type.Sliced;
                panelImg.pixelsPerUnitMultiplier = 1f;
            }

            foreach (var pb in root.GetComponentsInChildren<PixelButton>(true))
            {
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateOfflineSetupPrefab(Sprite popupSprite)
    {
        var root = PrefabUtility.LoadPrefabContents(OfflineSetupPrefabPath);
        try
        {
            var panel = FindDescendant(root.transform, "OfflineSetupPanel");
            if (panel != null && panel.TryGetComponent<Image>(out var panelImg))
            {
                panelImg.sprite = popupSprite;
                panelImg.type = Image.Type.Sliced;
                panelImg.pixelsPerUnitMultiplier = 1f;
            }

            foreach (var pb in root.GetComponentsInChildren<PixelButton>(true))
            {
                // 장치 변경 버튼은 상단 장치명 + 하단 보조 안내 + 우측 '변경' 칩의 2줄 커스텀 레이아웃을 유지한다.
                if (pb.name.Contains("Device Button")) continue;
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }

            PrefabUtility.SaveAsPrefabAsset(root, OfflineSetupPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateMainScene(Sprite secondarySprite)
    {
        var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var primarySprite = AssetDatabase.LoadAssetAtPath<Sprite>(PrimaryFramePath);
            var popupSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PopupPanelPath);

            // 씬 내 구형 codex_online_* 프레임(Language 버튼, 복제 메뉴 버튼 등)을 전수 교체한다.
            foreach (var img in canvas.GetComponentsInChildren<Image>(true))
            {
                if (img.sprite == null) continue;
                string spriteName = img.sprite.name;
                Sprite replacement = spriteName.StartsWith("codex_online_secondary_frame") ? secondarySprite
                    : spriteName.StartsWith("codex_online_primary_frame") ? primarySprite
                    : spriteName.StartsWith("codex_online_panel") ? popupSprite
                    : null;
                if (replacement == null) continue;

                var imgSo = new SerializedObject(img);
                imgSo.FindProperty("m_Sprite").objectReferenceValue = replacement;
                imgSo.FindProperty("m_Type").enumValueIndex = (int)Image.Type.Sliced;
                imgSo.FindProperty("m_PixelsPerUnitMultiplier").floatValue = 1f;
                imgSo.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(img);
            }

            foreach (var pb in canvas.GetComponentsInChildren<PixelButton>(true))
            {
                // 커스텀 내부 배치(장치 변경 버튼, 플레이어 색 스와치 버튼)는 라벨 좌표를 건드리지 않는다.
                if (pb.name.Contains("Device Button") || pb.name.StartsWith("Color Preset")) continue;

                // 비-프리팹 복제 버튼(Offline Button, Map Editor Button)의 구형 스프라이트를 직접 교체한다.
                if (pb.name == "Offline Button" || pb.name == "Map Editor Button")
                {
                    if (pb.TryGetComponent<Image>(out var img))
                    {
                        img.sprite = secondarySprite;
                        img.type = Image.Type.Sliced;
                        img.pixelsPerUnitMultiplier = 1f;
                    }
                }

                // 씬 직속 PixelButton(메인 메뉴·설정 트리 등)의 인셋과 다국어 1줄 규칙 정리
                if (PrefabUtility.GetOutermostPrefabInstanceRoot(pb.gameObject) == pb.gameObject
                    || !PrefabUtility.IsPartOfPrefabInstance(pb.gameObject))
                {
                    SetFrameInset(pb, new Vector2(20f, 12f));
                    pb.ApplyStandardLabelLayout(preserveHorizontalAlignment: pb.Label != null && pb.Label.alignment != TextAlignmentOptions.Center);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void UpdateMapEditorScene(Sprite hudBarSprite, Sprite popupSprite, Sprite primarySprite)
    {
        var scene = EditorSceneManager.OpenScene(MapEditorScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var root = canvas.transform;

            // 상단·하단·좌우 4개 HUD 바/패널은 16px HUD 바 프레임으로 통일하고 2배 밀도 보정을 제거한다.
            foreach (var hudName in new[] { "HUDPanel", "StatusBar", "PalettePanel", "ToolRail" })
            {
                var t = FindDescendant(root, hudName);
                if (t != null && t.TryGetComponent<Image>(out var img))
                {
                    var imgSo = new SerializedObject(img);
                    imgSo.FindProperty("m_Sprite").objectReferenceValue = hudBarSprite;
                    imgSo.FindProperty("m_Type").enumValueIndex = (int)Image.Type.Sliced;
                    imgSo.FindProperty("m_PixelsPerUnitMultiplier").floatValue = 1f;
                    imgSo.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(img);
                }
            }

            // 불러오기·덮어쓰기 확인 팝업은 32px 팝업 패널 프레임으로 통일한다.
            var loadPopup = root.Find("LoadPopup");
            if (loadPopup != null && loadPopup.TryGetComponent<Image>(out var loadImg))
            {
                loadImg.sprite = popupSprite;
                loadImg.type = Image.Type.Sliced;
                loadImg.pixelsPerUnitMultiplier = 1f;
            }

            var overwriteDialog = root.Find("OverwritePopup/Dialog");
            if (overwriteDialog != null && overwriteDialog.TryGetComponent<Image>(out var ovImg))
            {
                ovImg.sprite = popupSprite;
                ovImg.type = Image.Type.Sliced;
                ovImg.pixelsPerUnitMultiplier = 1f;
            }

            // PaletteUI.selectedFrame도 신규 주 버튼 프레임으로 교체한다.
            var paletteUi = Object.FindAnyObjectByType<PaletteUI>(FindObjectsInactive.Include);
            if (paletteUi != null)
            {
                var so = new SerializedObject(paletteUi);
                var prop = so.FindProperty("selectedFrame");
                if (prop != null)
                {
                    prop.objectReferenceValue = primarySprite;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 하단 상태 문구 여백도 16px 프레임에 맞게 여유를 확보한다(기존 48px 모서리 회피용 96px -> 28px).
            if (root.Find("StatusText") is RectTransform statusRect)
                statusRect.anchoredPosition = new Vector2(28f, statusRect.anchoredPosition.y);
            if (root.Find("ValidationText") is RectTransform valRect)
                valRect.anchoredPosition = new Vector2(28f, valRect.anchoredPosition.y);
            if (root.Find("TestHintText") is RectTransform hintRect)
                hintRect.anchoredPosition = new Vector2(-28f, hintRect.anchoredPosition.y);

            // 맵 에디터 내 모든 PixelButton의 아이콘/라벨 대칭 인셋 및 다국어 1줄 규칙 정리
            foreach (var pb in canvas.GetComponentsInChildren<PixelButton>(true))
            {
                SetFrameInset(pb, new Vector2(18f, 10f));
                pb.ApplyStandardLabelLayout();
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void UpdateQuantumPlayScene(Sprite popupSprite)
    {
        var scene = EditorSceneManager.OpenScene(QuantumPlayScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var banner = canvas.transform.Find("ResultBanner");
            if (banner != null && banner.TryGetComponent<Image>(out var img))
            {
                img.sprite = popupSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }

            foreach (var pb in canvas.GetComponentsInChildren<PixelButton>(true))
            {
                SetFrameInset(pb, new Vector2(20f, 12f));
                pb.ApplyStandardLabelLayout();
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void RestoreDirectPrimaryFrame(Button button, Sprite primarySprite)
    {
        if (button == null) return;
        var legacyChild = button.transform.Find("Primary Frame");
        if (legacyChild != null)
            Object.DestroyImmediate(legacyChild.gameObject);

        if (button.TryGetComponent<Image>(out var img))
        {
            img.sprite = primarySprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.pixelsPerUnitMultiplier = 1f;
            button.targetGraphic = img;
        }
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

    private static Transform FindDescendant(Transform root, string targetName)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == targetName) return child;
        }
        return null;
    }
}
