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

    private QuantumGameFlow flow;
    private int? previousMessageVersion;
    private bool showNotice;
    private bool ownsRequest;
    private RectTransform panelRect;
    private float basePanelHeight;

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
        hostButton.Button.onClick.AddListener(() => RunRequest(() => flow.HostOnlineLobbyAsync()));
        joinCodeButton.Button.onClick.AddListener(() => Navigator.OpenJoinCode(this, joinCodeButton.Button));
        inviteButton.Button.onClick.AddListener(() => RunRequest(() => flow.JoinOnlineLobbyAsync(null, fromInvite: true)));
        backButton.Button.onClick.AddListener(OnCancel);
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
        flow = QuantumGameFlow.Instance;
        previousMessageVersion = showNotice || flow.HasSteamInvite ? null : flow.MessageVersion;
        showNotice = false;
        flow.Changed += Refresh;
        GameLanguage.Changed += OnLanguageChanged;
        Refresh();
    }

    protected override void OnHide()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        if (flow == null) return;
        flow.Changed -= Refresh;
        if (flow.Lobby == null) CancelOwnedRequest();
        ownsRequest = false;
    }

    protected override void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        if (flow != null) flow.Changed -= Refresh;
        base.OnDisable();
    }

    internal void SetJoinCodeOpen(bool open) => entryPanel.alpha = open ? 0f : 1f;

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
        if (!CancelOwnedRequest()) NavigateBack();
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
        UIInputModeController.RequestSelection(IsPending ? backButton.gameObject : hostButton.gameObject);
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale) => Refresh();

    private void Refresh()
    {
        title.text = GameLanguage.Source(QuantumGameFlow.UseDevelopmentLobby ? "개발 온라인 플레이" : "온라인 플레이");
        bool pending = IsPending;
        if (!pending) ownsRequest = false;
        hostButton.Button.interactable = joinCodeButton.Button.interactable = !pending;
        bool hasInvite = flow.HasSteamInvite;
        inviteButton.gameObject.SetActive(hasInvite);
        inviteButton.Button.interactable = !pending;
        backButton.Text = ownsRequest && pending ? GameLanguage.Source("취소") : GameLanguage.Source("뒤로");
        string message = StatusMessage;
        status.text = message;
        float panelHeight = basePanelHeight;
        if (hasInvite) panelHeight += ((RectTransform)inviteButton.transform).rect.height + ActionGap;
        if (!string.IsNullOrEmpty(message)) panelHeight += status.rectTransform.rect.height + StatusGap;
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
        status.color = !pending && !string.IsNullOrEmpty(message) ? WarningColor : SoftInkColor;

        SetVertical(hostButton.Button, backButton.Button, joinCodeButton.Button);
        SetVertical(joinCodeButton.Button, hostButton.Button, hasInvite ? inviteButton.Button : backButton.Button);
        SetVertical(inviteButton.Button, joinCodeButton.Button, backButton.Button);
        SetVertical(backButton.Button, pending ? null : hasInvite ? inviteButton.Button : joinCodeButton.Button,
            pending ? null : hostButton.Button);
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
