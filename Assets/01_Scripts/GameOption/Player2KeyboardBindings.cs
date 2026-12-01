using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public enum Player2KeyboardAction
{
    MoveUp = 0,
    MoveDown = 1,
    MoveLeft = 2,
    MoveRight = 3,
    Jump = 4,
    Interact = 5,
    Sprint = 6,
    Reset = 7
}

// 로컬 2인 공유 키보드(2P · 우측)의 키 배치를 저장·복원·조회한다.
public static class Player2KeyboardBindings
{
    public const string PreferenceKey = "bindings_p2";

    private static readonly SharedKeyboardProfile Profile = new(
        PreferenceKey,
        "공유 2P",
        new Dictionary<Player2KeyboardAction, string>
        {
            { Player2KeyboardAction.MoveUp, "<Keyboard>/upArrow" },
            { Player2KeyboardAction.MoveDown, "<Keyboard>/downArrow" },
            { Player2KeyboardAction.MoveLeft, "<Keyboard>/leftArrow" },
            { Player2KeyboardAction.MoveRight, "<Keyboard>/rightArrow" },
            { Player2KeyboardAction.Jump, "<Keyboard>/rightCtrl" },
            { Player2KeyboardAction.Interact, "<Keyboard>/enter" },
            { Player2KeyboardAction.Sprint, "<Keyboard>/rightShift" },
            { Player2KeyboardAction.Reset, "<Keyboard>/backspace" }
        });

    public static event Action Changed
    {
        add => Profile.Changed += value;
        remove => Profile.Changed -= value;
    }

    public static void EnsureLoaded() => Profile.EnsureLoaded();
    public static void Reload() => Profile.Reload();
    public static string GetPath(Player2KeyboardAction action) => Profile.GetPath(action);
    public static string GetDefaultPath(Player2KeyboardAction action) => Profile.GetDefaultPath(action);
    public static void SetPath(Player2KeyboardAction action, string controlPath) => Profile.SetPath(action, controlPath);

    public static bool TryFindActionUsingPath(string controlPath, out Player2KeyboardAction matchedAction, Player2KeyboardAction? exclude = null) =>
        Profile.TryFindActionUsingPath(controlPath, out matchedAction, exclude);

    public static void ResetToDefaults() => Profile.ResetToDefaults();
    public static string GetDisplayString(Player2KeyboardAction action) => Profile.GetDisplayString(action);
    public static (string Up, string Down, string Interact, string Jump) GetPlayHints() => Profile.GetPlayHints();
    public static string FormatDeviceSummary() => Profile.FormatDeviceSummary();
    public static bool IsActionPressed(Keyboard keyboard, Player2KeyboardAction action) => Profile.IsActionPressed(keyboard, action);
    public static string NormalizePath(string path) => SharedKeyboardProfile.NormalizePath(path);
}
