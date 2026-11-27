using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Gamepad.current는 마지막으로 이벤트를 보낸 패드라, 정지 상태에서도 스틱 노이즈를 보내는 패드가 있으면
// 실제로 누른 패드가 무시된다. UI 단축 버튼은 연결된 패드 전체에서 확인한다.
public static class AnyGamepad
{
    public static bool WasPressedThisFrame(Func<Gamepad, ButtonControl> button)
    {
        foreach (Gamepad pad in Gamepad.all)
            if (button(pad).wasPressedThisFrame) return true;
        return false;
    }
}
