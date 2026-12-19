using System;
using FlipFriends.Network;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Navigation = UnityEngine.UI.Navigation;

[DisallowMultipleComponent]
// EventSystem(-1000)의 Submit보다 먼저 신규 참가 입력을 소비한다.
[DefaultExecutionOrder(-1500)]
public sealed class OfflineSetupScreen : NavigableScreen
{
    private static readonly Color32 InkColor = new(7, 53, 56, 255);
    private static readonly Color32 SoftInkColor = new(44, 89, 93, 255);
    private static readonly Color32 TealFrameColor = new(8, 85, 101, 255);
    private static readonly Color32 CreamColor = new(246, 241, 220, 255);
    private static readonly Color32 CreamSubColor = new(234, 227, 199, 255);
    private static readonly Color32 CreamMutedColor = new(223, 215, 184, 255);
    private static readonly Color32 WarningColor = new(166, 43, 51, 255);
    private static readonly Color32 WarningFillColor = new(244, 221, 216, 255);
    private static readonly Color32 LimeColor = new(183, 239, 53, 255);
    private static readonly Color32 ActiveBadgeFill = new(12, 69, 73, 255);
    private static readonly Color32 TerrainColor = new(130, 211, 166, 255);
    private static readonly Color32 TerrainBackgroundColor = new(21, 31, 43, 255);
    private static readonly Color32[] PlayerColors =
    {
        new(41, 216, 224, 255),
        new(242, 212, 59, 255),
        new(240, 122, 165, 255),
        new(156, 230, 87, 255)
    };

    [Serializable]
    public sealed class SlotView
    {
        public Image cardBorder;
        public Image cardFill;
        public Image badgeBorder;
        public Image badgeFill;
        public Image slimeIcon;
        public TMP_Text playerIndexLabel;
        public GameObject activeGroup;
        public PixelButton deviceButton;
        public TMP_Text deviceSubLabel;
        public Image deviceStatusBadgeBg;
        public TMP_Text deviceStatusBadgeLabel;
        public PixelButton removeButton;
        public GameObject emptyGroup;
        public TMP_Text emptyHintLabel;
        public PixelButton addButton;
    }

    [Header("선택한 맵 영역")]
    [SerializeField] private CanvasGroup mapPickerBackground;
    [SerializeField] private TMP_Text mapSourceBadge;
    [SerializeField] private Image mapSourceBadgeBackground;
    [SerializeField] private RawImage mapPreviewImage;
    [SerializeField] private TMP_Text mapPreviewPlaceholder;
    [SerializeField] private TMP_Text mapNameLabel;
    [SerializeField] private TMP_Text mapRequirementsLabel;
    [SerializeField] private PixelButton mapSelectionButton;

    [Header("참가자 및 장치 배정 (최대 4명)")]
    [SerializeField] private TMP_Text participantsHeaderLabel;
    [SerializeField] private TMP_Text devicesSummaryLabel;
    [SerializeField] private SlotView[] slotViews = new SlotView[QuantumGameContent.MaxPlayers];

    [Header("하단 시작·뒤로 및 1줄 사유")]
    [SerializeField] private TMP_Text startReasonLabel;
    [SerializeField] private PixelButton backButton;
    [SerializeField] private PixelButton startButton;

    private QuantumGameFlow flow;
    private Texture2D previewTexture;
    private string cachedPreviewEncoded;
    private int pendingSlotFocusIndex = -1;
    private bool pendingFocusAddButton;
    private int openedFrame;
    private int lastCount;
    private float joinedAt;
    private float readyCheerAt;
    private bool wasStartReady;

    protected override string FallbackScreenId => "main-menu";

    internal Sprite SlimeSprite => slotViews is { Length: > 0 } && slotViews[0]?.slimeIcon != null
        ? slotViews[0].slimeIcon.sprite
        : null;

    internal void SetMapPickerOpen(bool isOpen) => mapPickerBackground.alpha = isOpen ? 0f : 1f;

