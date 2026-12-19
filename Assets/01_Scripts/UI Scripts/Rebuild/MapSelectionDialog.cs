using System;
using System.Collections.Generic;
using System.Linq;
using FlipFriends.Maps;
using FlipFriends.Network;
using Quantum;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Navigation = UnityEngine.UI.Navigation;

[DisallowMultipleComponent]
public sealed class MapSelectionDialog : MonoBehaviour
{
    private const float RowHeight = 72f;
    private const float CourseHeight = 248f;
    private int columns = 1;
    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 WarningColor = new(166, 43, 51, 255);
    private static readonly Color32 TerrainColor = new(130, 211, 166, 255);
    private static readonly Color32 TerrainBackgroundColor = new(21, 31, 43, 255);
    private static readonly Color32 BadgeBackgroundColor = new(7, 53, 56, 255);
    private static readonly Color32 BadgeTextColor = new(183, 239, 53, 255);

    [SerializeField] private PixelButton soloTab;
    [SerializeField] private PixelButton coopTab;
    [SerializeField] private PixelButton savedTab;
    [SerializeField] private PixelButton rowPrefab;
    [SerializeField] private PixelButton confirmButton;
    [SerializeField] private PixelButton cancelButton;
    [SerializeField] private ScrollRect mapList;
    [SerializeField] private TMP_Text detailTitle;
    [SerializeField] private TMP_Text detailInfo;
    [SerializeField] private TMP_Text notice;
    [SerializeField] private RawImage terrainPreview;
    [Header("시안 확장 요소 (선택 연결)")]
    [SerializeField] private TMP_Text contextBadge;
    [SerializeField] private TMP_Text previousSelectionHint;
    [SerializeField] private TMP_Text previewPlaceholder;
    [SerializeField] private GameObject emptyStateRoot;
    [SerializeField] private TMP_Text emptyStateTitle;
    [SerializeField] private TMP_Text emptyStateBody;
    [SerializeField] private PixelButton emptyActionButton;

    private sealed class Choice
    {
        public string Name { get; }
        public int OfficialIndex { get; }
        public SavedMapListEntry Saved { get; }
        public TMP_Text RouteHint { get; set; }

        public Choice(string name, int officialIndex, SavedMapListEntry saved)
        {
            Name = name;
            OfficialIndex = officialIndex;
            Saved = saved;
        }
    }

    private readonly List<(PixelButton Button, Choice Choice, TMP_Text Badge)> rows = new();
    private QuantumGameFlow flow;
    private QuantumLobby lobbyAtOpen;
    private Action<bool> close;
    private Choice draft;
    private Choice dailyPick;
    private DateTimeOffset selectionDate;
    private enum MapTab { Solo, Coop, Saved }
    private MapTab activeTab;
    private bool IsShowingSaved => activeTab == MapTab.Saved;
    // 체험판은 맵 에디터가 없어 저장 맵을 만들 수 없다.
    private static bool HasSavedTab => !DemoBuild.IsActive;
    private static MapTab LastTab => HasSavedTab ? MapTab.Saved : MapTab.Coop;
    private Texture2D previewTexture;
    private Texture2D courseTexture;
    private int soloCount;
    private int coopCount;
    private int savedCount;
    private bool isOnlineCreation;

    internal PixelButton OptionTemplate => cancelButton;
    internal bool CanRemainOpen => flow != null && flow.Lobby == lobbyAtOpen && flow.CanChooseMap;

