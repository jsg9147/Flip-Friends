using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.EventSystems;

// 세로 목록의 위아래 탐색을 목록 순서대로 잇는다. 이동 자체는 EventSystem의 Navigate가 맡아서,
// 이 컴포넌트가 없는 화면(오프라인 준비·온라인·모달)과 같은 입력 경로로 키보드·패드가 동작한다.
public class ButtonSelectController : MonoBehaviour
{
    public List<Selectable> tagetButtonList;
    private int currentIndex = 0;
    private readonly List<Selectable> usableItems = new();

    private void OnEnable()
    {
        currentIndex = 0;
        if (tagetButtonList.Count > 0)
            UIInputModeController.RequestSelection(tagetButtonList[0].gameObject);
    }

    private void Update()
    {
        if (EventSystem.current == null || tagetButtonList.Count == 0) return;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        int selectedIndex = tagetButtonList.FindIndex(item => item != null && item.gameObject == selected);
        if (selectedIndex >= 0) currentIndex = selectedIndex;

        // 항목의 표시·활성 상태가 바뀌어도 꺼진 항목을 건너뛰도록 매 프레임 다시 잇는다
        WireNavigation();
    }

    // UIInputModeController의 선택 복원(LateUpdate, 실행 순서 -200) 뒤에 확인해야 첫 방향 입력이 이동으로 겹치지 않는다
    private void LateUpdate()
    {
        if (EventSystem.current == null || tagetButtonList.Count == 0 || UIInputModeController.IsPointerMode) return;

        if (!IsAnyButtonSelected())
        {
            SelectNearest();
        }
    }

    // 끝에서 처음으로 순환하게 잇고, 좌우는 비워 설정 값 행의 좌우 조작과 겹치지 않게 한다
    private void WireNavigation()
    {
        usableItems.Clear();
        foreach (var item in tagetButtonList)
            if (item != null && item.IsActive() && item.IsInteractable()) usableItems.Add(item);

        int count = usableItems.Count;
        for (int i = 0; i < count; i++)
        {
            var navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = count > 1 ? usableItems[(i - 1 + count) % count] : null,
                selectOnDown = count > 1 ? usableItems[(i + 1) % count] : null,
            };
            if (!IsSameNavigation(usableItems[i].navigation, navigation)) usableItems[i].navigation = navigation;
        }
    }

    private static bool IsSameNavigation(Navigation a, Navigation b)
    {
        return a.mode == b.mode && a.selectOnUp == b.selectOnUp && a.selectOnDown == b.selectOnDown &&
            a.selectOnLeft == b.selectOnLeft && a.selectOnRight == b.selectOnRight;
    }

    private void SelectNearest()
    {
        for (int offset = 0; offset < tagetButtonList.Count; offset++)
        {
            int index = (currentIndex + offset) % tagetButtonList.Count;
            var selectable = tagetButtonList[index];
            if (selectable == null || !selectable.IsActive() || !selectable.IsInteractable()) continue;
            currentIndex = index;
            selectable.Select();
            return;
        }
    }

    private bool IsAnyButtonSelected()
    {
        GameObject selectedObject = EventSystem.current.currentSelectedGameObject;
        return selectedObject != null && tagetButtonList.Exists(selectable => selectable != null &&
            selectable.gameObject == selectedObject && selectable.IsActive() && selectable.IsInteractable());
    }

    public void SelectFirstBtn()
    {
        if (tagetButtonList.Count > 0)
            UIInputModeController.RequestSelection(tagetButtonList[0].gameObject);
    }

    // 런타임에 생기는 항목은 고정 버튼 사이에 끼워 넣어야 하므로 위치를 받는다
    public void InsertSelectable(int index, Selectable selectable)
    {
        if (selectable == null || tagetButtonList.Contains(selectable))
        {
            return;
        }

        tagetButtonList.Insert(Mathf.Clamp(index, 0, tagetButtonList.Count), selectable);
    }

    public void RemoveSelectable(Selectable selectable)
    {
        int index = tagetButtonList.IndexOf(selectable);
        if (index < 0)
        {
            return;
        }

        tagetButtonList.RemoveAt(index);

        // 항목이 빠진 뒤에도 Update가 범위 밖 인덱스로 선택하지 않게 맞춘다
        if (currentIndex > index || currentIndex >= tagetButtonList.Count)
        {
            currentIndex = Mathf.Max(0, currentIndex - 1);
        }
    }
}
