using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

internal static class GamepadBindingIcons
{
    internal static bool UsesPlayStationIcons(Gamepad pad) => pad is DualShockGamepad;

    internal static string Format(string path, Gamepad pad, string fallback, string direction = null)
    {
        bool isPlayStation = UsesPlayStationIcons(pad);
        string control = path switch
        {
            "*/{Submit}" => "buttonSouth",
            "*/{Cancel}" => "buttonEast",
            _ => GamepadControl(path)
        };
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
        string movement = (icon, direction) switch
        {
            ("left_stick" or "right_stick", "up") => " 위",
            ("left_stick" or "right_stick", "down") => " 아래",
            _ => ""
        };
        return $"<sprite name=\"{icon}\">{movement}";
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
