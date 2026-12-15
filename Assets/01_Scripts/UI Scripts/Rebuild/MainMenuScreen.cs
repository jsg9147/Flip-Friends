using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MainMenuScreen : UIScreen
{
    private const string MapEditorSceneName = "MapEditor";
    private const string MapEditorButtonName = "Map Editor Button";
    [SerializeField] private GameObject titleLogo;

    protected override void Awake()
    {
        base.Awake();
        CreateMenuButtons();
    }

    protected override void OnShow()
    {
        if (titleLogo != null) titleLogo.SetActive(true);
    }

    protected override void OnHide()
    {
        if (titleLogo != null) titleLogo.SetActive(false);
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
            AddMenuButton(controller, templateButton, "Offline Button", "오프라인", 1, navigator.OpenOfflineSetup);
        else Debug.LogError("오프라인 준비 화면을 열 ScreenNavigator가 없습니다.", this);
        if (DemoBuild.IsActive) HideMapEditorButton(controller, templateButton.transform.parent);
        else AddMenuButton(controller, templateButton, MapEditorButtonName, "맵 에디터",
            controller.tagetButtonList.Count - 1, OpenMapEditor);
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
}
