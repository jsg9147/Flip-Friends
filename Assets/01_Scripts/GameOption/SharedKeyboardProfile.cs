using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// 로컬 2인 공유 키보드(1P · 2P) 각 슬롯의 키 배치를 저장·복원·조회하는 공통 저장소.
public sealed class SharedKeyboardProfile
{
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

    private readonly string preferenceKey;
    private readonly string logLabel;
    private readonly Dictionary<Player2KeyboardAction, string> defaultPaths;
    private readonly Dictionary<Player2KeyboardAction, string> currentPaths;
    private bool isLoaded;

    public event Action Changed;

    public SharedKeyboardProfile(string preferenceKey, string logLabel, Dictionary<Player2KeyboardAction, string> defaultPaths)
    {
        this.preferenceKey = preferenceKey;
        this.logLabel = logLabel;
        this.defaultPaths = new Dictionary<Player2KeyboardAction, string>(defaultPaths);
        currentPaths = new Dictionary<Player2KeyboardAction, string>(defaultPaths);
    }

    public void EnsureLoaded()
    {
        if (isLoaded) return;
        Reload();
    }

    public void Reload()
    {
        isLoaded = true;
        foreach (var pair in defaultPaths)
            currentPaths[pair.Key] = pair.Value;

        if (!PlayerPrefs.HasKey(preferenceKey)) return;
        string json = PlayerPrefs.GetString(preferenceKey, string.Empty);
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
            Debug.LogWarning($"{logLabel} 키보드 설정을 읽지 못해 기본값으로 되돌립니다: {ex.Message}");
            ResetToDefaults();
        }
    }

    public string GetPath(Player2KeyboardAction action)
    {
        EnsureLoaded();
        return currentPaths.TryGetValue(action, out string path) ? path : defaultPaths[action];
    }

    public string GetDefaultPath(Player2KeyboardAction action) => defaultPaths[action];

    public void SetPath(Player2KeyboardAction action, string controlPath)
    {
        EnsureLoaded();
        string normalized = NormalizePath(controlPath);
        if (string.IsNullOrEmpty(normalized)) return;
        currentPaths[action] = normalized;
        Save();
        Changed?.Invoke();
    }

    public bool TryFindActionUsingPath(string controlPath, out Player2KeyboardAction matchedAction, Player2KeyboardAction? exclude = null)
    {
        EnsureLoaded();
        string target = NormalizePath(controlPath);
        foreach (var pair in currentPaths)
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

    public void ResetToDefaults()
    {
        isLoaded = true;
        foreach (var pair in defaultPaths)
            currentPaths[pair.Key] = pair.Value;
        PlayerPrefs.DeleteKey(preferenceKey);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public string GetDisplayString(Player2KeyboardAction action)
    {
        string path = GetPath(action);
        string label = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return string.IsNullOrEmpty(label) ? path : label;
    }

    public (string Up, string Down, string Interact, string Jump) GetPlayHints()
    {
        EnsureLoaded();
        return (
            FormatShortKey(GetPath(Player2KeyboardAction.MoveUp)),
            FormatShortKey(GetPath(Player2KeyboardAction.MoveDown)),
            FormatShortKey(GetPath(Player2KeyboardAction.Interact)),
            FormatShortKey(GetPath(Player2KeyboardAction.Jump))
        );
    }

    public string FormatDeviceSummary()
    {
        EnsureLoaded();
        bool isArrowMove =
            IsSamePath(GetPath(Player2KeyboardAction.MoveUp), "<Keyboard>/upArrow") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveDown), "<Keyboard>/downArrow") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveLeft), "<Keyboard>/leftArrow") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveRight), "<Keyboard>/rightArrow");

        bool isWasdMove =
            IsSamePath(GetPath(Player2KeyboardAction.MoveUp), "<Keyboard>/w") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveDown), "<Keyboard>/s") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveLeft), "<Keyboard>/a") &&
            IsSamePath(GetPath(Player2KeyboardAction.MoveRight), "<Keyboard>/d");

        string moveLabel = isArrowMove
            ? GameLanguage.Source("방향키")
            : isWasdMove
                ? "WASD"
                : $"{FormatShortKey(GetPath(Player2KeyboardAction.MoveUp))}/{FormatShortKey(GetPath(Player2KeyboardAction.MoveLeft))}/{FormatShortKey(GetPath(Player2KeyboardAction.MoveDown))}/{FormatShortKey(GetPath(Player2KeyboardAction.MoveRight))}";

        string jumpLabel = FormatShortKey(GetPath(Player2KeyboardAction.Jump));
        string interactLabel = FormatShortKey(GetPath(Player2KeyboardAction.Interact));
        return $"{moveLabel} / {jumpLabel} / {interactLabel}";
    }

    public bool IsActionPressed(Keyboard keyboard, Player2KeyboardAction action)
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
            "<keyboard>/space" => "Space",
            _ => InputControlPath.ToHumanReadableString(normalized, InputControlPath.HumanReadableStringOptions.OmitDevice)
        };
    }

    private void ApplyIfValid(Player2KeyboardAction action, string path)
    {
        string normalized = NormalizePath(path);
        if (normalized.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
            currentPaths[action] = normalized;
    }

    private void Save()
    {
        var data = new SerializedData
        {
            moveUp = currentPaths[Player2KeyboardAction.MoveUp],
            moveDown = currentPaths[Player2KeyboardAction.MoveDown],
            moveLeft = currentPaths[Player2KeyboardAction.MoveLeft],
            moveRight = currentPaths[Player2KeyboardAction.MoveRight],
            jump = currentPaths[Player2KeyboardAction.Jump],
            interact = currentPaths[Player2KeyboardAction.Interact],
            sprint = currentPaths[Player2KeyboardAction.Sprint],
            reset = currentPaths[Player2KeyboardAction.Reset]
        };

        try
        {
            PlayerPrefs.SetString(preferenceKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogError($"{logLabel} 키보드 설정 저장에 실패했습니다: {ex.Message}");
        }
    }
}
