using System;
using TMPro;
using UnityEngine;

public sealed class PlayerColorPalette : MonoBehaviour
{
    private const string RedKey = "Red";
    private const string GreenKey = "Green";
    private const string BlueKey = "Blue";
    private const float LegacyFormatMark = -1f;
    private const float ChannelMax = 255f;
    private static readonly Color32 DefaultColor = new(150, 250, 250, 255);

    [Serializable]
    private struct Swatch
    {
        [SerializeField] private PixelButton button;
        [SerializeField] private Color32 color;

        public PixelButton Button => button;
        public Color32 Color => color;
    }

    [SerializeField] private Swatch[] swatches;
    [SerializeField] private TMP_Text currentColorName;

    public event Action<Color> ColorChanged;
    public Color SelectedColor { get; private set; }

    private void Awake()
    {
        for (int i = 0; i < swatches.Length; i++)
        {
            int index = i;
            swatches[i].Button.Button.onClick.AddListener(() => Select(index));
        }
        Refresh(ReadSavedColor());
    }

    private void Select(int index)
    {
        Color color = swatches[index].Color;
        PlayerPrefs.SetFloat(RedKey, color.r);
        PlayerPrefs.SetFloat(GreenKey, color.g);
        PlayerPrefs.SetFloat(BlueKey, color.b);
        PlayerPrefs.Save();
        Refresh(color);
    }

    private void Refresh(Color color)
    {
        SelectedColor = color;
        currentColorName.text = "기존 색상";
        for (int i = 0; i < swatches.Length; i++)
        {
            Color preset = swatches[i].Color;
            bool isSelected = color == preset;
            swatches[i].Button.SetHighlighted(isSelected);
            if (isSelected) currentColorName.text = swatches[i].Button.Text;
        }
        ColorChanged?.Invoke(color);
    }

    internal static Color ReadSavedColor()
    {
        bool hasMigratedValue = false;
        var color = new Color(
            ReadChannel(RedKey, DefaultColor.r, ref hasMigratedValue),
            ReadChannel(GreenKey, DefaultColor.g, ref hasMigratedValue),
            ReadChannel(BlueKey, DefaultColor.b, ref hasMigratedValue));
        if (hasMigratedValue) PlayerPrefs.Save();
        return color;
    }

    private static float ReadChannel(string key, byte defaultValue, ref bool hasMigratedValue)
    {
        if (!PlayerPrefs.HasKey(key)) return defaultValue / ChannelMax;
        float stored = PlayerPrefs.GetFloat(key, LegacyFormatMark);
        if (stored != LegacyFormatMark) return Mathf.Clamp01(stored);

        float converted = Mathf.Clamp01(PlayerPrefs.GetInt(key, defaultValue) / ChannelMax);
        PlayerPrefs.SetFloat(key, converted);
        hasMigratedValue = true;
        return converted;
    }
}
