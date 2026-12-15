using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

public class PaletteUI : MonoBehaviour
{
    // 팔레트 분류 탭. 인스펙터의 tabButtons 순서와 같다.
    private enum PaletteTab { Essential, Terrain, Device }

    private const int GridColumns = 3;

    [SerializeField] private Transform buttonContainer;
    [SerializeField] private GameObject paletteButtonPrefab;
    [Header("분류 탭과 지형 격자")]
    [SerializeField] private PixelButton[] tabButtons;
    [SerializeField] private Transform gridContainer;
    [SerializeField] private GameObject paletteTilePrefab;
    [SerializeField] private ScrollRect scrollRect;
    [Header("도트 프레임")]
    [SerializeField] private Sprite normalFrame;
    [SerializeField] private Sprite selectedFrame;

    private Button selectedButton;
    private string selectedPrefabId;
    private PaletteTab currentTab = PaletteTab.Terrain;
    private readonly Dictionary<string, Button> buttonsById = new();
    private readonly Dictionary<string, (TMP_Text Label, PaletteEntry Entry)> entriesById = new();
    private readonly List<(Button Button, PaletteTab Tab)> itemButtons = new();
    private readonly List<Button> visibleButtons = new();
    private Selectable navigationUp;
    private Selectable navigationRight;
    private bool isBuilt;
    private static readonly Color LabelInk = new Color32(7, 53, 56, 255);

    // HUD가 Start에서 키보드·패드 탐색을 이을 때 팔레트 버튼이 필요하다. Start 순서와 무관하게 먼저 만든다.
    public Selectable FirstSelectable
    {
        get
        {
            BuildPalette();
            PixelButton tab = TabButton(currentTab);
            if (tab != null) return tab.Button;
            return visibleButtons.Count > 0 ? visibleButtons[0] : null;
        }
    }

    public static string LocalizedEntryName(PaletteEntry entry)
    {
        if (entry == null) return string.Empty;
        return GameLanguage.Lookup("palette." + entry.id, entry.displayName);
    }

    // 탭을 바꾸면 보이는 버튼이 달라지므로 HUD가 준 바깥 연결(위·오른쪽)을 기억해 두고 다시 잇는다.
    public void LinkNavigation(Selectable up, Selectable right)
    {
        BuildPalette();
        navigationUp = up;
        navigationRight = right;
        RelinkNavigation();
    }

    private void Start()
    {
        BuildPalette();
        GameLanguage.Changed += OnLanguageChanged;
    }

    private void OnDestroy()
    {
        GameLanguage.Changed -= OnLanguageChanged;
    }

    private void OnLanguageChanged(Locale _)
    {
        foreach (var pair in entriesById.Values)
        {
            if (pair.Label != null)
                pair.Label.text = LocalizedEntryName(pair.Entry);
        }

        if (!string.IsNullOrEmpty(selectedPrefabId) && entriesById.TryGetValue(selectedPrefabId, out var selected))
            FindAnyObjectByType<MapEditorHUD>()?.SetSelectedObjectLabel(LocalizedEntryName(selected.Entry));
    }

    private void BuildPalette()
    {
        if (isBuilt) return;
        isBuilt = true;

        if (buttonContainer == null || paletteButtonPrefab == null || gridContainer == null || paletteTilePrefab == null)
        {
            Debug.LogError($"PaletteUI의 Inspector 참조가 누락되었습니다. buttonContainer: {buttonContainer != null}, paletteButtonPrefab: {paletteButtonPrefab != null}, gridContainer: {gridContainer != null}, paletteTilePrefab: {paletteTilePrefab != null}", this);
            return;
        }

        MapEditorPalette palette = MapEditorManager.instance?.palette;
        if (palette == null)
        {
            Debug.LogError("MapEditorManager에 팔레트가 연결되어 있지 않습니다.", this);
            return;
        }

        if (palette.entries.Count == 0)
        {
            Debug.LogWarning("팔레트 항목이 비어 있습니다.", palette);
            return;
        }

        // 자리만 다른 부분 지형 묶음은 첫 항목 하나만 버튼으로 만든다. 나머지는 배치할 때 마우스 위치로 고른다.
        var shownGroups = new HashSet<string>();
        for (int i = 0; i < palette.entries.Count; i++)
        {
            PaletteEntry entry = palette.entries[i];
            if (entry == null) continue;
            if (entry.IsPlacementGroupMember && !shownGroups.Add(entry.PlacementGroup)) continue;
            CreatePaletteButton(entry);
        }

        for (int i = 0; tabButtons != null && i < tabButtons.Length; i++)
        {
            if (tabButtons[i] == null) continue;
            PaletteTab tab = (PaletteTab)i;
            tabButtons[i].Button.onClick.AddListener(() => SelectTab(tab));
        }

        // 맵을 만들 때 가장 먼저 쓰는 지형 탭에서 시작한다.
        SelectTab(PaletteTab.Terrain);
        Button first = visibleButtons.Count > 0 ? visibleButtons[0] : null;
        foreach (var pair in buttonsById)
        {
            if (pair.Value != first) continue;
            SelectPrefab(pair.Key);
            break;
        }
    }

    private static PaletteTab TabOf(MapObjectCategory category)
    {
        switch (category)
        {
            case MapObjectCategory.Essential: return PaletteTab.Essential;
            case MapObjectCategory.Terrain: return PaletteTab.Terrain;
            default: return PaletteTab.Device;
        }
    }

    private PixelButton TabButton(PaletteTab tab)
    {
        int index = (int)tab;
        return tabButtons != null && index < tabButtons.Length ? tabButtons[index] : null;
    }

