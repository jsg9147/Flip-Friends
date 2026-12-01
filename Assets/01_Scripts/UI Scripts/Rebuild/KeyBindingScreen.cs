using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Navigation = UnityEngine.UI.Navigation;

// 키보드 1P · 키보드 2P · 게임패드 키 설정을 상단 탭으로 통합해 보여 주는 화면.
public class KeyBindingScreen : NavigableScreen
{
    private const float ResetConfirmTimeoutSeconds = 4f;
    private const float ScrollWheelSensitivity = 40f;

    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 WarningColor = new(166, 43, 51, 255);

    [Header("서비스 및 프리팹")]
    [SerializeField] private KeyRebindingManager rebindingManager;
    [SerializeField] private KeyBindItem rowPrefab;
    [SerializeField] private GameObject sectionHeaderTemplate;

    [Header("상단 탭 및 안내")]
    [SerializeField] private PixelButton tabKeyboard1P;
    [SerializeField] private PixelButton tabKeyboard2P;
    [SerializeField] private PixelButton tabGamepad;
    [SerializeField] private TMP_Text subtitleLabel;

    [Header("목록 스크롤")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;

    [Header("하단 상태 및 푸터")]
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private PixelButton resetButton;
    [SerializeField] private PixelButton backButton;

    private readonly List<GameObject> spawnedObjects = new();
    private readonly List<KeyBindItem> activeRows = new();
    private KeyBindingTab currentTab = KeyBindingTab.Keyboard1P;
    private KeyBindItem listeningRow;
    private bool isResetConfirmPending;
    private float resetConfirmExpiresAt;
    private bool hasCustomStatus;

    protected override void Awake()
    {
        base.Awake();
        if (rebindingManager == null)
            rebindingManager = FindAnyObjectByType<KeyRebindingManager>(FindObjectsInactive.Include);

        if (tabKeyboard1P != null) tabKeyboard1P.Button.onClick.AddListener(() => SelectTab(KeyBindingTab.Keyboard1P, true));
        if (tabKeyboard2P != null) tabKeyboard2P.Button.onClick.AddListener(() => SelectTab(KeyBindingTab.Keyboard2P, true));
        if (tabGamepad != null) tabGamepad.Button.onClick.AddListener(() => SelectTab(KeyBindingTab.Gamepad, true));
        if (resetButton != null) resetButton.Button.onClick.AddListener(HandleResetClicked);
        if (backButton != null) backButton.Button.onClick.AddListener(HandleBackClicked);

        if (sectionHeaderTemplate != null) sectionHeaderTemplate.SetActive(false);
        ConfigureScrollView();
    }

    protected override void OnShow()
    {
        base.OnShow();
        if (rebindingManager != null)
        {
            rebindingManager.EnsureLoaded();
            rebindingManager.BindingsChanged += HandleBindingsChanged;
        }
        GameLanguage.Changed += HandleLanguageChanged;

        CancelResetConfirm(false);
        hasCustomStatus = false;
        RefreshTabLabels();
        RebuildList(resetScroll: true);
        SetDefaultStatus();
        FocusFirstRowOrActiveTab();
    }

    protected override void OnHide()
    {
        base.OnHide();
        if (rebindingManager != null)
        {
            rebindingManager.CancelActiveRebind();
            rebindingManager.BindingsChanged -= HandleBindingsChanged;
        }
        GameLanguage.Changed -= HandleLanguageChanged;
        CancelResetConfirm(false);
        listeningRow = null;
    }

    public override void SelectDefault()
    {
        FocusFirstRowOrActiveTab();
    }

    protected override void OnCancel()
    {
        if (rebindingManager != null && (rebindingManager.IsRebinding || rebindingManager.EndedRebindThisFrame))
            return;

        if (isResetConfirmPending)
        {
            CancelResetConfirm(true);
            return;
        }

        NavigateBack();
    }

    private void Update()
    {
        if (!IsVisible) return;

        if (isResetConfirmPending)
        {
            bool expired = Time.unscaledTime >= resetConfirmExpiresAt;
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool leftResetInNav = !UIInputModeController.IsPointerMode && resetButton != null && selected != null && selected != resetButton.gameObject;
            if (expired || leftResetInNav)
                CancelResetConfirm(true);
        }

        if (rebindingManager != null && rebindingManager.IsRebinding) return;

        int tabStep = AnyGamepad.WasPressedThisFrame(pad => pad.rightShoulder) ? 1
            : AnyGamepad.WasPressedThisFrame(pad => pad.leftShoulder) ? -1
            : 0;
        if (tabStep != 0)
        {
            int nextIndex = ((int)currentTab + tabStep + 3) % 3;
            SelectTab((KeyBindingTab)nextIndex, true);
        }
    }

    public void SelectTab(KeyBindingTab tab, bool focusActiveTabButton = false)
    {
        if (rebindingManager != null && rebindingManager.IsRebinding) return;

        bool changed = currentTab != tab;
        currentTab = tab;
        CancelResetConfirm(false);
        if (changed) hasCustomStatus = false;

        RefreshTabLabels();
        RebuildList(resetScroll: true);
        if (!hasCustomStatus) SetDefaultStatus();

        if (focusActiveTabButton)
        {
            var tabBtn = GetTabButton(currentTab);
            if (tabBtn != null) UIInputModeController.RequestSelection(tabBtn.gameObject);
        }
    }

    private void HandleBindingsChanged()
    {
        if (!IsVisible || (rebindingManager != null && rebindingManager.IsRebinding)) return;
        RefreshTabLabels();
        RebuildList(resetScroll: false);
    }

    private void HandleLanguageChanged(UnityEngine.Localization.Locale locale)
    {
        if (!IsVisible) return;
        RefreshTabLabels();
        CancelResetConfirm(false);
        RebuildList(resetScroll: false);
        if (!hasCustomStatus) SetDefaultStatus();
    }

    private void ConfigureScrollView()
    {
        if (scrollRect == null) return;
        scrollRect.scrollSensitivity = ScrollWheelSensitivity;

        Scrollbar scrollbar = scrollRect.verticalScrollbar;
        if (scrollbar == null) return;

        Image track = scrollbar.GetComponent<Image>();
        if (track != null)
        {
            track.sprite = null;
            track.type = Image.Type.Simple;
            track.color = new Color32(223, 215, 184, 255);
        }

        if (scrollbar.targetGraphic is Image handle)
        {
            handle.sprite = null;
            handle.type = Image.Type.Simple;
            handle.color = Color.white;
        }

        ColorBlock colors = scrollbar.colors;
        colors.normalColor = new Color32(8, 85, 101, 255);
        colors.highlightedColor = new Color32(183, 239, 53, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(44, 130, 145, 255);
        colors.fadeDuration = 0f;
        scrollbar.colors = colors;
        scrollbar.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 20f);
    }

    private void RefreshTabLabels()
    {
        UpdateTabButton(tabKeyboard1P, KeyBindingTab.Keyboard1P);
        UpdateTabButton(tabKeyboard2P, KeyBindingTab.Keyboard2P);
        UpdateTabButton(tabGamepad, KeyBindingTab.Gamepad);

        if (subtitleLabel != null)
            subtitleLabel.text = BuildSubtitleText(currentTab);

        if (resetButton != null && !isResetConfirmPending)
            resetButton.Text = GameLanguage.Get("keys.reset-tab");

        if (backButton != null)
            backButton.Text = GameLanguage.Source("뒤로");
    }

    private void UpdateTabButton(PixelButton button, KeyBindingTab tab)
    {
        if (button == null) return;
        button.Text = KeyRebindingManager.GetTabDisplayName(tab);
        button.SetHighlighted(currentTab == tab);
    }

    private static string BuildSubtitleText(KeyBindingTab tab)
    {
        return tab switch
        {
            KeyBindingTab.Keyboard1P => GameLanguage.Get("keys.subtitle.keyboard1p"),
            KeyBindingTab.Keyboard2P => GameLanguage.Get("keys.subtitle.keyboard2p"),
            KeyBindingTab.Gamepad => BuildGamepadSubtitle(),
            _ => string.Empty
        };
    }

    private static string BuildGamepadSubtitle()
    {
        Gamepad pad = Gamepad.current;
        if (pad == null) return GameLanguage.Get("keys.subtitle.gamepad-none");
        string padType = GamepadBindingIcons.UsesPlayStationIcons(pad) ? "PlayStation" : "Xbox / Standard";
        return GameLanguage.Get("keys.subtitle.gamepad-connected", padType);
    }

    private void RebuildList(bool resetScroll)
    {
        if (rebindingManager == null || content == null || rowPrefab == null) return;

        int previousFocusedRowIndex = GetFocusedRowIndex();

        for (int i = 0; i < spawnedObjects.Count; i++)
        {
            if (spawnedObjects[i] != null) Destroy(spawnedObjects[i]);
        }
        spawnedObjects.Clear();
        activeRows.Clear();

        var entries = rebindingManager.BuildEntries(currentTab);
        KeyBindingSection? currentSection = null;
        int rowIndexInSection = 0;

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (currentSection != entry.Section)
            {
                currentSection = entry.Section;
                rowIndexInSection = 0;
                SpawnSectionHeader(entry.Section);
            }

            KeyBindItem row = Instantiate(rowPrefab, content);
            row.name = $"Row_{i:00}_{entry.ActionDisplayName}";
            row.SetActionName(entry.ActionDisplayName);
            row.SetBindText(entry.BindingDisplayText);
            row.SetRowStripe(rowIndexInSection % 2 == 1);
            row.SetListening(false);

            var capturedEntry = entry;
            var capturedRow = row;
            row.keyBindBtn.onClick.RemoveAllListeners();
            row.keyBindBtn.onClick.AddListener(() => BeginRebind(capturedEntry, capturedRow));

            spawnedObjects.Add(row.gameObject);
            activeRows.Add(row);
            rowIndexInSection++;
        }

        WireExplicitNavigation();
        Canvas.ForceUpdateCanvases();

        if (resetScroll && scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;

        if (!resetScroll && previousFocusedRowIndex >= 0 && previousFocusedRowIndex < activeRows.Count)
            UIInputModeController.RequestSelection(activeRows[previousFocusedRowIndex].keyBindBtn.gameObject);
    }

    private void SpawnSectionHeader(KeyBindingSection section)
    {
        if (sectionHeaderTemplate == null) return;
        GameObject headerObj = Instantiate(sectionHeaderTemplate, content);
        headerObj.name = $"Section_{section}";
        headerObj.SetActive(true);
        var label = headerObj.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = KeyRebindingManager.GetSectionDisplayName(section);
        spawnedObjects.Add(headerObj);
    }

    private void BeginRebind(KeyBindingEntry entry, KeyBindItem row)
    {
        if (rebindingManager == null || rebindingManager.IsRebinding) return;

        CancelResetConfirm(false);
        listeningRow = row;
        SetAllControlsInteractable(false);
        row.SetListening(true, GameLanguage.Get("keys.listening"));

        string cancelHint = currentTab == KeyBindingTab.Gamepad
            ? GameLanguage.Get("keys.status.listening-gamepad")
            : GameLanguage.Get("keys.status.listening-keyboard");
        SetStatus(cancelHint, InkColor, isCustom: true);

        rebindingManager.StartRebind(entry, result => FinishRebind(row, result));
    }

    private void FinishRebind(KeyBindItem row, KeyRebindResult result)
    {
        listeningRow = null;
        SetAllControlsInteractable(true);

        switch (result.Status)
        {
            case KeyRebindStatus.Completed:
                SetStatus(GameLanguage.Get("keys.status.updated"), InkColor, isCustom: true);
                break;
            case KeyRebindStatus.Swapped:
                SetStatus(GameLanguage.Get("keys.status.swapped", result.RelatedActionName), InkColor, isCustom: true);
                break;
            case KeyRebindStatus.BlockedByOtherPlayer:
                SetStatus(GameLanguage.Get("keys.status.conflict", result.OtherPlayerLabel, result.RelatedActionName), WarningColor, isCustom: true);
                break;
            case KeyRebindStatus.Canceled:
                SetStatus(GameLanguage.Get("keys.status.canceled"), SoftInkColor, isCustom: true);
                break;
        }

        int targetIndex = activeRows.IndexOf(row);
        RebuildList(resetScroll: false);
        if (targetIndex >= 0 && targetIndex < activeRows.Count)
            UIInputModeController.RequestSelection(activeRows[targetIndex].keyBindBtn.gameObject);
    }

    private void HandleResetClicked()
    {
        if (rebindingManager == null || rebindingManager.IsRebinding) return;

        if (!isResetConfirmPending)
        {
            isResetConfirmPending = true;
            resetConfirmExpiresAt = Time.unscaledTime + ResetConfirmTimeoutSeconds;
            if (resetButton != null)
            {
                resetButton.Text = GameLanguage.Get("keys.reset-confirm");
                resetButton.SetHighlighted(true);
            }
            SetStatus(
                GameLanguage.Get("keys.status.reset-confirm", KeyRebindingManager.GetTabDisplayName(currentTab)),
                WarningColor,
                isCustom: true);
            return;
        }

        CancelResetConfirm(false);
        rebindingManager.ResetTabBindings(currentTab);
        SetStatus(
            GameLanguage.Get("keys.status.reset-done", KeyRebindingManager.GetTabDisplayName(currentTab)),
            InkColor,
            isCustom: true);
        if (resetButton != null)
            UIInputModeController.RequestSelection(resetButton.gameObject);
    }

    private void CancelResetConfirm(bool restoreDefaultStatus)
    {
        isResetConfirmPending = false;
        if (resetButton != null)
        {
            resetButton.SetHighlighted(false);
            resetButton.Text = GameLanguage.Get("keys.reset-tab");
        }
        if (restoreDefaultStatus)
        {
            hasCustomStatus = false;
            SetDefaultStatus();
        }
    }

    private void HandleBackClicked()
    {
        if (rebindingManager != null && rebindingManager.IsRebinding) return;
        CancelResetConfirm(false);
        NavigateBack();
    }

    private void SetAllControlsInteractable(bool interactable)
    {
        if (tabKeyboard1P != null) tabKeyboard1P.Button.interactable = interactable;
        if (tabKeyboard2P != null) tabKeyboard2P.Button.interactable = interactable;
        if (tabGamepad != null) tabGamepad.Button.interactable = interactable;
        if (resetButton != null) resetButton.Button.interactable = interactable;
        if (backButton != null) backButton.Button.interactable = interactable;

        for (int i = 0; i < activeRows.Count; i++)
        {
            if (activeRows[i] != null && activeRows[i].keyBindBtn != null)
                activeRows[i].keyBindBtn.interactable = interactable;
        }
    }

    private void SetDefaultStatus()
    {
        SetStatus(GameLanguage.Get("keys.status.idle"), SoftInkColor, isCustom: false);
    }

    private void SetStatus(string message, Color32 color, bool isCustom)
    {
        hasCustomStatus = isCustom;
        if (statusLabel == null) return;
        statusLabel.text = message;
        statusLabel.color = color;
    }

    private void WireExplicitNavigation()
    {
        Button t1 = tabKeyboard1P != null ? tabKeyboard1P.Button : null;
        Button t2 = tabKeyboard2P != null ? tabKeyboard2P.Button : null;
        Button t3 = tabGamepad != null ? tabGamepad.Button : null;
        Button reset = resetButton != null ? resetButton.Button : null;
        Button back = backButton != null ? backButton.Button : null;

        Button activeTabBtn = GetTabButton(currentTab)?.Button ?? t1;
        Button firstRow = activeRows.Count > 0 ? activeRows[0].keyBindBtn : back;
        Button lastRow = activeRows.Count > 0 ? activeRows[activeRows.Count - 1].keyBindBtn : activeTabBtn;
        Button footerDefault = back ?? reset;

        if (t1 != null) SetNav(t1, up: footerDefault, down: firstRow, left: t3, right: t2);
        if (t2 != null) SetNav(t2, up: footerDefault, down: firstRow, left: t1, right: t3);
        if (t3 != null) SetNav(t3, up: footerDefault, down: firstRow, left: t2, right: t1);

        for (int i = 0; i < activeRows.Count; i++)
        {
            Button btn = activeRows[i].keyBindBtn;
            Selectable up = i > 0 ? activeRows[i - 1].keyBindBtn : activeTabBtn;
            Selectable down = i + 1 < activeRows.Count ? activeRows[i + 1].keyBindBtn : footerDefault;
            SetNav(btn, up: up, down: down);
        }

        if (reset != null) SetNav(reset, up: lastRow, down: activeTabBtn, left: back, right: back);
        if (back != null) SetNav(back, up: lastRow, down: activeTabBtn, left: reset, right: reset);
    }

    private static void SetNav(Selectable item, Selectable up = null, Selectable down = null,
        Selectable left = null, Selectable right = null)
    {
        item.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };
    }

    private PixelButton GetTabButton(KeyBindingTab tab) => tab switch
    {
        KeyBindingTab.Keyboard1P => tabKeyboard1P,
        KeyBindingTab.Keyboard2P => tabKeyboard2P,
        KeyBindingTab.Gamepad => tabGamepad,
        _ => tabKeyboard1P
    };

    private int GetFocusedRowIndex()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null) return -1;
        for (int i = 0; i < activeRows.Count; i++)
        {
            if (activeRows[i] != null && activeRows[i].keyBindBtn != null && activeRows[i].keyBindBtn.gameObject == selected)
                return i;
        }
        return -1;
    }

    private void FocusFirstRowOrActiveTab()
    {
        if (activeRows.Count > 0 && activeRows[0].keyBindBtn != null)
        {
            UIInputModeController.RequestSelection(activeRows[0].keyBindBtn.gameObject);
            return;
        }
        var tab = GetTabButton(currentTab);
        if (tab != null)
            UIInputModeController.RequestSelection(tab.gameObject);
    }
}