    private void Awake()
    {
        soloTab.Button.onClick.AddListener(() => ShowTab(MapTab.Solo));
        coopTab.Button.onClick.AddListener(() => ShowTab(MapTab.Coop));
        savedTab.Button.onClick.AddListener(() => ShowTab(MapTab.Saved));
        confirmButton.Button.onClick.AddListener(Confirm);
        cancelButton.Button.onClick.AddListener(() => close?.Invoke(true));
        savedTab.gameObject.SetActive(HasSavedTab);
        if (emptyActionButton != null)
            emptyActionButton.Button.onClick.AddListener(() => ShowTab(MapTab.Saved));

        previewTexture = new Texture2D(QuantumLobbyPreview.Width, QuantumLobbyPreview.Height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        terrainPreview.texture = previewTexture;
    }

    internal void Show(QuantumGameFlow gameFlow, Action<bool> onClose, bool onlineCreation = false)
    {
        isOnlineCreation = onlineCreation;
        flow = gameFlow;
        lobbyAtOpen = flow.Lobby;
        close = onClose;
        gameObject.SetActive(true);
        GameLanguage.Changed += OnLanguageChanged;
        UpdateHeaderContext();
        ShowTab(GetInitialTab());
    }

    private void OnDisable() => GameLanguage.Changed -= OnLanguageChanged;

    internal void Hide()
    {
        gameObject.SetActive(false);
        ClearRows();
        flow = null;
        lobbyAtOpen = null;
        close = null;
        draft = null;
    }

    private void UpdateHeaderContext()
    {
        if (contextBadge != null)
            contextBadge.text = GameLanguage.Source(lobbyAtOpen != null ? "온라인 방장" :
                isOnlineCreation ? "온라인 방 생성" : "오프라인 준비");

        if (previousSelectionHint != null)
        {
            string applied = GetAppliedMapName();
            previousSelectionHint.text = string.IsNullOrEmpty(applied)
                ? string.Empty
                : GameLanguage.Source("취소 시 이전 선택 유지: {0}", applied);
        }
    }

    private string GetAppliedMapName()
    {
        if (flow == null) return null;
        if (lobbyAtOpen != null) return flow.LocalizedLobbyMapName;
        return flow.HasSelectedPlayableMap ? flow.LocalizedSelectedMapName : null;
    }

    private string ChoiceName(Choice choice) => choice != null && choice.OfficialIndex >= 0
        ? flow.LocalizedStageName(flow.OfficialStages[choice.OfficialIndex]) : choice?.Name;

    private MapTab GetInitialTab()
    {
        if (flow.SelectedSavedFileName != null) return MapTab.Saved;
        if (flow.SelectedContent is QuantumOfficialStageAsset stage && QuantumGameFlow.IsPlayerStage(stage))
            return OfficialTabFor(stage);
        if (flow.OfficialStages.Any(item => QuantumGameFlow.IsPlayerStage(item) && OfficialTabFor(item) == MapTab.Solo))
            return MapTab.Solo;
        return flow.OfficialStages.Any(QuantumGameFlow.IsPlayerStage) ? MapTab.Coop : MapTab.Saved;
    }

    private static MapTab OfficialTabFor(QuantumOfficialStageAsset stage) =>
        stage.MinimumPlayers == 1 ? MapTab.Solo : MapTab.Coop;

    private void UpdateTabLabels()
    {
        soloTab.Text = GameLanguage.Get("front.general") + $" ({soloCount})";
        coopTab.Text = GameLanguage.Get("front.coop") + $" ({coopCount})";
        savedTab.Text = GameLanguage.Get("front.custom") + $" ({savedCount})";
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale)
    {
        UpdateHeaderContext();
        UpdateTabLabels();
        foreach (var row in rows)
        {
            row.Button.Text = ChoiceName(row.Choice);
            if (row.Choice.RouteHint != null)
                row.Choice.RouteHint.text = RouteText(row.Choice);
            if (row.Badge != null)
                row.Badge.text = BadgeText(row.Choice);
        }
        UpdateEmptyState();
        SelectDraft(draft);
    }

    private string BadgeText(Choice choice) => GameLanguage.Source(
        IsCurrentlyApplied(choice) ? "적용 중" : choice == dailyPick ? "오늘의 도전" : "오류");

    private void ShowTab(MapTab tab)
    {
        activeTab = tab;
        var savedEntries = flow.GetSavedMapEntries();
        var officialEntries = flow.OfficialStages
            .Select((stage, index) => (Stage: stage, Index: index))
            .Where(item => QuantumGameFlow.IsPlayerStage(item.Stage))
            .ToArray();

        soloCount = officialEntries.Count(item => OfficialTabFor(item.Stage) == MapTab.Solo);
        coopCount = officialEntries.Length - soloCount;
        savedCount = savedEntries.Count;
        UpdateTabLabels();
        soloTab.SetHighlighted(tab == MapTab.Solo);
        coopTab.SetHighlighted(tab == MapTab.Coop);
        savedTab.SetHighlighted(IsShowingSaved);
        ClearRows();

        var choices = IsShowingSaved
            ? savedEntries.Select(entry => new Choice(entry.MapName, -1, entry))
            : officialEntries.Where(item => OfficialTabFor(item.Stage) == tab)
                .OrderBy(item => StageSequence.StageNumber(item.Stage.StageId))
                .Select(item => new Choice(item.Stage.DisplayName, item.Index, null));

        var entries = choices.ToList();
        selectionDate = DateTimeOffset.UtcNow;
        int dailyIndex = StageChallenge.DailyIndex(selectionDate, entries.Count);
        dailyPick = IsShowingSaved || dailyIndex < 0 ? null : entries[dailyIndex];
        foreach (var choice in entries)
        {
            var row = Instantiate(rowPrefab, mapList.content);
            row.name = "Map Row";
            ((RectTransform)row.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, RowHeight);
            row.Text = ChoiceName(choice);
            row.Label.alignment = TextAlignmentOptions.MidlineLeft;
            row.SetFontRange(18, 24);
            bool isApplied = IsCurrentlyApplied(choice);
            bool isInvalid = choice.Saved != null && !choice.Saved.CanSelect;
            TMP_Text badge = null;
            if (isApplied) badge = AddRowBadge(row, BadgeText(choice), BadgeBackgroundColor, BadgeTextColor);
            else if (choice == dailyPick) badge = AddRowBadge(row, BadgeText(choice), BadgeTextColor, BadgeBackgroundColor);
            else if (isInvalid) badge = AddRowBadge(row, GameLanguage.Source("오류"), WarningColor, new Color32(246, 241, 220, 255));
            if (choice.OfficialIndex >= 0 && !DemoBuild.IsActive)
                FormatCourse(row, choice, rows.Count + 1, badge);
            row.Button.onClick.AddListener(() => SelectDraft(choice));
            if (!isOnlineCreation && lobbyAtOpen == null)
            {
                var trigger = row.gameObject.AddComponent<EventTrigger>();
                var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                click.callback.AddListener(data =>
                {
                    if (data is PointerEventData { clickCount: 2, button: PointerEventData.InputButton.Left } &&
                        draft == choice) Confirm();
                });
                trigger.triggers.Add(click);
            }
            rows.Add((row, choice, badge));
        }

        UpdateEmptyState();
        LayoutCards();
        mapList.StopMovement();
        LayoutRebuilder.ForceRebuildLayoutImmediate(mapList.content);
        mapList.verticalNormalizedPosition = 1;

        var initial = rows.FirstOrDefault(item => IsCurrentlyApplied(item.Choice));
        if (initial.Button == null && rows.Count > 0) initial = rows[dailyPick == null ? 0 : dailyIndex];
        int selectedIndex = rows.IndexOf(initial);
        float overflow = mapList.content.rect.height - mapList.viewport.rect.height;
        if (selectedIndex > 0 && overflow > 0)
        {
            var rect = (RectTransform)initial.Button.transform;
            float center = -rect.anchoredPosition.y + (rect.pivot.y - 0.5f) * rect.rect.height;
            mapList.verticalNormalizedPosition = 1f - Mathf.Clamp01((center - mapList.viewport.rect.height / 2) / overflow);
        }
        SelectDraft(initial.Choice);

        GameObject focusTarget = initial.Button != null
            ? initial.Button.gameObject
            : emptyActionButton != null && emptyActionButton.gameObject.activeInHierarchy
                ? emptyActionButton.gameObject
                : ActiveTab.gameObject;
        UIInputModeController.RequestSelection(focusTarget);
    }

    private bool IsCurrentlyApplied(Choice choice)
    {
        if (flow == null || choice == null) return false;
        if (choice.Saved != null) return choice.Saved.FileName == flow.SelectedSavedFileName;
        return flow.SelectedSavedFileName == null && flow.OfficialMapIndex(choice.OfficialIndex) == flow.SelectedMap;
    }

    private void UpdateEmptyState()
    {
        bool isEmpty = rows.Count == 0;
        if (emptyStateRoot != null) emptyStateRoot.SetActive(isEmpty);
        if (!isEmpty) return;

        if (emptyStateTitle != null)
            emptyStateTitle.text = IsShowingSaved ? GameLanguage.Source("저장된 맵이 없습니다") : GameLanguage.Source("이 탭에 등록된 공식 맵이 없습니다");
        if (emptyStateBody != null)
            emptyStateBody.text = IsShowingSaved
                ? GameLanguage.Source("메인 메뉴의 '맵 에디터'에서 새 맵을 만들고\n저장하면 이 목록에서 선택할 수 있습니다.")
                : GameLanguage.Source("다른 탭에서 맵을 선택할 수 있습니다.");
        if (emptyActionButton != null)
            emptyActionButton.gameObject.SetActive(!IsShowingSaved && savedCount > 0);
    }

    private string RouteText(Choice choice) =>
        GameLanguage.Lookup("route." + flow.OfficialStages[choice.OfficialIndex].StageId, string.Empty);

    private void FormatCourse(PixelButton row, Choice choice, int number, TMP_Text badge)
    {
        var hint = RouteText(choice);
        var shot = QuantumGameFlow.Screenshot(flow.OfficialStages[choice.OfficialIndex]);
        var image = new GameObject("Stage Preview", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(row.transform, false);
        image.raycastTarget = false;
        image.texture = shot;
        image.enabled = shot != null;
        var rank = AddRowBadge(row, GameLanguage.Get("front.difficulty") + " " + number + "/3",
            BadgeBackgroundColor, BadgeTextColor);
        var rankPlate = (RectTransform)rank.transform.parent;
        rankPlate.SetParent(image.transform, false);
        rankPlate.anchorMin = rankPlate.anchorMax = rankPlate.pivot = Vector2.zero;
        rankPlate.anchoredPosition = Vector2.zero;
        rankPlate.sizeDelta = new Vector2(114, 28);
        var index = AddRowBadge(row, number.ToString("00"), BadgeBackgroundColor, BadgeTextColor);
        var plate = (RectTransform)index.transform.parent;
        plate.name = "Course Number";
        plate.anchorMin = plate.anchorMax = plate.pivot = Vector2.up;
        plate.sizeDelta = new Vector2(42, 32);
        plate.anchoredPosition = new Vector2(16, -16);
        if (badge != null)
        {
            var status = (RectTransform)badge.transform.parent;
            status.SetAsLastSibling();
            status.anchorMin = status.anchorMax = status.pivot = Vector2.one;
            status.anchoredPosition = new Vector2(-16, -16);
        }
        row.SetFontRange(16, 23);
        var subtitle = Instantiate(row.Label, row.transform);
        subtitle.name = "Route Hint";
        subtitle.raycastTarget = false;
        subtitle.text = hint;
        subtitle.fontSizeMin = 13;
        subtitle.fontSizeMax = 17;
        subtitle.textWrappingMode = TextWrappingModes.Normal;
        choice.RouteHint = subtitle;
    }

    private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private int ColumnCount()
    {
        if (IsShowingSaved || DemoBuild.IsActive || rows.Count == 0) return 1;
        float width = ((RectTransform)transform).rect.width;
        return width >= 2020 ? 4 : width >= 1680 ? 3 : 2;
    }

    private void LayoutCards()
    {
        columns = ColumnCount();
        float extra = Mathf.Max(0, columns - 2) * 280;
        var panel = (RectTransform)soloTab.transform.parent;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1320 + extra);
        var list = (RectTransform)mapList.transform.parent.parent;
        list.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 572 + extra);
        ((RectTransform)panel.Find("Map Details Container")).anchoredPosition = new Vector2(680 + extra, -204);
        ((RectTransform)panel.Find("ContextBadge")).anchoredPosition = new Vector2(1044 + extra, -52);
        ((RectTransform)confirmButton.transform).anchoredPosition = new Vector2(924 + extra, -754);
        var content = mapList.content;
        content.GetComponent<VerticalLayoutGroup>().enabled = columns == 1;
        content.GetComponent<ContentSizeFitter>().enabled = columns == 1;
        if (columns == 1) return;
        const float gap = 12;
        bool singleLine = rows.Count <= columns;
        float height = singleLine ? 320 : CourseHeight;
        float width = (538 + extra - gap * (columns + 1)) / columns;
        content.sizeDelta = new Vector2(0, gap + Mathf.CeilToInt((float)rows.Count / columns) * (CourseHeight + gap));
        for (int i = 0; i < rows.Count; i++)
        {
            var rect = (RectTransform)rows[i].Button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.sizeDelta = new Vector2(width, height);
            var hint = rows[i].Choice.RouteHint;
            float footer = singleLine ? 130 : 94;
            Stretch((RectTransform)rect.Find("Stage Preview"), 16, footer, 16, 16);
            Stretch(rows[i].Button.Label.rectTransform, 16, footer - 36, 16, height - footer);
            Stretch(hint.rectTransform, 16, 12, 16, height - footer + 36);
            hint.fontSizeMax = singleLine ? 21 : 17;
            rect.anchoredPosition = new Vector2(gap + i % columns * (width + gap), -(singleLine ? 90 : gap) - i / columns * (CourseHeight + gap));
        }
    }

