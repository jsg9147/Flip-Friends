using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

public class MapEditorHUD : MonoBehaviour
{
    private enum ConfirmationAction
    {
        None,
        Overwrite,
        Delete
    }

    private static readonly Regex MinCountPattern = new(@"^(.+?)(?:은\(는\)|은|는) 최소 (\d+)개가 필요하지만 현재 (\d+)개입니다\.$", RegexOptions.Compiled);
    private static readonly Regex MaxCountPattern = new(@"^(.+?) \(([^)]+)\)은\(는\) 최대 (\d+)개만 배치할 수 있습니다\.$", RegexOptions.Compiled);
    private static readonly Regex UnknownPalettePattern = new(@"^오브젝트 #(\d+)의 팔레트 ID가 없거나 등록되지 않았습니다\.$", RegexOptions.Compiled);
    private static readonly Regex OutOfBoundsPattern = new(@"^오브젝트 #(\d+) \(([^)]+)\)의 좌표가 맵 경계 밖입니다: (.+)$", RegexOptions.Compiled);
    private static readonly Regex OverlapPattern = new(@"^오브젝트 #(\d+) \(([^)]+)\)과 #(\d+) \(([^)]+)\)의 위치가 겹칩니다\.$", RegexOptions.Compiled);
    private static readonly Regex PrefixedErrorPattern = new(@"^(맵을 저장할 수 없습니다|맵을 불러올 수 없습니다|맵을 삭제할 수 없습니다|맵 파일을 확인할 수 없습니다|맵 저장 중 오류가 발생했습니다|맵 불러오기 중 오류가 발생했습니다|맵 삭제 중 오류가 발생했습니다|맵 파일 존재 여부 확인 중 오류가 발생했습니다|맵 파일을 찾을 수 없습니다|삭제할 맵 파일을 찾을 수 없습니다): (.+)$", RegexOptions.Compiled);
    private static readonly Regex ReservedNamePattern = new(@"^'(.+)'은\(는\) 파일명으로 사용할 수 없는 이름입니다\.$", RegexOptions.Compiled);

    // 장치 검증 문구. 묶음에서 얻은 값을 순서대로 번역문 자리에 넣는다.
    private static readonly (Regex Pattern, string Format)[] DevicePatterns =
    {
        (new(@"^오브젝트 #(\d+): 장치는 칸 중심에 원본 크기로 놓고 90도 단위로만 돌릴 수 있습니다\.$", RegexOptions.Compiled), "오브젝트 #{0}: 장치는 칸 중심에 원본 크기로 놓고 90도 단위로만 돌릴 수 있습니다."),
        (new(@"^오브젝트 #(\d+): 장치 설정값이 허용 범위를 벗어났습니다\.$", RegexOptions.Compiled), "오브젝트 #{0}: 장치 설정값이 허용 범위를 벗어났습니다."),
        (new(@"^연결 (\d+)번: 블록이나 벨트를 바꿀 전환 버튼이 없습니다\.$", RegexOptions.Compiled), "연결 {0}번: 블록이나 벨트를 바꿀 전환 버튼이 없습니다."),
        (new(@"^연결 (\d+)번: 전환 버튼으로 바꿀 블록이나 벨트가 없습니다\.$", RegexOptions.Compiled), "연결 {0}번: 전환 버튼으로 바꿀 블록이나 벨트가 없습니다."),
        (new(@"^연결 (\d+)번: 문을 열 감지판이 없습니다\.$", RegexOptions.Compiled), "연결 {0}번: 문을 열 감지판이 없습니다."),
        (new(@"^연결 (\d+)번: 감지판으로 열 문이 없습니다\.$", RegexOptions.Compiled), "연결 {0}번: 감지판으로 열 문이 없습니다."),
        (new(@"^연결 (\d+)번: 문은 번호마다 하나만 놓을 수 있습니다\.$", RegexOptions.Compiled), "연결 {0}번: 문은 번호마다 하나만 놓을 수 있습니다."),
        (new(@"^움직이거나 바뀌는 장치는 최대 (\d+)개입니다\. 현재 (\d+)개입니다\.$", RegexOptions.Compiled), "움직이거나 바뀌는 장치는 최대 {0}개입니다. 현재 {1}개입니다."),
        (new(@"^버튼과 감지판은 최대 (\d+)개입니다\. 현재 (\d+)개입니다\.$", RegexOptions.Compiled), "버튼과 감지판은 최대 {0}개입니다. 현재 {1}개입니다."),
        (new(@"^체크포인트는 최대 (\d+)개입니다\. 현재 (\d+)개입니다\.$", RegexOptions.Compiled), "체크포인트는 최대 {0}개입니다. 현재 {1}개입니다.")
    };
    private static readonly Regex BlockedPathPattern = new(@"^오브젝트 #(\d+) \(([^)]+)\)의 이동 경로를 #(\d+) \(([^)]+)\)이 막고 있습니다\.$", RegexOptions.Compiled);

