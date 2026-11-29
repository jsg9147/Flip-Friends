using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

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

// 로컬 2인 공유 키보드(2P)의 키 배치를 저장·복원·조회한다.
public static class Player2KeyboardBindings
{
    public const string PreferenceKey = "bindings_p2";

    [Serializable]
    private sealed class SerializedData
    {
        public string moveUp;
        public string moveDown;
        public string moveLeft;
        public string moveRight;
        public string jump;
        public string interact;
        public string sprint;
        public string reset;
    }

    private static readonly Dictionary<Player2KeyboardAction, string> DefaultPaths = new()
    {
        { Player2KeyboardAction.MoveUp, "<Keyboard>/upArrow" },
        { Player2KeyboardAction.MoveDown, "<Keyboard>/downArrow" },
        { Player2KeyboardAction.MoveLeft, "<Keyboard>/leftArrow" },
        { Player2KeyboardAction.MoveRight, "<Keyboard>/rightArrow" },
        { Player2KeyboardAction.Jump, "<Keyboard>/rightCtrl" },
        { Player2KeyboardAction.Interact, "<Keyboard>/enter" },
        { Player2KeyboardAction.Sprint, "<Keyboard>/rightShift" },
        { Player2KeyboardAction.Reset, "<Keyboard>/backspace" }
    };

    private static readonly Dictionary<Player2KeyboardAction, string> CurrentPaths = new(DefaultPaths);
    private static bool isLoaded;

    public static event Action Changed;

    public static void EnsureLoaded()
    {
        if (isLoaded) return;
        Reload();
    }

