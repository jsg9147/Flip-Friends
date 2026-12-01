using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public enum KeyBindingTab
{
    Keyboard1P = 0,
    Keyboard2P = 1,
    Gamepad = 2
}

public enum KeyBindingSection
{
    Movement = 0,
    Actions = 1,
    CameraAndSystem = 2
}

public enum KeyRebindStatus
{
    Completed = 0,
    Swapped = 1,
    Canceled = 2,
    BlockedByOtherPlayer = 3
}

public readonly struct KeyRebindResult
{
    public readonly KeyRebindStatus Status;
    public readonly string RelatedActionName;
    public readonly string OtherPlayerLabel;

    public KeyRebindResult(KeyRebindStatus status, string relatedActionName = null, string otherPlayerLabel = null)
    {
        Status = status;
        RelatedActionName = relatedActionName;
        OtherPlayerLabel = otherPlayerLabel;
    }
}

public sealed class KeyBindingEntry
{
    public KeyBindingTab Tab;
    public KeyBindingSection Section;
    public string ActionDisplayName;
    public string BindingDisplayText;
    public bool IsPlayer2;
    public InputAction Action;
    public int BindingIndex;
    public Player2KeyboardAction Player2Action;

    public string CurrentPath => IsPlayer2
        ? Player2KeyboardBindings.GetPath(Player2Action)
        : (Action != null && BindingIndex >= 0 && BindingIndex < Action.bindings.Count
            ? Action.bindings[BindingIndex].effectivePath
            : string.Empty);
}

public class KeyRebindingManager : MonoBehaviour
{
    public InputActionAsset inputActions;

    private static readonly (string ActionName, KeyBindingSection Section)[] OrderedActions =
    {
        ("Move", KeyBindingSection.Movement),
        ("Jump", KeyBindingSection.Actions),
        ("Interact", KeyBindingSection.Actions),
        ("Sprint", KeyBindingSection.Actions),
        ("Reset", KeyBindingSection.Actions),
        ("Previous", KeyBindingSection.CameraAndSystem),
        ("Next", KeyBindingSection.CameraAndSystem),
        ("Menu", KeyBindingSection.CameraAndSystem)
    };

    private static readonly (Player2KeyboardAction Action, KeyBindingSection Section)[] OrderedPlayer2Actions =
    {
        (Player2KeyboardAction.MoveUp, KeyBindingSection.Movement),
        (Player2KeyboardAction.MoveDown, KeyBindingSection.Movement),
        (Player2KeyboardAction.MoveLeft, KeyBindingSection.Movement),
        (Player2KeyboardAction.MoveRight, KeyBindingSection.Movement),
        (Player2KeyboardAction.Jump, KeyBindingSection.Actions),
        (Player2KeyboardAction.Interact, KeyBindingSection.Actions),
        (Player2KeyboardAction.Sprint, KeyBindingSection.Actions),
        (Player2KeyboardAction.Reset, KeyBindingSection.Actions)
    };

    private InputActionRebindingExtensions.RebindingOperation activeOperation;
    private InputAction tempPlayer2Action;
    private bool isUiNavigationBlocked;
    private bool wasNavigationEnabled = true;
    private bool isLoaded;
    private bool usesPlayStationIcons;

    public bool IsRebinding => activeOperation != null;
    public int LastRebindEndFrame { get; private set; } = -1;
    public bool EndedRebindThisFrame => LastRebindEndFrame == Time.frameCount;

    public event Action BindingsChanged;

    private void Awake()
    {
        EnsureLoaded();
    }

    private void OnEnable()
    {
        usesPlayStationIcons = GamepadBindingIcons.UsesPlayStationIcons(Gamepad.current);
        GameLanguage.Changed += OnLanguageChanged;
    }