    private static TMP_Text AddRowBadge(PixelButton row, string text, Color32 backgroundColor, Color32 textColor)
    {
        var badgeObject = new GameObject("Status Badge", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)badgeObject.transform;
        rect.SetParent(row.transform, false);
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-22f, 0f);
        rect.sizeDelta = new Vector2(92f, 32f);

        var background = badgeObject.GetComponent<Image>();
        background.color = backgroundColor;
        background.raycastTarget = false;

        var labelObject = new GameObject("Badge Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(4f, 2f);
        labelRect.offsetMax = new Vector2(-4f, -2f);

        var label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = row.Label.font;
        label.text = text;
        label.color = textColor;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 17f;
        label.richText = false;
        label.raycastTarget = false;

        // 배지와 본문 라벨이 겹치지 않도록 오른쪽 안쪽 여백을 넓힌다.
        row.SetLabelInsets(24f, 122f);
        return label;
    }

    private PixelButton ActiveTab => activeTab switch
    {
        MapTab.Solo => soloTab,
        MapTab.Coop => coopTab,
        _ => savedTab
    };

    private void ClearRows()
    {
        foreach (var (button, _, _) in rows)
        {
            button.gameObject.SetActive(false);
            Destroy(button.gameObject);
        }
        rows.Clear();
    }

