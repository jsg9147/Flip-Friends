using System;
using System.Threading.Tasks;
using FlipFriends.Network;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class OnlineEntryScreen : NavigableScreen
{
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 WarningColor = new(166, 43, 51, 255);

    private const float ActionGap = 16f;
    private const float StatusGap = 12f;

    [SerializeField] private CanvasGroup entryPanel;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text status;
    [SerializeField] private PixelButton hostButton;
    [SerializeField] private PixelButton joinCodeButton;
    [SerializeField] private PixelButton inviteButton;
    [SerializeField] private PixelButton backButton;
    [SerializeField] private PixelButton mapSelectionButton;
    [SerializeField] private PixelButton visibilityButton;
    [SerializeField] private TMP_Text creationInfo;

    private QuantumGameFlow flow;
    private int? previousMessageVersion;
    private bool showNotice;
    private bool ownsRequest;
    private RectTransform panelRect;
    private float basePanelHeight;
    private bool isPublicRoom;
    private bool configuring;
    private PixelButton configureButton;

    protected override string FallbackScreenId => "main-menu";
    internal string DraftCode { get; set; } = string.Empty;
    internal bool IsPending => flow?.IsOnlineEntryPending == true;
    internal string StatusMessage => flow != null && (IsPending || previousMessageVersion != flow.MessageVersion)
        ? flow.LocalizedMessage : string.Empty;

    protected override void Awake()
    {
        base.Awake();
        panelRect = (RectTransform)entryPanel.transform;
        basePanelHeight = panelRect.rect.height;
        configureButton = Instantiate(hostButton, panelRect);
        configureButton.name = "Configure Host Button";
        configureButton.Button.onClick.AddListener(() =>
        {
            configuring = true;
            Refresh();
            SelectDefault();
        });
        panelRect.Find("Subtitle").GetComponent<LocalizedLabel>().SetKey("front.help");
        PositionAction(configureButton, 170);
        PositionAction(joinCodeButton, 262);
        PositionAction(inviteButton, 354);
        hostButton.Button.onClick.AddListener(() => RunRequest(() => flow.HostOnlineLobbyAsync(isPublicRoom)));
        mapSelectionButton.Button.onClick.AddListener(() => Navigator.OpenMapSelection(this, mapSelectionButton.Button, flow));
        visibilityButton.Button.onClick.AddListener(() =>
        {
            if (IsPending) return;
            isPublicRoom = !isPublicRoom;
            Refresh();
        });
        joinCodeButton.Button.onClick.AddListener(() => Navigator.OpenJoinCode(this, joinCodeButton.Button));
        inviteButton.Button.onClick.AddListener(() => RunRequest(() => flow.JoinOnlineLobbyAsync(null, fromInvite: true)));
        backButton.Button.onClick.AddListener(OnCancel);
    }

    private static void PositionAction(PixelButton action, float y)
    {
        ((RectTransform)action.transform).anchoredPosition = new Vector2(0, -y);
    }

    internal void SetEntryNotice(bool display)
    {
        showNotice = display;
        if (!IsVisible || !display) return;
        previousMessageVersion = null;
        Refresh();
    }

    protected override void OnShow()
    {
        configuring = false;
        flow = QuantumGameFlow.Instance;
        previousMessageVersion = showNotice || flow.HasSteamInvite ? null : flow.MessageVersion;
        showNotice = false;
        flow.Changed += Refresh;
        GameLanguage.Changed += OnLanguageChanged;
        MapCompletionProgress.Changed += Refresh;
        Refresh();
    }

    protected override void OnHide()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        MapCompletionProgress.Changed -= Refresh;
        if (flow == null) return;
        flow.Changed -= Refresh;
        if (flow.Lobby == null) CancelOwnedRequest();
        ownsRequest = false;
    }

    protected override void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        MapCompletionProgress.Changed -= Refresh;
        if (flow != null) flow.Changed -= Refresh;
        base.OnDisable();
    }

    internal void SetJoinCodeOpen(bool open) => entryPanel.alpha = open ? 0f : 1f;
    internal void SetMapPickerOpen(bool open) => entryPanel.alpha = open ? 0f : 1f;

    internal void SubmitCode() => RunRequest(() => flow.JoinOnlineLobbyAsync(DraftCode));

    private async void RunRequest(Func<Task> begin)
    {
        if (!IsVisible || flow == null || IsPending || flow.Lobby != null) return;
        ownsRequest = true;
        previousMessageVersion = null;
        try { await begin(); }
        catch (Exception error)
        {
            Debug.LogWarning($"온라인 요청 실패: {error}", this);
            if (this != null && IsVisible && ownsRequest) flow.ReportLobby("연결에 실패했습니다. 다시 시도하세요.");
        }
    }

    protected override void OnCancel()
    {
        if (CancelOwnedRequest()) return;
        if (!configuring) { NavigateBack(); return; }
        configuring = false;
        Refresh();
        SelectDefault();
    }

    internal bool CancelOwnedRequest()
    {
        if (!ownsRequest || !IsPending) return false;
        ownsRequest = false;
        flow.CancelOnlineEntryRequest();
        return true;
    }

    public override void SelectDefault()
    {
        if (Navigator.IsModalOpen) return;
        UIInputModeController.RequestSelection(IsPending ? backButton.gameObject :
            !configuring ? configureButton.gameObject : hostButton.Button.IsInteractable() ? hostButton.gameObject : mapSelectionButton.gameObject);
    }

    private string CreatableMessage()
    {
        if (!isPublicRoom) return "코드 전용 방은 완료 여부와 관계없이 만들 수 있습니다.";
        return flow.IsCompletionRequiredForPublicRoom
            ? "현재 버전 완료 · 공개방을 만들 수 있습니다."
            : "공식 맵은 완료 여부와 관계없이 공개방을 만들 수 있습니다.";
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale) => Refresh();

    private void Refresh()
    {
        title.text = GameLanguage.Source(QuantumGameFlow.UseDevelopmentLobby ? "개발 온라인 플레이" : "온라인 플레이");
        bool pending = IsPending;
        if (!pending) ownsRequest = false;
        panelRect.Find("Subtitle").gameObject.SetActive(!configuring);
        configureButton.gameObject.SetActive(!configuring);
        configureButton.Text = GameLanguage.Get("front.create");
        configureButton.Button.interactable = !pending;
        joinCodeButton.gameObject.SetActive(!configuring);
        hostButton.gameObject.SetActive(configuring);
        mapSelectionButton.gameObject.SetActive(configuring);
        visibilityButton.gameObject.SetActive(configuring);
        creationInfo.gameObject.SetActive(configuring);
        if (configuring) title.text = configureButton.Text;
        var eligibility = flow.RoomCreationEligibility(isPublicRoom);
        hostButton.Button.interactable = !pending && eligibility.CanCreate;
        joinCodeButton.Button.interactable = mapSelectionButton.Button.interactable = visibilityButton.Button.interactable = !pending;
        mapSelectionButton.Text = GameLanguage.Source("맵 선택: {0}", flow.LocalizedSelectedMapName);
        visibilityButton.Text = GameLanguage.Source(isPublicRoom ? "공개 범위: 공개 방" : "공개 범위: 코드 전용 방");
        creationInfo.text = GameLanguage.Source(eligibility.CanCreate
            ? CreatableMessage()
            : QuantumRoomCreationSelection.BlockMessage(eligibility.BlockReason));
        creationInfo.color = eligibility.CanCreate ? SoftInkColor : WarningColor;
        bool hasInvite = !configuring && flow.HasSteamInvite;
        inviteButton.gameObject.SetActive(hasInvite);
        inviteButton.Button.interactable = !pending;
        backButton.Text = ownsRequest && pending ? GameLanguage.Source("취소") : GameLanguage.Source("뒤로");
        string message = StatusMessage;
        status.text = message;
        float panelHeight = basePanelHeight - (configuring ? 92 : 216);
        if (hasInvite) panelHeight += ((RectTransform)inviteButton.transform).rect.height + ActionGap;
        if (!string.IsNullOrEmpty(message)) panelHeight += status.rectTransform.rect.height + StatusGap;
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
        status.color = !pending && !string.IsNullOrEmpty(message) ? WarningColor : SoftInkColor;

        var first = configuring ? mapSelectionButton.Button : configureButton.Button;
        var last = configuring ? (hostButton.Button.interactable ? hostButton.Button : visibilityButton.Button)
            : hasInvite ? inviteButton.Button : joinCodeButton.Button;
        SetVertical(configureButton.Button, backButton.Button, joinCodeButton.Button);
        SetVertical(joinCodeButton.Button, configureButton.Button, hasInvite ? inviteButton.Button : backButton.Button);
        SetVertical(inviteButton.Button, joinCodeButton.Button, backButton.Button);
        SetVertical(mapSelectionButton.Button, backButton.Button, visibilityButton.Button);
        SetVertical(visibilityButton.Button, mapSelectionButton.Button,
            hostButton.Button.interactable ? hostButton.Button : backButton.Button);
        SetVertical(hostButton.Button, visibilityButton.Button, backButton.Button);
        SetVertical(backButton.Button, pending ? null : last, pending ? null : first);
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == null || !selected.activeInHierarchy ||
            selected.TryGetComponent<Selectable>(out var button) && !button.IsInteractable())
            SelectDefault();
    }

    private static void SetVertical(Selectable button, Selectable up, Selectable down)
    {
        button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
    }
}
