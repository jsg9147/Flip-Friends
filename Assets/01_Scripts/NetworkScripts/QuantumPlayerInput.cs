using System;
using System.Collections.Generic;
using Photon.Deterministic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlipFriends.Network
{
    public enum LocalInputDeviceKind
    {
        Keyboard1 = 0,
        Keyboard2 = 1,
        Gamepad1 = 2,
        Gamepad2 = 3,
        Gamepad3 = 4,
        Gamepad4 = 5
    }

    public sealed class QuantumPlayerInput : IDisposable
    {
        private const string SharedViewActionName = "SharedView";
        private const string SplitViewActionName = "SplitView";
        private const string PreviousCameraActionName = "Previous";
        private const string NextCameraActionName = "Next";

        private readonly InputActionAsset[] actions;
        private readonly Gamepad[] pads;
        private readonly LocalInputDeviceKind[] slotKinds;
        private readonly IReadOnlyList<Gamepad> assignedGamepads;
        private readonly bool isSharedDeviceSlot;
        private readonly bool isSharedKeyboardMode;
        private Keyboard keyboard;
        private InputActionAsset sharedKeyboardActions;
        private (string Previous, string Next) sharedKeyboardSpectatorHints;
        private readonly string savedBindings;
        private readonly (string Up, string Down, string Interact, string Jump, string Previous, string Next, string Move)[] playHints;
        private (string Up, string Down, string Interact, string Jump, string Previous, string Next, string Move) sharedGamepadHints;
        private bool isSharedGamepadActive;
        private string firstMove, secondMove;
        private bool isDisposed;
        public static int ActiveDeviceSubscriptions { get; private set; }

        public QuantumPlayerInput(int slots, int keyboardCount, bool isSharedDeviceSlot = false)
            : this(BuildDefaultSlots(slots, keyboardCount), isSharedDeviceSlot)
        {
        }

        public QuantumPlayerInput(IReadOnlyList<LocalInputDeviceKind> assignments, bool isSharedDeviceSlot = false)
            : this(assignments, isSharedDeviceSlot, null)
        {
        }

        internal QuantumPlayerInput(IReadOnlyList<LocalInputDeviceKind> assignments, bool isSharedDeviceSlot,
            IReadOnlyList<Gamepad> assignedGamepads)
        {
            if (assignments == null) throw new ArgumentNullException(nameof(assignments));
            slotKinds = new LocalInputDeviceKind[assignments.Count];
            playHints = new (string, string, string, string, string, string, string)[assignments.Count];
            for (int i = 0; i < assignments.Count; i++) slotKinds[i] = assignments[i];
            this.isSharedDeviceSlot = isSharedDeviceSlot;
            isSharedKeyboardMode = !isSharedDeviceSlot && HasSharedKeyboard(slotKinds);
            this.assignedGamepads = assignedGamepads;
            actions = new InputActionAsset[slotKinds.Length];
            pads = new Gamepad[slotKinds.Length];
            savedBindings = PlayerPrefs.GetString("bindings", string.Empty);
            try { AssignDevices(); }
            catch
            {
                ReleaseSharedKeyboardActions();
                for (int slot = 0; slot < actions.Length; slot++) Release(slot);
                throw;
            }
            InputSystem.onDeviceChange += OnDeviceChange;
            ActiveDeviceSubscriptions++;
        }

        private static LocalInputDeviceKind[] BuildDefaultSlots(int slots, int keyboardCount)
        {
            var result = new LocalInputDeviceKind[Math.Max(0, slots)];
            int padIndex = 0;
            for (int i = 0; i < result.Length; i++)
            {
                if (i < keyboardCount && i == 0) result[i] = LocalInputDeviceKind.Keyboard1;
                else if (i < keyboardCount && i == 1) result[i] = LocalInputDeviceKind.Keyboard2;
                else result[i] = LocalInputDeviceKind.Gamepad1 + Math.Min(padIndex++, 3);
            }
            return result;
        }

        public static bool IsKeyboardKind(LocalInputDeviceKind kind) =>
            kind == LocalInputDeviceKind.Keyboard1 || kind == LocalInputDeviceKind.Keyboard2;

        // 오프라인에서 키보드 1P·2P를 동시에 배정했을 때만 2인 공유 키보드 세팅을 사용한다.
        private static bool HasSharedKeyboard(IReadOnlyList<LocalInputDeviceKind> kinds)
        {
            bool hasP1 = false;
            bool hasP2 = false;
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] == LocalInputDeviceKind.Keyboard1) hasP1 = true;
                else if (kinds[i] == LocalInputDeviceKind.Keyboard2) hasP2 = true;
            }
            return hasP1 && hasP2;
        }

        public static int GamepadSlotIndex(LocalInputDeviceKind kind) =>
            IsKeyboardKind(kind) ? -1 : (int)kind - (int)LocalInputDeviceKind.Gamepad1;

        internal static bool IsConnected(Gamepad pad) => pad is { added: true, enabled: true };

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad || device is Keyboard) AssignDevices();
        }

        private void AssignDevices()
        {
            if (slotKinds.Length == 0) return;
            if (isSharedDeviceSlot)
            {
                var nextKeyboard = Keyboard.current;
                var nextPad = Gamepad.current;
                if (nextKeyboard == keyboard && nextPad == pads[0] && actions[0] != null) return;
                keyboard = nextKeyboard;
                pads[0] = nextPad;
                if (keyboard != null && nextPad != null) SetDevices(0, keyboard, nextPad);
                else SetDevices(0, (InputDevice)keyboard ?? nextPad);
                return;
            }

            var currentKeyboard = Keyboard.current;
            bool keyboardChanged = keyboard != currentKeyboard;
            keyboard = currentKeyboard;

            for (int slot = 0; slot < slotKinds.Length; slot++)
            {
                if (slotKinds[slot] == LocalInputDeviceKind.Keyboard1)
                {
                    if (isSharedKeyboardMode)
                    {
                        // 2인 공유 키보드 1P는 별도 공유 키맵(Player1SharedKeyboardBindings)을 직접 읽는다.
                        Release(slot);
                    }
                    else if (keyboardChanged || actions[slot] == null)
                    {
                        SetDevices(slot, keyboard);
                    }
                }
                else if (slotKinds[slot] == LocalInputDeviceKind.Keyboard2)
                {
                    // 2인 공유 키보드 2P는 별도 공유 키맵(Player2KeyboardBindings)을 직접 읽는다.
                    Release(slot);
                }
            }

            UpdateSharedKeyboardActions(keyboardChanged);

            for (int slot = 0; slot < slotKinds.Length; slot++)
            {
                int preferredIndex = GamepadSlotIndex(slotKinds[slot]);
                if (preferredIndex < 0) continue;
                if (assignedGamepads != null)
                {
                    var assigned = preferredIndex < assignedGamepads.Count ? assignedGamepads[preferredIndex] : null;
                    var connected = IsConnected(assigned) ? assigned : null;
                    if (pads[slot] != connected || connected != null && actions[slot] == null)
                    {
                        pads[slot] = connected;
                        SetDevices(slot, connected);
                    }
                    continue;
                }
                if (pads[slot] != null && pads[slot].added) continue;
                pads[slot] = null;

                Gamepad chosen = null;
                if (preferredIndex < Gamepad.all.Count)
                {
                    var candidate = Gamepad.all[preferredIndex];
                    if (candidate.added && Array.IndexOf(pads, candidate) < 0) chosen = candidate;
                }
                if (chosen == null)
                {
                    foreach (var pad in Gamepad.all)
                    {
                        if (!pad.added || Array.IndexOf(pads, pad) >= 0) continue;
                        chosen = pad;
                        break;
                    }
                }
                pads[slot] = chosen;
                SetDevices(slot, pads[slot]);
            }
        }

        private bool NeedsSharedKeyboardActions()
        {
            if (isSharedDeviceSlot) return false;
            for (int slot = 0; slot < slotKinds.Length; slot++)
            {
                if (slotKinds[slot] == LocalInputDeviceKind.Keyboard2 ||
                    (isSharedKeyboardMode && slotKinds[slot] == LocalInputDeviceKind.Keyboard1))
                    return true;
            }
            return false;
        }

        // 공유 키보드 슬롯은 이동 입력을 별도 프로필로 읽어 actions[slot]이 비어 있으므로,
        // 공용 카메라 전환 액션을 받을 키보드 자산을 따로 유지한다.
        private void UpdateSharedKeyboardActions(bool keyboardChanged)
        {
            if (!NeedsSharedKeyboardActions() || keyboard == null)
            {
                ReleaseSharedKeyboardActions();
                return;
            }
            if (!keyboardChanged && sharedKeyboardActions != null) return;
            ReleaseSharedKeyboardActions();
            sharedKeyboardActions = CreatePlayerAsset(new InputDevice[] { keyboard }, applyKeyboardMoveDefaults: false);
            if (sharedKeyboardActions != null)
                sharedKeyboardSpectatorHints = BuildSpectatorHints(sharedKeyboardActions.FindActionMap("Player", true), null);
        }

        private InputActionAsset CreatePlayerAsset(InputDevice[] devices, bool applyKeyboardMoveDefaults)
        {
            if (devices == null || devices.Length == 0 || devices[0] == null || InputSystem.actions == null)
                return null;
            var asset = UnityEngine.Object.Instantiate(InputSystem.actions);
            asset.Disable();
            asset.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(savedBindings))
            {
                try { asset.LoadBindingOverridesFromJson(savedBindings); }
                catch (Exception error) { Debug.LogWarning("[Quantum] 키 설정을 읽지 못했습니다. " + error.Message); }
            }
            var map = asset.FindActionMap("Player", true);
            if (applyKeyboardMoveDefaults && devices[0] is Keyboard)
            {
                var move = map.FindAction("Move", true);
                string[] defaultKeys = { "upArrow", "downArrow", "leftArrow", "rightArrow" };
                for (int i = 0; i < defaultKeys.Length; i++)
                    if (move.bindings[i + 1].overridePath == null)
                        move.ApplyBindingOverride(i + 1, "<Keyboard>/" + defaultKeys[i]);
            }
            asset.devices = devices;
            map.Enable();
            return asset;
        }

        private void SetDevices(int slot, params InputDevice[] devices)
        {
            Release(slot);
            playHints[slot] = default;
            var asset = CreatePlayerAsset(devices, applyKeyboardMoveDefaults: true);
            if (asset == null) return;
            actions[slot] = asset;
            var map = asset.FindActionMap("Player", true);
            var pad = devices[0] as Gamepad;
            playHints[slot] = BuildPlayHints(map, pad);
            if (isSharedDeviceSlot && devices.Length > 1)
            {
                sharedGamepadHints = BuildPlayHints(map, pads[slot]);
                map.actionTriggered += TrackHintDevice;
            }
        }

        private void TrackHintDevice(InputAction.CallbackContext context)
        {
            if (context.performed)
                isSharedGamepadActive = context.control.device is Gamepad;
        }

        private static (string Previous, string Next) BuildSpectatorHints(InputActionMap map, Gamepad pad)
        {
            string layout = pad == null ? "Keyboard" : "Gamepad";
            string fallbackPrevious = pad == null ? "1" : "이전";
            string fallbackNext = pad == null ? "2" : "다음";
            return (
                InputManager.BindingLabel(map.FindAction(PreviousCameraActionName), layout, null, fallbackPrevious, pad),
                InputManager.BindingLabel(map.FindAction(NextCameraActionName), layout, null, fallbackNext, pad));
        }

        private static (string Up, string Down, string Interact, string Jump, string Previous, string Next, string Move) BuildPlayHints(
            InputActionMap map, Gamepad pad)
        {
            string layout = pad == null ? "Keyboard" : "Gamepad";
            var movement = map.FindAction("Move");
            var spectator = BuildSpectatorHints(map, pad);
            var left = InputManager.BindingLabel(movement, layout, "left", "←", pad);
            var right = InputManager.BindingLabel(movement, layout, "right", "→", pad);
            return (
                InputManager.BindingLabel(movement, layout, "up", "위", pad),
                InputManager.BindingLabel(movement, layout, "down", "아래", pad),
                InputManager.BindingLabel(map.FindAction("Interact"), layout, null, "들기", pad),
                InputManager.BindingLabel(map.FindAction("Jump"), layout, null, "점프", pad),
                spectator.Previous,
                spectator.Next,
                left == right ? left : left + " / " + right);
        }

        internal (string Up, string Down, string Interact, string Jump, string Previous, string Next, string Move) GetPlayHints(int slot)
        {
            if (slot < 0 || slot >= slotKinds.Length) return ("위", "아래", "들기", "점프", "1", "2", "← / →");
            if (isSharedDeviceSlot && isSharedGamepadActive && sharedGamepadHints.Up != null)
                return sharedGamepadHints;
            (string Previous, string Next) sharedSpectator =
                sharedKeyboardSpectatorHints.Previous != null ? sharedKeyboardSpectatorHints : ("1", "2");
            if (isSharedKeyboardMode && slotKinds[slot] == LocalInputDeviceKind.Keyboard1)
            {
                var hints = Player1SharedKeyboardBindings.GetPlayHints();
                return (hints.Up, hints.Down, hints.Interact, hints.Jump, sharedSpectator.Previous, sharedSpectator.Next,
                    firstMove ??= Player1SharedKeyboardBindings.GetDisplayString(Player2KeyboardAction.MoveLeft) + " / " +
                    Player1SharedKeyboardBindings.GetDisplayString(Player2KeyboardAction.MoveRight));
            }
            if (slotKinds[slot] == LocalInputDeviceKind.Keyboard2)
            {
                var hints = Player2KeyboardBindings.GetPlayHints();
                return (hints.Up, hints.Down, hints.Interact, hints.Jump, sharedSpectator.Previous, sharedSpectator.Next,
                    secondMove ??= Player2KeyboardBindings.GetDisplayString(Player2KeyboardAction.MoveLeft) + " / " +
                    Player2KeyboardBindings.GetDisplayString(Player2KeyboardAction.MoveRight));
            }
            if (playHints[slot].Up != null) return playHints[slot];
            return slotKinds[slot] == LocalInputDeviceKind.Keyboard1
                ? ("Up", "Down", "Z", "Space", "1", "2", "← / →")
                : ("위", "아래", "들기", "점프", "이전", "다음", "← / →");
        }

        public Quantum.Input ReadSlot(int slot)
        {
            if (slot < 0 || slot >= actions.Length) return default;
            var kind = slotKinds[slot];
            if (isSharedKeyboardMode && kind == LocalInputDeviceKind.Keyboard1)
                return ReadSharedKeyboard(keyboard, isPlayer2: false);
            if (!isSharedDeviceSlot && kind == LocalInputDeviceKind.Keyboard2)
                return ReadSharedKeyboard(keyboard, isPlayer2: true);
            var asset = actions[slot];
            if (asset == null)
                return kind == LocalInputDeviceKind.Keyboard1 ? ReadKeyboard(keyboard, 0) : default;
            var map = asset.FindActionMap("Player", true);
            var move = map.FindAction("Move", true).ReadValue<Vector2>();
            if (IsKeyboardKind(kind) && (!isSharedDeviceSlot || map.FindAction("Move").activeControl?.device is Keyboard))
                move = new Vector2(Math.Sign(move.x), Math.Sign(move.y));
            return new Quantum.Input
            {
                Horizontal = FP.FromFloat_UNSAFE(move.x),
                Vertical = FP.FromFloat_UNSAFE(move.y),
                Jump = map.FindAction("Jump", true).IsPressed(),
                Run = map.FindAction("Sprint", true).IsPressed(),
                Interact = map.FindAction("Interact", true).IsPressed(),
                Reset = map.FindAction("Reset", true).IsPressed()
            };
        }

        // 로컬 표시 전용 화면 전환 요청을 배정된 키보드·게임패드 자산에서 눌린 순간 한 번만 읽는다.
        public CameraViewRequest ReadCameraViewRequest()
        {
            var (hasShared, hasSplit) = ReadActionPairPressedThisFrame(SharedViewActionName, SplitViewActionName);
            if (hasShared == hasSplit) return CameraViewRequest.None;
            return hasShared ? CameraViewRequest.Shared : CameraViewRequest.Split;
        }

        // 온라인 관전 중 이전/다음 대상 전환 요청을 배정된 키보드·게임패드 자산에서 눌린 순간 한 번만 읽는다.
        public SpectatorStep ReadSpectatorStep()
        {
            var (hasPrevious, hasNext) = ReadActionPairPressedThisFrame(PreviousCameraActionName, NextCameraActionName);
            if (hasPrevious == hasNext) return SpectatorStep.None;
            return hasNext ? SpectatorStep.Next : SpectatorStep.Previous;
        }

        private (bool First, bool Second) ReadActionPairPressedThisFrame(string firstActionName, string secondActionName)
        {
            if (isDisposed) return (false, false);
            bool hasFirst = false;
            bool hasSecond = false;
            CheckActionPairPressed(sharedKeyboardActions, firstActionName, secondActionName, ref hasFirst, ref hasSecond);
            for (int slot = 0; slot < actions.Length; slot++)
                CheckActionPairPressed(actions[slot], firstActionName, secondActionName, ref hasFirst, ref hasSecond);
            return (hasFirst, hasSecond);
        }

        private static void CheckActionPairPressed(
            InputActionAsset asset,
            string firstActionName,
            string secondActionName,
            ref bool hasFirst,
            ref bool hasSecond)
        {
            if (asset == null) return;
            var map = asset.FindActionMap("Player", false);
            if (map == null) return;
            var firstAction = map.FindAction(firstActionName, false);
            if (firstAction != null && firstAction.WasPressedThisFrame()) hasFirst = true;
            var secondAction = map.FindAction(secondActionName, false);
            if (secondAction != null && secondAction.WasPressedThisFrame()) hasSecond = true;
        }

        private void ReleaseSharedKeyboardActions()
        {
            sharedKeyboardSpectatorHints = default;
            if (sharedKeyboardActions == null) return;
            sharedKeyboardActions.Disable();
            UnityEngine.Object.Destroy(sharedKeyboardActions);
            sharedKeyboardActions = null;
        }

        private void Release(int slot)
        {
            if (actions[slot] == null) return;
            if (isSharedDeviceSlot)
            {
                actions[slot].FindActionMap("Player", true).actionTriggered -= TrackHintDevice;
                sharedGamepadHints = default;
                isSharedGamepadActive = false;
            }
            actions[slot].Disable();
            UnityEngine.Object.Destroy(actions[slot]);
            actions[slot] = null;
        }

        public void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            InputSystem.onDeviceChange -= OnDeviceChange;
            ActiveDeviceSubscriptions--;
            ReleaseSharedKeyboardActions();
            for (int slot = 0; slot < actions.Length; slot++) Release(slot);
        }

        private static Quantum.Input ReadSharedKeyboard(Keyboard keyboard, bool isPlayer2)
        {
            if (keyboard == null || !keyboard.added) return default;
            Func<Player2KeyboardAction, bool> isPressed = isPlayer2
                ? action => Player2KeyboardBindings.IsActionPressed(keyboard, action)
                : action => Player1SharedKeyboardBindings.IsActionPressed(keyboard, action);
            return new Quantum.Input
            {
                Horizontal = (isPressed(Player2KeyboardAction.MoveRight) ? 1 : 0) - (isPressed(Player2KeyboardAction.MoveLeft) ? 1 : 0),
                Vertical = (isPressed(Player2KeyboardAction.MoveUp) ? 1 : 0) - (isPressed(Player2KeyboardAction.MoveDown) ? 1 : 0),
                Jump = isPressed(Player2KeyboardAction.Jump),
                Run = isPressed(Player2KeyboardAction.Sprint),
                Interact = isPressed(Player2KeyboardAction.Interact),
                Reset = isPressed(Player2KeyboardAction.Reset)
            };
        }

        private static Quantum.Input ReadKeyboard(Keyboard keyboard, int localSlot)
        {
            if (keyboard == null || !keyboard.added || localSlot < 0 || localSlot > 1) return default;
            if (localSlot == 1) return ReadSharedKeyboard(keyboard, isPlayer2: true);

            return new Quantum.Input
            {
                Horizontal = (keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.leftArrowKey.isPressed ? 1 : 0),
                Vertical = (keyboard.upArrowKey.isPressed ? 1 : 0) - (keyboard.downArrowKey.isPressed ? 1 : 0),
                Jump = keyboard.spaceKey.isPressed,
                Run = keyboard.leftShiftKey.isPressed,
                Interact = keyboard.zKey.isPressed,
                Reset = keyboard.rKey.isPressed
            };
        }

        public static Quantum.Input ReadScripted(int frame, int player) => new Quantum.Input
        {
            Horizontal = (frame / 120 + player) % 2 == 0 ? FP._1 : -FP._1,
            Jump = frame % 90 < 10
        };
    }
}
