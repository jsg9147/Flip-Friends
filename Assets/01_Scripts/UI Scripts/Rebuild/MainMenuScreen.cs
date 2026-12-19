using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MainMenuScreen : UIScreen
{
    private const string MapEditorSceneName = "MapEditor";
    private const string MapEditorButtonName = "Map Editor Button";
    [SerializeField] private GameObject titleLogo;

    private readonly Dictionary<GameObject, string> buttonHintKeys = new();
    private LocalizedLabel hintLabel;
    private GameObject hoveredButton;
    private string activeHintKey;

    protected override void Awake()
    {
        base.Awake();
        CreateMenuButtons();
        var offlineSetup = FindAnyObjectByType<OfflineSetupScreen>(FindObjectsInactive.Include);
        if (offlineSetup != null && offlineSetup.SlimeSprite != null)
            TitleCoopSlimeShow.Attach(transform, offlineSetup.SlimeSprite);
    }

    protected override void OnShow()
    {
        if (titleLogo != null) titleLogo.SetActive(true);
        hoveredButton = null;
        ApplyHintKey("front.titleHint");
    }

    protected override void OnHide()
    {
        if (titleLogo != null) titleLogo.SetActive(false);
        hoveredButton = null;
    }

    private void Update()
    {
        if (!IsVisible || hintLabel == null) return;
        GameObject target = UIInputModeController.IsPointerMode
            ? hoveredButton
            : EventSystem.current?.currentSelectedGameObject;
        string nextKey = target != null && buttonHintKeys.TryGetValue(target, out string mapped)
            ? mapped
            : "front.titleHint";
        ApplyHintKey(nextKey);
    }

    private void ApplyHintKey(string key)
    {
        if (hintLabel == null || activeHintKey == key) return;
        activeHintKey = key;
        hintLabel.SetKey(key);
    }

    public void OpenMapEditor()
    {
        if (!Application.CanStreamedLevelBeLoaded(MapEditorSceneName))
        {
            Debug.LogError($"맵 에디터 씬을 불러올 수 없습니다. Build Settings에서 '{MapEditorSceneName}' 씬이 활성화되어 있는지 확인하세요.", this);
            return;
        }

        SceneManager.LoadScene(MapEditorSceneName);
    }

    private void CreateMenuButtons()
    {
        var controller = GetComponent<ButtonSelectController>();
        if (controller == null || controller.tagetButtonList.Count < 3 ||
            controller.tagetButtonList[1] is not Button templateButton)
        {
            Debug.LogError("Main 메뉴의 버튼 배치와 탐색 목록을 찾지 못했습니다.", this);
            return;
        }

        var navigator = GetComponentInParent<ScreenNavigator>() ?? FindAnyObjectByType<ScreenNavigator>();
        if (navigator != null)
            AddMenuButton(controller, templateButton, "Offline Button", "front.local", 1, navigator.OpenOfflineSetup);
        else Debug.LogError("오프라인 준비 화면을 열 ScreenNavigator가 없습니다.", this);
        if (DemoBuild.IsActive) HideMapEditorButton(controller, templateButton.transform.parent);
        else AddMenuButton(controller, templateButton, MapEditorButtonName, "맵 에디터",
            controller.tagetButtonList.Count - 1, OpenMapEditor);

        var hint = Instantiate(templateButton.GetComponentInChildren<TMP_Text>(true), transform);
        hint.name = "Play Hint";
        hint.raycastTarget = false;
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(.5f, .5f);
        hint.rectTransform.anchoredPosition = new Vector2(0, -430);
        hint.rectTransform.sizeDelta = new Vector2(960, 50);
        hint.enableAutoSizing = true;
        hint.fontSizeMin = 16;
        hint.fontSizeMax = 24;
        hint.alignment = TextAlignmentOptions.Center;
        hint.color = new Color32(176, 226, 225, 255);
        if (!hint.TryGetComponent<LocalizedLabel>(out var help)) help = hint.gameObject.AddComponent<LocalizedLabel>();
        hintLabel = help;
        ApplyHintKey("front.titleHint");

        for (int i = 0; i < controller.tagetButtonList.Count; i++)
        {
            var button = controller.tagetButtonList[i];
            RegisterButtonHint(button.gameObject);
            bool primary = i < 2;
            if (!button.TryGetComponent<LayoutElement>(out var layout))
                layout = button.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = primary ? 94 : 64;
            layout.flexibleHeight = 0;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.enableAutoSizing = true;
            if (!primary)
            {
                if (button.TryGetComponent<PixelButton>(out var secondaryPixel))
                    secondaryPixel.ApplyStandardLabelLayout();
                label.fontSizeMin = 18;
                label.fontSizeMax = 26;
                continue;
            }
            if (!label.TryGetComponent<LocalizedLabel>(out var localized))
                localized = label.gameObject.AddComponent<LocalizedLabel>();
            localized.SetKey(i == 0 ? "front.online" : "front.local");
            label.fontSizeMin = 20;
            label.fontSizeMax = 36;
        }
    }

    private static void HideMapEditorButton(ButtonSelectController controller, Transform buttonContainer)
    {
        var existing = buttonContainer.Find(MapEditorButtonName);
        if (existing == null) return;
        controller.RemoveSelectable(existing.GetComponent<Button>());
        existing.gameObject.SetActive(false);
    }

    private void AddMenuButton(ButtonSelectController controller, Button templateButton, string buttonName,
        string label, int insertionIndex, UnityEngine.Events.UnityAction onClick)
    {
        Transform buttonContainer = templateButton.transform.parent;
        Transform existingButton = buttonContainer.Find(buttonName);
        Button button = existingButton != null
            ? existingButton.GetComponent<Button>()
            : Instantiate(templateButton, buttonContainer);

        if (button == null)
        {
            Debug.LogError($"Main 메뉴의 '{buttonName}'에 Button 컴포넌트가 없습니다.", this);
            return;
        }

        button.name = buttonName;
        if (button.TryGetComponent<ScreenNavigationButton>(out var navigation)) Destroy(navigation);
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(onClick);
        if (button.GetComponentInChildren<TMP_Text>(true) is TMP_Text buttonLabel)
        {
            if (!buttonLabel.TryGetComponent<LocalizedLabel>(out var localized))
                localized = buttonLabel.gameObject.AddComponent<LocalizedLabel>();
            localized.SetKey(label);
        }
        controller.tagetButtonList.Remove(button);
        insertionIndex = Mathf.Min(insertionIndex, controller.tagetButtonList.Count - 1);
        int siblingIndex = controller.tagetButtonList[insertionIndex].transform.GetSiblingIndex();
        if (button.transform.GetSiblingIndex() < siblingIndex) siblingIndex--;
        button.transform.SetSiblingIndex(siblingIndex);
        controller.InsertSelectable(insertionIndex, button);
    }

    private void RegisterButtonHint(GameObject buttonObject)
    {
        if (buttonObject == null) return;
        string key = buttonObject.name switch
        {
            "Start Button" => "play3.hintOnline",
            "Offline Button" => "play3.hintLocal",
            "Setting Button" => "play3.hintSettings",
            MapEditorButtonName => "play3.hintEditor",
            "Exit Button" => "play3.hintExit",
            _ => "front.titleHint"
        };
        buttonHintKeys[buttonObject] = key;

        if (!buttonObject.TryGetComponent<EventTrigger>(out var trigger))
            trigger = buttonObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => hoveredButton = buttonObject);
        trigger.triggers.Add(enter);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => { if (hoveredButton == buttonObject) hoveredButton = null; });
        trigger.triggers.Add(exit);
    }
}
