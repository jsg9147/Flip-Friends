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
    CameraAndSystem = 2,
    SharedP1 = 3,
    SharedP2 = 4
}

public enum SharedKeyboardSlot
{
    None = 0,
    Player1 = 1,
    Player2 = 2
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
    public SharedKeyboardSlot SharedSlot;
    public InputAction Action;
    public int BindingIndex;
    public Player2KeyboardAction SharedAction;

    public bool IsSharedKeyboard => SharedSlot != SharedKeyboardSlot.None;

    public string CurrentPath => SharedSlot switch
    {
        SharedKeyboardSlot.Player1 => Player1SharedKeyboardBindings.GetPath(SharedAction),
        SharedKeyboardSlot.Player2 => Player2KeyboardBindings.GetPath(SharedAction),
        _ => (Action != null && BindingIndex >= 0 && BindingIndex < Action.bindings.Count
            ? Action.bindings[BindingIndex].effectivePath
            : string.Empty)
    };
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
        ("SharedView", KeyBindingSection.CameraAndSystem),
        ("SplitView", KeyBindingSection.CameraAndSystem),
        ("Menu", KeyBindingSection.CameraAndSystem)
    };

    private static readonly string[] SharedCommonCameraActions =
    {
        "Previous",
        "Next",
        "SharedView",
        "SplitView"
    };

    // 공유/분할 화면은 오프라인 로컬 2인 전용이다. 1P 키보드 탭에 두면 쓸 일이 없고,
    // 그 탭의 재설정은 1·2P 공유 키와 충돌 검사를 하지 않아 공유 키보드의 다른 키와 겹칠 수 있다.
    private static readonly HashSet<string> TwoPlayerViewActions = new() { "SharedView", "SplitView" };

    private static readonly Player2KeyboardAction[] OrderedSharedActions =
    {
        Player2KeyboardAction.MoveUp,
        Player2KeyboardAction.MoveDown,
        Player2KeyboardAction.MoveLeft,
        Player2KeyboardAction.MoveRight,
        Player2KeyboardAction.Jump,
        Player2KeyboardAction.Interact,
        Player2KeyboardAction.Sprint,
        Player2KeyboardAction.Reset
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
            AppendSharedEntries(list, tab, SharedKeyboardSlot.Player1, KeyBindingSection.SharedP1);
            AppendSharedEntries(list, tab, SharedKeyboardSlot.Player2, KeyBindingSection.SharedP2);
            AppendSharedCommonCameraEntries(list, tab);
            return list;
        }

        if (inputActions == null) return list;
        InputActionMap playerMap = inputActions.FindActionMap("Player", false);
        if (playerMap == null) return list;

        bool isGamepadTab = tab == KeyBindingTab.Gamepad;
        foreach (var (actionName, section) in OrderedActions)
        {
            if (!isGamepadTab && TwoPlayerViewActions.Contains(actionName)) continue;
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
                    SharedSlot = SharedKeyboardSlot.None,
                    Action = action,
                    BindingIndex = i
                });
            }
        }

        return list;
    }

    private static void AppendSharedEntries(List<KeyBindingEntry> list, KeyBindingTab tab, SharedKeyboardSlot slot, KeyBindingSection section)
    {
        foreach (var sharedAction in OrderedSharedActions)
        {
            string displayText = slot == SharedKeyboardSlot.Player1
                ? Player1SharedKeyboardBindings.GetDisplayString(sharedAction)
                : Player2KeyboardBindings.GetDisplayString(sharedAction);

            list.Add(new KeyBindingEntry
            {
                Tab = tab,
                Section = section,
                ActionDisplayName = GetSharedActionDisplayName(sharedAction),
                BindingDisplayText = displayText,
                SharedSlot = slot,
                SharedAction = sharedAction
            });
        }
    }

    private void AppendSharedCommonCameraEntries(List<KeyBindingEntry> list, KeyBindingTab tab)
    {
        if (inputActions == null) return;
        InputActionMap playerMap = inputActions.FindActionMap("Player", false);
        if (playerMap == null) return;

        foreach (string actionName in SharedCommonCameraActions)
        {
            InputAction action = playerMap.FindAction(actionName, false);
            if (action == null) continue;

            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || !IsKeyboardBinding(binding)) continue;

                list.Add(new KeyBindingEntry
                {
                    Tab = tab,
                    Section = KeyBindingSection.CameraAndSystem,
                    ActionDisplayName = GetBindingActionName(action, binding),
                    BindingDisplayText = FormatBindingDisplay(binding.effectivePath, isGamepadTab: false),
                    SharedSlot = SharedKeyboardSlot.None,
                    Action = action,
                    BindingIndex = i
                });
            }
        }
    }

    public void StartRebind(KeyBindingEntry entry, Action<KeyRebindResult> onCompleted)
    {
        if (entry == null || IsRebinding) return;
        EnsureLoaded();

        if (entry.IsSharedKeyboard)
        {
            StartSharedRebind(entry, onCompleted);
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

    private void StartSharedRebind(KeyBindingEntry entry, Action<KeyRebindResult> onCompleted)
    {
        string previousPath = entry.CurrentPath;
        CleanupTempPlayer2Action();
        tempPlayer2Action = new InputAction("SharedKeyboardRebind", InputActionType.Button, previousPath);
        SetUiNavigationBlocked(true);

        activeOperation = tempPlayer2Action.PerformInteractiveRebinding(0)
            .WithControlsExcluding("Mouse")
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnComplete(op => CompleteSharedRebind(entry, previousPath, onCompleted))
            .OnCancel(op => CancelSharedRebind(onCompleted))
            .Start();
    }

    private void CompletePrimaryRebind(KeyBindingEntry entry, string previousPath, Action<KeyRebindResult> onCompleted)
    {
        FinishRebindCleanup(entry.Action);
        string newPath = entry.CurrentPath;

        // 1·2P 공유 키보드 탭의 공용 카메라 키는 공유 1P·2P 키와 교차 충돌을 차단한다.
        if (entry.Tab == KeyBindingTab.Keyboard2P)
        {
            if (Player1SharedKeyboardBindings.TryFindActionUsingPath(newPath, out Player2KeyboardAction p1Conflict))
            {
                ApplyPathOverride(entry.Action, entry.BindingIndex, previousPath);
                SaveBindings();
                BindingsChanged?.Invoke();
                onCompleted?.Invoke(new KeyRebindResult(
                    KeyRebindStatus.BlockedByOtherPlayer,
                    GetSharedActionDisplayName(p1Conflict),
                    GetSectionDisplayName(KeyBindingSection.SharedP1)));
                return;
            }
            if (Player2KeyboardBindings.TryFindActionUsingPath(newPath, out Player2KeyboardAction p2Conflict))
            {
                ApplyPathOverride(entry.Action, entry.BindingIndex, previousPath);
                SaveBindings();
                BindingsChanged?.Invoke();
                onCompleted?.Invoke(new KeyRebindResult(
                    KeyRebindStatus.BlockedByOtherPlayer,
                    GetSharedActionDisplayName(p2Conflict),
                    GetSectionDisplayName(KeyBindingSection.SharedP2)));
                return;
            }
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

    private void CompleteSharedRebind(KeyBindingEntry entry, string previousPath, Action<KeyRebindResult> onCompleted)
    {
        string rawPath = tempPlayer2Action != null && tempPlayer2Action.bindings.Count > 0
            ? tempPlayer2Action.bindings[0].effectivePath
            : string.Empty;
        string normalizedPath = SharedKeyboardProfile.NormalizePath(rawPath);

        FinishRebindCleanup(null);
        CleanupTempPlayer2Action();

        if (string.IsNullOrEmpty(normalizedPath))
        {
            onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Canceled));
            return;
        }

        bool isPlayer2 = entry.SharedSlot == SharedKeyboardSlot.Player2;

        // 2인 공유 키보드에서는 1P와 2P가 같은 물리 키보드를 나누므로 교차 충돌을 차단한다.
        bool hasOtherConflict = isPlayer2
            ? Player1SharedKeyboardBindings.TryFindActionUsingPath(normalizedPath, out Player2KeyboardAction otherAction)
            : Player2KeyboardBindings.TryFindActionUsingPath(normalizedPath, out otherAction);
        if (hasOtherConflict)
        {
            BindingsChanged?.Invoke();
            string otherLabel = GetSectionDisplayName(isPlayer2 ? KeyBindingSection.SharedP1 : KeyBindingSection.SharedP2);
            onCompleted?.Invoke(new KeyRebindResult(
                KeyRebindStatus.BlockedByOtherPlayer,
                GetSharedActionDisplayName(otherAction),
                otherLabel));
            return;
        }

        // 1·2P 공유 키보드 공용 카메라 키와도 중복을 차단한다.
        KeyBindingEntry commonConflict = FindDuplicateInPrimaryTab(KeyBindingTab.Keyboard2P, normalizedPath, null, -1);
        if (commonConflict != null)
        {
            BindingsChanged?.Invoke();
            onCompleted?.Invoke(new KeyRebindResult(
                KeyRebindStatus.BlockedByOtherPlayer,
                commonConflict.ActionDisplayName,
                GetSectionDisplayName(KeyBindingSection.CameraAndSystem)));
            return;
        }

        // 같은 플레이어(공유 1P 내부 또는 공유 2P 내부) 중복이면 두 액션의 키를 맞바꾼다.
        bool hasSelfConflict = isPlayer2
            ? Player2KeyboardBindings.TryFindActionUsingPath(normalizedPath, out Player2KeyboardAction conflictAction, entry.SharedAction)
            : Player1SharedKeyboardBindings.TryFindActionUsingPath(normalizedPath, out conflictAction, entry.SharedAction);
        if (hasSelfConflict)
        {
            if (isPlayer2)
            {
                Player2KeyboardBindings.SetPath(conflictAction, previousPath);
                Player2KeyboardBindings.SetPath(entry.SharedAction, normalizedPath);
            }
            else
            {
                Player1SharedKeyboardBindings.SetPath(conflictAction, previousPath);
                Player1SharedKeyboardBindings.SetPath(entry.SharedAction, normalizedPath);
            }
            BindingsChanged?.Invoke();
            onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Swapped, GetSharedActionDisplayName(conflictAction)));
            return;
        }

        if (isPlayer2) Player2KeyboardBindings.SetPath(entry.SharedAction, normalizedPath);
        else Player1SharedKeyboardBindings.SetPath(entry.SharedAction, normalizedPath);
        BindingsChanged?.Invoke();
        onCompleted?.Invoke(new KeyRebindResult(KeyRebindStatus.Completed));
    }

    private void CancelSharedRebind(Action<KeyRebindResult> onCompleted)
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
            if (candidate.IsSharedKeyboard) continue;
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
        Player1SharedKeyboardBindings.EnsureLoaded();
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
            Player1SharedKeyboardBindings.ResetToDefaults();
            Player2KeyboardBindings.ResetToDefaults();
            if (inputActions != null)
            {
                InputActionMap sharedPlayerMap = inputActions.FindActionMap("Player", false);
                if (sharedPlayerMap != null)
                {
                    foreach (string actionName in SharedCommonCameraActions)
                    {
                        InputAction action = sharedPlayerMap.FindAction(actionName, false);
                        if (action == null) continue;
                        for (int i = 0; i < action.bindings.Count; i++)
                        {
                            InputBinding binding = action.bindings[i];
                            if (!binding.isComposite && IsKeyboardBinding(binding))
                                action.RemoveBindingOverride(i);
                        }
                    }
                    SaveBindings();
                }
            }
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
        Player1SharedKeyboardBindings.ResetToDefaults();
        Player2KeyboardBindings.ResetToDefaults();
        BindingsChanged?.Invoke();
    }

    public static string GetTabDisplayName(KeyBindingTab tab) => tab switch
    {
        KeyBindingTab.Keyboard1P => GameLanguage.Lookup("keys.tab.solo-keyboard", "1P 키보드"),
        KeyBindingTab.Keyboard2P => GameLanguage.Lookup("keys.tab.shared-keyboard", "1·2P 키보드"),
        KeyBindingTab.Gamepad => GameLanguage.Lookup("keys.tab.pad", "패드"),
        _ => string.Empty
    };

    public static string GetSectionDisplayName(KeyBindingSection section) => section switch
    {
        KeyBindingSection.Movement => GameLanguage.Get("keys.section.movement"),
        KeyBindingSection.Actions => GameLanguage.Get("keys.section.actions"),
        KeyBindingSection.CameraAndSystem => GameLanguage.Get("keys.section.camera-system"),
        KeyBindingSection.SharedP1 => GameLanguage.Lookup("keys.section.shared-p1", "1P (좌측)"),
        KeyBindingSection.SharedP2 => GameLanguage.Lookup("keys.section.shared-p2", "2P (우측)"),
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

    private static string GetSharedActionDisplayName(Player2KeyboardAction action) => action switch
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
        "SharedView" => GameLanguage.Get("keys.shared-view"),
        "SplitView" => GameLanguage.Get("keys.split-view"),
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
