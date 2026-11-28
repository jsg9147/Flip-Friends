using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// OnlineEntryScreen·JoinCodeDialog·LeaveRoomDialog 프리팹을
// 남색·크림·청록·연두 팔레트, 4px 도트 프레임, 통일된 헤더 구분선과 여백 기준으로 정비한다.
public static class OnlineAndModalUiUnifier
{
    private const string MainScenePath = "Assets/00_Scenes/Main.unity";
    private const string OnlineEntryPrefabPath = "Assets/03_Prefabs/UI/OnlineEntryScreen.prefab";
    private const string JoinCodePrefabPath = "Assets/03_Prefabs/UI/JoinCodeDialog.prefab";
    private const string LeaveRoomPrefabPath = "Assets/03_Prefabs/UI/LeaveRoomDialog.prefab";
    private const string HostIconPath = "Assets/02_Sprites/Generated/Codex/codex_online_host_icon.png";
    private const string DanjoFontPath = "Assets/Font/Danjo-bold-Regular SDF.asset";

    private static readonly Color32 DimColor = new(5, 38, 52, 189);
    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 DividerColor = new(8, 85, 101, 90);

    [MenuItem("Tools/Flip Friends/UI/Unify Online And Modal Prefabs")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("Play 모드에서는 온라인·모달 프리팹을 수정할 수 없습니다.");
            return;
        }

        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DanjoFontPath);
        var hostIcon = AssetDatabase.LoadAssetAtPath<Sprite>(HostIconPath);
        PolishOnlineEntryPrefab(font, hostIcon);
        PolishJoinCodePrefab();
        PolishLeaveRoomPrefab();

        var scene = SceneManager.GetActiveScene();
        if (scene.path != MainScenePath) scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[OnlineAndModalUiUnifier] 온라인 입장·코드 참가·나가기 확인 프리팹 시각 통일을 완료했습니다.");
    }

    private static void PolishOnlineEntryPrefab(TMP_FontAsset font, Sprite hostIcon)
    {
        var root = PrefabUtility.LoadPrefabContents(OnlineEntryPrefabPath);
        try
        {
            var panel = root.transform.Find("Panel") as RectTransform;
            if (panel != null)
            {
                CenterFixed(panel, 960f, 476f);
                if (!panel.TryGetComponent<CanvasGroup>(out var entryPanel))
                    entryPanel = panel.gameObject.AddComponent<CanvasGroup>();
                var entry = new SerializedObject(root.GetComponent<OnlineEntryScreen>());
                entry.FindProperty("entryPanel").objectReferenceValue = entryPanel;
                entry.ApplyModifiedPropertiesWithoutUndo();

                var title = panel.Find("Title") as RectTransform;
                if (title != null)
                {
                    TopCenter(title, 800f, 56f, -32f);
                    if (title.TryGetComponent<TMP_Text>(out var titleTmp))
                    {
                        titleTmp.alignment = TextAlignmentOptions.Center;
                        titleTmp.fontSizeMin = 38f;
                        titleTmp.fontSizeMax = 50f;
                        titleTmp.color = InkColor;
                    }
                }

                EnsureDivider(panel, "HeaderDivider", 832f, -100f);
                EnsureLabel(panel, "Subtitle", font, "방을 만들어 친구를 초대하거나 방 코드로 참가하세요.",
                    800f, 30f, -116f, 18f, 22f, SoftInkColor);

                var host = panel.Find("Host Lobby Button") as RectTransform;
                if (host != null)
                {
                    TopCenter(host, 640f, 76f, -168f);
                    if (host.TryGetComponent<PixelButton>(out var pb))
                    {
                        pb.SetFontRange(22f, 30f);
                        MatchHostFrame(pb.Button);
                        if (hostIcon != null)
                        {
                            pb.SetIcon(hostIcon, 42f);
                            pb.SetLabelInsets(74f, 74f);
                        }
                    }
                }

                var joinCode = panel.Find("Open Join Code Button") as RectTransform;
                if (joinCode != null)
                {
                    TopCenter(joinCode, 640f, 76f, -260f);
                    if (joinCode.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(22f, 30f);
                }

                var invite = panel.Find("Join Invite Button") as RectTransform;
                if (invite != null)
                {
                    TopCenter(invite, 640f, 76f, -352f);
                    if (invite.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(22f, 30f);
                }

                var status = panel.Find("Connection Status") as RectTransform;
                if (status != null)
                {
                    BottomCenter(status, 800f, 32f, 136f);
                    if (status.TryGetComponent<TMP_Text>(out var statusTmp))
                    {
                        statusTmp.alignment = TextAlignmentOptions.Center;
                        statusTmp.fontSizeMin = 18f;
                        statusTmp.fontSizeMax = 24f;
                    }
                }

                BottomCenter(EnsurePanelPlate(panel, "FooterDivider", DividerColor), 832f, 4f, 112f);

                var back = panel.Find("Online Back Button") as RectTransform;
                if (back != null)
                {
                    BottomCenter(back, 280f, 64f, 36f);
                    if (back.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(20f, 26f);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, OnlineEntryPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void MatchHostFrame(Button button)
    {
        var hitArea = button.GetComponent<Image>();
        var frame = EnsurePanelPlate((RectTransform)button.transform, "Primary Frame", Color.white);
        frame.SetAsFirstSibling();
        frame.anchorMin = Vector2.zero;
        frame.anchorMax = Vector2.one;
        // 연두 프레임의 여분 투명 여백을 보정하고 클릭 영역은 버튼 크기로 유지한다.
        frame.offsetMin = new Vector2(0f, -4f);
        frame.offsetMax = new Vector2(0f, 4f);
        var image = frame.GetComponent<Image>();
        image.sprite = hitArea.sprite;
        image.type = Image.Type.Sliced;
        hitArea.color = Color.clear;
        hitArea.pixelsPerUnitMultiplier = 1f;
        button.targetGraphic = image;
    }

    private static void PolishJoinCodePrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(JoinCodePrefabPath);
        try
        {
            if (root.TryGetComponent<Image>(out var dim)) dim.color = DimColor;

            var panel = root.transform.Find("Panel") as RectTransform;
            if (panel != null)
            {
                CenterFixed(panel, 940f, 520f);

                var title = panel.Find("Title") as RectTransform;
                if (title != null)
                {
                    TopCenter(title, 740f, 54f, -46f);
                    if (title.TryGetComponent<TMP_Text>(out var titleTmp))
                    {
                        titleTmp.alignment = TextAlignmentOptions.Center;
                        titleTmp.fontSizeMin = 34f;
                        titleTmp.fontSizeMax = 44f;
                        titleTmp.color = InkColor;
                    }
                }

                EnsureDivider(panel, "HeaderDivider", 796f, -112f);

                var hint = panel.Find("Code Hint") as RectTransform;
                if (hint != null)
                {
                    TopCenter(hint, 780f, 36f, -134f);
                    if (hint.TryGetComponent<TMP_Text>(out var hintTmp))
                    {
                        hintTmp.alignment = TextAlignmentOptions.MidlineLeft;
                        hintTmp.fontSizeMin = 18f;
                        hintTmp.fontSizeMax = 23f;
                        hintTmp.color = SoftInkColor;
                    }
                }

                var field = panel.Find("Join Code Field") as RectTransform;
                if (field != null)
                {
                    TopLeft(field, 80f, 184f, 580f, 84f);
                }

                var paste = panel.Find("Paste Join Code Button") as RectTransform;
                if (paste != null)
                {
                    TopLeft(paste, 676f, 184f, 184f, 84f);
                    if (paste.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(18f, 24f);
                }

                var status = panel.Find("Code Status") as RectTransform;
                if (status != null)
                {
                    TopCenter(status, 780f, 54f, -284f);
                    if (status.TryGetComponent<TMP_Text>(out var statusTmp))
                    {
                        statusTmp.alignment = TextAlignmentOptions.MidlineLeft;
                        statusTmp.fontSizeMin = 18f;
                        statusTmp.fontSizeMax = 22f;
                    }
                }

                EnsureDivider(panel, "FooterDivider", 796f, -356f);

                // 좌측 취소 ↔ 우측 참가로 공통 맵 선택 창과 방향 통일
                var cancel = panel.Find("Join Code Cancel Button") as RectTransform;
                if (cancel != null)
                {
                    TopLeft(cancel, 96f, 384f, 240f, 72f);
                    if (cancel.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(20f, 25f);
                }

                var submit = panel.Find("Join Code Submit Button") as RectTransform;
                if (submit != null)
                {
                    TopLeft(submit, 564f, 384f, 280f, 72f);
                    if (submit.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(22f, 26f);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, JoinCodePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void PolishLeaveRoomPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(LeaveRoomPrefabPath);
        try
        {
            if (root.TryGetComponent<Image>(out var dim)) dim.color = DimColor;

            var panel = root.transform.Find("Panel") as RectTransform;
            if (panel != null)
            {
                CenterFixed(panel, 780f, 396f);

                var title = panel.Find("Title") as RectTransform;
                if (title != null)
                {
                    TopCenter(title, 620f, 54f, -46f);
                    if (title.TryGetComponent<TMP_Text>(out var titleTmp))
                    {
                        titleTmp.alignment = TextAlignmentOptions.Center;
                        titleTmp.fontSizeMin = 32f;
                        titleTmp.fontSizeMax = 44f;
                        titleTmp.color = InkColor;
                    }
                }

                EnsureDivider(panel, "HeaderDivider", 636f, -112f);

                var hint = panel.Find("Room Exit Hint") as RectTransform;
                if (hint != null)
                {
                    TopCenter(hint, 620f, 56f, -148f);
                    if (hint.TryGetComponent<TMP_Text>(out var hintTmp))
                    {
                        hintTmp.alignment = TextAlignmentOptions.Center;
                        hintTmp.fontSizeMin = 19f;
                        hintTmp.fontSizeMax = 25f;
                        hintTmp.color = SoftInkColor;
                    }
                }

                EnsureDivider(panel, "FooterDivider", 636f, -234f);

                var stay = panel.Find("Stay In Room Button") as RectTransform;
                if (stay != null)
                {
                    TopLeft(stay, 110f, 266f, 256f, 72f);
                    if (stay.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(20f, 25f);
                }

                var confirm = panel.Find("Confirm Leave Room Button") as RectTransform;
                if (confirm != null)
                {
                    TopLeft(confirm, 414f, 266f, 256f, 72f);
                    if (confirm.TryGetComponent<PixelButton>(out var pb)) pb.SetFontRange(20f, 25f);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, LeaveRoomPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static RectTransform EnsurePanelPlate(RectTransform parent, string name, Color32 color)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            existing = (RectTransform)go.transform;
            existing.SetParent(parent, false);
        }
        var img = existing.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return existing;
    }

    private static void EnsureDivider(RectTransform parent, string name, float width, float y)
    {
        var div = EnsurePanelPlate(parent, name, DividerColor);
        TopCenter(div, width, 4f, y);
    }

    private static TMP_Text EnsureLabel(RectTransform parent, string name, TMP_FontAsset font, string text,
        float w, float h, float y, float minSize, float maxSize, Color32 color)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing == null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            existing = (RectTransform)go.transform;
            existing.SetParent(parent, false);
        }
        TopCenter(existing, w, h, y);
        var tmp = existing.GetComponent<TextMeshProUGUI>();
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

    private static void CenterFixed(RectTransform rect, float w, float h)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(w, h);
    }

    private static void TopCenter(RectTransform rect, float w, float h, float y)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(w, h);
    }

    private static void BottomCenter(RectTransform rect, float w, float h, float y)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, y);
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
