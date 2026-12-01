using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 로컬 2인 공유 키보드(1P · 좌측)의 키 배치를 저장·복원·조회한다.
public static class Player1SharedKeyboardBindings
{
    public const string PreferenceKey = "bindings_shared_p1";

    private static readonly SharedKeyboardProfile Profile = new(
        PreferenceKey,
        "공유 1P",
        new Dictionary<Player2KeyboardAction, string>
        {
            { Player2KeyboardAction.MoveUp, "<Keyboard>/w" },
            { Player2KeyboardAction.MoveDown, "<Keyboard>/s" },
            { Player2KeyboardAction.MoveLeft, "<Keyboard>/a" },
            { Player2KeyboardAction.MoveRight, "<Keyboard>/d" },
            { Player2KeyboardAction.Jump, "<Keyboard>/space" },
            { Player2KeyboardAction.Interact, "<Keyboard>/e" },
            { Player2KeyboardAction.Sprint, "<Keyboard>/leftShift" },
            { Player2KeyboardAction.Reset, "<Keyboard>/r" }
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