    public static void Reload()
    {
        isLoaded = true;
        foreach (var pair in DefaultPaths)
            CurrentPaths[pair.Key] = pair.Value;

        if (!PlayerPrefs.HasKey(PreferenceKey)) return;
        string json = PlayerPrefs.GetString(PreferenceKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            var data = JsonUtility.FromJson<SerializedData>(json);
            if (data == null) return;
            ApplyIfValid(Player2KeyboardAction.MoveUp, data.moveUp);
            ApplyIfValid(Player2KeyboardAction.MoveDown, data.moveDown);
            ApplyIfValid(Player2KeyboardAction.MoveLeft, data.moveLeft);
            ApplyIfValid(Player2KeyboardAction.MoveRight, data.moveRight);
            ApplyIfValid(Player2KeyboardAction.Jump, data.jump);
            ApplyIfValid(Player2KeyboardAction.Interact, data.interact);
            ApplyIfValid(Player2KeyboardAction.Sprint, data.sprint);
            ApplyIfValid(Player2KeyboardAction.Reset, data.reset);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"2P 키보드 설정을 읽지 못해 기본값으로 되돌립니다: {ex.Message}");
            ResetToDefaults();
        }
    }

    public static string GetPath(Player2KeyboardAction action)
    {
        EnsureLoaded();
        return CurrentPaths.TryGetValue(action, out string path) ? path : DefaultPaths[action];
    }

    public static string GetDefaultPath(Player2KeyboardAction action) => DefaultPaths[action];

    public static void SetPath(Player2KeyboardAction action, string controlPath)
    {
        EnsureLoaded();
        string normalized = NormalizePath(controlPath);
        if (string.IsNullOrEmpty(normalized)) return;
        CurrentPaths[action] = normalized;
        Save();
        Changed?.Invoke();
    }

    public static bool TryFindActionUsingPath(string controlPath, out Player2KeyboardAction matchedAction, Player2KeyboardAction? exclude = null)
    {
        EnsureLoaded();
        string target = NormalizePath(controlPath);
        foreach (var pair in CurrentPaths)
        {
            if (exclude.HasValue && pair.Key == exclude.Value) continue;
            if (string.Equals(NormalizePath(pair.Value), target, StringComparison.OrdinalIgnoreCase))
            {
                matchedAction = pair.Key;
                return true;
            }
        }
        matchedAction = default;
        return false;
    }

    public static void ResetToDefaults()
    {
        isLoaded = true;
        foreach (var pair in DefaultPaths)
            CurrentPaths[pair.Key] = pair.Value;
        PlayerPrefs.DeleteKey(PreferenceKey);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static string GetDisplayString(Player2KeyboardAction action)
    {
        string path = GetPath(action);
        string label = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return string.IsNullOrEmpty(label) ? path : label;
    }

    public static (string Up, string Down, string Interact, string Jump) GetPlayHints()
    {
        EnsureLoaded();
        return (
            FormatShortKey(GetPath(Player2KeyboardAction.MoveUp)),
            FormatShortKey(GetPath(Player2KeyboardAction.MoveDown)),
            FormatShortKey(GetPath(Player2KeyboardAction.Interact)),
            FormatShortKey(GetPath(Player2KeyboardAction.Jump))
        );
    }

    public static string FormatDeviceSummary()
    {
        EnsureLoaded();
        bool isArrowMove =
            IsSamePath(GetPath(Player2KeyboardAction.MoveUp), "<Keyboard>/upArrow") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveDown), "<Keyboard>/downArrow") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveLeft), "<Keyboard>/leftArrow") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveRight), "<Keyboard>/rightArrow");

        string moveLabel = isArrowMove
            ? GameLanguage.Source("방향키")
            : $"{FormatShortKey(GetPath(Player2KeyboardAction.MoveUp))}/{FormatShortKey(GetPath(Player2KeyboardAction.MoveLeft))}/{FormatShortKey(GetPath(Player2KeyboardAction.MoveDown))}/{FormatShortKey(GetPath(Player2KeyboardAction.MoveRight))}";

        string jumpLabel = FormatShortKey(GetPath(Player2KeyboardAction.Jump));
        string interactLabel = FormatShortKey(GetPath(Player2KeyboardAction.Interact));
        return $"{moveLabel} / {jumpLabel} / {interactLabel}";
    }

    public static bool IsActionPressed(Keyboard keyboard, Player2KeyboardAction action)
    {
        if (keyboard == null || !keyboard.added) return false;
        EnsureLoaded();
        string path = GetPath(action);
        var control = InputControlPath.TryFindControl(keyboard, path) as ButtonControl;
        return control != null && control.isPressed;
    }

    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        string trimmed = path.Trim();
        if (trimmed.StartsWith("/Keyboard/", StringComparison.OrdinalIgnoreCase))
            return "<Keyboard>/" + trimmed.Substring("/Keyboard/".Length);
        return trimmed;
    }

    private static bool IsSamePath(string a, string b) =>
        string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase);

    private static string FormatShortKey(string path)
    {
        string normalized = NormalizePath(path);
        return normalized.ToLowerInvariant() switch
        {
            "<keyboard>/uparrow" => "Up",
            "<keyboard>/downarrow" => "Down",
            "<keyboard>/leftarrow" => "Left",
            "<keyboard>/rightarrow" => "Right",
            "<keyboard>/rightctrl" => "RCtrl",
            "<keyboard>/leftctrl" => "LCtrl",
            "<keyboard>/rightshift" => "RShift",
            "<keyboard>/leftshift" => "LShift",
            "<keyboard>/enter" => "Enter",
            "<keyboard>/numpadenter" => "NumEnter",
            _ => InputControlPath.ToHumanReadableString(normalized, InputControlPath.HumanReadableStringOptions.OmitDevice)
        };
    }

    private static void ApplyIfValid(Player2KeyboardAction action, string path)
    {
        string normalized = NormalizePath(path);
        if (normalized.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
            CurrentPaths[action] = normalized;
    }

    private static void Save()
    {
        var data = new SerializedData
        {
            moveUp = CurrentPaths[Player2KeyboardAction.MoveUp],
            moveDown = CurrentPaths[Player2KeyboardAction.MoveDown],
            moveLeft = CurrentPaths[Player2KeyboardAction.MoveLeft],
            moveRight = CurrentPaths[Player2KeyboardAction.MoveRight],
            jump = CurrentPaths[Player2KeyboardAction.Jump],
            interact = CurrentPaths[Player2KeyboardAction.Interact],
            sprint = CurrentPaths[Player2KeyboardAction.Sprint],
            reset = CurrentPaths[Player2KeyboardAction.Reset]
        };

        try
        {
            PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogError($"2P 키보드 설정 저장에 실패했습니다: {ex.Message}");
        }
    }
}
