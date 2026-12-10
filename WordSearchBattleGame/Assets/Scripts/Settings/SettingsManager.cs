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

    private const string BackgroundColorKey = "Settings.BackgroundColor";

    //The main camera's original clear color.
    public static readonly Color DefaultBackgroundColor = new(0.18867922f, 0.18867922f, 0.18867922f);

    //Only dark colors, so the white menu text stays readable on every screen.
    public static readonly Color[] BackgroundColorPresets =
    {
        DefaultBackgroundColor,
        Color.black,
        new(0.08f, 0.12f, 0.28f),  //Navy
        new(0.06f, 0.22f, 0.14f),  //Forest
        new(0.05f, 0.22f, 0.24f),  //Teal
        new(0.2f, 0.1f, 0.3f),     //Purple
        new(0.3f, 0.08f, 0.1f),    //Maroon
    };

    private const string VolumeKey = "Settings.Volume";
    private const string MutedKey = "Settings.Muted";

    public const float DefaultVolume = 0.8f;

    //Raised after any setting changes, so open screens can update live.
    public static event Action Changed;

    private static bool _loaded;
    private static Color _fontColor;
    private static Color _backgroundColor;
    private static float _volume;
    private static bool _muted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStart()
    {
        Changed -= ApplyBackgroundColor;
        Changed += ApplyBackgroundColor;
        ApplyBackgroundColor();
        ApplyVolume();
    }

    //Not saved to disk on every change, since a slider drag changes it every frame. Call Save when done.
    public static float Volume
    {
        get
        {
            Load();
            return _volume;
        }
        set
        {
            Load();
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(_volume, value))
                return;

            _volume = value;
            PlayerPrefs.SetFloat(VolumeKey, value);
            ApplyVolume();
            RaiseChanged();
        }
    }

    public static bool Muted
    {
        get
        {
            Load();
            return _muted;
        }
        set
        {
            Load();
            if (_muted == value)
                return;

            _muted = value;
            PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyVolume();
            RaiseChanged();
        }
    }

    //Every sound in the game goes through the one AudioListener.
    private static void ApplyVolume()
        => AudioListener.volume = Muted ? 0f : Volume;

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

    public static Color BackgroundColor
    {
        get
        {
            Load();
            return _backgroundColor;
        }
        set
        {
            Load();
            if (SameColor(_backgroundColor, value))
                return;

            _backgroundColor = value;
            SaveColor(BackgroundColorKey, value);
            RaiseChanged();
        }
    }

    private static readonly Color[] HighlightFallbacks =
    {
        new(1f, 0.8f, 0.2f),   //Gold
        new(0.3f, 0.75f, 1f),  //Sky blue
        new(1f, 0.4f, 0.9f),   //Magenta
    };

    //Stands out from the font color: used for the letters being selected and for found words.
    //Black or white, unless that would vanish into the background (e.g. black on a black background).
    public static Color HighlightColor
    {
        get
        {
            var font = FontColor;
            var preferred = Luminance(font) > 0.5f ? Color.black : Color.white;
            if (Readable(preferred, font))
                return preferred;

            foreach (var color in HighlightFallbacks)
                if (Readable(color, font))
                    return color;

            return preferred;
        }
    }

    private static bool Readable(Color highlight, Color font)
        => Mathf.Abs(Luminance(highlight) - Luminance(BackgroundColor)) >= 0.15f
        && Vector3.Distance(new Vector3(highlight.r, highlight.g, highlight.b), new Vector3(font.r, font.g, font.b)) >= 0.5f;

    //The canvas has no full screen images, so the camera's clear color is the background of every screen.
    private static void ApplyBackgroundColor()
    {
        var camera = Camera.main;
        if (camera == null)
            return;

        var color = BackgroundColor;
        color.a = camera.backgroundColor.a;
        camera.backgroundColor = color;
    }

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
        _backgroundColor = LoadColor(BackgroundColorKey, DefaultBackgroundColor);
        _volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
        _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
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
