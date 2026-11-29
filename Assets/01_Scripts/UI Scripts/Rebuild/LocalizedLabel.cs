using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[DisallowMultipleComponent]
public class LocalizedLabel : MonoBehaviour
{
    [SerializeField] private string key;

    private TMP_Text label;

    private void OnEnable()
    {
        label = GetComponent<TMP_Text>();
        LocalizationSettings.SelectedLocaleChanged += Refresh;
        Refresh(LocalizationSettings.SelectedLocale);
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= Refresh;
    }

    public void SetKey(string newKey)
    {
        key = newKey;
        if (isActiveAndEnabled)
            Refresh(LocalizationSettings.SelectedLocale);
    }

    private void Refresh(Locale locale)
    {
        if (label != null && !string.IsNullOrEmpty(key))
            label.text = GameLanguage.Get(key);
    }
}
