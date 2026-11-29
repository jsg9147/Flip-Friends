using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class LanguageAdjuster : MonoBehaviour
{
    [SerializeField] private TMP_Text label;

    private readonly HorizontalStepInput stepInput = HorizontalStepInput.PressOnly();
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        button.onClick.AddListener(NextLanguage);
        LocalizationSettings.SelectedLocaleChanged += Refresh;
        Refresh(LocalizationSettings.SelectedLocale);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(NextLanguage);
        LocalizationSettings.SelectedLocaleChanged -= Refresh;
        stepInput.Reset();
    }

    private void Update()
    {
        int direction = stepInput.Read(gameObject);
        if (direction != 0)
            SwitchLanguage(direction);
    }

    private void NextLanguage() => SwitchLanguage(1);

    private static void SwitchLanguage(int direction)
    {
        var locales = LocalizationSettings.AvailableLocales.Locales;
        if (locales.Count < 2) return;
        int current = locales.IndexOf(LocalizationSettings.SelectedLocale);
        int next = (Mathf.Max(0, current) + direction + locales.Count) % locales.Count;
        GameLanguage.Select(locales[next].Identifier.Code);
    }

    private void Refresh(Locale locale)
    {
        string code = locale?.Identifier.Code ?? GameLanguage.English;
        string languageName = GameLanguage.Lookup("language." + code, locale?.LocaleName ?? "English");
        label.text = GameLanguage.Get("settings.language", languageName);
    }
}
