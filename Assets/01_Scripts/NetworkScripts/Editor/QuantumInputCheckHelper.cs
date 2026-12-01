using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;

// 에디터 입력 검사에서 포커스 정책·갱신 모드·가상 키보드·사용자 키 바인딩을 격리하고 종료 시 원복한다.
internal sealed class QuantumInputCheckHelper : IDisposable
{
    public const string PrimaryBindingsKey = "bindings";

    private readonly bool hadPrimaryBindings;
    private readonly string previousPrimaryBindings;
    private readonly bool hadSharedPlayer1Bindings;
    private readonly string previousSharedPlayer1Bindings;
    private readonly bool hadPlayer2Bindings;
    private readonly string previousPlayer2Bindings;
    private readonly InputSettings inputSettings;
    private readonly InputSettings.BackgroundBehavior previousBackgroundBehavior;
    private readonly InputSettings.EditorInputBehaviorInPlayMode previousEditorInputBehavior;
    private readonly InputSettings.UpdateMode previousUpdateMode;
    private readonly Keyboard previousKeyboard;
    private readonly bool wasPreviousKeyboardEnabled;
    private readonly (InputUser User, InputDevice[] Devices)[] pairedDevices;
    private readonly EventSystem eventSystem;
    private readonly bool wasEventSystemEnabled;
    private readonly PlayerInput uiPlayerInput;
    private readonly bool wasUiPlayerInputEnabled;
    private bool isDisposed;

    public Keyboard Keyboard { get; }

    private QuantumInputCheckHelper()
    {
        hadPrimaryBindings = PlayerPrefs.HasKey(PrimaryBindingsKey);
        previousPrimaryBindings = PlayerPrefs.GetString(PrimaryBindingsKey, string.Empty);
        hadSharedPlayer1Bindings = PlayerPrefs.HasKey(Player1SharedKeyboardBindings.PreferenceKey);
        previousSharedPlayer1Bindings = PlayerPrefs.GetString(Player1SharedKeyboardBindings.PreferenceKey, string.Empty);
        hadPlayer2Bindings = PlayerPrefs.HasKey(Player2KeyboardBindings.PreferenceKey);
        previousPlayer2Bindings = PlayerPrefs.GetString(Player2KeyboardBindings.PreferenceKey, string.Empty);

        inputSettings = InputSystem.settings;
        previousBackgroundBehavior = inputSettings.backgroundBehavior;
        previousEditorInputBehavior = inputSettings.editorInputBehaviorInPlayMode;
        previousUpdateMode = inputSettings.updateMode;
        previousKeyboard = Keyboard.current;
        wasPreviousKeyboardEnabled = previousKeyboard?.enabled == true;
        pairedDevices = PlayerInput.all.Select(input => (User: input.user, Devices: input.devices.ToArray())).ToArray();

        // 합성 키 입력(Space·Enter·방향키 등)이 Main 씬의 UI 버튼을 누르지 않도록 검사 동안 UI 입력을 잠시 끈다.
        eventSystem = EventSystem.current;
        wasEventSystemEnabled = eventSystem != null && eventSystem.enabled;
        if (wasEventSystemEnabled) eventSystem.enabled = false;
        uiPlayerInput = InputManager.instance != null ? InputManager.instance.GetComponent<PlayerInput>() : null;
        wasUiPlayerInputEnabled = uiPlayerInput != null && uiPlayerInput.enabled;
        if (wasUiPlayerInputEnabled) uiPlayerInput.enabled = false;

        // 포커스 없는 에디터 실행에서도 합성 입력이 게임 갱신 버퍼로 전달되도록 임시 전환한다.
        inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        inputSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;

        Keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(Keyboard);
        Keyboard.MakeCurrent();

        ResetAllBindingsForCheck();
    }

    public static QuantumInputCheckHelper Begin() => new();

    public static void ResetAllBindingsForCheck()
    {
        PlayerPrefs.DeleteKey(PrimaryBindingsKey);
        Player1SharedKeyboardBindings.ResetToDefaults();
        Player2KeyboardBindings.ResetToDefaults();
    }