    protected override void Awake()
    {
        base.Awake();
        previewTexture = new Texture2D(QuantumLobbyPreview.Width, QuantumLobbyPreview.Height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        if (mapPreviewImage != null) mapPreviewImage.texture = previewTexture;

        if (mapSelectionButton != null)
            mapSelectionButton.Button.onClick.AddListener(OpenMapSelection);
        if (startButton != null)
            startButton.Button.onClick.AddListener(StartOfflineGame);
        if (backButton != null)
            backButton.Button.onClick.AddListener(HandleBackClicked);

        if (mapSourceBadgeBackground != null)
        {
            mapSourceBadgeBackground.rectTransform.anchoredPosition = new Vector2(448f, -146f);
            mapSourceBadgeBackground.rectTransform.sizeDelta = new Vector2(128f, 32f);
        }
        if (mapSourceBadge != null) mapSourceBadge.fontSizeMin = 13f;
        if (participantsHeaderLabel != null)
            participantsHeaderLabel.rectTransform.sizeDelta = new Vector2(360f, 36f);
        if (devicesSummaryLabel != null)
        {
            devicesSummaryLabel.rectTransform.anchoredPosition = new Vector2(984f, -146f);
            devicesSummaryLabel.rectTransform.sizeDelta = new Vector2(344f, 32f);
            devicesSummaryLabel.fontSizeMin = 13f;
        }

        for (int i = 0; i < slotViews.Length; i++)
        {
            int slotIndex = i;
            var slot = slotViews[i];
            if (slot == null) continue;
            if (slot.deviceSubLabel != null)
            {
                slot.deviceSubLabel.rectTransform.sizeDelta = new Vector2(268f, 28f);
                slot.deviceSubLabel.fontSizeMin = 13f;
            }
            if (slot.deviceButton != null)
                slot.deviceButton.Button.onClick.AddListener(() => CycleSlotDevice(slotIndex, 1));
            if (slot.removeButton != null)
                slot.removeButton.Button.onClick.AddListener(() => RemoveSlot(slotIndex));
            if (slot.addButton != null)
                slot.addButton.Button.onClick.AddListener(AddSlot);
        }
    }

    protected override void OnShow()
    {
        openedFrame = Time.frameCount;
        flow = QuantumGameFlow.Instance;
        lastCount = flow?.PlayerCount ?? 0;
        cachedPreviewEncoded = null;
        pendingSlotFocusIndex = -1;
        pendingFocusAddButton = false;
        wasStartReady = false;
        readyCheerAt = 0f;
        if (flow != null) flow.Changed += Refresh;
        GameLanguage.Changed += OnLanguageChanged;
        Refresh();
    }

    protected override void OnHide()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        if (flow != null)
        {
            flow.Changed -= Refresh;
            if (!flow.IsBusy) flow.ClearSavedSelection();
        }
        pendingSlotFocusIndex = -1;
        pendingFocusAddButton = false;
    }

    public override void SelectDefault()
    {
        if (mapSelectionButton != null && mapSelectionButton.Button.IsInteractable())
            UIInputModeController.RequestSelection(mapSelectionButton.gameObject);
        else
            base.SelectDefault();
    }

    private void Update()
    {
        if (!IsVisible || flow == null || flow.IsBusy || Navigator != null && Navigator.IsModalOpen) return;
        if (Time.frameCount > openedFrame && flow.CanAddLocalSlot)
        {
            bool joined = Keyboard.current?.enterKey.wasPressedThisFrame == true && flow.TryJoinLocal(null);
            foreach (var pad in Gamepad.all)
                if (pad.buttonSouth.wasPressedThisFrame) joined |= flow.TryJoinLocal(pad);
            if (joined)
            {
                // 같은 입력으로 기존 포커스의 버튼까지 실행하지 않는다.
                EventSystem.current?.SetSelectedGameObject(null);
                pendingSlotFocusIndex = flow.PlayerCount - 1;
                pendingFocusAddButton = false;
                return;
            }
        }
        if (pendingSlotFocusIndex >= 0) ApplyPendingFocus();
        int direction = AnyGamepad.WasPressedThisFrame(pad => pad.rightShoulder) ? 1 :
            AnyGamepad.WasPressedThisFrame(pad => pad.leftShoulder) ? -1 : 0;
        if (direction == 0) return;

        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == null) return;
        for (int i = 0; i < slotViews.Length; i++)
        {
            if (slotViews[i]?.deviceButton != null && slotViews[i].deviceButton.gameObject == selected)
            {
                CycleSlotDevice(i, direction);
                return;
            }
        }
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        float joinBoost = 0f;
        if (joinedAt > 0f)
        {
            float jt = Mathf.Clamp01((now - joinedAt) / 0.32f);
            joinBoost = 0.22f * Mathf.Sin(jt * Mathf.PI);
            if (jt >= 1f) joinedAt = 0f;
        }