    private void Update()
    {
        if (flow == null) return;
        if (columns != ColumnCount())
        {
            LayoutCards();
            UpdateNavigation();
        }
        if (AnyGamepad.WasPressedThisFrame(pad => pad.leftShoulder) && activeTab > MapTab.Solo)
            ShowTab(activeTab - 1);
        else if (AnyGamepad.WasPressedThisFrame(pad => pad.rightShoulder) && activeTab < LastTab)
            ShowTab(activeTab + 1);
    }

    private void LateUpdate()
    {
        var focused = EventSystem.current?.currentSelectedGameObject;
        if (focused == null || UIInputModeController.IsPointerMode) return;
        var item = rows.Find(row => row.Button.gameObject == focused);
        if (item.Choice != null && item.Choice != draft) SelectDraft(item.Choice);
    }

    private void SelectDraft(Choice choice)
    {
        draft = choice;
        foreach (var (button, item, _) in rows)
        {
            button.SetHighlighted(item == draft);
            if (item.RouteHint != null) item.RouteHint.color = button.Label.color;
        }

        terrainPreview.enabled = false;
        confirmButton.Button.interactable = false;
        detailTitle.text = ChoiceName(choice) ?? (IsShowingSaved ? GameLanguage.Source("저장 맵 없음") : GameLanguage.Source("공식 맵 없음"));
        detailInfo.text = string.Empty;
        notice.text = string.Empty;
        notice.color = SoftInkColor;

        if (choice == null)
        {
            detailInfo.text = IsShowingSaved
                ? GameLanguage.Source("저장 맵을 만든 뒤 다시 열어 지형을 미리 보고 확정하세요.")
                : GameLanguage.Source("출시용 공식 스테이지가 등록되면 이 목록에 표시됩니다.");
            SetPreviewPlaceholder(IsShowingSaved ? GameLanguage.Source("미리볼 저장 맵 없음") : GameLanguage.Source("선택 가능한 공식 맵 없음"));
        }
        else
        {
            try
            {
                string encoded = null;
                terrainPreview.texture = previewTexture;
                string appliedTag = IsCurrentlyApplied(choice) ? GameLanguage.Source(" · 현재 적용 중") : string.Empty;
                if (choice.Saved != null)
                {
                    var entry = choice.Saved;
                    detailInfo.text = GameLanguage.Source("저장 맵 · 제작자 {0} · 최소 {1}명 · 최대 {2}명{3}",
                        entry.AuthorName, entry.MinimumPlayersToClear, QuantumGameContent.MaxPlayers, appliedTag);
                    if (entry.Availability != SavedMapAvailability.Playable)
                    {
                        notice.color = WarningColor;
                        notice.text = GameLanguage.Source(entry.Message);
                    }
                    encoded = entry.CanSelect ? flow.PreviewSavedMap(entry) : null;
                    if (MapCompletionTarget.TryCreateCustom(entry.MapId, entry.ContentHash, out var target))
                        detailInfo.text += "\n" + CompletionLabel(target);
                }
                else
                {
                    var stage = flow.OfficialStages[choice.OfficialIndex];
                    detailInfo.text = GameLanguage.Source("공식 맵 · 최소 {0}명 · 최대 {1}명{2}", stage.MinimumPlayers, QuantumGameContent.MaxPlayers, appliedTag);
                    var map = stage.ValidateAndApply(new RuntimeConfig());
                    if (choice.RouteHint != null)
                    {
                        courseTexture ??= CoursePreview.CreateTexture();
                        CoursePreview.Paint(courseTexture, stage, map);
                        terrainPreview.texture = courseTexture;
                    }
                    else encoded = QuantumLobbyPreview.Encode(map);
                    if (MapCompletionTarget.TryCreateOfficial("official." + stage.StageId, stage.CompletionRevision, out var target))
                    {
                        int players = Math.Max(stage.MinimumPlayers, lobbyAtOpen?.MemberCount ?? (isOnlineCreation ? 1 : flow.PlayerCount));
                        int best = StageRecords.Best(target, players);
                        string progress = CompletionLabel(target);
                        if (choice == dailyPick)
                        {
                            bool done = StageRecords.CompletedToday(target, players, selectionDate);
                            progress = GameLanguage.Source(done ? "오늘의 도전 완료" : "오늘의 도전");
                        }
                        detailInfo.text += "\n" + progress + (best > 0
                            ? GameLanguage.Source("  {0}인 최고 {1}", players, StageChallenge.FormatTime(best)) : string.Empty);
                    }
                }

                terrainPreview.enabled = terrainPreview.texture == courseTexture || QuantumLobbyPreview.TryPaint(previewTexture, encoded,
                    TerrainColor, TerrainBackgroundColor);
                confirmButton.Button.interactable = terrainPreview.enabled;
                SetPreviewPlaceholder(terrainPreview.enabled ? string.Empty : GameLanguage.Source("지형 미리보기를 표시할 수 없습니다"));

                if (terrainPreview.enabled && string.IsNullOrEmpty(notice.text))
                {
                    notice.color = SoftInkColor;
                    notice.text = lobbyAtOpen != null
                        ? GameLanguage.Source("확정 시 로비 맵이 바뀌고 모든 준비가 초기화됩니다.")
                        : isOnlineCreation ? GameLanguage.Get("front.hostMap")
                        : GameLanguage.Source("확정하면 이 맵으로 오프라인 준비가 갱신됩니다.");
                }
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning(error.Message, this);
                notice.color = WarningColor;
                notice.text = GameLanguage.Source(error.Message);
                SetPreviewPlaceholder(GameLanguage.Source("지형 검증에 실패했습니다"));
            }
        }
        UpdateNavigation();
    }