    private void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        CancelActiveRebind();
    }

    private void Update()
    {
        if (IsRebinding) return;
        bool currentPs = GamepadBindingIcons.UsesPlayStationIcons(Gamepad.current);
        if (usesPlayStationIcons != currentPs)
        {
            usesPlayStationIcons = currentPs;
            BindingsChanged?.Invoke();
        }
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale)
    {
        if (!IsRebinding) BindingsChanged?.Invoke();
    }

    public void EnsureLoaded()
    {
        if (isLoaded) return;
        isLoaded = true;
        LoadBindings();
    }

    public List<KeyBindingEntry> BuildEntries(KeyBindingTab tab)
    {
        EnsureLoaded();
        var list = new List<KeyBindingEntry>();

        if (tab == KeyBindingTab.Keyboard2P)
        {
            foreach (var (p2Action, section) in OrderedPlayer2Actions)
            {
                list.Add(new KeyBindingEntry
                {
                    Tab = tab,
                    Section = section,
                    ActionDisplayName = GetPlayer2ActionDisplayName(p2Action),
                    BindingDisplayText = Player2KeyboardBindings.GetDisplayString(p2Action),
                    IsPlayer2 = true,
                    Player2Action = p2Action
                });
            }
            return list;
        }

        if (inputActions == null) return list;
        InputActionMap playerMap = inputActions.FindActionMap("Player", false);
        if (playerMap == null) return list;

        bool isGamepadTab = tab == KeyBindingTab.Gamepad;
        foreach (var (actionName, section) in OrderedActions)
        {
            InputAction action = playerMap.FindAction(actionName, false);
            if (action == null) continue;

            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite) continue;

                bool isGamepadBinding = IsGamepadBinding(binding);
                bool isKeyboardBinding = IsKeyboardBinding(binding);
                if (isGamepadTab && !isGamepadBinding) continue;
                if (!isGamepadTab && !isKeyboardBinding) continue;

                list.Add(new KeyBindingEntry
                {
                    Tab = tab,
                    Section = section,
                    ActionDisplayName = GetBindingActionName(action, binding),
                    BindingDisplayText = FormatBindingDisplay(binding.effectivePath, isGamepadTab),
                    IsPlayer2 = false,
                    Action = action,
                    BindingIndex = i
                });
            }
        }

        return list;
    }

    public void StartRebind(KeyBindingEntry entry, Action<KeyRebindResult> onCompleted)
    {
        if (entry == null || IsRebinding) return;
        EnsureLoaded();

        if (entry.IsPlayer2)
        {
            StartPlayer2Rebind(entry, onCompleted);
            return;
        }

        if (entry.Action == null || entry.BindingIndex < 0 || entry.BindingIndex >= entry.Action.bindings.Count)
            return;

        string previousPath = entry.CurrentPath;
        bool isGamepadTab = entry.Tab == KeyBindingTab.Gamepad;
        entry.Action.Disable();
        SetUiNavigationBlocked(true);

        var operation = entry.Action.PerformInteractiveRebinding(entry.BindingIndex)
            .WithControlsExcluding("Mouse")
            .WithCancelingThrough("<Keyboard>/escape");

        if (isGamepadTab)
        {
            operation
                .WithControlsHavingToMatchPath("<Gamepad>")
                .WithCancelingThrough("<Gamepad>/start");
        }
        else
        {
            operation.WithControlsHavingToMatchPath("<Keyboard>");
        }

        activeOperation = operation
            .OnComplete(op => CompletePrimaryRebind(entry, previousPath, onCompleted))
            .OnCancel(op => CancelPrimaryRebind(entry, onCompleted))
            .Start();
    }

    private void StartPlayer2Rebind(KeyBindingEntry entry, Action<KeyRebindResult> onCompleted)
    {
        string previousPath = Player2KeyboardBindings.GetPath(entry.Player2Action);
        CleanupTempPlayer2Action();
        tempPlayer2Action = new InputAction("P2Rebind", InputActionType.Button, previousPath);
        SetUiNavigationBlocked(true);

        activeOperation = tempPlayer2Action.PerformInteractiveRebinding(0)
            .WithControlsExcluding("Mouse")
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnComplete(op => CompletePlayer2Rebind(entry, previousPath, onCompleted))
            .OnCancel(op => CancelPlayer2Rebind(onCompleted))
            .Start();
    }

    private void CompletePrimaryRebind(KeyBindingEntry entry, string previousPath, Action<KeyRebindResult> onCompleted)
    {
        FinishRebindCleanup(entry.Action);
        string newPath = entry.CurrentPath;

        // 1P 키보드와 2P 키보드는 같은 물리 장치를 공유하므로 교차 충돌을 차단한다.
        if (entry.Tab == KeyBindingTab.Keyboard1P &&
            Player2KeyboardBindings.TryFindActionUsingPath(newPath, out Player2KeyboardAction p2Conflict))
        {
            ApplyPathOverride(entry.Action, entry.BindingIndex, previousPath);
            SaveBindings();
            BindingsChanged?.Invoke();
            onCompleted?.Invoke(new KeyRebindResult(
                KeyRebindStatus.BlockedByOtherPlayer,
                GetPlayer2ActionDisplayName(p2Conflict),
                GetTabDisplayName(KeyBindingTab.Keyboard2P)));
            return;
        }

        // 같은 탭 내 다른 액션과 중복되면 기존 키와 자동 맞바꾸기(Swap)한다.
        KeyBindingEntry duplicate = FindDuplicateInPrimaryTab(entry.Tab, newPath, entry.Action, entry.BindingIndex);
        if (duplicate != null)
        {
            ApplyPathOverride(duplicate.Action, duplicate.BindingIndex, previousPath);
            SaveBindings();
            BindingsChanged?.Invoke();
            onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Swapped, duplicate.ActionDisplayName));
            return;
        }

        SaveBindings();
        BindingsChanged?.Invoke();
        onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Completed));
    }

    private void CancelPrimaryRebind(KeyBindingEntry entry, Action<KeyRebindResult> onCompleted)
    {
        FinishRebindCleanup(entry.Action);
        BindingsChanged?.Invoke();
        onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Canceled));
    }

    private void CompletePlayer2Rebind(KeyBindingEntry entry, string previousPath, Action<KeyRebindResult> onCompleted)
    {
        string rawPath = tempPlayer2Action != null && tempPlayer2Action.bindings.Count > 0
            ? tempPlayer2Action.bindings[0].effectivePath
            : string.Empty;
        string normalizedPath = Player2KeyboardBindings.NormalizePath(rawPath);

        FinishRebindCleanup(null);
        CleanupTempPlayer2Action();

        if (string.IsNullOrEmpty(normalizedPath))
        {
            onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Canceled));
            return;
        }

        // 1P 키보드에서 이미 사용 중인 키인지 검사한다.
        KeyBindingEntry p1Conflict = FindDuplicateInPrimaryTab(KeyBindingTab.Keyboard1P, normalizedPath, null, -1);
        if (p1Conflict != null)
        {
            BindingsChanged?.Invoke();
            onCompleted?.Invoke(new KeyRebindResult(
                KeyRebindStatus.BlockedByOtherPlayer,
                p1Conflict.ActionDisplayName,
                GetTabDisplayName(KeyBindingTab.Keyboard1P)));
            return;
        }

        // 2P 내부 중복이면 두 액션의 키를 맞바꾼다.
        if (Player2KeyboardBindings.TryFindActionUsingPath(normalizedPath, out Player2KeyboardAction conflictAction, entry.Player2Action))
        {
            Player2KeyboardBindings.SetPath(conflictAction, previousPath);
            Player2KeyboardBindings.SetPath(entry.Player2Action, normalizedPath);
            BindingsChanged?.Invoke();
            onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Swapped, GetPlayer2ActionDisplayName(conflictAction)));
            return;
        }

        Player2KeyboardBindings.SetPath(entry.Player2Action, normalizedPath);
        BindingsChanged?.Invoke();
        onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Completed));
    }

    private void CancelPlayer2Rebind(Action<KeyRebindResult> onCompleted)
    {
        FinishRebindCleanup(null);
        CleanupTempPlayer2Action();
        BindingsChanged?.Invoke();
        onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Canceled));
    }

    public void CancelActiveRebind()
    {
        if (activeOperation == null) return;
        activeOperation.Cancel();
    }

    private void FinishRebindCleanup(InputAction actionToEnable)
    {
        activeOperation?.Dispose();
        activeOperation = null;
        LastRebindEndFrame = Time.frameCount;
        actionToEnable?.Enable();
        SetUiNavigationBlocked(false);
    }

    private void CleanupTempPlayer2Action()
    {
        if (tempPlayer2Action == null) return;
        tempPlayer2Action.Dispose();
        tempPlayer2Action = null;
    }

    private KeyBindingEntry FindDuplicateInPrimaryTab(KeyBindingTab tab, string controlPath, InputAction excludeAction, int excludeBindingIndex)
    {
        if (string.IsNullOrWhiteSpace(controlPath)) return null;
        string normalizedTarget = NormalizeControlPath(controlPath);
        var entries = BuildEntries(tab);
        foreach (var candidate in entries)
        {
            if (candidate.Action == excludeAction && candidate.BindingIndex == excludeBindingIndex) continue;
            if (string.Equals(NormalizeControlPath(candidate.CurrentPath), normalizedTarget, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return null;
    }

    private static void ApplyPathOverride(InputAction action, int bindingIndex, string path)
    {
        if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count) return;
        string defaultPath = action.bindings[bindingIndex].path;
        if (string.Equals(NormalizeControlPath(defaultPath), NormalizeControlPath(path), StringComparison.OrdinalIgnoreCase))
            action.RemoveBindingOverride(bindingIndex);
        else
            action.ApplyBindingOverride(bindingIndex, path);
    }

    private void SetUiNavigationBlocked(bool isBlocked)
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) return;
        if (isBlocked)
        {
            if (!isUiNavigationBlocked) wasNavigationEnabled = eventSystem.sendNavigationEvents;
            eventSystem.sendNavigationEvents = false;
        }
        else if (isUiNavigationBlocked)
        {
            eventSystem.sendNavigationEvents = wasNavigationEnabled;
        }
        isUiNavigationBlocked = isBlocked;
    }

    public void SaveBindings()
    {
        if (inputActions == null) return;
        try
        {
            string json = inputActions.SaveBindingOverridesAsJson();
            PlayerPrefs.SetString("bindings", json);
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to save bindings: {ex.Message}");
        }
    }

    public void LoadBindings()
    {
        Player2KeyboardBindings.EnsureLoaded();
        if (inputActions == null) return;

        if (PlayerPrefs.HasKey("bindings"))
        {
            string json = PlayerPrefs.GetString("bindings");
            try
            {
                inputActions.LoadBindingOverridesFromJson(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Failed to load bindings: {ex.Message}");
                ResetBindings();
                return;
            }
        }

        BindingsChanged?.Invoke();
    }

    public void ResetTabBindings(KeyBindingTab tab)
    {
        EnsureLoaded();
        if (tab == KeyBindingTab.Keyboard2P)
        {
            Player2KeyboardBindings.ResetToDefaults();
            BindingsChanged?.Invoke();
            return;
        }

        if (inputActions == null) return;
        InputActionMap playerMap = inputActions.FindActionMap("Player", false);
        if (playerMap == null) return;

        bool resetGamepad = tab == KeyBindingTab.Gamepad;
        foreach (var action in playerMap.actions)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite) continue;
                bool match = resetGamepad ? IsGamepadBinding(binding) : IsKeyboardBinding(binding);
                if (match) action.RemoveBindingOverride(i);
            }
        }

        SaveBindings();
        BindingsChanged?.Invoke();
    }

    public void ResetBindings()
    {
        inputActions?.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey("bindings");
        PlayerPrefs.Save();
        Player2KeyboardBindings.ResetToDefaults();
        BindingsChanged?.Invoke();
    }

    public static string GetTabDisplayName(KeyBindingTab tab) => tab switch
    {
        KeyBindingTab.Keyboard1P => GameLanguage.Get("keys.tab.keyboard1p"),
        KeyBindingTab.Keyboard2P => GameLanguage.Get("keys.tab.keyboard2p"),
        KeyBindingTab.Gamepad => GameLanguage.Get("keys.tab.gamepad"),
        _ => string.Empty
    };

    public static string GetSectionDisplayName(KeyBindingSection section) => section switch
    {
        KeyBindingSection.Movement => GameLanguage.Get("keys.section.movement"),
        KeyBindingSection.Actions => GameLanguage.Get("keys.section.actions"),
        KeyBindingSection.CameraAndSystem => GameLanguage.Get("keys.section.camera-system"),
        _ => string.Empty
    };

    private static bool IsGamepadBinding(InputBinding binding) =>
        binding.groups.Contains("Gamepad") ||
        binding.path.StartsWith("<Gamepad>/", StringComparison.OrdinalIgnoreCase);

    private static bool IsKeyboardBinding(InputBinding binding) =>
        !IsGamepadBinding(binding) &&
        (binding.groups.Contains("Keyboard") ||
         binding.path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase));

    private static string FormatBindingDisplay(string path, bool isGamepadTab)
    {
        if (string.IsNullOrWhiteSpace(path)) return GameLanguage.Get("keys.unbound");
        string label = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return isGamepadTab
            ? GamepadBindingIcons.Format(path, Gamepad.current, label, includeTextLabel: true)
            : (string.IsNullOrEmpty(label) ? path : label);
    }

    private static string NormalizeControlPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        string trimmed = path.Trim();
        if (trimmed.StartsWith("/Keyboard/", StringComparison.OrdinalIgnoreCase))
            return "<Keyboard>/" + trimmed.Substring("/Keyboard/".Length);
        if (trimmed.StartsWith("/Gamepad/", StringComparison.OrdinalIgnoreCase))
            return "<Gamepad>/" + trimmed.Substring("/Gamepad/".Length);
        return trimmed;
    }

    private static string GetBindingActionName(InputAction action, InputBinding binding)
    {
        if (binding.isPartOfComposite)
            return GameLanguage.Get("keys.directional-action", GetActionDisplayName(action.name), GetDirectionDisplayName(binding.name));

        return (action.name, binding.path) switch
        {
            ("Move", "<Gamepad>/leftStick") => GameLanguage.Source("이동 (스틱)"),
            ("Move", "<Gamepad>/dpad") => GameLanguage.Source("이동 (방향 패드)"),
            _ => GetActionDisplayName(action.name)
        };
    }

    private static string GetPlayer2ActionDisplayName(Player2KeyboardAction action) => action switch
    {
        Player2KeyboardAction.MoveUp => GameLanguage.Get("keys.directional-action", GameLanguage.Get("keys.move"), GameLanguage.Get("keys.up")),
        Player2KeyboardAction.MoveDown => GameLanguage.Get("keys.directional-action", GameLanguage.Get("keys.move"), GameLanguage.Get("keys.down")),
        Player2KeyboardAction.MoveLeft => GameLanguage.Get("keys.directional-action", GameLanguage.Get("keys.move"), GameLanguage.Get("keys.left")),
        Player2KeyboardAction.MoveRight => GameLanguage.Get("keys.directional-action", GameLanguage.Get("keys.move"), GameLanguage.Get("keys.right")),
        Player2KeyboardAction.Jump => GameLanguage.Get("keys.jump"),
        Player2KeyboardAction.Interact => GameLanguage.Get("keys.interact"),
        Player2KeyboardAction.Sprint => GameLanguage.Get("keys.run"),
        Player2KeyboardAction.Reset => GameLanguage.Get("keys.respawn"),
        _ => action.ToString()
    };

    private static string GetActionDisplayName(string actionName) => actionName switch
    {
        "Move" => GameLanguage.Get("keys.move"),
        "Submit" => GameLanguage.Get("keys.confirm"),
        "Cancel" => GameLanguage.Source("뒤로"),
        "Interact" => GameLanguage.Get("keys.interact"),
        "Jump" => GameLanguage.Get("keys.jump"),
        "Previous" => GameLanguage.Get("keys.previous-camera"),
        "Next" => GameLanguage.Get("keys.next-camera"),
        "Sprint" => GameLanguage.Get("keys.run"),
        "Reset" => GameLanguage.Get("keys.respawn"),
        "Menu" => GameLanguage.Get("keys.menu"),
        _ => actionName
    };

    private static string GetDirectionDisplayName(string direction) => direction switch
    {
        "up" => GameLanguage.Get("keys.up"),
        "down" => GameLanguage.Get("keys.down"),
        "left" => GameLanguage.Get("keys.left"),
        "right" => GameLanguage.Get("keys.right"),
        _ => direction
    };
}
