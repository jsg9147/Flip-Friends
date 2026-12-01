using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class LeaveRoomDialog : MonoBehaviour
{
    [SerializeField] private PixelButton stayButton;
    [SerializeField] private PixelButton leaveButton;
    private Action<bool> close;
    private Func<bool> canRemainOpen;
    private Action leaveRoom;

    internal bool CanRemainOpen => canRemainOpen?.Invoke() == true;

    private void Awake()
    {
        stayButton.Button.onClick.AddListener(Cancel);
        leaveButton.Button.onClick.AddListener(Confirm);
        stayButton.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = leaveButton.Button };
        leaveButton.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = stayButton.Button };
    }

    internal void Show(Func<bool> canStay, Action leave, Action<bool> onClose)
    {
        close = onClose;
        canRemainOpen = canStay;
        leaveRoom = leave;
        gameObject.SetActive(true);
        UIInputModeController.RequestSelection(stayButton.gameObject);
    }

    internal void Hide()
    {
        gameObject.SetActive(false);
        close = null;
        canRemainOpen = null;
        leaveRoom = null;
    }

    internal void Cancel() => close?.Invoke(true);

    private void Confirm()
    {
        if (!CanRemainOpen) return;
        var leave = leaveRoom;
        close?.Invoke(false);
        leave?.Invoke();
    }
}
