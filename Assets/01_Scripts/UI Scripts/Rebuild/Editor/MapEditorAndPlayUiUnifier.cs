using FlipFriends.Network;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// MapEditor 씬(편집 화면 최대화·여백/색 통일)과 QuantumPlay 씬(영문 Hierarchy·도트 HUD·결과 배너)을 정비하고,
// GUID를 보존해 UI 프리팹과 스크립트 파일명을 역할에 맞게 정리한다.
public static class MapEditorAndPlayUiUnifier
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string MapEditorScenePath = "Assets/00_Scenes/MapEditor.unity";
    private const string QuantumPlayScenePath = "Assets/00_Scenes/QuantumPlay.unity";
    private const string PanelSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_popup_panel.png";
    private const string HudBarSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_hud_bar_frame.png";
    private const string DanjoFontPath = "Assets/Font/Danjo-bold-Regular SDF.asset";

    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 CreamColor = new(246, 241, 220, 255);
    private static readonly Color32 LimeColor = new(183, 239, 53, 255);
    private static readonly Color32 CyanEdgeColor = new(24, 196, 180, 255);
    private static readonly Color32 DividerColor = new(8, 85, 101, 90);
    private static readonly Color32 DimColor = new(5, 38, 52, 184);
    private static readonly Color32 HudPlateColor = new(5, 38, 52, 224);

    [MenuItem("Tools/Flip Friends/UI/Unify MapEditor QuantumPlay And Assets")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 씬과 에셋을 정리할 수 없습니다.");
            return;
        }

        RenameAndOrganizeUiAssets();
        UnifyMapEditorScene();
        UnifyQuantumPlayScene();

        // 작업 후 Main 씬으로 복귀
        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MapEditorAndPlayUiUnifier] MapEditor·QuantumPlay HUD 개선과 UI 에셋 정리를 완료했습니다.");
    }

    private static void RenameAndOrganizeUiAssets()
    {
        MoveIfExists("Assets/03_Prefabs/KeyBind Prefab.prefab", "Assets/03_Prefabs/UI/KeyBindingRow.prefab");
        MoveIfExists("Assets/03_Prefabs/UI/LoadListItem.prefab", "Assets/03_Prefabs/UI/MapEditorLoadRow.prefab");
        MoveIfExists("Assets/03_Prefabs/UI/PaletteButton.prefab", "Assets/03_Prefabs/UI/MapEditorPaletteButton.prefab");
        MoveIfExists("Assets/01_Scripts/UI Scripts/ButtonSelectContoller.cs", "Assets/01_Scripts/UI Scripts/ButtonSelectController.cs");
    }

    private static void MoveIfExists(string sourcePath, string targetPath)
    {
        if (AssetDatabase.LoadMainAssetAtPath(sourcePath) == null) return;
        if (AssetDatabase.LoadMainAssetAtPath(targetPath) != null) return;
        string error = AssetDatabase.MoveAsset(sourcePath, targetPath);
        if (!string.IsNullOrEmpty(error))
            Debug.LogWarning($"에셋 이동 실패 ({sourcePath} -> {targetPath}): {error}");
    }

    private static void UnifyMapEditorScene()
    {
        var scene = EditorSceneManager.OpenScene(MapEditorScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("MapEditor 씬에서 Canvas를 찾을 수 없습니다.");
            return;
        }
        var root = (RectTransform)canvas.transform;
        var hudBarSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HudBarSpritePath);
        var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);

        // 1. 상단 HUD 막대 슬림화 (88 -> 76px) 및 16px HUD 바 프레임 적용
        if (root.Find("HUDPanel") is RectTransform hudPanel)
        {
            hudPanel.anchorMin = new Vector2(0f, 1f);
            hudPanel.anchorMax = new Vector2(1f, 1f);
            hudPanel.pivot = new Vector2(0.5f, 1f);
            hudPanel.anchoredPosition = new Vector2(0f, -6f);
            hudPanel.sizeDelta = new Vector2(-12f, 76f);
            if (hudPanel.TryGetComponent<Image>(out var hudImg))
            {
                if (hudBarSprite != null) hudImg.sprite = hudBarSprite;
                hudImg.type = Image.Type.Sliced;
                hudImg.pixelsPerUnitMultiplier = 1f;
            }
        }

        if (root.Find("ManagementTitle") is RectTransform mgmt) mgmt.gameObject.SetActive(false);

        if (root.Find("MapNameLabel") is RectTransform nameLabel)
        {
            TopLeftAnchor(nameLabel, 82f, -44f, 44f, 36f);
            if (nameLabel.TryGetComponent<TMP_Text>(out var tmp))
            {
                tmp.text = "맵";
                tmp.fontSizeMin = 18f;
                tmp.fontSizeMax = 24f;
                tmp.color = InkColor;
            }
        }

        if (root.Find("MapNameInput") is RectTransform nameInput) TopLeftAnchor(nameInput, 238f, -44f, 240f, 52f);
        ConfigureTopBarButton(root.Find("NewMapButton") as RectTransform, 434f, 116f);
        ConfigureTopBarButton(root.Find("LoadButton") as RectTransform, 586f, 168f);
        ConfigureTopBarButton(root.Find("SaveButton") as RectTransform, 742f, 124f);
        ConfigureTopBarButton(root.Find("ReturnButton") as RectTransform, 888f, 148f);

        if (root.Find("TestPlayButton") is RectTransform testBtn)
        {
            testBtn.anchorMin = new Vector2(1f, 1f);
            testBtn.anchorMax = new Vector2(1f, 1f);
            testBtn.pivot = new Vector2(0.5f, 0.5f);
            testBtn.anchoredPosition = new Vector2(-140f, -44f);
            testBtn.sizeDelta = new Vector2(236f, 56f);
        }

        // 2. 좌측 팔레트(248 -> 208px) & 우측 도구 레일(248 -> 208px) 슬림화로 편집 공간 최대화
        if (root.Find("PalettePanel") is RectTransform palettePanel)
        {
            palettePanel.anchorMin = new Vector2(0f, 0f);
            palettePanel.anchorMax = new Vector2(0f, 1f);
            palettePanel.pivot = new Vector2(0.5f, 0.5f);
            palettePanel.anchoredPosition = new Vector2(110f, 0f);
            palettePanel.sizeDelta = new Vector2(208f, -176f);
            if (palettePanel.TryGetComponent<Image>(out var palImg) && hudBarSprite != null)
            {
                palImg.sprite = hudBarSprite;
                palImg.type = Image.Type.Sliced;
                palImg.pixelsPerUnitMultiplier = 1f;
            }

            if (palettePanel.Find("tile_icon") is RectTransform icon)
            {
                icon.anchoredPosition = new Vector2(38f, -44f);
                icon.sizeDelta = new Vector2(24f, 24f);
            }
            if (palettePanel.Find("PaletteTitle") is RectTransform pt)
            {
                pt.anchoredPosition = new Vector2(124f, -44f);
                pt.sizeDelta = new Vector2(128f, 36f);
                if (pt.TryGetComponent<TMP_Text>(out var ptTmp))
                {
                    ptTmp.fontSizeMin = 18f;
                    ptTmp.fontSizeMax = 24f;
                    ptTmp.color = InkColor;
                }
            }
            if (palettePanel.Find("ButtonContainer") is RectTransform bc)
            {
                bc.anchoredPosition = new Vector2(0f, -24f);
                bc.sizeDelta = new Vector2(-36f, -96f);
            }
        }

        if (root.Find("ToolRail") is RectTransform toolRail)
        {
            toolRail.anchorMin = new Vector2(1f, 0f);
            toolRail.anchorMax = new Vector2(1f, 1f);
            toolRail.pivot = new Vector2(0.5f, 0.5f);
            toolRail.anchoredPosition = new Vector2(-110f, 0f);
            toolRail.sizeDelta = new Vector2(208f, -176f);
            if (toolRail.TryGetComponent<Image>(out var toolImg) && hudBarSprite != null)
            {
                toolImg.sprite = hudBarSprite;
                toolImg.type = Image.Type.Sliced;
                toolImg.pixelsPerUnitMultiplier = 1f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(toolImg);
            }

            if (toolRail.Find("Title") is RectTransform toolTitle)
            {
                toolTitle.anchoredPosition = new Vector2(0f, -28f);
                toolTitle.sizeDelta = new Vector2(-44f, 40f);
                if (toolTitle.TryGetComponent<TMP_Text>(out var tt))
                {
                    // 기존 36-26 역전 범위 수정
                    tt.fontSizeMin = 18f;
                    tt.fontSizeMax = 26f;
                    tt.color = InkColor;
                }
            }

            string[] toolNames = { "PlaceButton", "DeleteButton", "RotateButton", "FlipButton" };
            for (int i = 0; i < toolNames.Length; i++)
            {
                if (toolRail.Find(toolNames[i]) is RectTransform tb)
                {
                    tb.anchoredPosition = new Vector2(0f, -114f - i * 68f);
                    tb.sizeDelta = new Vector2(166f, 58f);
                    if (tb.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(16f, 22f);
                }
            }

            if (toolRail.Find("SelectedObjectText") is RectTransform sel)
            {
                sel.anchoredPosition = new Vector2(0f, -400f);
                sel.sizeDelta = new Vector2(168f, 64f);
                if (sel.TryGetComponent<TMP_Text>(out var st))
                {
                    st.fontSizeMin = 16f;
                    st.fontSizeMax = 20f;
                    st.color = SoftInkColor;
                }
            }
        }

        // 3. 하단 상태 막대(76px) 16px HUD 바 프레임 적용
        if (root.Find("StatusBar") is RectTransform statusBar)
        {
            statusBar.anchorMin = new Vector2(0f, 0f);
            statusBar.anchorMax = new Vector2(1f, 0f);
            statusBar.pivot = new Vector2(0.5f, 0f);
            statusBar.anchoredPosition = new Vector2(0f, 4f);
            statusBar.sizeDelta = new Vector2(-12f, 76f);
            if (statusBar.TryGetComponent<Image>(out var sbImg))
            {
                if (hudBarSprite != null) sbImg.sprite = hudBarSprite;
                sbImg.type = Image.Type.Sliced;
                sbImg.pixelsPerUnitMultiplier = 1f;
            }
        }

        if (root.Find("StatusText") is RectTransform statusText)
        {
            statusText.anchorMin = new Vector2(0f, 0f);
            statusText.anchorMax = new Vector2(0f, 0f);
            statusText.pivot = new Vector2(0f, 0.5f);
            statusText.anchoredPosition = new Vector2(96f, 56f);
            statusText.sizeDelta = new Vector2(760f, 24f);
            if (statusText.TryGetComponent<TMP_Text>(out var tmp))
            {
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.fontSizeMin = 15f;
                tmp.fontSizeMax = 19f;
                tmp.color = InkColor;
            }
        }

        if (root.Find("ValidationText") is RectTransform valText)
        {
            valText.anchorMin = new Vector2(0f, 0f);
            valText.anchorMax = new Vector2(0f, 0f);
            valText.pivot = new Vector2(0f, 0.5f);
            valText.anchoredPosition = new Vector2(96f, 28f);
            valText.sizeDelta = new Vector2(760f, 24f);
            if (valText.TryGetComponent<TMP_Text>(out var tmp))
            {
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.fontSizeMin = 15f;
                tmp.fontSizeMax = 19f;
                tmp.color = InkColor;
            }
        }

        if (root.Find("TestHintText") is RectTransform hintText)
        {
            hintText.anchorMin = new Vector2(1f, 0f);
            hintText.anchorMax = new Vector2(1f, 0f);
            hintText.pivot = new Vector2(1f, 0.5f);
            hintText.anchoredPosition = new Vector2(-96f, 42f);
            hintText.sizeDelta = new Vector2(520f, 28f);
            if (hintText.TryGetComponent<TMP_Text>(out var tmp))
            {
                tmp.alignment = TextAlignmentOptions.MidlineRight;
                tmp.fontSizeMin = 15f;
                tmp.fontSizeMax = 19f;
                tmp.color = SoftInkColor;
            }
        }

        // 4. 불러오기 팝업 & 덮어쓰기/삭제 확인 팝업 스타일 통일
        if (root.Find("LoadPopupBlocker")?.TryGetComponent<Image>(out var blockerImg) == true)
            blockerImg.color = DimColor;

        if (root.Find("LoadPopup") is RectTransform loadPopup)
        {
            loadPopup.sizeDelta = new Vector2(580f, 560f);
            if (loadPopup.Find("Title") is RectTransform lt)
            {
                lt.anchoredPosition = new Vector2(0f, -46f);
                lt.sizeDelta = new Vector2(-140f, 44f);
                if (lt.TryGetComponent<TMP_Text>(out var ltmp))
                {
                    ltmp.text = "저장된 맵 불러오기";
                    ltmp.fontSizeMin = 24f;
                    ltmp.fontSizeMax = 32f;
                    ltmp.color = InkColor;
                }
            }
            EnsureDivider(loadPopup, "HeaderDivider", 468f, -96f);
        }

        if (root.Find("OverwritePopup") is RectTransform overwritePopup)
        {
            if (overwritePopup.TryGetComponent<Image>(out var dimImg)) dimImg.color = DimColor;
            if (overwritePopup.Find("Dialog") is RectTransform dialog)
            {
                dialog.sizeDelta = new Vector2(640f, 336f);
                if (dialog.Find("Title") is RectTransform ot)
                {
                    ot.gameObject.SetActive(true);
                    ot.anchoredPosition = new Vector2(0f, -42f);
                    ot.sizeDelta = new Vector2(-140f, 44f);
                    if (ot.TryGetComponent<TMP_Text>(out var otmp))
                    {
                        otmp.text = "확인";
                        otmp.fontSizeMin = 24f;
                        otmp.fontSizeMax = 32f;
                        otmp.color = InkColor;
                    }
                }
                EnsureDivider(dialog, "HeaderDivider", 516f, -94f);

                if (dialog.Find("Message") is RectTransform msg)
                {
                    msg.anchoredPosition = new Vector2(0f, 8f);
                    msg.sizeDelta = new Vector2(520f, 92f);
                    if (msg.TryGetComponent<TMP_Text>(out var mtmp))
                    {
                        mtmp.fontSizeMin = 18f;
                        mtmp.fontSizeMax = 24f;
                        mtmp.color = SoftInkColor;
                    }
                }
                // 좌측 취소 ↔ 우측 확인으로 모달 버튼 방향 통일
                if (dialog.Find("CancelButton") is RectTransform cancelBtn)
                {
                    cancelBtn.anchoredPosition = new Vector2(-120f, -96f);
                    cancelBtn.sizeDelta = new Vector2(204f, 64f);
                }
                if (dialog.Find("ConfirmButton") is RectTransform confirmBtn)
                {
                    confirmBtn.anchoredPosition = new Vector2(120f, -96f);
                    confirmBtn.sizeDelta = new Vector2(204f, 64f);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void UnifyQuantumPlayScene()
    {
        var scene = EditorSceneManager.OpenScene(QuantumPlayScenePath, OpenSceneMode.Single);
        var view = Object.FindAnyObjectByType<QuantumGameView>();
        var canvas = Object.FindAnyObjectByType<Canvas>();
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DanjoFontPath);
        var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);

        if (view == null || canvas == null)
        {
            Debug.LogError("QuantumPlay 씬에서 QuantumGameView 또는 Canvas를 찾을 수 없습니다.");
            return;
        }
        var root = (RectTransform)canvas.transform;

        // 1. 좌측 상단 HUD 플레이트 + 맵 제목 + 조작 안내 (기존 '안내' 영문 전환)
        var hudPlate = EnsurePlate(root, "HudStatusPanel", HudPlateColor);
        hudPlate.anchorMin = new Vector2(0f, 1f);
        hudPlate.anchorMax = new Vector2(0f, 1f);
        hudPlate.pivot = new Vector2(0f, 1f);
        hudPlate.anchoredPosition = new Vector2(24f, -20f);
        hudPlate.sizeDelta = new Vector2(820f, 76f);
        EnsurePixelTrim(hudPlate, CyanEdgeColor);

        var mapTitle = EnsureLabel(hudPlate, "HudMapTitle", font, "플레이 중", 18f, -10f, 784f, 28f, 18f, 22f, LimeColor, TextAlignmentOptions.MidlineLeft);

        var statusTransform = root.Find("안내") ?? hudPlate.Find("HudStatusText") ?? root.Find("HudStatusText");
        if (statusTransform != null)
        {
            statusTransform.name = "HudStatusText";
            statusTransform.SetParent(hudPlate, false);
            var srt = (RectTransform)statusTransform;
            srt.anchorMin = new Vector2(0f, 1f);
            srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(18f, -40f);
            srt.sizeDelta = new Vector2(784f, 28f);
            if (statusTransform.TryGetComponent<TMP_Text>(out var st))
            {
                if (font != null) st.font = font;
                st.color = CreamColor;
                st.alignment = TextAlignmentOptions.MidlineLeft;
                st.enableAutoSizing = true;
                st.fontSizeMin = 15f;
                st.fontSizeMax = 19f;
            }
        }

        // 2. 우측 하단 종료 버튼 영문 이름 통일 ('플레이 종료' -> 'Exit Play Button')
        var exitTransform = root.Find("플레이 종료") ?? root.Find("Exit Play Button");
        if (exitTransform is RectTransform exitRect)
        {
            exitRect.name = "Exit Play Button";
            exitRect.anchorMin = new Vector2(1f, 0f);
            exitRect.anchorMax = new Vector2(1f, 0f);
            exitRect.pivot = new Vector2(1f, 0f);
            exitRect.anchoredPosition = new Vector2(-24f, 24f);
            exitRect.sizeDelta = new Vector2(248f, 64f);
            if (exitRect.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(16f, 24f);
        }

        // 3. 중앙 완료·중단 안내 배너 (평소 비활성, Finish 시 표시)
        var banner = root.Find("ResultBanner") as RectTransform;
        if (banner == null)
        {
            var go = new GameObject("ResultBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            banner = (RectTransform)go.transform;
            banner.SetParent(root, false);
        }
        banner.anchorMin = new Vector2(0.5f, 0.5f);
        banner.anchorMax = new Vector2(0.5f, 0.5f);
        banner.pivot = new Vector2(0.5f, 0.5f);
        banner.anchoredPosition = Vector2.zero;
        banner.sizeDelta = new Vector2(740f, 176f);
        var bannerImg = banner.GetComponent<Image>();
        bannerImg.sprite = panelSprite;
        bannerImg.type = Image.Type.Sliced;
        bannerImg.color = Color.white;
        bannerImg.raycastTarget = false;

        var resultTitle = EnsureLabelCenter(banner, "ResultTitle", font, "스테이지 완료!", 600f, 44f, 28f, 26f, 34f, InkColor);
        var resultMessage = EnsureLabelCenter(banner, "ResultMessage", font, string.Empty, 600f, 48f, -26f, 18f, 22f, SoftInkColor);
        banner.gameObject.SetActive(false);

        var so = new SerializedObject(view);
        so.FindProperty("mapTitleText").objectReferenceValue = mapTitle;
        so.FindProperty("resultBanner").objectReferenceValue = banner.gameObject;
        so.FindProperty("resultTitleText").objectReferenceValue = resultTitle;
        so.FindProperty("resultMessageText").objectReferenceValue = resultMessage;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureTopBarButton(RectTransform rect, float x, float width)
    {
        if (rect == null) return;
        TopLeftAnchor(rect, x, -44f, width, 56f);
        if (rect.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(15f, 21f);
        var label = rect.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private static void TopLeftAnchor(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
    }

    private static RectTransform EnsurePlate(RectTransform parent, string name, Color32 color)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
        }
        var img = rect.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rect;
    }

    private static void EnsureDivider(RectTransform parent, string name, float width, float y)
    {
        var div = EnsurePlate(parent, name, DividerColor);
        div.anchorMin = new Vector2(0.5f, 1f);
        div.anchorMax = new Vector2(0.5f, 1f);
        div.pivot = new Vector2(0.5f, 1f);
        div.anchoredPosition = new Vector2(0f, y);
        div.sizeDelta = new Vector2(width, 4f);
    }

    private static void EnsurePixelTrim(RectTransform parent, Color32 color)
    {
        var edges = new (string Name, Vector2 Min, Vector2 Max, Vector2 Pivot, Vector2 Size)[]
        {
            ("Trim Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 4)),
            ("Trim Bottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4)),
            ("Trim Left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(4, 0)),
            ("Trim Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(4, 0)),
        };
        foreach (var e in edges)
        {
            var edge = EnsurePlate(parent, e.Name, color);
            edge.anchorMin = e.Min;
            edge.anchorMax = e.Max;
            edge.pivot = e.Pivot;
            edge.anchoredPosition = Vector2.zero;
            edge.sizeDelta = e.Size;
        }
    }

    private static TMP_Text EnsureLabel(RectTransform parent, string name, TMP_FontAsset font, string text,
        float x, float y, float w, float h, float minSize, float maxSize, Color32 color, TextAlignmentOptions align)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
        }
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        var tmp = rect.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = align;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.richText = false;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static TMP_Text EnsureLabelCenter(RectTransform parent, string name, TMP_FontAsset font, string text,
        float w, float h, float y, float minSize, float maxSize, Color32 color)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
        }
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(w, h);
        var tmp = rect.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.richText = false;
        tmp.raycastTarget = false;
        return tmp;
    }
}
