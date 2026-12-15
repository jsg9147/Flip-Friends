using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using TMPro;

public class ObjectTransformEditor : MonoBehaviour
{
    private const float QuarterTurn = 90f;

    [Header("참조")]
    [SerializeField] private ObjectPlacer objectPlacer;

    [Header("편집")]
    [SerializeField] private float rotationStep = 15f;
    [SerializeField] private Color selectionColor = new(0.35f, 1f, 1f, 1f);

    private PlacedObjectView selectedView;
    private readonly HashSet<string> paintedGridPositions = new();
    private bool isPlacementDragging;
    private bool isDeleteMode;
    private bool isEditingPlaced;

    public PlacedObjectView SelectedView => selectedView;
    public bool IsDeleteMode => isDeleteMode;
    public event Action<bool> DeleteModeChanged;
    public event Action EditingChanged;

    // 우클릭으로 고른 장치가 있으면 그 장치를, 없으면 다음에 놓을 장치를 설정한다.
    public bool IsEditingPlaced => isEditingPlaced && selectedView != null && selectedView.Data != null;
    public MapDeviceDefinition EditingDevice => IsEditingPlaced
        ? MapDeviceCatalog.TryGet(selectedView.Data.prefabID, out MapDeviceDefinition definition) ? definition : null
        : isDeleteMode || objectPlacer == null ? null : objectPlacer.CurrentDevice;
    public MapDeviceSettings EditingSettings => IsEditingPlaced ? selectedView.Data.device : objectPlacer.CurrentDeviceSettings;

    private void Awake()
    {
        if (objectPlacer == null)
            objectPlacer = GetComponent<ObjectPlacer>();

        if (objectPlacer != null)
        {
            objectPlacer.PlacementChanged += RaiseEditingChanged;
            return;
        }

        Debug.LogError("ObjectTransformEditor의 ObjectPlacer 참조가 누락되었습니다.", this);
        enabled = false;
    }

    private void OnDestroy()
    {
        if (objectPlacer != null) objectPlacer.PlacementChanged -= RaiseEditingChanged;
    }

    private void RaiseEditingChanged() => EditingChanged?.Invoke();

    public void StepSetting(MapDeviceParameter parameter, int step)
    {
        MapDeviceDefinition device = EditingDevice;
        if (device == null || !device.TryGetRange(parameter, out MapDeviceRange range)) return;
        int value = device.Value(EditingSettings, parameter) + step;
        // 방향과 상태는 크고 작음이 없으므로 끝에서 처음으로 돌아간다.
        if (parameter is MapDeviceParameter.Direction or MapDeviceParameter.State)
            value = value > range.Maximum ? range.Minimum : value < range.Minimum ? range.Maximum : value;
        SetSetting(parameter, Mathf.Clamp(value, range.Minimum, range.Maximum));
    }

    private void SetSetting(MapDeviceParameter parameter, int value)
    {
        if (!IsEditingPlaced)
        {
            objectPlacer.CurrentDeviceSettings[parameter] = value;
            objectPlacer.RefreshPlacementPreview();
            return;
        }

        PlacedObjectData data = selectedView.Data;
        data.device ??= new MapDeviceSettings();
        data.device[parameter] = value;
        RebuildSelection();
    }

    private void RebuildSelection()
    {
        PlacedObjectView rebuilt = objectPlacer.RebuildView(selectedView);
        selectedView = null;
        Select(rebuilt);
        MapEditorManager.instance?.NotifyObjectChanged();
        RaiseEditingChanged();
    }

    private void Update()
    {
        HandlePointerRelease();
        if (isDeleteMode)
        {
            UpdateDeleteHover();
            HandleContinuousDelete();
        }
        else
        {
            HandleSecondaryPointer();
            HandlePrimaryPointer();
            HandleContinuousPlacement();
        }

        HandleKeyboard();
    }

    public void ClearSelection()
    {
        Select(null);
    }