    [Header("맵 이름")]
    [SerializeField] private TMP_InputField mapNameInput;
    [SerializeField] private TMP_Text statusText;

    [Header("맵 불러오기 팝업")]
    [SerializeField] private GameObject loadPopup;
    [SerializeField] private Transform loadListContainer;
    [SerializeField] private ScrollRect loadScroll;
    [SerializeField] private GameObject loadListItemPrefab;

    [Tooltip("불러오기 목록 항목마다 붙이는 삭제 버튼")]
    [SerializeField] private PixelButton buttonPrefab;

    [Header("HUD 버튼")]
    [SerializeField] private PixelButton newMapButton;
    [SerializeField] private PixelButton loadButton;
    [SerializeField] private PixelButton saveButton;
    [SerializeField] private PixelButton returnButton;
    [SerializeField] private PixelButton testPlayButton;
    [SerializeField] private PixelButton placeButton;
    [SerializeField] private PixelButton deleteButton;
    [SerializeField] private PixelButton rotateButton;
    [SerializeField] private PixelButton flipButton;

    [Header("상태 표시")]
    [SerializeField] private TMP_Text validationText;
    [SerializeField] private TMP_Text selectedObjectText;
    [SerializeField] private TMP_Text testHintText;

    [Header("팝업")]
    [SerializeField] private Button loadPopupBlocker;
    [SerializeField] private GameObject overwritePopup;
    [SerializeField] private TMP_Text overwriteMessage;
    [SerializeField] private PixelButton confirmButton;
    [SerializeField] private PixelButton cancelButton;

    [Header("키보드·패드 탐색")]
    [SerializeField] private PaletteUI paletteUI;

    [Header("장치 설정")]
    [SerializeField] private DeviceSettingsPanel deviceSettingsPanel;

    private ObjectTransformEditor transformEditor;
    private GameObject confirmationReturnSelection;
    private bool isCancelSubscribed;
    private ConfirmationAction pendingConfirmation;
    private string pendingDeleteMapName;
    private bool isStartingTestPlay;
    private string selectedObjectLabel;

    // 배치는 MapEditor 씬에 있다(1600×900 기준). 여기서는 동작만 연결한다.
    private void Start()
    {
        ResponsiveLayoutController.Attach(statusText.transform, 1440);
        if (!ValidateReferences()) return;

        placeButton.Button.onClick.AddListener(() => ObjectTransformEditorMode(false));
        loadPopupBlocker.onClick.AddListener(() => SetLoadPopupVisible(false));
        confirmButton.Button.onClick.AddListener(ConfirmPendingAction);
        cancelButton.Button.onClick.AddListener(CancelConfirmation);
        overwritePopup.SetActive(false);
        RefreshToolStatusText();
        ShowCurrentValidation();
        MapDataRepository.OperationFailed += ShowError;
        GameLanguage.Changed += OnLanguageChanged;
        SubscribeToMapChanges();
        InitializeDeleteModeUI();
        mapNameInput.onEndEdit.AddListener(OnMapNameChanged);
        mapNameInput.text = MapEditorManager.instance?.CurrentMapData?.mapName ?? "새 맵";
        SetLoadPopupVisible(false);
        LinkHudNavigation();
        SubscribeToCancel();
        // Main에서 남은 선택은 씬과 함께 사라졌다. 키보드·패드로 처음 움직일 때 배치 도구부터 고르게 한다.
        if (placeButton != null) UIInputModeController.RequestSelection(placeButton.gameObject);
    }

    private void OnLanguageChanged(Locale _)
    {
        RefreshToolStatusText();
        ShowCurrentValidation();
        if (loadPopup != null && loadPopup.activeSelf)
            PopulateLoadList();
    }

