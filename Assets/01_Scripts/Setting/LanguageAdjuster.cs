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
        button.onClick.AddListener(SwitchLanguage);
        LocalizationSettings.SelectedLocaleChanged += Refresh;
        Refresh(LocalizationSettings.SelectedLocale);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(SwitchLanguage);
        LocalizationSettings.SelectedLocaleChanged -= Refresh;
        stepInput.Reset();
    }

    private void Update()
    {
        if (stepInput.Read(gameObject) != 0)
        {
            SwitchLanguage();
        }
    }

    private static void SwitchLanguage()
    {
        bool isKorean = LocalizationSettings.SelectedLocale?.Identifier.Code == GameLanguage.Korean;
        GameLanguage.Select(isKorean ? GameLanguage.English : GameLanguage.Korean);
    }

    private void Refresh(Locale locale)
    {
        bool isKorean = locale?.Identifier.Code == GameLanguage.Korean;
        string languageName = isKorean ? "한국어" : "English";
        label.text = GameLanguage.Get("settings.language", languageName);
    }
}
