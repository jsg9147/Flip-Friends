using System;
using FlipFriends.Network;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class JoinCodeDialog : MonoBehaviour
{
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 WarningColor = new(166, 43, 51, 255);

    [SerializeField] private TMP_InputField codeField;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private TMP_Text status;
    [SerializeField] private PixelButton pasteButton;
    [SerializeField] private PixelButton joinButton;
    [SerializeField] private PixelButton cancelButton;

    private OnlineEntryScreen owner;
    private QuantumGameFlow flow;
    private Action<bool> close;

    private void Awake()
    {
        codeField.onValueChanged.AddListener(value =>
        {
            if (owner == null) return;
            owner.DraftCode = value;
            UpdateJoinButton();
        });
        codeField.onSubmit.AddListener(_ => Submit());
        pasteButton.Button.onClick.AddListener(Paste);
        joinButton.Button.onClick.AddListener(Submit);
        cancelButton.Button.onClick.AddListener(Cancel);
    }

    internal void Show(OnlineEntryScreen entry, Action<bool> onClose)
    {
        owner = entry;
        close = onClose;
        flow = QuantumGameFlow.Instance;
        gameObject.SetActive(true);
        codeField.SetTextWithoutNotify(owner.DraftCode);
        flow.Changed += Refresh;
        GameLanguage.Changed += OnLanguageChanged;
        Refresh();
        UIInputModeController.RequestSelection(codeField.gameObject);
    }

    internal void Hide()
    {
        codeField.DeactivateInputField();
        gameObject.SetActive(false);
        owner = null;
        close = null;
    }

    private void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        if (flow != null) flow.Changed -= Refresh;
        flow = null;
    }

    internal void Cancel()
    {
        owner?.CancelOwnedRequest();
        close?.Invoke(true);
    }

    private void Paste()
    {
        if (owner == null || owner.IsPending) return;
        codeField.text = GUIUtility.systemCopyBuffer.Trim();
        // 패드는 붙여넣기가 유일한 입력 수단이라, 코드가 들어오면 바로 참가를 누를 수 있게 한다.
        var next = joinButton.Button.IsInteractable() ? joinButton.gameObject : codeField.gameObject;
        UIInputModeController.RequestSelection(next);
    }

    private void Submit()
    {
        if (owner == null || !joinButton.Button.IsInteractable() || string.IsNullOrWhiteSpace(codeField.text)) return;
        owner.SubmitCode();
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale) => Refresh();

    private void Refresh()
    {
        hint.text = QuantumGameFlow.UseDevelopmentLobby ? GameLanguage.Source("DEV-ASIA-로 시작하는 방 코드를 입력하세요.") :
            GameLanguage.Source("친구가 보낸 방 코드를 입력하세요.");
        bool pending = owner.IsPending;
        codeField.interactable = pasteButton.Button.interactable = !pending;
        UpdateJoinButton();
        string message = owner.StatusMessage;
        status.text = message;
        status.color = !pending && !string.IsNullOrEmpty(message) ? WarningColor : SoftInkColor;
        if (pending) UIInputModeController.RequestSelection(cancelButton.gameObject);
        else if (EventSystem.current?.currentSelectedGameObject == cancelButton.gameObject)
            UIInputModeController.RequestSelection(codeField.gameObject);
    }

    private void UpdateJoinButton()
    {
        var join = joinButton.Button;
        var paste = pasteButton.Button;
        var cancel = cancelButton.Button;
        join.interactable = !owner.IsPending && !string.IsNullOrWhiteSpace(codeField.text);
        SetNavigation(codeField, right: paste, down: cancel);
        SetNavigation(paste, left: codeField, down: join.interactable ? join : cancel);
        SetNavigation(cancel, right: join.interactable ? join : null, up: owner.IsPending ? null : codeField);
        SetNavigation(join, left: cancel, up: paste);
    }

    private static void SetNavigation(Selectable button, Selectable left = null, Selectable right = null,
        Selectable up = null, Selectable down = null)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right,
            selectOnUp = up, selectOnDown = down,
        };
    }
}
