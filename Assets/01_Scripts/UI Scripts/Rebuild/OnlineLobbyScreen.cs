using System;
using FlipFriends.Network;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class OnlineLobbyScreen : NavigableScreen
{
    private static readonly Color32 StartActiveLabelColor = new(7, 53, 56, 255);
    private static readonly Color32 StartDisabledLabelColor = new(196, 208, 204, 220);
    private const float StatusLeftDefault = 240f;
    private const float StatusLeftWithMode = 460f;
    private const float StatusRightHost = 684f;
    private const float StatusRightGuest = 264f;
    private const float StatusHalfHeight = 42f;

    [SerializeField] private QuantumWaitingRoomView waitingRoomView;
    [SerializeField] private TMP_Text roomCode;
    [SerializeField] private GameObject developmentBadge;
    [SerializeField] private TMP_Text status;
    [SerializeField] private PixelButton selectMap;
    [SerializeField] private PixelButton ready;
    [SerializeField] private PixelButton start;
    [SerializeField] private PixelButton copy;
    [SerializeField] private PixelButton invite;
    [SerializeField] private PixelButton leave;
    [SerializeField] private PixelButton mode;

    private PixelButton[] controls;
    private QuantumGameFlow flow;
    private InputManager input;
    private EventSystem navigationSystem;
    private bool previousNavigationEvents;
    private bool isMenuMode;
    private string menuBindingHint;
    private int lastCancelFrame = -1;
    private float copiedUntil;

    protected override void Awake()
    {
        base.Awake();
        controls = new[] { leave, mode, copy, invite, selectMap, ready, start };
        selectMap.Button.onClick.AddListener(() => UseMenu(selectMap, _ => Navigator.OpenMapSelection(this, selectMap.Button, flow)));
        ready.Button.onClick.AddListener(() => UseMenu(ready, lobby => lobby.ToggleReady()));
        start.Button.onClick.AddListener(() => UseMenu(start, lobby => lobby.Start()));
        copy.Button.onClick.AddListener(() => UseMenu(copy, CopyCode));
        invite.Button.onClick.AddListener(() => UseMenu(invite, lobby => lobby.Invite()));
        leave.Button.onClick.AddListener(OnLeaveClicked);
        mode.Button.onClick.AddListener(ToggleMode);
    }

    protected override void OnShow()
    {
        flow = QuantumGameFlow.Instance;
        flow.Changed += Refresh;
        GameLanguage.Changed += OnLanguageChanged;
        input = InputManager.instance;
        waitingRoomView.SetLocalColor(PlayerColorPalette.ReadSavedColor());
        menuBindingHint = input?.GetMenuBindingHint();
        if (input != null) input.OnMenuEvent += HandleMenuInput;
        Refresh();
    }

    protected override void OnHide() => StopViewing();

    protected override void OnDisable()
    {
        StopViewing();
        base.OnDisable();
    }

    private void StopViewing()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        if (input != null) input.OnMenuEvent -= HandleMenuInput;
        input = null;
        if (flow != null)
        {
            flow.Changed -= Refresh;
            flow.WaitingSession?.SetWaitingInput(false);
            flow = null;
        }
        if (navigationSystem != null) navigationSystem.sendNavigationEvents = previousNavigationEvents;
        navigationSystem = null;
        isMenuMode = false;
        copiedUntil = 0;
    }

    private void HandleMenuInput()
    {
        if (IsVisible && !Navigator.TryCancelModalInput()) OnCancel();
    }

    protected override void OnCancel()
    {
        if (flow?.Lobby is not { } lobby || lastCancelFrame == Time.frameCount) return;
        lastCancelFrame = Time.frameCount;
        if (lobby.HasStartAttempt) CancelStart();
        else ToggleMode();
    }

    private void ToggleMode()
    {
        if (flow?.Lobby is not { HasStartAttempt: false } || Navigator.IsModalOpen) return;
        isMenuMode = !isMenuMode;
        Refresh();
    }

    private void UseMenu(PixelButton button, Action<QuantumLobby> action)
    {
        if (flow?.Lobby is not { } lobby || !button.Button.IsInteractable() || Navigator.IsModalOpen) return;
        isMenuMode = true;
        ApplyInputMode(lobby);
        action(lobby);
        if (IsVisible) Refresh();
    }

    private void CopyCode(QuantumLobby lobby)
    {
        GUIUtility.systemCopyBuffer = lobby.Code;
        copiedUntil = Time.unscaledTime + 1.5f;
    }

    private void OnLeaveClicked()
    {
        if (flow?.Lobby is not { } lobby || !leave.Button.IsInteractable()) return;
        if (lobby.HasStartAttempt)
        {
            CancelStart();
            return;
        }
        UseMenu(leave, room => Navigator.OpenLeaveRoom(this, leave.Button,
            () => IsVisible && flow?.Lobby == room && !room.HasStartAttempt,
            () => room.Leave("로비를 나갔습니다.")));
    }

    private async void CancelStart()
    {
        if (flow == null || flow.State == QuantumGameState.Stopping) return;
        try { await flow.ReturnAsync("로비 시작을 취소했습니다."); }
        catch (Exception error) { Debug.LogException(error, this); }
    }

    private void ApplyInputMode(QuantumLobby lobby)
    {
        bool isNavigating = isMenuMode || lobby.HasStartAttempt;
        if (navigationSystem == null && EventSystem.current != null)
        {
            navigationSystem = EventSystem.current;
            previousNavigationEvents = navigationSystem.sendNavigationEvents;
        }
        if (navigationSystem != null)
        {
            navigationSystem.sendNavigationEvents = isNavigating && previousNavigationEvents;
            if (!isNavigating && navigationSystem.currentSelectedGameObject != null)
                navigationSystem.SetSelectedGameObject(null);
        }
        flow.WaitingSession?.SetWaitingInput(!isNavigating && !Navigator.IsModalOpen && !lobby.IsLocked);
    }

    private void Update()
    {
        if (flow?.Lobby is not { } lobby) return;
        ApplyInputMode(lobby);
        if (copiedUntil <= 0 || Time.unscaledTime < copiedUntil) return;
        copiedUntil = 0;
        copy.Text = GameLanguage.Source("코드 복사");
    }

    private void LateUpdate()
    {
        // Quantum의 예측 프레임 계산이 끝난 뒤 슬라임을 그린다.
        if (flow?.Lobby is not { } lobby) return;
        waitingRoomView.UpdateLayout();
        waitingRoomView.Draw(flow.WaitingSession, lobby,
            lobby.HasStartAttempt ? GameLanguage.Source("게임으로 이동 중…") : GameLanguage.Source(flow.WaitingMessage));
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale) => Refresh();

    private void Refresh()
    {
        Navigator.ValidateMapSelection();
        Navigator.ValidateLeaveRoom();
        if (flow?.Lobby is not { } lobby) return;
        ApplyInputMode(lobby);
        bool starting = lobby.HasStartAttempt;
        bool showModeButton = !starting && isMenuMode;
        selectMap.gameObject.SetActive(lobby.IsOwner && !starting);
        start.gameObject.SetActive(lobby.IsOwner && !starting);
        ready.gameObject.SetActive(!starting);
        copy.gameObject.SetActive(!starting);
        invite.gameObject.SetActive(lobby.CanInvite && !starting);
        mode.gameObject.SetActive(showModeButton);
        selectMap.Button.interactable = flow.CanChooseMap;
        selectMap.Text = GameLanguage.Source(lobby.IsPublicRoom ? "공개방 맵 고정" : "맵 선택");
        ready.Button.interactable = lobby.MapName != null && !lobby.IsLocked;
        start.Button.interactable = lobby.CanStart;
        copy.Button.interactable = !string.IsNullOrEmpty(lobby.Code);
        invite.Button.interactable = !lobby.IsLocked;
        leave.Button.interactable = flow.State != QuantumGameState.Stopping;
        selectMap.SetHighlighted(lobby.IsOwner && lobby.MapName == null && !lobby.IsLocked);
        ready.Text = lobby.IsReady ? GameLanguage.Source("준비 완료") : lobby.WasReadinessResetByMapSelection ? GameLanguage.Source("다시 준비") : GameLanguage.Source("준비");
        ready.SetHighlighted(lobby.IsReady);
        start.Label.color = lobby.CanStart ? StartActiveLabelColor : StartDisabledLabelColor;
        developmentBadge.SetActive(lobby.IsDevelopment);
        copy.Text = copiedUntil > Time.unscaledTime ? GameLanguage.Source("복사됨") : GameLanguage.Source("코드 복사");
        leave.Text = starting ? GameLanguage.Source("시작 취소") : GameLanguage.Source("나가기");
        mode.Text = GameLanguage.Source("캐릭터 조작");
        roomCode.text = GameLanguage.Source("방 코드  {0}", lobby.Code ?? GameLanguage.Source("발급 중…"));
        status.text = StatusMessage(lobby);
        ApplyStatusLayout(showModeButton, lobby.IsOwner && !starting, starting);
        waitingRoomView.RefreshMap(flow.LocalizedLobbyMapName, lobby.Preview, flow.LobbyScreenshot);
        WireNavigation();
        SelectDefault();
    }

    // 좌측 이탈·모드 버튼과 우측 진행 버튼 사이에 상태 안내가 겹치지 않도록 가로 영역을 맞춘다.
    private void ApplyStatusLayout(bool showModeButton, bool hasHostActions, bool starting)
    {
        var rect = status.rectTransform;
        float left = showModeButton ? StatusLeftWithMode : StatusLeftDefault;
        float right = starting ? 36f : hasHostActions ? StatusRightHost : StatusRightGuest;
        rect.offsetMin = new Vector2(left, -StatusHalfHeight);
        rect.offsetMax = new Vector2(-right, StatusHalfHeight);
    }

    private string StatusMessage(QuantumLobby lobby)
    {
        if (flow.State is QuantumGameState.Failed or QuantumGameState.Stopping || lobby.HasStartAttempt) return flow.LocalizedMessage;
        string instruction = lobby.IsOwner ? lobby.StartBlockReason ?? GameLanguage.Source("모두 준비했어요.") :
            lobby.MapName == null ? GameLanguage.Source("방장이 맵을 고르는 중이에요.") :
            lobby.IsReady ? GameLanguage.Source("방장이 시작하기를 기다려요.") : GameLanguage.Source("맵을 확인하고 준비하세요.");
        string inputMode = isMenuMode
            ? GameLanguage.Source("메뉴 조작 중 · {0}로 캐릭터 조작", menuBindingHint)
            : GameLanguage.Source("캐릭터 조작 중 · {0}로 메뉴 열기", GameLanguage.Source(menuBindingHint ?? "메뉴 키"));
        string guidance = instruction + "\n" + inputMode;
        return string.IsNullOrEmpty(lobby.Notice) ? guidance : GameLanguage.Source(lobby.Notice) + "\n" + guidance;
    }

    private void WireNavigation()
    {
        Button first = null;
        Button previous = null;
        foreach (var control in controls)
        {
            var button = control.Button;
            if (!button.IsActive() || !button.interactable) continue;
            first ??= button;
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = previous };
            if (previous != null) SetRight(previous, button);
            previous = button;
        }
        if (first == null || first == previous) return;
        var firstNav = first.navigation;
        firstNav.selectOnLeft = previous;
        first.navigation = firstNav;
        SetRight(previous, first);
    }

    private static void SetRight(Button button, Button right)
    {
        var navigation = button.navigation;
        navigation.selectOnRight = right;
        button.navigation = navigation;
    }

    public override void SelectDefault()
    {
        if (flow?.Lobby is not { } lobby || !(isMenuMode || lobby.HasStartAttempt) || Navigator.IsModalOpen) return;
        var selected = EventSystem.current?.currentSelectedGameObject;
        foreach (var control in controls)
        {
            if (control.gameObject == selected && control.Button.IsActive() && control.Button.IsInteractable()) return;
        }
        // 메뉴 진입 시 이탈 버튼 대신 현재 단계의 핵심 진행 버튼에 기본 포커스를 둔다.
        var preferred = lobby.HasStartAttempt
            ? new[] { leave }
            : lobby.IsOwner && lobby.MapName == null
                ? new[] { selectMap, copy, invite, mode, leave }
                : lobby.CanStart
                    ? new[] { start, ready, selectMap, copy, invite, mode, leave }
                    : new[] { ready, selectMap, start, copy, invite, mode, leave };
        foreach (var control in preferred)
        {
            if (!control.Button.IsActive() || !control.Button.IsInteractable()) continue;
            UIInputModeController.RequestSelection(control.gameObject);
            return;
        }
    }
}
