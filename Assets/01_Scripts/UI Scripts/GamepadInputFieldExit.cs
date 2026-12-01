using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 편집 중인 TMP 입력란은 방향 입력을 막는다. 패드는 글자를 칠 수 없으므로 갇히지 않게,
// 패드 방향을 누르면 편집을 끝내고 입력란의 탐색 대상으로 포커스를 옮긴다. 키보드 방향키는 커서 이동으로 남긴다.
[RequireComponent(typeof(TMP_InputField))]
public sealed class GamepadInputFieldExit : MonoBehaviour
{
    private TMP_InputField field;

    private void Awake()
    {
        field = GetComponent<TMP_InputField>();
    }

    private void Update()
    {
        if (!field.isFocused) return;

        Selectable next = FindTarget();
        if (next == null || !next.IsInteractable()) return;

        field.DeactivateInputField();
        UIInputModeController.RequestSelection(next.gameObject);
    }

    private Selectable FindTarget()
    {
        if (AnyGamepad.WasPressedThisFrame(pad => pad.dpad.up) || AnyGamepad.WasPressedThisFrame(pad => pad.leftStick.up))
            return field.FindSelectableOnUp();
        if (AnyGamepad.WasPressedThisFrame(pad => pad.dpad.down) || AnyGamepad.WasPressedThisFrame(pad => pad.leftStick.down))
            return field.FindSelectableOnDown();
        if (AnyGamepad.WasPressedThisFrame(pad => pad.dpad.left) || AnyGamepad.WasPressedThisFrame(pad => pad.leftStick.left))
            return field.FindSelectableOnLeft();
        if (AnyGamepad.WasPressedThisFrame(pad => pad.dpad.right) || AnyGamepad.WasPressedThisFrame(pad => pad.leftStick.right))
            return field.FindSelectableOnRight();
        return null;
    }
}
