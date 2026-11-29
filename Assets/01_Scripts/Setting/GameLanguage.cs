using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public static class GameLanguage
{
    public const string PreferenceKey = "Language";
    public const string English = "en";
    public const string Korean = "ko";
    public const string TableName = "Menu";

    public static event Action<Locale> Changed
    {
        add => LocalizationSettings.SelectedLocaleChanged += value;
        remove => LocalizationSettings.SelectedLocaleChanged -= value;
    }

    public static string Source(string source, params object[] arguments) => Lookup(source, source, arguments);

    public static string Lookup(string key, string fallback, params object[] arguments)
    {
        if (string.IsNullOrEmpty(key)) return key;
        var entry = LocalizationSettings.StringDatabase.GetTable(TableName)?.GetEntry(key);
        string format = entry?.Value ?? fallback;
        return arguments.Length == 0 ? format : string.Format(CultureInfo.CurrentCulture, format, arguments);
    }

    public static string Get(string key, params object[] arguments)
    {
        return LocalizationSettings.StringDatabase.GetLocalizedString(
            TableName, key, fallbackBehavior: FallbackBehavior.UseFallback, arguments: arguments);
    }

    public static void Select(string code)
    {
        Locale locale = LocalizationSettings.AvailableLocales.GetLocale(code);
        if (locale == null)
        {
            Debug.LogError($"지원하는 언어 에셋을 찾을 수 없습니다. ({code})");
            return;
        }

        LocalizationSettings.SelectedLocale = locale;
        PlayerPrefs.SetString(PreferenceKey, code);
        PlayerPrefs.Save();
    }
}
