using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

internal static class GamepadBindingIcons
{
    internal static bool UsesPlayStationIcons(Gamepad pad) => pad is DualShockGamepad;

    internal static string Format(string path, Gamepad pad, string fallback, string direction = null, bool includeTextLabel = false)
    {
        bool isPlayStation = UsesPlayStationIcons(pad);
        string control = path switch
        {
            "*/{Submit}" => "buttonSouth",
            "*/{Cancel}" => "buttonEast",
            _ => GamepadControl(path)
        };

        // PlayStation 연결 시 Xbox 문자가 새겨진 범퍼/트리거 스프라이트(LB/RB/LT/RT) 대신 L1/R1/L2/R2 텍스트를 표시한다.
        if (isPlayStation && includeTextLabel)
        {
            string psShoulder = control switch
            {
                "leftShoulder" => "L1",
                "rightShoulder" => "R1",
                "leftTrigger" => "L2",
                "rightTrigger" => "R2",
                _ => null
            };
            if (psShoulder != null) return psShoulder;
        }

        string icon = control switch
        {
            "buttonSouth" or "a" or "cross" => isPlayStation ? "ps_cross" : "a",
            "buttonEast" or "b" or "circle" => isPlayStation ? "ps_circle" : "b",
            "buttonWest" or "x" or "square" => isPlayStation ? "ps_square" : "x",
            "buttonNorth" or "y" or "triangle" => isPlayStation ? "ps_triangle" : "y",
            "dpad" => direction == null ? "dpad" : "dpad_" + direction,
            "dpad/up" => "dpad_up",
            "dpad/down" => "dpad_down",
            "dpad/left" => "dpad_left",
            "dpad/right" => "dpad_right",
            "leftShoulder" => "lb",
            "rightShoulder" => "rb",
            "leftTrigger" => "lt",
            "rightTrigger" => "rt",
            "start" => "start",
            "leftStick" => "left_stick",
            "leftStickPress" => "left_stick_press",
            "rightStick" => "right_stick",
            "rightStickPress" => "right_stick_press",
            _ => null
        };

        if (icon == null) return fallback;

        if (!includeTextLabel)
        {
            string movement = (icon, direction) switch
            {
                ("left_stick" or "right_stick", "up") => " " + GameLanguage.Lookup("play1.up", "Up"),
                ("left_stick" or "right_stick", "down") => " " + GameLanguage.Lookup("play1.down", "Down"),
                _ => ""
            };
            return $"<sprite name=\"{icon}\">{movement}";
        }

        string shortLabel = control switch
        {
            "leftStick" => "L Stick",
            "rightStick" => "R Stick",
            "leftStickPress" => isPlayStation ? "L3" : "LS",
            "rightStickPress" => isPlayStation ? "R3" : "RS",
            "dpad" => "D-Pad",
            "dpad/up" => "D-Pad Up",
            "dpad/down" => "D-Pad Down",
            "dpad/left" => "D-Pad Left",
            "dpad/right" => "D-Pad Right",
            "start" => isPlayStation ? "Options" : "Menu",
            "leftShoulder" => "LB",
            "rightShoulder" => "RB",
            "leftTrigger" => "LT",
            "rightTrigger" => "RT",
            _ => null
        };

        return string.IsNullOrEmpty(shortLabel)
            ? $"<sprite name=\"{icon}\">"
            : $"<sprite name=\"{icon}\">  {shortLabel}";
    }

    private static string GamepadControl(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string layout = InputControlPath.TryGetDeviceLayout(path);
        if (string.IsNullOrEmpty(layout) ||
            (layout != "Gamepad" && !InputSystem.IsFirstLayoutBasedOnSecond(layout, "Gamepad"))) return null;
        int separator = path.IndexOf('/');
        return separator < 0 ? null : path.Substring(separator + 1);
    }
}