    public void RotatePlacementPreview()
    {
        if (IsEditingPlaced)
        {
            TurnPlacedDevice();
            return;
        }

        SetDeleteMode(false);
        MapDeviceDefinition device = objectPlacer.CurrentDevice;
        if (device == null) objectPlacer.RotatePreview(rotationStep);
        else if (device.IsRotatable) objectPlacer.RotatePreview(QuarterTurn);
        else TurnDirection(device);
    }

    public void FlipPlacementPreview()
    {
        if (!IsEditingPlaced) SetDeleteMode(false);
        MapDeviceDefinition device = EditingDevice;
        if (device == null) objectPlacer.FlipPreview();
        else if (device.TryGetRange(MapDeviceParameter.Direction, out _)) SetSetting(MapDeviceParameter.Direction, OppositeOf(CurrentDirection(device)));
        else if (device.Kind == MapDeviceKind.Cannon) HalfTurnDevice();
    }

    private void TurnPlacedDevice()
    {
        MapDeviceDefinition device = EditingDevice;
        if (device.IsRotatable) TurnPlaced(QuarterTurn);
        else TurnDirection(device);
    }

    private void HalfTurnDevice()
    {
        if (IsEditingPlaced) TurnPlaced(QuarterTurn * 2f);
        else objectPlacer.RotatePreview(QuarterTurn * 2f);
    }

    private void TurnPlaced(float degrees)
    {
        selectedView.Data.rotation = Mathf.Repeat(selectedView.Data.rotation + degrees, 360f);
        RebuildSelection();
    }

    // 회전하지 않는 장치는 회전 버튼으로 이동 방향을 반시계로 돌린다. 좌우만 있는 벨트는 반대로 바꾼다.
    private void TurnDirection(MapDeviceDefinition device)
    {
        if (!device.TryGetRange(MapDeviceParameter.Direction, out MapDeviceRange range)) return;
        int current = CurrentDirection(device);
        int next = range.Maximum <= MapDeviceCatalog.DirectionLeft ? OppositeOf(current) : current switch
        {
            MapDeviceCatalog.DirectionRight => MapDeviceCatalog.DirectionUp,
            MapDeviceCatalog.DirectionUp => MapDeviceCatalog.DirectionLeft,
            MapDeviceCatalog.DirectionLeft => MapDeviceCatalog.DirectionDown,
            _ => MapDeviceCatalog.DirectionRight
        };
        SetSetting(MapDeviceParameter.Direction, next);
    }

    private int CurrentDirection(MapDeviceDefinition device) => device.Value(EditingSettings, MapDeviceParameter.Direction);

    private static int OppositeOf(int direction) => direction switch
    {
        MapDeviceCatalog.DirectionRight => MapDeviceCatalog.DirectionLeft,
        MapDeviceCatalog.DirectionLeft => MapDeviceCatalog.DirectionRight,
        MapDeviceCatalog.DirectionUp => MapDeviceCatalog.DirectionDown,
        _ => MapDeviceCatalog.DirectionUp
    };

    public bool ToggleDeleteMode()
    {
        SetDeleteMode(!isDeleteMode);
        return isDeleteMode;
    }

    public void ExitDeleteMode()
    {
        SetDeleteMode(false);
    }

    public void DeleteSelected()
    {
        if (!TryGetSelection(out PlacedObjectView view)) return;

        ClearSelection();
        objectPlacer.Remove(view);
    }

    private void HandlePrimaryPointer()
    {
        if (!IsPrimaryButton(button => button.wasPressedThisFrame) || IsPointerOverUI()) return;

        // 장치를 고쳐 보던 중의 첫 클릭은 선택만 풀어 원하지 않은 배치를 막는다.
        if (IsEditingPlaced)
        {
            ClearSelection();
            return;
        }

        ClearSelection();
        BeginPlacementDrag();
    }