    private string CurrentSelectedObjectText() =>
        string.IsNullOrWhiteSpace(selectedObjectLabel)
            ? GameLanguage.Source("오브젝트를 선택하세요")
            : selectedObjectLabel;

    private void RefreshToolStatusText()
    {
        string currentObj = CurrentSelectedObjectText();
        if (transformEditor != null && transformEditor.IsEditingPlaced)
        {
            MapDeviceDefinition device = transformEditor.EditingDevice;
            string deviceName = GameLanguage.Lookup("palette." + device.Id, device.Id);
            if (selectedObjectText != null) selectedObjectText.text = GameLanguage.Source("장치 설정\n{0}", deviceName);
            if (statusText != null) statusText.text = GameLanguage.Source("놓은 장치 설정 · {0}", deviceName);
            return;
        }

        if (selectedObjectText != null)
            selectedObjectText.text = GameLanguage.Source("선택됨\n{0}", currentObj);
        if (statusText != null)
        {
            bool isDelete = transformEditor != null && transformEditor.IsDeleteMode;
            statusText.text = isDelete
                ? GameLanguage.Source("지우개 도구 선택됨")
                : GameLanguage.Source("배치 도구 · {0} 선택됨", currentObj);
        }
    }

    // 자동 탐색은 화면 가운데가 비어 있어 반전↓대포, 새 맵↓대포처럼 먼 버튼으로 튄다.
    // 상단 막대(가로)·왼쪽 팔레트(탭과 항목)·오른쪽 도구(세로) 세 구역으로 나눠 직접 잇는다.
    private void LinkHudNavigation()
    {
        if (paletteUI == null) Debug.LogWarning("MapEditorHUD에 PaletteUI 참조가 없어 팔레트 키보드 탐색을 잇지 못했습니다.", this);
        Selectable firstPalette = paletteUI != null ? paletteUI.FirstSelectable : null;

        List<Selectable> topBar = CollectSelectables(mapNameInput, ButtonOf(newMapButton), ButtonOf(loadButton), ButtonOf(saveButton),
            ButtonOf(returnButton), ButtonOf(testPlayButton));
        List<Selectable> tools = CollectSelectables(ButtonOf(placeButton), ButtonOf(deleteButton), ButtonOf(rotateButton), ButtonOf(flipButton));
        Selectable firstTool = tools.Count > 0 ? tools[0] : null;

        // 상단 막대 왼쪽 절반은 팔레트로, 오른쪽 절반은 도구로 내려간다(화면 위치와 맞춘다).
        for (int i = 0; i < topBar.Count; i++)
        {
            Selectable down = i < topBar.Count / 2 ? firstPalette : firstTool;
            SetExplicitNavigation(topBar[i], null, down ?? firstTool ?? firstPalette,
                i > 0 ? topBar[i - 1] : null, i < topBar.Count - 1 ? topBar[i + 1] : null);
        }

        Selectable topLeft = topBar.Count > 0 ? topBar[0] : null;
        Selectable topRight = topBar.Count > 0 ? topBar[topBar.Count - 1] : null;
        // 팔레트 안쪽(탭·목록·격자)은 탭에 따라 달라지므로 PaletteUI가 잇고, 여기서는 바깥 연결만 넘긴다.
        if (paletteUI != null) paletteUI.LinkNavigation(topLeft, firstTool);
        for (int i = 0; i < tools.Count; i++)
            SetExplicitNavigation(tools[i], i > 0 ? tools[i - 1] : topRight,
                i < tools.Count - 1 ? tools[i + 1] : null, firstPalette, null);
        if (deviceSettingsPanel != null && tools.Count > 0) deviceSettingsPanel.LinkNavigation(tools[tools.Count - 1], firstPalette);
    }

    private static Selectable ButtonOf(PixelButton button)
    {
        return button != null ? button.Button : null;
    }

    private static List<Selectable> CollectSelectables(params Selectable[] candidates)
    {
        List<Selectable> result = new();
        foreach (Selectable candidate in candidates)
            if (candidate != null) result.Add(candidate);
        return result;
    }

    private void SubscribeToCancel()
    {
        if (InputManager.instance == null) return;
        InputManager.instance.OnCancelEvent += HandleCancel;
        isCancelSubscribed = true;
    }