    public Key KeyForPath(string controlPath)
    {
        var control = InputControlPath.TryFindControl(Keyboard, controlPath) as KeyControl;
        if (control == null)
            throw new InvalidOperationException("검사 키보드에서 바인딩 경로를 찾지 못했습니다: " + controlPath);
        return control.keyCode;
    }

    public Key KeyForDefaultAction(string actionName, string compositePart = null)
    {
        if (InputSystem.actions == null)
            throw new InvalidOperationException("기본 InputSystem.actions 자산을 찾을 수 없습니다.");
        var playerMap = InputSystem.actions.FindActionMap("Player", true);
        var action = playerMap.FindAction(actionName, true);
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var binding = action.bindings[i];
            if (binding.isComposite) continue;
            if (!binding.path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase)) continue;
            if (compositePart != null && (!binding.isPartOfComposite || !string.Equals(binding.name, compositePart, StringComparison.OrdinalIgnoreCase)))
                continue;
            return KeyForPath(binding.path);
        }
        throw new InvalidOperationException($"기본 키보드 바인딩을 찾지 못했습니다: Player/{actionName} ({compositePart ?? "single"})");
    }

    public static async Task AfterGameInputUpdate(Action verify)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void AfterUpdate()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.onAfterUpdate -= AfterUpdate;
            try { verify(); completion.TrySetResult(true); }
            catch (Exception error) { completion.TrySetException(error); }
        }

        // InputSystem.Update()는 에디터 호출 문맥에서 Editor 버퍼를 선택할 수 있다. 실제 게임 입력과 같은 시점에서 판정한다.
        InputSystem.onAfterUpdate += AfterUpdate;
        try
        {
            if (await Task.WhenAny(completion.Task, Task.Delay(10000)) != completion.Task)
                throw new InvalidOperationException("게임 입력 갱신 제한 시간");
            await completion.Task;
        }
        finally { InputSystem.onAfterUpdate -= AfterUpdate; }
    }

    public void Dispose()
    {
        if (isDisposed) return;
        isDisposed = true;

        RestorePreference(PrimaryBindingsKey, hadPrimaryBindings, previousPrimaryBindings);
        RestorePreference(Player1SharedKeyboardBindings.PreferenceKey, hadSharedPlayer1Bindings, previousSharedPlayer1Bindings);
        RestorePreference(Player2KeyboardBindings.PreferenceKey, hadPlayer2Bindings, previousPlayer2Bindings);
        PlayerPrefs.Save();
        Player1SharedKeyboardBindings.Reload();
        Player2KeyboardBindings.Reload();

        if (Keyboard is { added: true }) InputSystem.RemoveDevice(Keyboard);
        // 가상 키보드로 자동 전환된 UI 입력을 검사 전 장치에 다시 연결한다.
        foreach (var paired in pairedDevices)
        {
            if (!paired.User.valid) continue;
            foreach (var device in paired.Devices.Where(device => device.added))
                InputUser.PerformPairingWithDevice(device, paired.User);
        }
        if (previousKeyboard is { added: true }) previousKeyboard.MakeCurrent();

        inputSettings.editorInputBehaviorInPlayMode = previousEditorInputBehavior;
        inputSettings.backgroundBehavior = previousBackgroundBehavior;
        inputSettings.updateMode = previousUpdateMode;
        if (wasPreviousKeyboardEnabled && previousKeyboard is { added: true, enabled: false })
            InputSystem.EnableDevice(previousKeyboard);
        if (wasUiPlayerInputEnabled && uiPlayerInput != null) uiPlayerInput.enabled = true;
        if (wasEventSystemEnabled && eventSystem != null) eventSystem.enabled = true;
    }

    private static void RestorePreference(string key, bool hadKey, string value)
    {
        if (hadKey) PlayerPrefs.SetString(key, value);
        else PlayerPrefs.DeleteKey(key);
    }
}