    private void HandleSecondaryPointer()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.rightButton.wasPressedThisFrame || IsPointerOverUI()) return;

        PlacedObjectView view = objectPlacer.FindTopViewAt(objectPlacer.GetWorldMousePosition());
        bool isDevice = view != null && MapDeviceCatalog.IsDevice(view.Data?.prefabID);
        Select(isDevice ? view : null);
        isEditingPlaced = isDevice;
        RaiseEditingChanged();
    }

    private void BeginPlacementDrag()
    {
        isPlacementDragging = true;
        paintedGridPositions.Clear();
        PlaceAtCurrentGridPosition();
    }

    private void HandleContinuousPlacement()
    {
        if (!isPlacementDragging || !objectPlacer.CanPaintContinuously || !IsPrimaryButton(button => button.isPressed) || IsPointerOverUI()) return;
        PlaceAtCurrentGridPosition();
    }

    private void PlaceAtCurrentGridPosition()
    {
        Vector3 position = objectPlacer.GetSnappedWorldPosition();
        if (!paintedGridPositions.Add(objectPlacer.GetPlacementKey())) return;

        objectPlacer.TryPlaceCurrent(position);
    }

    private void UpdateDeleteHover()
    {
        if (IsPointerOverUI())
        {
            ClearSelection();
            return;
        }

        Select(objectPlacer.FindTopViewAt(objectPlacer.GetWorldMousePosition()));
    }

    private void HandleContinuousDelete()
    {
        if (!IsPrimaryButton(button => button.isPressed) || IsPointerOverUI()) return;
        if (!TryGetSelection(out PlacedObjectView view)) return;

        Select(null);
        objectPlacer.Remove(view);
    }

    private void HandlePointerRelease()
    {
        if (!IsPrimaryButton(button => button.wasReleasedThisFrame)) return;

        isPlacementDragging = false;
        paintedGridPositions.Clear();
    }

    private void HandleKeyboard()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || IsKeyboardInputBlocked()) return;

        if (keyboard.rKey.wasPressedThisFrame)
            RotatePlacementPreview();
        if (keyboard.fKey.wasPressedThisFrame)
            FlipPlacementPreview();
        if (!isDeleteMode &&
            (keyboard.deleteKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame))
            DeleteSelected();
        if (keyboard.escapeKey.wasPressedThisFrame)
            SetDeleteMode(false);
    }

    private static bool IsPrimaryButton(Func<ButtonControl, bool> predicate)
    {
        Mouse mouse = Mouse.current;
        return mouse != null && predicate(mouse.leftButton);
    }

    private void Select(PlacedObjectView view)
    {
        if (selectedView == view) return;

        if (selectedView != null)
            selectedView.SetSelected(false, selectionColor);

        selectedView = view;
        if (view == null && isEditingPlaced)
        {
            isEditingPlaced = false;
            RaiseEditingChanged();
        }

        if (selectedView != null)
            selectedView.SetSelected(true, selectionColor);

        objectPlacer.SetGhostVisible(selectedView == null && !isDeleteMode);
    }

    private void SetDeleteMode(bool shouldEnable)
    {
        if (isDeleteMode == shouldEnable)
        {
            ClearSelection();
            return;
        }

        isDeleteMode = shouldEnable;
        isPlacementDragging = false;
        paintedGridPositions.Clear();
        ClearSelection();
        objectPlacer.SetGhostVisible(!isDeleteMode);
        DeleteModeChanged?.Invoke(isDeleteMode);
        RaiseEditingChanged();
    }

    private bool TryGetSelection(out PlacedObjectView view)
    {
        view = selectedView;
        if (view != null && view.Data != null) return true;

        if (view != null)
            Debug.LogWarning($"데이터 연결이 소실된 오브젝트 선택을 해제합니다: {view.name}", view);
        ClearSelection();
        return false;
    }

    private bool IsKeyboardInputBlocked()
    {
        GameObject selectedUI = EventSystem.current?.currentSelectedGameObject;
        if (selectedUI == null) return false;

        TMP_InputField tmpInput = selectedUI.GetComponent<TMP_InputField>();
        if (tmpInput != null && tmpInput.isFocused) return true;

        InputField legacyInput = selectedUI.GetComponent<InputField>();
        return legacyInput != null && legacyInput.isFocused;
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current != null)
            return EventSystem.current.IsPointerOverGameObject();

        Debug.LogError("UI 입력 차단에 필요한 EventSystem이 씬에 없습니다.", this);
        enabled = false;
        return true;
    }

    private void OnValidate()
    {
        if (rotationStep <= 0f)
            rotationStep = 15f;
    }
}