    // 키보드 Esc·패드 B는 열린 팝업만 닫는다. 에디터 나가기는 저장 안 된 편집을 잃을 수 있어 버튼으로만 한다.
    private void HandleCancel()
    {
        if (overwritePopup != null && overwritePopup.activeSelf)
            CancelConfirmation();
        else if (loadPopup.activeSelf)
            SetLoadPopupVisible(false);
    }

    public void SetSelectedObjectLabel(string label)
    {
        selectedObjectLabel = string.IsNullOrWhiteSpace(label) ? null : label;
        string currentObj = CurrentSelectedObjectText();
        if (selectedObjectText != null)
            selectedObjectText.text = GameLanguage.Source("선택됨\n{0}", currentObj);
        if (statusText != null && (transformEditor == null || !transformEditor.IsDeleteMode))
            statusText.text = GameLanguage.Source("배치 도구 · {0} 선택됨", currentObj);
    }

    private void ObjectTransformEditorMode(bool isDeleteMode)
    {
        ObjectTransformEditor editor = GetTransformEditor();
        if (editor == null) return;
        if (editor.IsDeleteMode != isDeleteMode) editor.ToggleDeleteMode();
    }

    private void OnMapNameChanged(string newName)
    {
        if (MapEditorManager.instance?.SetMapName(newName) == true)
        {
            mapNameInput.text = MapEditorManager.instance.CurrentMapData.mapName;
            return;
        }

        ShowMapNameError(newName);
    }

    public void OnSaveButtonClicked()
    {
        MapEditorManager manager = MapEditorManager.instance;
        if (manager == null || !manager.SetMapName(mapNameInput.text))
        {
            ShowMapNameError(mapNameInput.text);
            return;
        }

        mapNameInput.text = manager.CurrentMapData.mapName;
        if (!MapDataRepository.TryExists(
                manager.CurrentMapData.mapName,
                out bool alreadyExists))
            return;

        if (alreadyExists)
        {
            ShowOverwritePopup(manager.CurrentMapData.mapName);
            return;
        }

        SaveCurrentMap(false);
    }

    public void OnNewMapButtonClicked()
    {
        MapEditorManager manager = MapEditorManager.instance;
        if (manager == null || !manager.NewMap(mapNameInput.text))
        {
            ShowMapNameError(mapNameInput.text);
            return;
        }

        ObjectPlacer.instance?.ClearDisplayObjects();
        mapNameInput.text = manager.CurrentMapData.mapName;
        ShowValidation(manager.ValidateCurrentMap());
        ShowStatus(GameLanguage.Source("새 맵 생성: {0}", manager.CurrentMapData.mapName), Color.white);
    }

    public void OnLoadButtonClicked()
    {
        bool isOpen = !loadPopup.activeSelf;
        SetLoadPopupVisible(isOpen);
        if (isOpen) PopulateLoadList();
    }

    public void OnReturnButtonClicked()
    {
        if (MapEditorManager.instance == null)
        {
            Debug.LogError("Main으로 돌아갈 수 없습니다. MapEditorManager 참조가 없습니다.", this);
            return;
        }

        MapEditorManager.instance.ReturnToMain();
    }

    public async void OnTestPlayButtonClicked()
    {
        if (isStartingTestPlay) return;
        MapEditorManager manager = MapEditorManager.instance;
        if (manager == null)
        {
            Debug.LogError("테스트 플레이를 시작할 수 없습니다. MapEditorManager 참조가 없습니다.", this);
            return;
        }

        ShowCurrentValidation();
        isStartingTestPlay = true;
        try
        {
            ShowStatus(GameLanguage.Source("테스트 플레이를 시작합니다..."), Color.white);
            string error = await manager.StartTestPlayAsync();
            if (this != null && error != null) ShowError(error);
        }
        catch (System.Exception error)
        {
            Debug.LogException(error, this);
            if (this != null) ShowError(GameLanguage.Source("테스트 플레이를 시작하지 못했습니다."));
        }
        finally
        {
            isStartingTestPlay = false;
        }
    }

    public void OnRotateButtonClicked()
    {
        GetTransformEditor()?.RotatePlacementPreview();
    }

    public void OnFlipButtonClicked()
    {
        GetTransformEditor()?.FlipPlacementPreview();
    }

    public void OnDeleteButtonClicked()
    {
        GetTransformEditor()?.ToggleDeleteMode();
    }

