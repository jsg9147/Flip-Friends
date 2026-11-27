using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MainMenuScreen : UIScreen
{
    private const string MapEditorSceneName = "MapEditor";
    [SerializeField] private GameObject titleLogo;
    private GameObject transitionBackdrop;

    protected override void Awake()
    {
        base.Awake();
        CreateMenuButtons();
        CreateTransitionBackdrop();
    }

    protected override void OnShow()
    {
        if (titleLogo != null) titleLogo.SetActive(true);
    }

    protected override void OnHide()
    {
        if (titleLogo != null) titleLogo.SetActive(false);
    }

    // 메인·설정·준비 화면이 같은 도트 배경을 공유해야 화면 전환 때 색이 튀지 않는다.
    private void CreateTransitionBackdrop()
    {
        if (transform.parent == null) return;
        transitionBackdrop = new GameObject("Pixel Menu Backdrop", typeof(RectTransform), typeof(Image));
        transitionBackdrop.transform.SetParent(transform.parent, false);
        transitionBackdrop.transform.SetAsFirstSibling();
        RectTransform backgroundRect = (RectTransform)transitionBackdrop.transform;
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;
        Image backgroundImage = transitionBackdrop.GetComponent<Image>();
        backgroundImage.color = new Color32(5, 38, 52, 255);
        backgroundImage.raycastTarget = false;

        AddPixel(0.12f, 0.78f, 14, 14, new Color32(232, 242, 209, 255));
        AddPixel(0.28f, 0.88f, 10, 10, new Color32(19, 113, 125, 255));
        AddPixel(0.48f, 0.74f, 12, 12, new Color32(232, 242, 209, 255));
        AddPixel(0.71f, 0.91f, 14, 14, new Color32(19, 113, 125, 255));
        AddPixel(0.87f, 0.68f, 10, 10, new Color32(232, 242, 209, 255));
        AddPlatform(0f, 0.22f, 0.14f);
        AddPlatform(0.78f, 1f, 0.14f);
    }

    private void AddPixel(float x, float y, float width, float height, Color color)
    {
        GameObject pixel = new GameObject("Pixel Star", typeof(RectTransform), typeof(Image));
        pixel.transform.SetParent(transitionBackdrop.transform, false);
        RectTransform rect = (RectTransform)pixel.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        Image image = pixel.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    // Screen.width 대신 정규화 앵커를 써서 1280×720·16:10·21:9에서도 발판 비율이 일정하게 유지된다.
    private void AddPlatform(float minX, float maxX, float y)
    {
        GameObject platform = new GameObject("Pixel Platform", typeof(RectTransform));
        platform.transform.SetParent(transitionBackdrop.transform, false);
        RectTransform rect = (RectTransform)platform.transform;
        rect.anchorMin = new Vector2(minX, y);
        rect.anchorMax = new Vector2(maxX, y);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, 50f);
        Image block = platform.gameObject.AddComponent<Image>();
        block.color = new Color32(8, 85, 101, 255);
        block.raycastTarget = false;
        GameObject top = new GameObject("Lime Platform Edge", typeof(RectTransform), typeof(Image));
        top.transform.SetParent(platform.transform, false);
        RectTransform topRect = (RectTransform)top.transform;
        topRect.anchorMin = new Vector2(0, 1);
        topRect.anchorMax = new Vector2(1, 1);
        topRect.pivot = new Vector2(0.5f, 1);
        topRect.sizeDelta = new Vector2(0, 12);
        Image topImage = top.GetComponent<Image>();
        topImage.color = new Color32(183, 239, 53, 255);
        topImage.raycastTarget = false;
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
        AddMenuButton(controller, templateButton, "Map Editor Button", "맵 에디터",
            controller.tagetButtonList.Count - 1, OpenMapEditor);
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
        if (button.GetComponentInChildren<TMP_Text>(true) is TMP_Text buttonLabel) buttonLabel.text = label;
        controller.tagetButtonList.Remove(button);
        insertionIndex = Mathf.Min(insertionIndex, controller.tagetButtonList.Count - 1);
        int siblingIndex = controller.tagetButtonList[insertionIndex].transform.GetSiblingIndex();
        if (button.transform.GetSiblingIndex() < siblingIndex) siblingIndex--;
        button.transform.SetSiblingIndex(siblingIndex);
        controller.InsertSelectable(insertionIndex, button);
    }
}