    private void SetPreviewPlaceholder(string text)
    {
        if (previewPlaceholder == null) return;
        previewPlaceholder.text = text;
        previewPlaceholder.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    private void Confirm()
    {
        if (!CanRemainOpen || draft == null || !confirmButton.Button.IsInteractable()) return;
        bool selected = draft.Saved != null
            ? flow.TrySelectSavedMap(draft.Saved, out string error)
            : flow.TrySelectMap(flow.OfficialMapIndex(draft.OfficialIndex), out error);
        if (selected) close?.Invoke(true);
        else
        {
            notice.color = WarningColor;
            notice.text = GameLanguage.Source(error ?? "지금은 맵을 확정할 수 없습니다.");
        }
    }

    private void UpdateNavigation()
    {
        var confirm = confirmButton.Button;
        var cancel = cancelButton.Button;
        var emptyAction = emptyActionButton != null && emptyActionButton.gameObject.activeInHierarchy
            ? emptyActionButton.Button
            : null;
        var primaryFooter = confirm.interactable ? confirm : cancel;
        var first = rows.Count > 0 ? rows[0].Button.Button : (emptyAction != null ? emptyAction : primaryFooter);
        var last = rows.Count > 0 ? rows[^1].Button.Button : (emptyAction != null ? emptyAction : ActiveTab.Button);

        SetNavigation(soloTab.Button, down: first, right: coopTab.Button);
        SetNavigation(coopTab.Button, down: first, left: soloTab.Button, right: HasSavedTab ? savedTab.Button : null);
        SetNavigation(savedTab.Button, down: first, left: coopTab.Button);

        for (int i = 0; i < rows.Count; i++)
        {
            SetNavigation(rows[i].Button.Button,
                up: i >= columns ? rows[i - columns].Button.Button : ActiveTab.Button,
                down: i + columns < rows.Count ? rows[i + columns].Button.Button : primaryFooter,
                left: i % columns > 0 ? rows[i - 1].Button.Button : null,
                right: i % columns + 1 < columns && i + 1 < rows.Count ? rows[i + 1].Button.Button : primaryFooter);
        }

        if (emptyAction != null)
            SetNavigation(emptyAction, up: ActiveTab.Button, down: cancel, right: cancel);

        // 시안 배치 기준: 좌측 취소 ↔ 우측 확정
        SetNavigation(cancel, up: last, right: confirm.interactable ? confirm : null);
        SetNavigation(confirm, up: last, left: cancel);
    }

    private static void SetNavigation(Selectable item, Selectable up = null, Selectable down = null,
        Selectable left = null, Selectable right = null)
    {
        item.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };
    }

    private static string CompletionLabel(MapCompletionTarget target) => GameLanguage.Source(
        MapCompletionProgress.GetVerificationState(target) == CurrentRevisionVerificationState.Unavailable
            ? "완료 기록 확인 불가" : MapCompletionDisplay.GetLabel(MapCompletionProgress.GetState(target)));

    private void OnDestroy()
    {
        if (previewTexture != null) Destroy(previewTexture);
        if (courseTexture != null) Destroy(courseTexture);
    }
}