    private void PopulateLoadList()
    {
        foreach (Transform child in loadListContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        List<string> mapNames = MapDataRepository.GetAllMapNames();
        List<Button> items = new();
        List<Button> deleteButtons = new();
        foreach (string mapName in mapNames)
        {
            if (!CreateLoadListItem(mapName, out Button item, out Button deleteItemButton)) continue;
            items.Add(item);
            deleteButtons.Add(deleteItemButton);
        }

        LinkLoadListNavigation(items, deleteButtons);
        if (items.Count == 0) CreateEmptyLoadListNotice();
        LayoutRebuilder.ForceRebuildLayoutImmediate(loadScroll.content);
        loadScroll.StopMovement();
        loadScroll.verticalNormalizedPosition = 1f;
        // 목록이 비면 불러오기 버튼에 선택이 남아 같은 버튼으로 팝업을 다시 닫을 수 있다.
        if (items.Count > 0) UIInputModeController.RequestSelection(items[0].gameObject);
    }

    private void CreateEmptyLoadListNotice()
    {
        var noticeObj = new GameObject("EmptyLoadNotice", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        var rect = (RectTransform)noticeObj.transform;
        rect.SetParent(loadListContainer, false);
        rect.sizeDelta = new Vector2(460f, 80f);
        var label = noticeObj.GetComponent<TextMeshProUGUI>();
        if (statusText != null) label.font = statusText.font;
        label.text = GameLanguage.Source("저장된 맵이 없습니다.");
        label.color = new Color32(44, 89, 93, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 22f;
        label.raycastTarget = false;
    }

    // 자동 탐색은 팝업 뒤 HUD 버튼까지 고르므로, 목록 안에서만 움직이도록 직접 잇는다(이름 ↔ 삭제, 위아래는 같은 열).
    private static void LinkLoadListNavigation(List<Button> items, List<Button> deleteButtons)
    {
        for (int i = 0; i < items.Count; i++)
        {
            Button previousItem = i > 0 ? items[i - 1] : null;
            Button nextItem = i < items.Count - 1 ? items[i + 1] : null;
            SetExplicitNavigation(items[i], previousItem, nextItem, null, deleteButtons[i]);
            SetExplicitNavigation(deleteButtons[i], i > 0 ? deleteButtons[i - 1] : null,
                i < deleteButtons.Count - 1 ? deleteButtons[i + 1] : null, items[i], null);
        }
    }

    private static void SetExplicitNavigation(Selectable selectable, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        selectable.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };
    }

    private bool CreateLoadListItem(string mapName, out Button button, out Button deleteItemButton)
    {
        deleteItemButton = null;
        GameObject item = Instantiate(loadListItemPrefab, loadListContainer);
        TMP_Text label = item.GetComponentInChildren<TMP_Text>();
        button = item.GetComponent<Button>();
        if (label == null || button == null)
        {
            Debug.LogError($"맵 목록 버튼 프리팹에 필요한 TMP_Text 또는 Button이 없습니다: {loadListItemPrefab.name}", loadListItemPrefab);
            Destroy(item);
            return false;
        }

        label.text = mapName;
        deleteItemButton = AddDeleteButton(item, label, mapName);
        button.onClick.AddListener(() =>
        {
            MapEditorManager.instance?.LoadMap(mapName);
            mapNameInput.text = mapName;
            ShowCurrentValidation();
            SetLoadPopupVisible(false);
        });
        return true;
    }

    private Button AddDeleteButton(GameObject item, TMP_Text label, string mapName)
    {
        RectTransform labelRect = label.rectTransform;
        labelRect.offsetMax = new Vector2(-130f, labelRect.offsetMax.y);

        PixelButton deleteItemButton = Instantiate(buttonPrefab, item.transform);
        deleteItemButton.name = "DeleteButton";
        RectTransform deleteRect = (RectTransform)deleteItemButton.transform;
        deleteRect.anchorMin = new Vector2(1f, 0.5f);
        deleteRect.anchorMax = new Vector2(1f, 0.5f);
        deleteRect.anchoredPosition = new Vector2(-70f, 0f);
        deleteRect.sizeDelta = new Vector2(100f, 48f);
        deleteItemButton.Text = GameLanguage.Source("삭제");
        deleteItemButton.SetFontRange(14f, 20f);
        deleteItemButton.SetLabelInsets(16f, 16f);
        deleteItemButton.Button.onClick.AddListener(() => ShowDeletePopup(mapName, deleteItemButton.gameObject));
        return deleteItemButton.Button;
    }

    private bool ValidateReferences()
    {
        bool isValid = true;
        isValid &= ValidateReference(mapNameInput, nameof(mapNameInput));
        isValid &= ValidateReference(loadPopup, nameof(loadPopup));
        isValid &= ValidateReference(loadListContainer, nameof(loadListContainer));
        isValid &= ValidateReference(loadScroll, nameof(loadScroll));
        isValid &= ValidateReference(loadListItemPrefab, nameof(loadListItemPrefab));
        isValid &= ValidateReference(buttonPrefab, nameof(buttonPrefab));
        isValid &= ValidateReference(statusText, nameof(statusText));
        isValid &= ValidateReference(placeButton, nameof(placeButton));
        isValid &= ValidateReference(loadPopupBlocker, nameof(loadPopupBlocker));
        isValid &= ValidateReference(overwritePopup, nameof(overwritePopup));
        isValid &= ValidateReference(overwriteMessage, nameof(overwriteMessage));
        isValid &= ValidateReference(confirmButton, nameof(confirmButton));
        isValid &= ValidateReference(cancelButton, nameof(cancelButton));
        return isValid;
    }

    private ObjectTransformEditor GetTransformEditor()
    {
        if (transformEditor != null) return transformEditor;

        transformEditor = ObjectPlacer.instance?.GetComponent<ObjectTransformEditor>();
        if (transformEditor != null) return transformEditor;

        Debug.LogError("HUD 편집 동작을 처리할 ObjectTransformEditor가 없습니다.", this);
        return null;
    }

    private void InitializeDeleteModeUI()
    {
        transformEditor = GetTransformEditor();
        if (transformEditor == null) return;

        transformEditor.DeleteModeChanged += OnDeleteModeChanged;
        OnDeleteModeChanged(transformEditor.IsDeleteMode);
        if (deviceSettingsPanel == null)
        {
            Debug.LogError("MapEditorHUD에 장치 설정 패널이 연결되어 있지 않습니다.", this);
            return;
        }

        transformEditor.EditingChanged += RefreshToolStatusText;
        deviceSettingsPanel.Bind(transformEditor);
    }

    private void OnDeleteModeChanged(bool isEnabled)
    {
        if (statusText != null)
            statusText.text = isEnabled
                ? GameLanguage.Source("지우개 도구 선택됨")
                : GameLanguage.Source("배치 도구 · {0} 선택됨", CurrentSelectedObjectText());

        if (deleteButton != null) deleteButton.SetHighlighted(isEnabled);
        if (placeButton != null) placeButton.SetHighlighted(!isEnabled);
    }

    private void OnDestroy()
    {
        MapDataRepository.OperationFailed -= ShowError;
        GameLanguage.Changed -= OnLanguageChanged;
        if (isCancelSubscribed && InputManager.instance != null)
            InputManager.instance.OnCancelEvent -= HandleCancel;
        UnsubscribeFromMapChanges();
        if (transformEditor != null)
        {
            transformEditor.DeleteModeChanged -= OnDeleteModeChanged;
            transformEditor.EditingChanged -= RefreshToolStatusText;
        }
    }

    private void SubscribeToMapChanges()
    {
        if (MapEditorManager.instance != null)
            MapEditorManager.instance.MapDataChanged += ShowCurrentValidation;
    }

    private void UnsubscribeFromMapChanges()
    {
        if (MapEditorManager.instance != null)
            MapEditorManager.instance.MapDataChanged -= ShowCurrentValidation;
    }

    private void SetLoadPopupVisible(bool isVisible)
    {
        bool wasVisible = loadPopup.activeSelf;
        loadPopupBlocker.gameObject.SetActive(isVisible);
        loadPopup.SetActive(isVisible);
        if (wasVisible && !isVisible && loadButton != null)
            UIInputModeController.RequestSelection(loadButton.gameObject);
    }

    private void ShowOverwritePopup(string mapName)
    {
        pendingConfirmation = ConfirmationAction.Overwrite;
        overwriteMessage.text = GameLanguage.Source("'{0}' 맵이 이미 존재합니다.\n덮어쓰시겠습니까?", mapName);
        OpenConfirmation(saveButton != null ? saveButton.gameObject : null);
    }

    private void ShowDeletePopup(string mapName, GameObject returnSelection)
    {
        pendingDeleteMapName = mapName;
        pendingConfirmation = ConfirmationAction.Delete;
        overwriteMessage.text = GameLanguage.Source("'{0}' 맵을 삭제하시겠습니까?\n이 작업은 되돌릴 수 없습니다.", mapName);
        OpenConfirmation(returnSelection);
    }

    // 덮어쓰기·삭제는 되돌릴 수 없으므로 패드로 연속 입력해도 바로 실행되지 않게 취소를 먼저 고른다.
    private void OpenConfirmation(GameObject returnSelection)
    {
        confirmationReturnSelection = returnSelection;
        overwritePopup.SetActive(true);
        UIInputModeController.RequestSelection(cancelButton.gameObject);
    }

    private void CloseConfirmation()
    {
        overwritePopup.SetActive(false);
        if (confirmationReturnSelection != null)
            UIInputModeController.RequestSelection(confirmationReturnSelection);
        confirmationReturnSelection = null;
    }

    private void ConfirmPendingAction()
    {
        CloseConfirmation();
        if (pendingConfirmation == ConfirmationAction.Overwrite)
            SaveCurrentMap(true);
        else if (pendingConfirmation == ConfirmationAction.Delete)
            DeletePendingMap();

        ClearPendingConfirmation();
    }

    private void CancelConfirmation()
    {
        CloseConfirmation();
        string message = pendingConfirmation == ConfirmationAction.Delete
            ? GameLanguage.Source("삭제를 취소했습니다.")
            : GameLanguage.Source("저장을 취소했습니다.");
        ClearPendingConfirmation();
        ShowStatus(message, Color.white);
    }

    private void SaveCurrentMap(bool replaceExistingFile)
    {
        MapEditorManager manager = MapEditorManager.instance;
        if (manager == null) return;

        MapValidationReport report = manager.ValidateCurrentMap();
        ShowValidation(report);
        if (manager.SaveMap(replaceExistingFile, out MapSaveResult _))
            ShowStatus(GameLanguage.Source("저장 완료: {0}", manager.CurrentMapData.mapName), Color.white);
    }

    private void ShowCurrentValidation()
    {
        MapEditorManager manager = MapEditorManager.instance;
        if (manager != null)
            ShowValidation(manager.ValidateCurrentMap());
    }

    private void ShowValidation(MapValidationReport report)
    {
        if (validationText == null || report == null) return;
        if (report.Issues.Count == 0)
        {
            validationText.text = GameLanguage.Source("플레이 가능성 검증 통과");
            validationText.color = new Color32(7, 53, 56, 255);
            if (testHintText != null) testHintText.text = GameLanguage.Source("테스트 플레이를 실행할 수 있어요");
            return;
        }

        validationText.text = BuildValidationMessage(report);
        validationText.color = report.HasErrors
            ? new Color32(166, 43, 51, 255)
            : new Color32(7, 53, 56, 255);
        if (testHintText != null)
            testHintText.text = report.CanStartPlay
                ? GameLanguage.Source("테스트 플레이를 실행할 수 있어요")
                : GameLanguage.Source("왼쪽에 표시된 문제를 해결하면 테스트할 수 있어요");
    }

    private string BuildValidationMessage(MapValidationReport report)
    {
        if (report.CanStartPlay)
            return GameLanguage.Source("플레이 가능 · 경고 {0}건", report.Issues.Count);

        MapValidationIssue firstIssue = report.Issues[0];
        string firstMessage = LocalizeCoreMessage(firstIssue.Message, firstIssue.PrefabID);
        return report.Issues.Count == 1
            ? firstMessage
            : GameLanguage.Source("{0} 외 {1}건", firstMessage, report.Issues.Count - 1);
    }

    private void DeletePendingMap()
    {
        string mapName = pendingDeleteMapName;
        if (!MapDataRepository.Delete(mapName)) return;

        PopulateLoadList();
        ShowStatus(GameLanguage.Source("삭제 완료: {0}", mapName), Color.white);
    }

    private void ClearPendingConfirmation()
    {
        pendingConfirmation = ConfirmationAction.None;
        pendingDeleteMapName = null;
    }

    private void ShowMapNameError(string mapName)
    {
        if (MapDataRepository.TryNormalizeMapName(mapName, out _, out string error))
            error = "맵 이름을 변경할 수 없습니다.";

        ShowError(error);
    }

    private void ShowError(string message)
    {
        ShowStatus(LocalizeCoreMessage(message), new Color32(166, 43, 51, 255));
    }

    private void ShowStatus(string message, Color color)
    {
        if (statusText == null) return;

        statusText.text = message;
        statusText.color = color == Color.white ? new Color32(7, 53, 56, 255) : color;
    }

    // FlipFriends.MapEditorCore 어셈블리의 검증·저장소 원문 메시지를 표시 시점에 현지화한다.
    private static string LocalizeCoreMessage(string message, string prefabId = null)
    {
        if (string.IsNullOrEmpty(message)) return message;

        Match minMatch = MinCountPattern.Match(message);
        if (minMatch.Success)
        {
            string subject = !string.IsNullOrEmpty(prefabId)
                ? GameLanguage.Lookup("palette." + prefabId, GameLanguage.Source(minMatch.Groups[1].Value))
                : GameLanguage.Source(minMatch.Groups[1].Value);
            return GameLanguage.Source("{0}은(는) 최소 {1}개가 필요하지만 현재 {2}개입니다.",
                subject, minMatch.Groups[2].Value, minMatch.Groups[3].Value);
        }

        Match maxMatch = MaxCountPattern.Match(message);
        if (maxMatch.Success)
        {
            string subject = GameLanguage.Lookup("palette." + maxMatch.Groups[2].Value, GameLanguage.Source(maxMatch.Groups[1].Value));
            return GameLanguage.Source("{0}은(는) 최대 {1}개만 배치할 수 있습니다.",
                subject, maxMatch.Groups[3].Value);
        }

        Match unknownMatch = UnknownPalettePattern.Match(message);
        if (unknownMatch.Success)
            return GameLanguage.Source("오브젝트 #{0}의 팔레트 ID가 없거나 등록되지 않았습니다.", unknownMatch.Groups[1].Value);

        Match boundsMatch = OutOfBoundsPattern.Match(message);
        if (boundsMatch.Success)
            return GameLanguage.Source("오브젝트 #{0} ({1})의 좌표가 맵 경계 밖입니다: {2}",
                boundsMatch.Groups[1].Value, boundsMatch.Groups[2].Value, boundsMatch.Groups[3].Value);

        Match overlapMatch = OverlapPattern.Match(message);
        if (overlapMatch.Success)
            return GameLanguage.Source("오브젝트 #{0} ({1})과 #{2} ({3})의 위치가 겹칩니다.",
                overlapMatch.Groups[1].Value, overlapMatch.Groups[2].Value,
                overlapMatch.Groups[3].Value, overlapMatch.Groups[4].Value);

        Match blockedMatch = BlockedPathPattern.Match(message);
        if (blockedMatch.Success)
            return GameLanguage.Source("{0}의 이동 경로를 {1}이(가) 막고 있습니다.",
                PaletteName(blockedMatch.Groups[2].Value), PaletteName(blockedMatch.Groups[4].Value));

        foreach ((Regex pattern, string format) in DevicePatterns)
        {
            Match deviceMatch = pattern.Match(message);
            if (!deviceMatch.Success) continue;
            var values = new object[deviceMatch.Groups.Count - 1];
            for (int i = 0; i < values.Length; i++) values[i] = deviceMatch.Groups[i + 1].Value;
            return GameLanguage.Source(format, values);
        }

        Match reservedMatch = ReservedNamePattern.Match(message);
        if (reservedMatch.Success)
            return GameLanguage.Source("'{0}'은(는) 파일명으로 사용할 수 없는 이름입니다.", reservedMatch.Groups[1].Value);

        Match prefixedMatch = PrefixedErrorPattern.Match(message);
        if (prefixedMatch.Success)
        {
            string prefix = GameLanguage.Source(prefixedMatch.Groups[1].Value);
            string detail = LocalizeCoreMessage(prefixedMatch.Groups[2].Value);
            return $"{prefix}: {detail}";
        }

        return GameLanguage.Source(message);
    }

    private static string PaletteName(string prefabId) => GameLanguage.Lookup("palette." + prefabId, prefabId);

    private bool ValidateReference(Object reference, string fieldName)
    {
        if (reference != null) return true;

        Debug.LogError($"MapEditorHUD의 Inspector 참조가 누락되었습니다: {fieldName}", this);
        return false;
    }
}
