using System;
using TMPro;
using UnityEngine;

// 장치 설정 한 줄(이름, -, 값, +).
public sealed class DeviceSettingRow : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private PixelButton decreaseButton;
    [SerializeField] private PixelButton increaseButton;

    public event Action<DeviceSettingRow, int> Stepped;

    public PixelButton DecreaseButton => decreaseButton;
    public PixelButton IncreaseButton => increaseButton;
    public MapDeviceParameter Parameter { get; private set; }

    private void Awake()
    {
        if (titleText == null || valueText == null || decreaseButton == null || increaseButton == null)
        {
            Debug.LogError($"장치 설정 줄의 Inspector 참조가 누락되었습니다: {name}", this);
            return;
        }

        decreaseButton.Button.onClick.AddListener(() => Stepped?.Invoke(this, -1));
        increaseButton.Button.onClick.AddListener(() => Stepped?.Invoke(this, 1));
    }

    public void Show(MapDeviceParameter parameter, string title, string value)
    {
        Parameter = parameter;
        titleText.text = title;
        valueText.text = value;
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);
}