    private void CreatePaletteButton(PaletteEntry entry)
    {
        PaletteTab tab = TabOf(entry.category);
        // 지형은 종류가 많아 아이콘 격자로, 나머지는 이름이 보이는 목록으로 둔다.
        bool isGrid = tab == PaletteTab.Terrain;
        GameObject btnObj = Instantiate(isGrid ? paletteTilePrefab : paletteButtonPrefab, isGrid ? gridContainer : buttonContainer);
        TMP_Text label = btnObj.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.text = LocalizedEntryName(entry);
            // 밝은 도트 프레임 위라 짙은 글자를 쓴다. 흰 글자는 흰 바탕에서 보이지 않았다.
            label.color = LabelInk;
        }

        Image buttonImage = btnObj.GetComponent<Image>();
        if (buttonImage != null)
        {
            buttonImage.sprite = normalFrame;
            buttonImage.type = Image.Type.Sliced;
            buttonImage.color = Color.white;
        }

        var icon = btnObj.transform.Find("Icon");
        // 배치되는 그림과 같은 재질로 그린 아이콘을 먼저 쓰고, 새 그림이 없는 항목만 저장된 아이콘을 쓴다.
        Sprite rendered = ObjectPlacer.instance != null ? ObjectPlacer.instance.GetPaletteIcon(entry) : null;
        if (icon == null)
        {
            Debug.LogWarning($"팔레트 버튼에 Icon 자식이 없습니다: {entry.id}", btnObj);
        }
        else if (rendered != null || entry.paletteIcon != null || entry.thumbnail != null)
        {
            Image image = icon.GetComponent<Image>();
            image.sprite = rendered != null ? rendered : entry.paletteIcon != null ? entry.paletteIcon : entry.thumbnail;
            // 프리팹의 회색 틴트는 옛 흰 타일용이라 새 그림에는 원래 색을 쓴다.
            if (rendered != null) image.color = Color.white;
            if (rendered != null || entry.paletteIcon != null || isGrid)
                image.preserveAspect = true;
        }
        else
        {
            Debug.LogWarning($"팔레트 썸네일이 누락되었습니다: {entry.id}", this);
        }

        string prefabID = entry.id;
        Button button = btnObj.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => SelectPrefab(prefabID));
        buttonsById[prefabID] = button;
        entriesById[prefabID] = (label, entry);
        itemButtons.Add((button, tab));
    }

    private void SelectTab(PaletteTab tab)
    {
        currentTab = tab;
        bool isGrid = tab == PaletteTab.Terrain;
        buttonContainer.gameObject.SetActive(!isGrid);
        gridContainer.gameObject.SetActive(isGrid);
        if (scrollRect != null)
        {
            scrollRect.content = (RectTransform)(isGrid ? gridContainer : buttonContainer);
            scrollRect.verticalNormalizedPosition = 1f;
        }

        visibleButtons.Clear();
        foreach (var item in itemButtons)
        {
            bool isVisible = item.Tab == tab;
            item.Button.gameObject.SetActive(isVisible);
            if (isVisible) visibleButtons.Add(item.Button);
        }

        for (int i = 0; tabButtons != null && i < tabButtons.Length; i++)
            if (tabButtons[i] != null) tabButtons[i].SetHighlighted(i == (int)tab);
        RelinkNavigation();
    }

    private void RelinkNavigation()
    {
        int columns = currentTab == PaletteTab.Terrain ? GridColumns : 1;
        Selectable firstItem = visibleButtons.Count > 0 ? visibleButtons[0] : null;
        Selectable activeTab = TabButton(currentTab) != null ? TabButton(currentTab).Button : null;

        for (int i = 0; tabButtons != null && i < tabButtons.Length; i++)
        {
            if (tabButtons[i] == null) continue;
            Selectable left = i > 0 && tabButtons[i - 1] != null ? tabButtons[i - 1].Button : null;
            Selectable right = i < tabButtons.Length - 1 && tabButtons[i + 1] != null ? tabButtons[i + 1].Button : navigationRight;
            SetExplicitNavigation(tabButtons[i].Button, navigationUp, firstItem, left, right);
        }

        for (int i = 0; i < visibleButtons.Count; i++)
        {
            int column = i % columns;
            Selectable up = i - columns >= 0 ? visibleButtons[i - columns] : activeTab ?? navigationUp;
            Selectable down = i + columns < visibleButtons.Count ? visibleButtons[i + columns] : null;
            Selectable left = column > 0 ? visibleButtons[i - 1] : null;
            Selectable right = column < columns - 1 && i + 1 < visibleButtons.Count ? visibleButtons[i + 1] : navigationRight;
            SetExplicitNavigation(visibleButtons[i], up, down, left, right);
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

    private void SelectPrefab(string prefabID)
    {
        if (selectedButton != null) selectedButton.image.sprite = normalFrame;

        selectedPrefabId = prefabID;
        buttonsById.TryGetValue(prefabID, out selectedButton);
        if (selectedButton != null) selectedButton.image.sprite = selectedFrame;

        MapEditorManager.instance?.SelectPrefab(prefabID);
        ObjectPlacer.instance?.OnPaletteChanged(prefabID);
        if (MapEditorManager.instance?.palette != null && MapEditorManager.instance.palette.TryGetEntry(prefabID, out PaletteEntry entry))
            FindAnyObjectByType<MapEditorHUD>()?.SetSelectedObjectLabel(LocalizedEntryName(entry));
    }
}
