using System;
using UnityEngine;

//The player's own preferences. Saved in PlayerPrefs (IndexedDB on WebGL), so they survive page reloads.
public static class SettingsManager
{
    private const string FontColorKey = "Settings.FontColor";

    public static readonly Color DefaultFontColor = Color.white;

    public static readonly Color[] FontColorPresets =
    {
        Color.white,
        new(1f, 0.92f, 0.35f),  //Yellow
        new(1f, 0.65f, 0.25f),  //Orange
        new(1f, 0.6f, 0.8f),    //Pink
        new(0.45f, 0.9f, 1f),   //Cyan
        new(0.55f, 1f, 0.55f),  //Green
        Color.black,
    };

    //Raised after any setting changes, so open screens can update live.
    public static event Action Changed;

    private static bool _loaded;
    private static Color _fontColor;

    public static Color FontColor
    {
        get
        {
            Load();
            return _fontColor;
        }
        set
        {
            Load();
            if (SameColor(_fontColor, value))
                return;

            _fontColor = value;
            SaveColor(FontColorKey, value);
            RaiseChanged();
        }
    }

    //Stands out from the font color: used for the letters being selected and for found words.
    public static Color HighlightColor
        => Luminance(FontColor) > 0.5f ? Color.black : Color.white;

    public static void Save()
        => PlayerPrefs.Save();

    //Compared in bytes, since saved colors come back from a hex string.
    public static bool SameColor(Color a, Color b)
    {
        Color32 x = a, y = b;
        return x.r == y.r && x.g == y.g && x.b == y.b;
    }

    public static float Luminance(Color color)
        => 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;

    private static void Load()
    {
        if (_loaded)
            return;

        _loaded = true;
        _fontColor = LoadColor(FontColorKey, DefaultFontColor);
    }

    private static void RaiseChanged()
        => Changed?.Invoke();

    private static Color LoadColor(string key, Color fallback)
        => ColorUtility.TryParseHtmlString("#" + PlayerPrefs.GetString(key, ""), out var color) ? color : fallback;

    private static void SaveColor(string key, Color color)
    {
        PlayerPrefs.SetString(key, ColorUtility.ToHtmlStringRGB(color));
        PlayerPrefs.Save();
    }
}
