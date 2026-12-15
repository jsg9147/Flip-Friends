using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 4단계: 4개 언어(en/ko/zh-Hans/ja) 최장 문자열 기준으로 메인 메뉴·오프라인 준비·온라인 입장/대기실·
// 공통 모달 3종·맵 에디터 HUD·QuantumPlay 결과 배너의 글자 크기·폭·줄바꿈·잘림을 일괄 피팅한다.
public static class Step4AllScreensFitter
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string MapEditorScenePath = "Assets/00_Scenes/MapEditor.unity";
    private const string QuantumPlayScenePath = "Assets/00_Scenes/QuantumPlay.unity";

    private const string OfflineSetupPrefabPath = "Assets/03_Prefabs/UI/OfflineSetupScreen.prefab";
    private const string OnlineEntryPrefabPath = "Assets/03_Prefabs/UI/OnlineEntryScreen.prefab";
    private const string OnlineLobbyPrefabPath = "Assets/03_Prefabs/UI/OnlineLobbyScreen.prefab";
    private const string MapSelectionPrefabPath = "Assets/03_Prefabs/UI/MapSelectionDialog.prefab";
    private const string JoinCodePrefabPath = "Assets/03_Prefabs/UI/JoinCodeDialog.prefab";
    private const string LeaveRoomPrefabPath = "Assets/03_Prefabs/UI/LeaveRoomDialog.prefab";

    [MenuItem("Tools/Flip Friends/UI/Fit All Screens For 4 Languages")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 화면 피팅을 실행할 수 없습니다.");
            return;
        }

        FitOfflineSetupPrefab();
        FitOnlineEntryPrefab();
        FitOnlineLobbyPrefab();
        FitMapSelectionPrefab();
        FitJoinCodePrefab();
        FitLeaveRoomPrefab();

        FitMainMenuScene();
        FitMapEditorScene();
        FitQuantumPlayScene();

        EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Step4AllScreensFitter] 4개 언어 기준 전 화면 글자 크기·여백 최종 피팅을 완료했습니다.");
    }

    private static void FitMainMenuScene()
    {
        var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var mainMenu = canvas.transform.Find("MainMenuScreen");
            if (mainMenu != null)
            {
                // 메인 메뉴 5버튼(높이 96px): 세로 인셋 16px(라벨 높이 64px) + 24-38pt로 4개 언어 모두 38pt 통일
                foreach (var pb in mainMenu.GetComponentsInChildren<PixelButton>(true))
                {
                    SetFrameInset(pb, new Vector2(20f, 16f));
                    pb.SetFontRange(24f, 38f);
                    pb.ApplyStandardLabelLayout();
                    RecordButton(pb);
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void FitOfflineSetupPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(OfflineSetupPrefabPath);
        try
        {
            var panel = root.transform.Find("OfflineSetupPanel") as RectTransform;
            if (panel != null)
            {
                // 제목: 높이 62 -> 74px, 36-48pt로 4개 언어 모두 48pt 통일
                if (panel.Find("Title") is RectTransform titleRect)
                {
                    titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, -36f);
                    titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 74f);
                    if (titleRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 36f, 48f);
                }

                // 섹션 헤더 2개: 높이 32 -> 36px, 18-22pt로 4개 언어 통일
                foreach (var headerName in new[] { "MapSectionHeader", "ParticipantsHeader" })
                {
                    if (panel.Find(headerName) is RectTransform hr)
                    {
                        hr.sizeDelta = new Vector2(hr.sizeDelta.x, 36f);
                        if (hr.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 18f, 22f);
                    }
                }

                // 2줄 장치 안내문: 중국어/일본어 Noto Sans SC 2줄 높이 확보(44 -> 52px, y=-708, 14-18pt)
                if (panel.Find("SlotGuideLabel") is RectTransform guideRect)
                {
                    guideRect.anchoredPosition = new Vector2(guideRect.anchoredPosition.x, -708f);
                    guideRect.sizeDelta = new Vector2(guideRect.sizeDelta.x, 52f);
                    if (guideRect.TryGetComponent<TMP_Text>(out var tmp))
                    {
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 14f;
                        tmp.fontSizeMax = 18f;
                        tmp.textWrappingMode = TextWrappingModes.Normal;
                        tmp.overflowMode = TextOverflowModes.Ellipsis;
                    }
                }

                // 하단 Back / Start 및 Map Selection 버튼 20-26pt 통일, Remove 버튼 16-21pt 통일
                foreach (var pb in panel.GetComponentsInChildren<PixelButton>(true))
                {
                    if (pb.name.Contains("Device Button")) continue;
                    if (pb.name.Contains("Remove Button"))
                    {
                        SetFrameInset(pb, new Vector2(14f, 10f));
                        pb.SetFontRange(16f, 21f);
                        pb.ApplyStandardLabelLayout();
                    }
                    else if (pb.name == "Back Button" || pb.name == "Start Offline Button" || pb.name == "Map Selection Button")
                    {
                        SetFrameInset(pb, new Vector2(20f, 10f));
                        pb.SetFontRange(20f, 26f);
                        pb.ApplyStandardLabelLayout();
                    }
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, OfflineSetupPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FitOnlineEntryPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(OnlineEntryPrefabPath);
        try
        {
            var panel = root.transform.Find("Panel") as RectTransform;
            if (panel != null)
            {
                if (panel.Find("Title") is RectTransform titleRect)
                {
                    titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, -26f);
                    titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 68f);
                    if (titleRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 34f, 46f);
                }

                if (panel.Find("Subtitle")?.TryGetComponent<TMP_Text>(out var sub) == true)
                    ApplySingleLine(sub, 16f, 20f);

                foreach (var pb in panel.GetComponentsInChildren<PixelButton>(true))
                {
                    SetFrameInset(pb, new Vector2(20f, 10f));
                    pb.SetFontRange(20f, pb.name == "Online Back Button" ? 26f : 28f);
                    pb.ApplyStandardLabelLayout();
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, OnlineEntryPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FitOnlineLobbyPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(OnlineLobbyPrefabPath);
        try
        {
            // 상단 방 제목: 높이 48 -> 56px, 28-38pt로 4개 언어 모두 38pt 통일
            var roomTitle = FindDescendant(root.transform, "Room Title") as RectTransform;
            if (roomTitle != null)
            {
                roomTitle.sizeDelta = new Vector2(roomTitle.sizeDelta.x, 56f);
                if (roomTitle.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 28f, 38f);
            }

            foreach (var pb in root.GetComponentsInChildren<PixelButton>(true))
            {
                SetFrameInset(pb, new Vector2(18f, 10f));
                if (pb.name == "Map Selection Button" || pb.name == "Ready Button" || pb.name == "Start Match Button")
                {
                    // 하단 우측 진행 버튼 3개: 18-24pt 통일
                    pb.SetFontRange(18f, 24f);
                }
                else
                {
                    // 상단 코드 복사/초대 및 하단 좌측 나가기/캐릭터 조작: 16-20pt 통일
                    pb.SetFontRange(16f, 20f);
                }
                pb.ApplyStandardLabelLayout();
            }

            PrefabUtility.SaveAsPrefabAsset(root, OnlineLobbyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FitMapSelectionPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(MapSelectionPrefabPath);
        try
        {
            var panel = FindDescendant(root.transform, "MapSelectionPanel") as RectTransform;
            if (panel != null)
            {
                if (panel.Find("Title") is RectTransform titleRect)
                {
                    titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, -40f);
                    titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 64f);
                    if (titleRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 32f, 42f);
                }

                foreach (var pb in panel.GetComponentsInChildren<PixelButton>(true))
                {
                    SetFrameInset(pb, new Vector2(18f, 10f));
                    if (pb.name == "Cancel Map Selection Button" || pb.name == "Confirm Map Selection Button")
                        pb.SetFontRange(18f, 24f);
                    else if (pb.name is "Solo Maps Tab" or "Co-op Maps Tab" or "Saved Maps Tab")
                        pb.SetFontRange(16f, 21f);
                    pb.ApplyStandardLabelLayout();
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, MapSelectionPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FitJoinCodePrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(JoinCodePrefabPath);
        try
        {
            var panel = root.transform.Find("Panel") as RectTransform;
            if (panel != null)
            {
                if (panel.Find("Title") is RectTransform titleRect)
                {
                    titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, -40f);
                    titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 64f);
                    if (titleRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 32f, 42f);
                }

                // 일본어 'キャンセル' 여유 확보를 위해 취소 버튼 폭 240 -> 260px
                if (panel.Find("Join Code Cancel Button") is RectTransform cancelRect)
                    cancelRect.sizeDelta = new Vector2(260f, cancelRect.sizeDelta.y);

                foreach (var pb in panel.GetComponentsInChildren<PixelButton>(true))
                {
                    SetFrameInset(pb, new Vector2(18f, 10f));
                    pb.SetFontRange(18f, 24f);
                    pb.ApplyStandardLabelLayout();
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, JoinCodePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FitLeaveRoomPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(LeaveRoomPrefabPath);
        try
        {
            var panel = root.transform.Find("Panel") as RectTransform;
            if (panel != null)
            {
                if (panel.Find("Title") is RectTransform titleRect)
                {
                    titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, -40f);
                    titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 64f);
                    if (titleRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 32f, 42f);
                }

                foreach (var pb in panel.GetComponentsInChildren<PixelButton>(true))
                {
                    SetFrameInset(pb, new Vector2(18f, 10f));
                    pb.SetFontRange(18f, 24f);
                    pb.ApplyStandardLabelLayout();
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, LeaveRoomPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FitMapEditorScene()
    {
        var scene = EditorSceneManager.OpenScene(MapEditorScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var root = canvas.transform;

            // 1) 상단 '맵' 라벨(일본어 'マップ' 2줄 깨짐 수정) + 입력란 미세 조정
            if (FindDescendant(root, "MapNameLabel") is RectTransform mapLabelRect)
            {
                mapLabelRect.anchoredPosition = new Vector2(56f, -44f);
                mapLabelRect.sizeDelta = new Vector2(72f, 36f);
                if (mapLabelRect.TryGetComponent<TMP_Text>(out var tmp))
                {
                    ApplySingleLine(tmp, 16f, 21f);
                    tmp.alignment = TextAlignmentOptions.MidlineRight;
                }
            }

            if (FindDescendant(root, "MapNameInput") is RectTransform nameInputRect)
            {
                nameInputRect.anchoredPosition = new Vector2(226f, -44f);
                nameInputRect.sizeDelta = new Vector2(236f, 52f);
            }

            // 2) 상단 버튼 4개 폭·여백·글자 크기(14-19pt) 균일화
            ConfigureTopBarBtn(FindDescendant(root, "NewMapButton") as RectTransform, 422f, 132f);
            ConfigureTopBarBtn(FindDescendant(root, "LoadButton") as RectTransform, 580f, 164f);
            ConfigureTopBarBtn(FindDescendant(root, "SaveButton") as RectTransform, 738f, 132f);
            ConfigureTopBarBtn(FindDescendant(root, "ReturnButton") as RectTransform, 886f, 144f);

            if (FindDescendant(root, "TestPlayButton") is RectTransform testBtn && testBtn.TryGetComponent<PixelButton>(out var testPb))
            {
                SetFrameInset(testPb, new Vector2(16f, 10f));
                testPb.SetFontRange(16f, 21f);
                testPb.ApplyStandardLabelLayout();
                RecordButton(testPb);
            }

            // 3) 좌측 팔레트 제목 (일본어 'オブジェクト' 2줄 깨짐 수정)
            if (FindDescendant(root, "PaletteTitle") is RectTransform ptRect)
            {
                ptRect.anchoredPosition = new Vector2(126f, -44f);
                ptRect.sizeDelta = new Vector2(138f, 36f);
                if (ptRect.TryGetComponent<TMP_Text>(out var ptTmp)) ApplySingleLine(ptTmp, 16f, 22f);
            }

            // 4) 우측 도구 버튼 4개(15-19pt 균일화) & 선택 대상 표시(높이 76px, AutoSize 14-18pt)
            foreach (var name in new[] { "PlaceButton", "DeleteButton", "RotateButton", "FlipButton" })
            {
                if (FindDescendant(root, name)?.TryGetComponent<PixelButton>(out var pb) == true)
                {
                    SetFrameInset(pb, new Vector2(14f, 10f));
                    pb.SetFontRange(15f, 19f);
                    pb.ApplyStandardLabelLayout();
                    RecordButton(pb);
                }
            }

            if (FindDescendant(root, "SelectedObjectText") is RectTransform selRect)
            {
                selRect.sizeDelta = new Vector2(172f, 76f);
                if (selRect.TryGetComponent<TMP_Text>(out var selTmp))
                {
                    selTmp.enableAutoSizing = true;
                    selTmp.fontSizeMin = 14f;
                    selTmp.fontSizeMax = 18f;
                    selTmp.textWrappingMode = TextWrappingModes.Normal;
                    selTmp.overflowMode = TextOverflowModes.Ellipsis;
                }
            }

            // 5) 하단 상태 바 3종: 중국어/일본어 Noto Sans SC 행 높이 확보(24 -> 28/32px, AutoSize 13-17pt, NoWrap)
            if (FindDescendant(root, "StatusText") is RectTransform statusRect)
            {
                statusRect.anchoredPosition = new Vector2(28f, 52f);
                statusRect.sizeDelta = new Vector2(780f, 28f);
                if (statusRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 13f, 17f);
            }
            if (FindDescendant(root, "ValidationText") is RectTransform valRect)
            {
                valRect.anchoredPosition = new Vector2(28f, 24f);
                valRect.sizeDelta = new Vector2(780f, 28f);
                if (valRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 13f, 17f);
            }
            if (FindDescendant(root, "TestHintText") is RectTransform hintRect)
            {
                hintRect.anchoredPosition = new Vector2(-28f, 38f);
                hintRect.sizeDelta = new Vector2(560f, 32f);
                if (hintRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 13f, 17f);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureTopBarBtn(RectTransform rect, float x, float width)
    {
        if (rect == null) return;
        rect.anchoredPosition = new Vector2(x, -44f);
        rect.sizeDelta = new Vector2(width, 56f);
        if (rect.TryGetComponent<PixelButton>(out var pb))
        {
            SetFrameInset(pb, new Vector2(14f, 10f));
            pb.SetFontRange(14f, 19f);
            pb.ApplyStandardLabelLayout();
            RecordButton(pb);
        }
    }

    private static void FitQuantumPlayScene()
    {
        var scene = EditorSceneManager.OpenScene(QuantumPlayScenePath, OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var root = canvas.transform;

            // 완료 배너 제목: 높이 52 -> 64px, 32-42pt로 4개 언어 모두 42pt 통일
            if (FindDescendant(root, "ResultTitle") is RectTransform titleRect)
            {
                titleRect.sizeDelta = new Vector2(titleRect.sizeDelta.x, 64f);
                if (titleRect.TryGetComponent<TMP_Text>(out var tmp)) ApplySingleLine(tmp, 32f, 42f);
            }

            // 완료 배너 버튼 2개: 20-26pt 통일
            foreach (var name in new[] { "Result Next Button", "Result Retry Button", "Result Menu Button" })
            {
                if (FindDescendant(root, name)?.TryGetComponent<PixelButton>(out var pb) == true)
                {
                    SetFrameInset(pb, new Vector2(20f, 10f));
                    pb.SetFontRange(20f, 26f);
                    pb.ApplyStandardLabelLayout();
                    RecordButton(pb);
                }
            }

            // 우측 하단 종료 버튼: 폭 248 -> 280px, 16-22pt로 영어/일본어 긴 문구도 시원하게 통일
            if (FindDescendant(root, "Exit Play Button") is RectTransform exitRect)
            {
                exitRect.sizeDelta = new Vector2(280f, 64f);
                if (exitRect.TryGetComponent<PixelButton>(out var pb))
                {
                    SetFrameInset(pb, new Vector2(18f, 10f));
                    pb.SetFontRange(16f, 22f);
                    pb.ApplyStandardLabelLayout();
                    RecordButton(pb);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ApplySingleLine(TMP_Text tmp, float min, float max)
    {
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = min;
        tmp.fontSizeMax = max;
        tmp.fontSize = max;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);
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

    private static void RecordButton(PixelButton pb)
    {
        PrefabUtility.RecordPrefabInstancePropertyModifications(pb);
        if (pb.Label != null)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(pb.Label);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pb.Label.rectTransform);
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