        float readyBoost = 0f;
        if (readyCheerAt > 0f)
        {
            float rt = Mathf.Clamp01((now - readyCheerAt) / 0.36f);
            readyBoost = 0.14f * Mathf.Sin(rt * Mathf.PI);
            if (rt >= 1f) readyCheerAt = 0f;
        }

        for (int i = 0; i < slotViews.Length; i++)
        {
            var icon = slotViews[i]?.slimeIcon;
            if (icon == null || !icon.gameObject.activeInHierarchy) continue;
            float breathe = 0.035f * Mathf.Sin(now * 3.4f + i * 1.1f);
            float pop = readyBoost + (i == lastCount - 1 ? joinBoost : 0f);
            float sy = 1f + breathe + pop;
            float sx = 1f - breathe * 0.6f + pop * 0.5f;
            icon.transform.localScale = new Vector3(sx, sy, 1f);
        }
    }

    private void OpenMapSelection()
    {
        if (flow == null || Navigator == null || mapSelectionButton == null) return;
        Navigator.OpenMapSelection(this, mapSelectionButton.Button, flow);
    }

    private void CycleSlotDevice(int slotIndex, int direction)
    {
        if (flow == null) return;
        pendingSlotFocusIndex = slotIndex;
        pendingFocusAddButton = false;
        flow.CycleLocalSlotDevice(slotIndex, direction);
    }

    private void RemoveSlot(int slotIndex)
    {
        if (flow == null) return;
        int remaining = flow.PlayerCount - 1;
        if (slotIndex < remaining)
        {
            pendingSlotFocusIndex = slotIndex;
            pendingFocusAddButton = false;
        }
        else
        {
            pendingSlotFocusIndex = remaining;
            pendingFocusAddButton = true;
        }
        flow.RemoveLocalSlot(slotIndex);
    }

    private void AddSlot()
    {
        if (flow == null) return;
        pendingSlotFocusIndex = flow.PlayerCount;
        pendingFocusAddButton = false;
        flow.AddLocalSlot();
    }

    private async void StartOfflineGame()
    {
        if (flow == null || flow.IsBusy) return;
        try
        {
            if (flow.GetOfflineStartBlockReason() != null)
            {
                Refresh();
                return;
            }
            await flow.StartAsync(false);
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
    }

    protected override void OnCancel() => HandleBackClicked();

    private async void HandleBackClicked()
    {
        if (flow == null)
        {
            NavigateBack();
            return;
        }

        try
        {
            if (flow.State == QuantumGameState.Stopping) return;
            if (!flow.IsBusy)
            {
                NavigateBack();
                return;
            }

            await flow.ReturnAsync("시작을 취소했습니다. 다시 시작할 수 있습니다.");
            if (this != null && IsVisible) NavigateBack();
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
    }

    private void OnLanguageChanged(UnityEngine.Localization.Locale locale) => Refresh();

    private void Refresh()
    {
        if (this == null || flow == null || previewTexture == null) return;
        Navigator?.ValidateMapSelection();

        bool isBusy = flow.IsBusy;
        string blockReason = flow.GetOfflineStartBlockReason();
        bool canStart = !isBusy && blockReason == null;
        bool hasMap = flow.HasSelectedPlayableMap;
        int minimum = flow.SelectedMapMinimumPlayers;
        bool isMinShortage = hasMap && flow.PlayerCount < minimum;
        bool isDeviceShortage = hasMap && !isMinShortage && !flow.HasLocalDevices;

        RefreshMapCard(hasMap, minimum, isMinShortage, isBusy);
        RefreshSlots(isMinShortage, isDeviceShortage, isBusy);
        RefreshFooter(blockReason, canStart, isBusy);
        UpdateNavigation();
        ApplyPendingFocus();
    }

    private void RefreshMapCard(bool hasMap, int minimum, bool isMinShortage, bool isBusy)
    {
        if (mapSourceBadge != null)
        {
            mapSourceBadge.text = GameLanguage.Source(flow.SelectedMapSourceLabel);
            mapSourceBadge.color = hasMap ? CreamColor : SoftInkColor;
        }
        if (mapSourceBadgeBackground != null)
            mapSourceBadgeBackground.color = hasMap ? TealFrameColor : CreamMutedColor;

        if (mapNameLabel != null)
        {
            mapNameLabel.text = flow.LocalizedSelectedMapName;
            mapNameLabel.color = hasMap ? InkColor : SoftInkColor;
        }

        if (mapRequirementsLabel != null)
        {
            mapRequirementsLabel.text = hasMap
                ? GameLanguage.Source("최소 {0}명 · 최대 {1}명", minimum, QuantumGameContent.MaxPlayers)
                : GameLanguage.Source("맵을 선택하면 인원 조건이 표시됩니다");
            mapRequirementsLabel.color = isMinShortage ? WarningColor : SoftInkColor;
        }

        if (mapSelectionButton != null)
            mapSelectionButton.Button.interactable = !isBusy;

        var shot = hasMap ? flow.SelectedScreenshot : null;
        if (shot != null)
        {
            mapPreviewImage.texture = shot;
            mapPreviewImage.enabled = true;
            mapPreviewPlaceholder.gameObject.SetActive(false);
            cachedPreviewEncoded = null;
            return;
        }
        mapPreviewImage.texture = previewTexture;
        string encoded = hasMap ? flow.SelectedMapPreview : null;
        if (encoded != cachedPreviewEncoded || (encoded == null && mapPreviewImage != null && mapPreviewImage.enabled))
        {
            cachedPreviewEncoded = encoded;
            bool painted = encoded != null && QuantumLobbyPreview.TryPaint(
                previewTexture, encoded, TerrainColor, TerrainBackgroundColor);
            if (mapPreviewImage != null) mapPreviewImage.enabled = painted;
        }
        if (mapPreviewPlaceholder != null)
        {
            mapPreviewPlaceholder.text = hasMap ? GameLanguage.Source("지형 미리보기 없음") : GameLanguage.Source("선택된 맵이 없습니다");
            mapPreviewPlaceholder.gameObject.SetActive(mapPreviewImage == null || !mapPreviewImage.enabled);
        }
    }

    private void RefreshSlots(bool isMinShortage, bool isDeviceShortage, bool isBusy)
    {
        var slots = flow.LocalSlots;
        int activeCount = slots.Count;
        if (activeCount != lastCount && lastCount > 0)
            slotViews[lastCount - 1].slimeIcon.transform.localScale = Vector3.one;
        if (activeCount != lastCount) joinedAt = activeCount > lastCount ? Time.unscaledTime : 0;
        lastCount = activeCount;
        int connectedPads = Gamepad.all.Count;
        bool hasKeyboard = Keyboard.current != null;

        if (participantsHeaderLabel != null)
        {
            participantsHeaderLabel.text = GameLanguage.Source("참가자 및 장치 배정 ({0} / {1}명)", activeCount, QuantumGameContent.MaxPlayers);
            participantsHeaderLabel.color = isMinShortage ? WarningColor : InkColor;
        }

        if (devicesSummaryLabel != null)
        {
            string keyboardText = hasKeyboard ? GameLanguage.Source("키보드 연결됨") : GameLanguage.Source("키보드 없음");
            string padText = GameLanguage.Source("패드 {0}대 연결", connectedPads);
            devicesSummaryLabel.text = $"{keyboardText} · {padText}";
            devicesSummaryLabel.color = isDeviceShortage ? WarningColor : SoftInkColor;
        }

        bool canRemove = !isBusy && flow.CanRemoveLocalSlot;

        for (int i = 0; i < slotViews.Length; i++)
        {
            var view = slotViews[i];
            if (view == null) continue;
            bool isActive = i < activeCount;
            bool isFirstEmpty = !isActive && i == activeCount;
            view.cardBorder.gameObject.SetActive(isActive || isFirstEmpty);
            if (!isActive && !isFirstEmpty)
            {
                view.addButton.gameObject.SetActive(false);
                continue;
            }
            bool isDisconnected = isActive && !flow.IsLocalSlotConnected(i);

            if (view.cardBorder != null)
                view.cardBorder.color = isDisconnected ? WarningColor : (isActive ? TealFrameColor : CreamMutedColor);
            if (view.cardFill != null)
                view.cardFill.color = isDisconnected ? WarningFillColor : (isActive ? CreamSubColor : CreamColor);

            if (view.badgeBorder != null)
                view.badgeBorder.color = isActive ? InkColor : CreamMutedColor;
            if (view.badgeFill != null)
                view.badgeFill.color = isActive ? ActiveBadgeFill : CreamColor;
            if (view.slimeIcon != null)
            {
                view.slimeIcon.gameObject.SetActive(isActive);
                view.slimeIcon.color = PlayerColors[i % PlayerColors.Length];
            }
            if (view.playerIndexLabel != null)
            {
                view.playerIndexLabel.text = $"{i + 1}P";
                view.playerIndexLabel.color = isActive ? CreamColor : SoftInkColor;
            }

            if (view.activeGroup != null) view.activeGroup.SetActive(isActive);
            if (view.emptyGroup != null) view.emptyGroup.SetActive(!isActive);

            if (isActive)
            {
                var kind = slots[i];
                if (view.deviceButton != null)
                {
                    view.deviceButton.Text = QuantumGameFlow.FormatLocalDeviceLabel(kind);
                    view.deviceButton.Button.interactable = !isBusy;
                }
                if (view.deviceSubLabel != null)
                    view.deviceSubLabel.text = flow.FormatLocalDeviceHint(kind, !isDisconnected);
                if (view.deviceStatusBadgeBg != null)
                    view.deviceStatusBadgeBg.color = isDisconnected ? WarningColor : InkColor;
                if (view.deviceStatusBadgeLabel != null)
                {
                    view.deviceStatusBadgeLabel.text = isDisconnected ? GameLanguage.Source("연결 끊김") : GameLanguage.Source("변경");
                    view.deviceStatusBadgeLabel.color = isDisconnected ? CreamColor : LimeColor;
                }
                if (view.removeButton != null)
                    view.removeButton.Button.interactable = canRemove;
            }
            else
            {
                if (view.emptyHintLabel != null)
                    view.emptyHintLabel.text = GameLanguage.Get(hasKeyboard && flow.KeyboardSlots < 2 ? "front.join" : "front.pad");
                if (view.addButton != null)
                {
                    view.addButton.gameObject.SetActive(isFirstEmpty);
                    view.addButton.Text = GameLanguage.Source("+ {0}P 참가 추가", i + 1);
                    view.addButton.Button.interactable = isFirstEmpty && !isBusy && flow.CanAddLocalSlot;
                }
            }
        }
    }

    private void RefreshFooter(string blockReason, bool canStart, bool isBusy)
    {
        if (canStart && !wasStartReady && Time.frameCount > openedFrame)
            readyCheerAt = Time.unscaledTime;
        wasStartReady = canStart;
        if (startButton != null) startButton.Button.interactable = canStart;
        if (backButton != null)
        {
            backButton.Button.interactable = flow.State != QuantumGameState.Stopping;
            backButton.Text = flow.State == QuantumGameState.Starting ? GameLanguage.Source("취소") : GameLanguage.Source("뒤로");
        }

        if (startReasonLabel == null) return;
        if (isBusy)
        {
            startReasonLabel.color = SoftInkColor;
            startReasonLabel.text = flow.LocalizedMessage;
        }
        else if (flow.State == QuantumGameState.Failed && !string.IsNullOrWhiteSpace(flow.LocalizedMessage))
        {
            startReasonLabel.color = WarningColor;
            startReasonLabel.text = "!  " + flow.LocalizedMessage;
        }
        else if (blockReason != null)
        {
            startReasonLabel.color = WarningColor;
            startReasonLabel.text = "!  " + blockReason;
        }
        else
        {
            startReasonLabel.color = SoftInkColor;
            startReasonLabel.text = GameLanguage.Source("모든 조건이 준비되었습니다. 바로 시작할 수 있습니다.");
        }
    }

    private void UpdateNavigation()
    {
        if (mapSelectionButton == null || backButton == null || startButton == null) return;

        var mapBtn = mapSelectionButton.Button;
        var backBtn = backButton.Button;
        var startBtn = startButton.Button;
        var footerRight = startBtn.interactable ? startBtn : backBtn;

        int activeCount = flow.LocalSlots.Count;
        var primarySlots = new Button[slotViews.Length];
        var removeSlots = new Button[slotViews.Length];
        int interactiveRows = 0;

        for (int i = 0; i < slotViews.Length; i++)
        {
            var view = slotViews[i];
            if (view == null) continue;
            if (i < activeCount)
            {
                primarySlots[interactiveRows] = view.deviceButton?.Button;
                removeSlots[interactiveRows] = view.removeButton != null && view.removeButton.Button.interactable
                    ? view.removeButton.Button
                    : null;
                interactiveRows++;
            }
            else if (i == activeCount && view.addButton != null && view.addButton.gameObject.activeSelf)
            {
                primarySlots[interactiveRows] = view.addButton.Button;
                removeSlots[interactiveRows] = null;
                interactiveRows++;
            }
        }

        Button firstSlot = interactiveRows > 0 ? primarySlots[0] : footerRight;
        Button lastSlot = interactiveRows > 0 ? primarySlots[interactiveRows - 1] : mapBtn;

        SetNavigation(mapBtn, down: backBtn, right: firstSlot);
        SetNavigation(backBtn, up: mapBtn, right: startBtn.interactable ? startBtn : null);
        SetNavigation(startBtn, up: lastSlot, left: backBtn);

        for (int r = 0; r < interactiveRows; r++)
        {
            var primary = primarySlots[r];
            var remove = removeSlots[r];
            var upPrimary = r > 0 ? primarySlots[r - 1] : null;
            var downPrimary = r + 1 < interactiveRows ? primarySlots[r + 1] : footerRight;
            if (primary != null)
                SetNavigation(primary, up: upPrimary, down: downPrimary, left: mapBtn, right: remove);

            if (remove != null)
            {
                var upRemove = r > 0 ? (removeSlots[r - 1] ?? primarySlots[r - 1]) : null;
                var downRemove = r + 1 < interactiveRows ? (removeSlots[r + 1] ?? primarySlots[r + 1]) : footerRight;
                SetNavigation(remove, up: upRemove, down: downRemove, left: primary);
            }
        }
    }

    private void ApplyPendingFocus()
    {
        if (pendingSlotFocusIndex < 0) return;
        int index = pendingSlotFocusIndex;
        bool focusAdd = pendingFocusAddButton;
        pendingSlotFocusIndex = -1;
        pendingFocusAddButton = false;

        if (Navigator != null && Navigator.IsModalOpen) return;
        if (index < slotViews.Length && slotViews[index] != null)
        {
            var target = focusAdd
                ? slotViews[index].addButton?.Button
                : slotViews[index].deviceButton?.Button;
            if (target != null && target.gameObject.activeInHierarchy && target.IsInteractable())
            {
                UIInputModeController.RequestSelection(target.gameObject);
                return;
            }
        }
        SelectDefault();
    }

    private static void SetNavigation(Selectable item, Selectable up = null, Selectable down = null,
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

    private void OnDestroy()
    {
        OnHide();
        if (previewTexture != null)
        {
            Destroy(previewTexture);
            previewTexture = null;
        }
    }
}
