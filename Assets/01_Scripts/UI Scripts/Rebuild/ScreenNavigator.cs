using System;
using System.Collections.Generic;
using FlipFriends.Network;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ScreenNavigator : MonoBehaviour
{
    private const string OnlineLobbyScreenId = "online-lobby";
    private const string OfflineSetupScreenId = "offline-setup";
    private const string OnlineEntryScreenId = "online-entry";
    [SerializeField] private UIScreen initialScreen;
    [SerializeField] private List<UIScreen> screens = new();
    [SerializeField] private bool autoDiscoverScreens = true;
    [SerializeField] private MapSelectionDialog mapSelectionDialog;
    [SerializeField] private JoinCodeDialog joinCodeDialog;
    [SerializeField] private LeaveRoomDialog leaveRoomDialog;

    private readonly Dictionary<string, UIScreen> screenLookup = new();
    // 화면과 함께 떠날 때의 선택을 기억해 두어, 뒤로 오면 들어갔던 버튼에 포커스가 돌아온다.
    private readonly Stack<(UIScreen screen, GameObject selected)> history = new();
    private CanvasGroup modalBackground;
    private Selectable modalOpener;
    private Action hideModal;
    private Action cancelModal;
    private bool wasBackgroundInteractable;
    private bool didBackgroundBlockRaycasts;
    private int modalCancelFrame = -1;

    public UIScreen CurrentScreen { get; private set; }
    internal bool IsModalOpen => modalBackground != null;

    internal void OpenMapSelection(UIScreen owner, Selectable opener, QuantumGameFlow flow)
    {
        if (!flow.CanChooseMap || mapSelectionDialog == null) return;
        var offline = owner as OfflineSetupScreen;
        var online = owner as OnlineEntryScreen;
        if (!BeginModal(owner, opener, () =>
        {
            mapSelectionDialog.Hide();
            offline?.SetMapPickerOpen(false);
            online?.SetMapPickerOpen(false);
        }, () => CloseModal(true))) return;
        offline?.SetMapPickerOpen(true);
        online?.SetMapPickerOpen(true);
        mapSelectionDialog.Show(flow, CloseModal, online != null);
    }

    internal void OpenJoinCode(OnlineEntryScreen owner, Selectable opener)
    {
        if (joinCodeDialog == null || !BeginModal(owner, opener, () =>
        {
            joinCodeDialog.Hide();
            owner.SetJoinCodeOpen(false);
        }, joinCodeDialog.Cancel)) return;
        owner.SetJoinCodeOpen(true);
        joinCodeDialog.Show(owner, CloseModal);
    }

    internal void OpenLeaveRoom(OnlineLobbyScreen owner, Selectable opener, Func<bool> canRemainOpen, Action leave)
    {
        if (leaveRoomDialog == null || !BeginModal(owner, opener, leaveRoomDialog.Hide, leaveRoomDialog.Cancel)) return;
        leaveRoomDialog.Show(canRemainOpen, leave, CloseModal);
    }

    internal void ValidateLeaveRoom()
    {
        if (IsModalOpen && leaveRoomDialog != null && leaveRoomDialog.isActiveAndEnabled && !leaveRoomDialog.CanRemainOpen)
            CloseModal(false);
    }

    internal SettingsDialog OpenSettingsDialog(Selectable opener, Action onClosed)
    {
        SettingsDialog dialog = null;
        if (CurrentScreen == null || !BeginModal(CurrentScreen, opener, () =>
            {
                if (dialog != null) Destroy(dialog.gameObject);
                onClosed?.Invoke();
            }, () => CloseModal(true))) return null;
        dialog = new GameObject("Settings Dialog", typeof(RectTransform), typeof(SettingsDialog)).GetComponent<SettingsDialog>();
        dialog.transform.SetParent(mapSelectionDialog.transform.parent, false);
        Sprite panelSprite = mapSelectionDialog.transform.childCount > 0
            ? mapSelectionDialog.transform.GetChild(0).GetComponent<Image>()?.sprite
            : null;
        dialog.Initialize(mapSelectionDialog.OptionTemplate, panelSprite, () => CloseModal(true));
        return dialog;
    }

    private bool BeginModal(UIScreen owner, Selectable opener, Action hide, Action cancel)
    {
        if (IsModalOpen || CurrentScreen != owner || !opener.IsInteractable()) return false;
        if (!owner.TryGetComponent(out CanvasGroup background))
        {
            Debug.LogError("모달 아래 화면에 CanvasGroup이 연결되지 않았습니다.", this);
            return false;
        }

        modalBackground = background;
        modalOpener = opener;
        hideModal = hide;
        cancelModal = cancel;
        wasBackgroundInteractable = background.interactable;
        didBackgroundBlockRaycasts = background.blocksRaycasts;
        background.interactable = false;
        background.blocksRaycasts = false;
        EventSystem.current?.SetSelectedGameObject(null);
        return true;
    }

    internal void ValidateMapSelection()
    {
        if (IsModalOpen && mapSelectionDialog != null && mapSelectionDialog.isActiveAndEnabled && !mapSelectionDialog.CanRemainOpen)
            CloseModal(false);
    }

    private void CloseModal(bool restoreFocus)
    {
        if (!IsModalOpen) return;
        EventSystem.current?.SetSelectedGameObject(null);
        hideModal();
        hideModal = cancelModal = null;
        modalBackground.interactable = wasBackgroundInteractable;
        modalBackground.blocksRaycasts = didBackgroundBlockRaycasts;
        modalBackground = null;
        if (restoreFocus && modalOpener != null && modalOpener.IsActive() && modalOpener.IsInteractable())
            UIInputModeController.RequestSelection(modalOpener.gameObject);
        modalOpener = null;
    }

    internal bool TryCancelModalInput()
    {
        if (modalCancelFrame == Time.frameCount) return true;
        if (!IsModalOpen) return false;
        modalCancelFrame = Time.frameCount;
        cancelModal();
        return true;
    }

    public void OpenOfflineSetup() => OpenOfflineSetup(true);

    internal void OpenOfflineSetup(bool rememberCurrent)
    {
        if (screenLookup.TryGetValue(OfflineSetupScreenId, out var offlineScreen) && offlineScreen != null)
        {
            if (!rememberCurrent) ClearHistory();
            Open(offlineScreen, rememberCurrent);
            return;
        }
        Debug.LogError("Main에 오프라인 준비 화면이 연결되지 않았습니다.", this);
    }

    public void OpenOnlineEntry() => OpenOnlineEntry(true);

    internal bool OpenOnlineEntry(bool rememberCurrent, bool showNotice = false)
    {
        if (!screenLookup.TryGetValue(OnlineEntryScreenId, out var screen) || screen is not OnlineEntryScreen entry)
        {
            Debug.LogError("Main에 온라인 입장 화면이 연결되지 않았습니다.", this);
            return false;
        }
        if (!rememberCurrent) ClearHistory();
        entry.SetEntryNotice(showNotice);
        if (CurrentScreen != entry) Open(entry, rememberCurrent);
        return true;
    }

    internal bool OpenOnlineLobby()
    {
        if (!screenLookup.TryGetValue(OnlineLobbyScreenId, out var screen) || screen is not OnlineLobbyScreen)
        {
            Debug.LogError("Main에 대기실 화면이 연결되지 않았습니다.", this);
            return false;
        }
        ClearHistory();
        if (CurrentScreen != screen) Open(screen, false);
        return true;
    }

    internal bool OpenPendingOnlineScreen(QuantumGameFlow flow)
    {
        if (flow == null || !flow.HasPendingOnlineScreen) return false;
        bool opened = flow.Lobby != null
            ? OpenOnlineLobby()
            : OpenOnlineEntry(rememberCurrent: false, showNotice: true);
        if (opened) flow.AcknowledgeOnlineScreen();
        return opened;
    }

    private void Awake()
    {
        ResponsiveLayoutController.Attach(initialScreen != null ? initialScreen.transform : transform, 1600);
        RebuildLookup();
        HideAllScreens();
    }

    private void Start()
    {
        // Main 로드 완료 콜백이 Start보다 먼저 대기실을 열 수 있다.
        if (CurrentScreen != null) return;
        if (OpenPendingOnlineScreen(QuantumGameFlow.Instance)) return;
        if (initialScreen != null)
        {
            Open(initialScreen, false);
        }
    }

    public void Open(string screenId, bool rememberCurrent = true)
    {
        if (screenId == OnlineEntryScreenId)
        {
            OpenOnlineEntry(rememberCurrent);
            return;
        }

        if (string.IsNullOrWhiteSpace(screenId))
        {
            Debug.LogWarning("ScreenNavigator.Open called with an empty screen id.", this);
            return;
        }

        if (!screenLookup.TryGetValue(screenId, out UIScreen targetScreen) || targetScreen == null)
        {
            Debug.LogWarning($"ScreenNavigator could not find screen '{screenId}'.", this);
            return;
        }

        Open(targetScreen, rememberCurrent);
    }

    public void Open(UIScreen targetScreen, bool rememberCurrent = true)
    {
        if (targetScreen == null)
        {
            Debug.LogWarning("ScreenNavigator.Open called with a null screen.", this);
            return;
        }

        CloseModal(false);
        if (CurrentScreen == targetScreen)
        {
            targetScreen.SelectDefault();
            return;
        }

        if (CurrentScreen != null)
        {
            if (rememberCurrent)
            {
                history.Push((CurrentScreen, EventSystem.current?.currentSelectedGameObject));
            }

            CurrentScreen.Hide();
        }

        CurrentScreen = targetScreen;
        CurrentScreen.Show();
    }

    public bool Back()
    {
        if (TryCancelModalInput()) return true;
        while (history.Count > 0)
        {
            var (previousScreen, previousSelection) = history.Pop();

            if (previousScreen == null)
            {
                continue;
            }

            Open(previousScreen, false);
            if (previousSelection != null && previousSelection.activeInHierarchy &&
                previousSelection.transform.IsChildOf(previousScreen.transform) &&
                previousSelection.TryGetComponent(out Selectable selectable) && selectable.IsInteractable())
                UIInputModeController.RequestSelection(previousSelection);
            return true;
        }

        return false;
    }

    public void ClearHistory()
    {
        history.Clear();
    }

    public void Register(UIScreen screen)
    {
        if (screen == null)
        {
            return;
        }

        if (!screens.Contains(screen))
        {
            screens.Add(screen);
        }

        AddToLookup(screen);
    }

    private void RebuildLookup()
    {
        screenLookup.Clear();

        for (int i = screens.Count - 1; i >= 0; i--)
        {
            if (screens[i] == null)
            {
                screens.RemoveAt(i);
            }
        }

        if (autoDiscoverScreens)
        {
            UIScreen[] discoveredScreens = UnityEngine.Object.FindObjectsByType<UIScreen>(FindObjectsInactive.Include);

            foreach (UIScreen screen in discoveredScreens)
            {
                if (screen == null || screens.Contains(screen))
                {
                    continue;
                }

                screens.Add(screen);
            }
        }

        foreach (UIScreen screen in screens)
        {
            AddToLookup(screen);
        }
    }

    private void AddToLookup(UIScreen screen)
    {
        if (screen == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(screen.ScreenId))
        {
            Debug.LogWarning($"UIScreen on '{screen.name}' is missing a screen id.", screen);
            return;
        }

        if (screenLookup.ContainsKey(screen.ScreenId))
        {
            Debug.LogWarning($"Duplicate UIScreen id '{screen.ScreenId}' found on '{screen.name}'.", screen);
            return;
        }

        screenLookup.Add(screen.ScreenId, screen);
    }

    private void HideAllScreens()
    {
        foreach (UIScreen screen in screens)
        {
            if (screen == null)
            {
                continue;
            }

            screen.HideImmediate();
        }

        CurrentScreen = null;
        history.Clear();
    }
}
