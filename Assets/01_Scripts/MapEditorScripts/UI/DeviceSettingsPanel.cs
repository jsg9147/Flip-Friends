using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

// 고른 장치(놓인 장치를 우클릭했으면 그 장치, 아니면 다음에 놓을 장치)의 설정을 보여 주고 바꾼다.
public sealed class DeviceSettingsPanel : MonoBehaviour
{
    private const float CannonIntervalUnit = 0.5f;

    [SerializeField] private DeviceSettingRow[] rows;
    [SerializeField] private TMP_Text hintText;

    private ObjectTransformEditor editor;
    private Selectable navigationUp;
    private Selectable navigationLeft;

    public void Bind(ObjectTransformEditor source)
    {
        if (rows == null || rows.Length == 0 || hintText == null)
        {
            Debug.LogError("DeviceSettingsPanel의 Inspector 참조가 누락되었습니다.", this);
            return;
        }

        editor = source;
        editor.EditingChanged += Refresh;
        GameLanguage.Changed += OnLanguageChanged;
        foreach (DeviceSettingRow row in rows) row.Stepped += OnStepped;
        Refresh();
    }

    public void LinkNavigation(Selectable up, Selectable left)
    {
        navigationUp = up;
        navigationLeft = left;
        RelinkNavigation();
    }

    private void OnDestroy()
    {
        GameLanguage.Changed -= OnLanguageChanged;
        if (editor != null) editor.EditingChanged -= Refresh;
    }

    private void OnLanguageChanged(Locale _) => Refresh();

    private void OnStepped(DeviceSettingRow row, int step) => editor.StepSetting(row.Parameter, step);

    private void Refresh()
    {
        MapDeviceDefinition device = editor.EditingDevice;
        int used = 0;
        if (device != null)
        {
            foreach (MapDeviceRange range in device.Ranges)
            {
                if (used == rows.Length)
                {
                    Debug.LogError($"장치 설정 줄이 모자랍니다: {device.Id}", this);
                    break;
                }

                rows[used++].Show(range.Parameter, TitleOf(device, range.Parameter),
                    ValueOf(device, range.Parameter, device.Value(editor.EditingSettings, range.Parameter)));
            }
        }

        for (int i = used; i < rows.Length; i++) rows[i].Hide();
        hintText.gameObject.SetActive(used == 0);
        hintText.text = GameLanguage.Source("놓은 장치를 우클릭하면 설정을 바꿀 수 있어요");
        RelinkNavigation();
    }

    private static string TitleOf(MapDeviceDefinition device, MapDeviceParameter parameter) => parameter switch
    {
        MapDeviceParameter.Length => GameLanguage.Source(device.Kind == MapDeviceKind.Door ? "높이" : "길이"),
        MapDeviceParameter.Distance => GameLanguage.Source(device.Kind == MapDeviceKind.Cannon ? "사거리" : "이동 거리"),
        MapDeviceParameter.Speed => GameLanguage.Source("속도"),
        MapDeviceParameter.Direction => GameLanguage.Source("방향"),
        MapDeviceParameter.Interval => GameLanguage.Source("발사 간격"),
        MapDeviceParameter.Link => GameLanguage.Source("연결 번호"),
        MapDeviceParameter.State => GameLanguage.Source("시작 상태"),
        MapDeviceParameter.Order => GameLanguage.Source("저장 순서"),
        _ => parameter.ToString()
    };

    private static string ValueOf(MapDeviceDefinition device, MapDeviceParameter parameter, int value)
    {
        switch (parameter)
        {
            case MapDeviceParameter.Length:
            case MapDeviceParameter.Distance: return GameLanguage.Source("{0}칸", value);
            case MapDeviceParameter.Speed: return GameLanguage.Source("{0}칸/초", value);
            case MapDeviceParameter.Interval: return GameLanguage.Source("{0}초", value * CannonIntervalUnit);
            case MapDeviceParameter.State: return GameLanguage.Source(value == MapDeviceCatalog.StateOn ? "켜짐" : "꺼짐");
            case MapDeviceParameter.Link: return value == 0 ? GameLanguage.Source("없음") : value.ToString();
            case MapDeviceParameter.Direction:
                return GameLanguage.Source(value switch
                {
                    MapDeviceCatalog.DirectionLeft => "왼쪽",
                    MapDeviceCatalog.DirectionUp => "위쪽",
                    MapDeviceCatalog.DirectionDown => "아래쪽",
                    _ => "오른쪽"
                });
            default: return value.ToString();
        }
    }

    private void RelinkNavigation()
    {
        var visible = new List<DeviceSettingRow>();
        foreach (DeviceSettingRow row in rows)
            if (row != null && row.gameObject.activeSelf) visible.Add(row);

        if (navigationUp != null)
        {
            Navigation above = navigationUp.navigation;
            above.selectOnDown = visible.Count > 0 ? visible[0].DecreaseButton.Button : null;
            navigationUp.navigation = above;
        }

        for (int i = 0; i < visible.Count; i++)
        {
            DeviceSettingRow previous = i > 0 ? visible[i - 1] : null;
            DeviceSettingRow next = i < visible.Count - 1 ? visible[i + 1] : null;
            Link(visible[i].DecreaseButton.Button, previous != null ? previous.DecreaseButton.Button : navigationUp,
                next != null ? next.DecreaseButton.Button : null, navigationLeft, visible[i].IncreaseButton.Button);
            Link(visible[i].IncreaseButton.Button, previous != null ? previous.IncreaseButton.Button : navigationUp,
                next != null ? next.IncreaseButton.Button : null, visible[i].DecreaseButton.Button, null);
        }
    }

    private static void Link(Selectable selectable, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        selectable.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right
        };
    }
}
