using System.Collections.Generic;
using FlipFriends.Network;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 승인된 1920x1080 시안 기준으로 OfflineSetupScreen·MapSelectionDialog 프리팹을 생성하고 Main 씬에 연결한다.
public static class PlayUiPrefabBuilder
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string OfflineSetupPrefabPath = "Assets/03_Prefabs/UI/OfflineSetupScreen.prefab";
    private const string MapSelectionPrefabPath = "Assets/03_Prefabs/UI/MapSelectionDialog.prefab";
    private const string PixelButtonPath = "Assets/03_Prefabs/UI/Common/PixelButton.prefab";
    private const string PixelPrimaryButtonPath = "Assets/03_Prefabs/UI/Common/PixelButton Primary.prefab";
    private const string PixelBackButtonPath = "Assets/03_Prefabs/UI/Common/PixelButton Back.prefab";
    private const string PanelSpritePath = "Assets/02_Sprites/Generated/Gemini/gemini_popup_panel.png";
    private const string DanjoFontPath = "Assets/Font/Danjo-bold-Regular SDF.asset";
    private const string SlimeSpritePath = "Assets/02_Sprites/PlayerSprites/White/WhiteSlimeIdle-Sheet.png";

    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 TealFrameColor = new(8, 85, 101, 255);
    private static readonly Color32 TealHandleColor = new(8, 114, 120, 255);
    private static readonly Color32 CreamColor = new(246, 241, 220, 255);
    private static readonly Color32 CreamSubColor = new(234, 227, 199, 255);
    private static readonly Color32 CreamMutedColor = new(223, 215, 184, 255);
    private static readonly Color32 DimColor = new(5, 38, 52, 189);
    private static readonly Color32 ArenaBgColor = new(21, 31, 43, 255);
    private static readonly Color32 ActiveBadgeFill = new(12, 69, 73, 255);
    private static readonly Color32 LimeColor = new(183, 239, 53, 255);

    [MenuItem("Tools/Flip Friends/UI/Build Offline Setup And Map Selection UI")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 UI 프리팹과 씬을 갱신할 수 없습니다.");
            return;
        }

        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DanjoFontPath);
        var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
        var slimeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SlimeSpritePath);
        var buttonPrefab = AssetDatabase.LoadAssetAtPath<PixelButton>(PixelButtonPath);
        var primaryPrefab = AssetDatabase.LoadAssetAtPath<PixelButton>(PixelPrimaryButtonPath);
        var backPrefab = AssetDatabase.LoadAssetAtPath<PixelButton>(PixelBackButtonPath);

        if (font == null || panelSprite == null || buttonPrefab == null || primaryPrefab == null || backPrefab == null)
        {
            Debug.LogError("공통 UI 에셋(글꼴/패널/PixelButton 프리팹)을 찾을 수 없습니다.");
            return;
        }

        BuildMapSelectionPrefab(font, panelSprite, buttonPrefab, primaryPrefab, backPrefab);
        BuildOfflineSetupPrefab(font, panelSprite, slimeSprite, buttonPrefab, primaryPrefab, backPrefab);
        WireMainScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PlayUiPrefabBuilder] OfflineSetupScreen과 MapSelectionDialog 프리팹 및 Main 씬 연결을 완료했습니다.");
    }

    private static void BuildMapSelectionPrefab(TMP_FontAsset font, Sprite panelSprite,
        PixelButton buttonPrefab, PixelButton primaryPrefab, PixelButton backPrefab)
    {
        var root = new GameObject("MapSelectionDialog", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(MapSelectionDialog));
        try
        {
            var rootRect = (RectTransform)root.transform;
            Stretch(rootRect);
            var dim = root.GetComponent<Image>();
            dim.color = DimColor;
            dim.raycastTarget = true;

            var panel = CreateObject("MapSelectionPanel", rootRect, typeof(CanvasRenderer), typeof(Image));
            CenterFixed(panel, 1320f, 880f);
            var panelImage = panel.GetComponent<Image>();
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
            panelImage.pixelsPerUnitMultiplier = 1f;
            panelImage.color = Color.white;
            panelImage.raycastTarget = false;

            // 상단 제목 및 컨텍스트 배지 (패널 48px 모서리 계단 장식을 피하도록 안쪽 여백 확보)
            CreateLabel("Title", panel, font, "맵 선택", 108f, 46f, 600f, 54f, 36f, 46f, InkColor, TextAlignmentOptions.MidlineLeft);
            var ctxBg = CreateBox("ContextBadge", panel, 1044f, 52f, 168f, 38f, TealFrameColor);
            var contextBadge = CreateLabelStretch("ContextLabel", ctxBg, font, "오프라인 준비", 17f, 20f, CreamColor, TextAlignmentOptions.Center);

            // 카테고리 탭 행
            var soloTab = InstantiateButton(buttonPrefab, panel, "Solo Maps Tab", "1인맵 (0)", 68f, 118f, 168f, 62f, 16f, 21f);
            var coopTab = InstantiateButton(buttonPrefab, panel, "Co-op Maps Tab", "2인맵 (0)", 252f, 118f, 168f, 62f, 16f, 21f);
            var savedTab = InstantiateButton(buttonPrefab, panel, "Saved Maps Tab", "저장 맵 (0)", 436f, 118f, 168f, 62f, 16f, 21f);
            CreateLabel("TabShortcutHint", panel, font, "LB / RB 탭 전환", 624f, 133f, 260f, 32f, 16f, 18f, SoftInkColor, TextAlignmentOptions.MidlineLeft);

            // 좌측 목록 컨테이너 (572x516)
            var listBorder = CreateBox("Map List Container", panel, 68f, 204f, 572f, 516f, TealFrameColor);
            var listFill = CreateInsetBox("ListFill", listBorder, 4f, CreamSubColor);

            var scrollObj = CreateObject("Map List", listFill, typeof(ScrollRect), typeof(ScrollViewController));
            Stretch(scrollObj, 0f, 26f, 0f, 0f);
            var scrollRect = scrollObj.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 36f;

            var viewport = CreateObject("Viewport", scrollObj, typeof(RectMask2D), typeof(Image));
            Stretch(viewport);
            viewport.GetComponent<Image>().color = new Color32(0, 0, 0, 0);

            var content = CreateObject("Map Rows", viewport, typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 12, 20, 20);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var track = CreateObject("Scroll Track", listFill, typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar));
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 0.5f);
            track.anchoredPosition = new Vector2(-8f, 0f);
            track.sizeDelta = new Vector2(14f, -32f);
            track.GetComponent<Image>().color = CreamMutedColor;

            var slidingArea = CreateObject("Sliding Area", track);
            Stretch(slidingArea);
            var handle = CreateObject("Scroll Handle", slidingArea, typeof(CanvasRenderer), typeof(Image));
            Stretch(handle);
            var handleImage = handle.GetComponent<Image>();
            handleImage.color = TealHandleColor;

            var scrollbar = track.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;

            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            var scrollControllerSo = new SerializedObject(scrollObj.GetComponent<ScrollViewController>());
            scrollControllerSo.FindProperty("scrollRect").objectReferenceValue = scrollRect;
            scrollControllerSo.FindProperty("content").objectReferenceValue = content;
            scrollControllerSo.FindProperty("edgePadding").floatValue = 16f;
            scrollControllerSo.ApplyModifiedPropertiesWithoutUndo();

            // 좌측 빈 상태 오버레이
            var emptyRoot = CreateObject("EmptyStateRoot", listFill);
            Stretch(emptyRoot, 24f, 36f, 24f, 24f);
            var emptyTitle = CreateLabel("EmptyStateTitle", emptyRoot, font, "등록된 출시용 공식 맵이 없습니다",
                12f, 130f, 480f, 44f, 20f, 25f, InkColor, TextAlignmentOptions.Center);
            var emptyBody = CreateLabel("EmptyStateBody", emptyRoot, font, "저장 맵 탭에서 직접 만든 맵을 선택해\n바로 플레이할 수 있습니다.",
                12f, 182f, 480f, 76f, 18f, 20f, SoftInkColor, TextAlignmentOptions.Center, wrap: true);
            var emptyAction = InstantiateButton(buttonPrefab, emptyRoot, "Go To Saved Maps Button", "저장 맵으로 이동",
                112f, 286f, 280f, 66f, 18f, 22f);
            emptyRoot.gameObject.SetActive(false);

            // 우측 미리보기 & 상세 컨테이너 (572x516)
            var detailBorder = CreateBox("Map Details Container", panel, 680f, 204f, 572f, 516f, TealFrameColor);
            var detailFill = CreateInsetBox("DetailFill", detailBorder, 4f, CreamSubColor);

            var previewFrame = CreateBox("PreviewFrame", detailFill, 42f, 24f, 488f, 308f, InkColor);
            var previewBg = CreateInsetBox("PreviewBg", previewFrame, 4f, ArenaBgColor);
            var previewObj = CreateObject("Terrain Preview", previewBg, typeof(CanvasRenderer), typeof(RawImage));
            Stretch(previewObj);
            var terrainPreview = previewObj.GetComponent<RawImage>();
            terrainPreview.raycastTarget = false;
            var previewPlaceholder = CreateLabelStretch("PreviewPlaceholder", previewBg, font, "미리볼 맵이 없습니다",
                18f, 22f, new Color32(246, 241, 220, 190), TextAlignmentOptions.Center);

            var detailTitle = CreateLabel("Map Name", detailFill, font, "맵 이름",
                42f, 344f, 488f, 42f, 24f, 30f, InkColor, TextAlignmentOptions.MidlineLeft);
            var detailInfo = CreateLabel("Map Details", detailFill, font, "저장 맵 · 최소 1명 · 최대 4명",
                42f, 392f, 488f, 34f, 18f, 20f, SoftInkColor, TextAlignmentOptions.MidlineLeft);
            CreateBox("DetailDivider", detailFill, 42f, 436f, 488f, 4f, new Color32(8, 85, 101, 64));
            var notice = CreateLabel("Map Status", detailFill, font, string.Empty,
                42f, 448f, 488f, 50f, 18f, 19f, SoftInkColor, TextAlignmentOptions.MidlineLeft, wrap: true);

            // 하단 액션 바 (모서리 계단 장식과 겹치지 않도록 안쪽 배치: 좌측 취소, 중앙 이전 선택 유지, 우측 확정)
            var cancelButton = InstantiateButton(backPrefab, panel, "Cancel Map Selection Button", "취소", 96f, 754f, 260f, 72f, 20f, 25f);
            var previousHint = CreateLabel("PreviousSelectionHint", panel, font, string.Empty,
                368f, 772f, 544f, 36f, 18f, 19f, SoftInkColor, TextAlignmentOptions.Center);
            var confirmButton = InstantiateButton(primaryPrefab, panel, "Confirm Map Selection Button", "확정", 924f, 754f, 300f, 72f, 22f, 26f);

            var dialog = root.GetComponent<MapSelectionDialog>();
            var so = new SerializedObject(dialog);
            so.FindProperty("soloTab").objectReferenceValue = soloTab;
            so.FindProperty("coopTab").objectReferenceValue = coopTab;
            so.FindProperty("savedTab").objectReferenceValue = savedTab;
            so.FindProperty("rowPrefab").objectReferenceValue = buttonPrefab;
            so.FindProperty("confirmButton").objectReferenceValue = confirmButton;
            so.FindProperty("cancelButton").objectReferenceValue = cancelButton;
            so.FindProperty("mapList").objectReferenceValue = scrollRect;
            so.FindProperty("detailTitle").objectReferenceValue = detailTitle;
            so.FindProperty("detailInfo").objectReferenceValue = detailInfo;
            so.FindProperty("notice").objectReferenceValue = notice;
            so.FindProperty("terrainPreview").objectReferenceValue = terrainPreview;
            so.FindProperty("contextBadge").objectReferenceValue = contextBadge;
            so.FindProperty("previousSelectionHint").objectReferenceValue = previousHint;
            so.FindProperty("previewPlaceholder").objectReferenceValue = previewPlaceholder;
            so.FindProperty("emptyStateRoot").objectReferenceValue = emptyRoot.gameObject;
            so.FindProperty("emptyStateTitle").objectReferenceValue = emptyTitle;
            so.FindProperty("emptyStateBody").objectReferenceValue = emptyBody;
            so.FindProperty("emptyActionButton").objectReferenceValue = emptyAction;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, MapSelectionPrefabPath, out bool saved);
            if (!saved) Debug.LogError("MapSelectionDialog.prefab 저장에 실패했습니다.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void BuildOfflineSetupPrefab(TMP_FontAsset font, Sprite panelSprite, Sprite slimeSprite,
        PixelButton buttonPrefab, PixelButton primaryPrefab, PixelButton backPrefab)
    {
        var root = new GameObject("OfflineSetupScreen", typeof(RectTransform), typeof(CanvasGroup), typeof(OfflineSetupScreen));
        try
        {
            var rootRect = (RectTransform)root.transform;
            Stretch(rootRect);

            var panel = CreateObject("OfflineSetupPanel", rootRect, typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            CenterFixed(panel, 1400f, 960f);
            var panelImage = panel.GetComponent<Image>();
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
            panelImage.pixelsPerUnitMultiplier = 1f;
            panelImage.color = Color.white;
            panelImage.raycastTarget = false;

            // 헤더
            CreateLabel("Title", panel, font, "오프라인 준비", 72f, 44f, 1256f, 62f, 40f, 52f, InkColor, TextAlignmentOptions.Center);
            CreateBox("TopDivider", panel, 72f, 122f, 1256f, 4f, new Color32(8, 85, 101, 90));

            // === 좌측 열: 선택한 맵 (X: 72, W: 504) ===
            CreateLabel("MapSectionHeader", panel, font, "선택한 맵", 72f, 146f, 380f, 32f, 20f, 25f, InkColor, TextAlignmentOptions.MidlineLeft);
            var sourceBg = CreateBox("MapSourceBadge", panel, 472f, 146f, 104f, 32f, CreamMutedColor);
            var sourceLabel = CreateLabelStretch("MapSourceLabel", sourceBg, font, "미선택", 16f, 18f, SoftInkColor, TextAlignmentOptions.Center);

            var mapCardBorder = CreateBox("MapCard", panel, 72f, 192f, 504f, 460f, TealFrameColor);
            var mapCardFill = CreateInsetBox("MapCardFill", mapCardBorder, 4f, CreamSubColor);

            var previewFrame = CreateBox("PreviewFrame", mapCardFill, 24f, 24f, 456f, 288f, InkColor);
            var previewBg = CreateInsetBox("PreviewBg", previewFrame, 4f, ArenaBgColor);
            var previewObj = CreateObject("MapPreviewImage", previewBg, typeof(CanvasRenderer), typeof(RawImage));
            Stretch(previewObj);
            var mapPreviewImage = previewObj.GetComponent<RawImage>();
            mapPreviewImage.raycastTarget = false;
            var mapPreviewPlaceholder = CreateLabelStretch("MapPreviewPlaceholder", previewBg, font, "선택된 맵이 없습니다",
                18f, 22f, new Color32(246, 241, 220, 190), TextAlignmentOptions.Center);

            var mapNameLabel = CreateLabel("MapNameLabel", mapCardFill, font, "선택 안 함",
                24f, 330f, 456f, 46f, 22f, 30f, SoftInkColor, TextAlignmentOptions.MidlineLeft);
            var mapReqLabel = CreateLabel("MapRequirementsLabel", mapCardFill, font, "맵을 선택하면 인원 조건이 표시됩니다",
                24f, 384f, 456f, 36f, 18f, 20f, SoftInkColor, TextAlignmentOptions.MidlineLeft);

            var mapSelectionButton = InstantiateButton(buttonPrefab, panel, "Map Selection Button", "맵 선택",
                72f, 668f, 504f, 72f, 20f, 26f);

            // === 우측 열: 최대 4명 키보드·패드 배정 (X: 620, W: 708) ===
            var participantsHeader = CreateLabel("ParticipantsHeader", panel, font, "참가자 및 장치 배정 (2 / 4명)",
                620f, 146f, 410f, 32f, 20f, 25f, InkColor, TextAlignmentOptions.MidlineLeft);
            var devicesSummary = CreateLabel("DevicesSummary", panel, font, "키보드 연결됨 · 패드 0대 연결",
                1032f, 146f, 296f, 32f, 16f, 19f, SoftInkColor, TextAlignmentOptions.MidlineRight);

            var slotViews = new List<OfflineSetupScreen.SlotView>(QuantumGameContent.MaxPlayers);
            for (int i = 0; i < QuantumGameContent.MaxPlayers; i++)
            {
                float sy = 192f + i * 132f;
                var slotBorder = CreateBox($"PlayerSlot {i + 1}", panel, 620f, sy, 708f, 116f, TealFrameColor);
                var slotFill = CreateInsetBox("SlotFill", slotBorder, 4f, CreamSubColor);

                // 좌측 1P~4P 슬라임 배지
                var badgeBorder = CreateBox("PlayerBadge", slotFill, 16f, 16f, 80f, 76f, InkColor);
                var badgeFill = CreateInsetBox("BadgeFill", badgeBorder, 4f, ActiveBadgeFill);
                var slimeObj = CreateObject("SlimeIcon", badgeFill, typeof(CanvasRenderer), typeof(Image));
                TopLeft(slimeObj, 16f, 8f, 40f, 32f);
                var slimeImage = slimeObj.GetComponent<Image>();
                slimeImage.sprite = slimeSprite;
                slimeImage.preserveAspect = true;
                slimeImage.raycastTarget = false;
                var indexLabel = CreateLabel("PlayerIndexLabel", badgeFill, font, $"{i + 1}P",
                    4f, 40f, 64f, 26f, 18f, 21f, CreamColor, TextAlignmentOptions.Center);

                // 활성 그룹: 장치 변경 버튼 + 제거 버튼
                var activeGroup = CreateObject("ActiveGroup", slotFill);
                Stretch(activeGroup);

                var deviceButton = InstantiateButton(buttonPrefab, activeGroup, $"Slot {i + 1} Device Button", "키보드 1P",
                    116f, 14f, 416f, 80f, 18f, 22f);
                deviceButton.Label.alignment = TextAlignmentOptions.MidlineLeft;
                // 위쪽에 장치명, 아래쪽에 보조 키/장치 힌트를 버튼 안쪽 테두리 안으로 안전하게 배치한다.
                deviceButton.Label.rectTransform.offsetMin = new Vector2(28f, 42f);
                deviceButton.Label.rectTransform.offsetMax = new Vector2(-126f, -11f);

                var deviceSubLabel = CreateLabel("DeviceSubLabel", (RectTransform)deviceButton.transform, font, "WASD / Space / E",
                    28f, 36f, 260f, 20f, 16f, 19f, new Color32(246, 241, 220, 220), TextAlignmentOptions.MidlineLeft);

                var statusBadgeBg = CreateObject("DeviceStatusBadge", (RectTransform)deviceButton.transform, typeof(CanvasRenderer), typeof(Image));
                statusBadgeBg.anchorMin = new Vector2(1f, 0.5f);
                statusBadgeBg.anchorMax = new Vector2(1f, 0.5f);
                statusBadgeBg.pivot = new Vector2(1f, 0.5f);
                statusBadgeBg.anchoredPosition = new Vector2(-24f, 0f);
                statusBadgeBg.sizeDelta = new Vector2(92f, 34f);
                var statusBadgeBgImg = statusBadgeBg.GetComponent<Image>();
                statusBadgeBgImg.color = InkColor;
                statusBadgeBgImg.raycastTarget = false;
                var statusBadgeLabel = CreateLabelStretch("StatusBadgeLabel", statusBadgeBg, font, "변경", 18f, 20f, LimeColor, TextAlignmentOptions.Center);

                var removeButton = InstantiateButton(buttonPrefab, activeGroup, $"Slot {i + 1} Remove Button", "제거",
                    552f, 18f, 132f, 72f, 18f, 22f);

                // 빈 슬롯 그룹
                var emptyGroup = CreateObject("EmptyGroup", slotFill);
                Stretch(emptyGroup);
                var emptyHint = CreateLabel("EmptyHintLabel", emptyGroup, font, "참가 대기 중",
                    120f, 34f, 296f, 40f, 18f, 20f, SoftInkColor, TextAlignmentOptions.MidlineLeft);
                var addButton = InstantiateButton(buttonPrefab, emptyGroup, $"Slot {i + 1} Add Button", $"+ {i + 1}P 참가 추가",
                    428f, 18f, 256f, 72f, 18f, 22f);

                slotViews.Add(new OfflineSetupScreen.SlotView
                {
                    cardBorder = slotBorder.GetComponent<Image>(),
                    cardFill = slotFill.GetComponent<Image>(),
                    badgeBorder = badgeBorder.GetComponent<Image>(),
                    badgeFill = badgeFill.GetComponent<Image>(),
                    slimeIcon = slimeImage,
                    playerIndexLabel = indexLabel,
                    activeGroup = activeGroup.gameObject,
                    deviceButton = deviceButton,
                    deviceSubLabel = deviceSubLabel,
                    deviceStatusBadgeBg = statusBadgeBgImg,
                    deviceStatusBadgeLabel = statusBadgeLabel,
                    removeButton = removeButton,
                    emptyGroup = emptyGroup.gameObject,
                    emptyHintLabel = emptyHint,
                    addButton = addButton
                });
            }

            CreateLabel("SlotGuideLabel", panel, font,
                "키보드 1P는 설정 키, 2P는 방향키.\n연결한 패드는 슬롯에 배정하세요.",
                624f, 714f, 700f, 44f, 18f, 20f, SoftInkColor, TextAlignmentOptions.MidlineLeft);

            // === 하단 액션 바 + 시작 불가 1줄 사유 ===
            CreateBox("BottomDivider", panel, 72f, 762f, 1256f, 4f, new Color32(8, 85, 101, 90));
            var startReasonLabel = CreateLabel("StartReasonLabel", panel, font, "!  플레이할 맵을 선택하세요.",
                72f, 774f, 1256f, 36f, 18f, 21f, new Color32(166, 43, 51, 255), TextAlignmentOptions.MidlineRight);

            var backButton = InstantiateButton(backPrefab, panel, "Back Button", "뒤로",
                88f, 816f, 280f, 76f, 20f, 26f);
            var startButton = InstantiateButton(primaryPrefab, panel, "Start Offline Button", "시작",
                932f, 816f, 380f, 76f, 22f, 28f);

            var screen = root.GetComponent<OfflineSetupScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("screenId").stringValue = "offline-setup";
            so.FindProperty("firstSelectedObject").objectReferenceValue = mapSelectionButton.gameObject;
            so.FindProperty("canvasGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();
            so.FindProperty("hideOnAwake").boolValue = false;
            so.FindProperty("mapPickerBackground").objectReferenceValue = panel.GetComponent<CanvasGroup>();
            so.FindProperty("mapSourceBadge").objectReferenceValue = sourceLabel;
            so.FindProperty("mapSourceBadgeBackground").objectReferenceValue = sourceBg.GetComponent<Image>();
            so.FindProperty("mapPreviewImage").objectReferenceValue = mapPreviewImage;
            so.FindProperty("mapPreviewPlaceholder").objectReferenceValue = mapPreviewPlaceholder;
            so.FindProperty("mapNameLabel").objectReferenceValue = mapNameLabel;
            so.FindProperty("mapRequirementsLabel").objectReferenceValue = mapReqLabel;
            so.FindProperty("mapSelectionButton").objectReferenceValue = mapSelectionButton;
            so.FindProperty("participantsHeaderLabel").objectReferenceValue = participantsHeader;
            so.FindProperty("devicesSummaryLabel").objectReferenceValue = devicesSummary;
            so.FindProperty("startReasonLabel").objectReferenceValue = startReasonLabel;
            so.FindProperty("backButton").objectReferenceValue = backButton;
            so.FindProperty("startButton").objectReferenceValue = startButton;

            var slotsProp = so.FindProperty("slotViews");
            slotsProp.arraySize = slotViews.Count;
            for (int i = 0; i < slotViews.Count; i++)
            {
                var elem = slotsProp.GetArrayElementAtIndex(i);
                var s = slotViews[i];
                elem.FindPropertyRelative("cardBorder").objectReferenceValue = s.cardBorder;
                elem.FindPropertyRelative("cardFill").objectReferenceValue = s.cardFill;
                elem.FindPropertyRelative("badgeBorder").objectReferenceValue = s.badgeBorder;
                elem.FindPropertyRelative("badgeFill").objectReferenceValue = s.badgeFill;
                elem.FindPropertyRelative("slimeIcon").objectReferenceValue = s.slimeIcon;
                elem.FindPropertyRelative("playerIndexLabel").objectReferenceValue = s.playerIndexLabel;
                elem.FindPropertyRelative("activeGroup").objectReferenceValue = s.activeGroup;
                elem.FindPropertyRelative("deviceButton").objectReferenceValue = s.deviceButton;
                elem.FindPropertyRelative("deviceSubLabel").objectReferenceValue = s.deviceSubLabel;
                elem.FindPropertyRelative("deviceStatusBadgeBg").objectReferenceValue = s.deviceStatusBadgeBg;
                elem.FindPropertyRelative("deviceStatusBadgeLabel").objectReferenceValue = s.deviceStatusBadgeLabel;
                elem.FindPropertyRelative("removeButton").objectReferenceValue = s.removeButton;
                elem.FindPropertyRelative("emptyGroup").objectReferenceValue = s.emptyGroup;
                elem.FindPropertyRelative("emptyHintLabel").objectReferenceValue = s.emptyHintLabel;
                elem.FindPropertyRelative("addButton").objectReferenceValue = s.addButton;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, OfflineSetupPrefabPath, out bool saved);
            if (!saved) Debug.LogError("OfflineSetupScreen.prefab 저장에 실패했습니다.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void WireMainScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != MainScenePath) scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

        var canvas = Object.FindAnyObjectByType<Canvas>();
        var navigator = Object.FindAnyObjectByType<ScreenNavigator>(FindObjectsInactive.Include);
        if (canvas == null || navigator == null)
        {
            Debug.LogError("Main 씬에서 Canvas 또는 ScreenNavigator를 찾을 수 없습니다.");
            return;
        }

        // OfflineSetupScreen 인스턴스 배치 (Modals 바로 앞)
        var offlinePrefab = AssetDatabase.LoadAssetAtPath<OfflineSetupScreen>(OfflineSetupPrefabPath);
        var existingOffline = canvas.GetComponentInChildren<OfflineSetupScreen>(true);
        if (existingOffline != null) Object.DestroyImmediate(existingOffline.gameObject);

        var offlineInstance = (OfflineSetupScreen)PrefabUtility.InstantiatePrefab(offlinePrefab, canvas.transform);
        offlineInstance.name = "OfflineSetupScreen";
        var modalsRoot = canvas.transform.Find("Modals");
        if (modalsRoot != null) offlineInstance.transform.SetSiblingIndex(modalsRoot.GetSiblingIndex());

        // MapSelectionDialog 인스턴스 갱신 (Modals 아래)
        if (modalsRoot == null)
        {
            var modalsObj = new GameObject("Modals", typeof(RectTransform));
            modalsRoot = modalsObj.transform;
            modalsRoot.SetParent(canvas.transform, false);
            Stretch((RectTransform)modalsRoot);
        }
        modalsRoot.SetAsLastSibling();

        var existingDialog = modalsRoot.GetComponentInChildren<MapSelectionDialog>(true);
        if (existingDialog != null) Object.DestroyImmediate(existingDialog.gameObject);
        var dialogPrefab = AssetDatabase.LoadAssetAtPath<MapSelectionDialog>(MapSelectionPrefabPath);
        var dialogInstance = (MapSelectionDialog)PrefabUtility.InstantiatePrefab(dialogPrefab, modalsRoot);
        dialogInstance.name = "MapSelectionDialog";
        dialogInstance.gameObject.SetActive(false);

        // ScreenNavigator에 연결
        var navSo = new SerializedObject(navigator);
        navSo.FindProperty("mapSelectionDialog").objectReferenceValue = dialogInstance;
        var screensProp = navSo.FindProperty("screens");
        bool hasOffline = false;
        for (int i = screensProp.arraySize - 1; i >= 0; i--)
        {
            var item = screensProp.GetArrayElementAtIndex(i).objectReferenceValue;
            if (item == null) screensProp.DeleteArrayElementAtIndex(i);
            else if (item == offlineInstance) hasOffline = true;
        }
        if (!hasOffline)
        {
            int idx = screensProp.arraySize;
            screensProp.InsertArrayElementAtIndex(idx);
            screensProp.GetArrayElementAtIndex(idx).objectReferenceValue = offlineInstance;
        }
        navSo.ApplyModifiedPropertiesWithoutUndo();

        var offlineSo = new SerializedObject(offlineInstance);
        offlineSo.FindProperty("navigator").objectReferenceValue = navigator;
        offlineSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static PixelButton InstantiateButton(PixelButton prefab, Transform parent, string objectName, string label,
        float x, float y, float w, float h, float minFont, float maxFont)
    {
        var button = (PixelButton)PrefabUtility.InstantiatePrefab(prefab, parent);
        button.name = objectName;
        TopLeft((RectTransform)button.transform, x, y, w, h);
        button.Text = label;
        button.SetFontRange(minFont, maxFont);
        return button;
    }

    private static RectTransform CreateObject(string name, Transform parent, params System.Type[] components)
    {
        var types = new List<System.Type> { typeof(RectTransform) };
        types.AddRange(components);
        var go = new GameObject(name, types.ToArray());
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform CreateBox(string name, Transform parent, float x, float y, float w, float h, Color32 color)
    {
        var rect = CreateObject(name, parent, typeof(CanvasRenderer), typeof(Image));
        TopLeft(rect, x, y, w, h);
        var image = rect.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform CreateInsetBox(string name, Transform parent, float inset, Color32 color)
    {
        var rect = CreateObject(name, parent, typeof(CanvasRenderer), typeof(Image));
        Stretch(rect, inset, inset, inset, inset);
        var image = rect.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static TMP_Text CreateLabel(string name, Transform parent, TMP_FontAsset font, string text,
        float x, float y, float w, float h, float minSize, float maxSize, Color32 color,
        TextAlignmentOptions alignment, bool wrap = false)
    {
        var rect = CreateObject(name, parent, typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        TopLeft(rect, x, y, w, h);
        return ConfigureLabel(rect.GetComponent<TextMeshProUGUI>(), font, text, minSize, maxSize, color, alignment, wrap);
    }

    private static TMP_Text CreateLabelStretch(string name, Transform parent, TMP_FontAsset font, string text,
        float minSize, float maxSize, Color32 color, TextAlignmentOptions alignment)
    {
        var rect = CreateObject(name, parent, typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        Stretch(rect, 6f, 6f, 2f, 2f);
        return ConfigureLabel(rect.GetComponent<TextMeshProUGUI>(), font, text, minSize, maxSize, color, alignment, false);
    }

    private static TMP_Text ConfigureLabel(TextMeshProUGUI label, TMP_FontAsset font, string text,
        float minSize, float maxSize, Color32 color, TextAlignmentOptions alignment, bool wrap)
    {
        label.font = font;
        label.text = text;
        label.color = color;
        label.alignment = alignment;
        label.enableAutoSizing = true;
        label.fontSizeMin = minSize;
        label.fontSizeMax = maxSize;
        label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        label.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
        label.richText = false;
        label.raycastTarget = false;
        return label;
    }

    private static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void CenterFixed(RectTransform rect, float w, float h)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(w, h);
    }

    private static void TopLeft(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }
}
