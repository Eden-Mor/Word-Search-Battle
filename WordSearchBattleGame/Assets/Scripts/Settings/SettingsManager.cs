using System;
using UnityEngine;

//The player's own preferences. Saved in PlayerPrefs (IndexedDB on WebGL), so they survive page reloads.
public static class SettingsManager
{
    private const string ThemeKey = "Settings.Theme";
    private const string VolumeKey = "Settings.Volume";
    private const string MutedKey = "Settings.Muted";
    private const string PlayerNameKey = "Settings.PlayerName";
    private const string RoundThemeKey = "Settings.RoundTheme";
    private const string WordCountKey = "Settings.WordCount";

    //Keys of the colour settings the Notebook papers replaced. Deleted on load so they do not linger.
    private static readonly string[] RetiredKeys = { "Settings.FontColor", "Settings.BackgroundColor" };

    public const float DefaultVolume = 0.8f;
    public const ThemeMode DefaultTheme = ThemeMode.MatchDevice;
    public const int DefaultWordCount = 10;

    //Raised after any setting changes, so open screens can update live.
    public static event Action Changed;

    private static bool _loaded;
    private static ThemeMode _theme;
    private static float _volume;
    private static bool _muted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStart()
        => ApplyVolume();

    //Day, Night or Match my device. Use NotebookTheme.Mode to change it, so the paper follows.
    public static ThemeMode Theme
    {
        get
        {
            Load();
            return _theme;
        }
        set
        {
            Load();
            if (_theme == value)
                return;

            _theme = value;
            PlayerPrefs.SetInt(ThemeKey, (int)value);
            PlayerPrefs.Save();
            RaiseChanged();
        }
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

    //The name typed on Home last time, so returning players do not have to type it again.
    public static string PlayerName
    {
        get => PlayerPrefs.GetString(PlayerNameKey, string.Empty);
        set
        {
            PlayerPrefs.SetString(PlayerNameKey, value ?? string.Empty);
            PlayerPrefs.Save();
        }
    }

    //The theme and word count last picked in the lobby (server theme names, e.g. FantasyCreatures).
    public static string RoundTheme
    {
        get => PlayerPrefs.GetString(RoundThemeKey, string.Empty);
        set
        {
            PlayerPrefs.SetString(RoundThemeKey, value ?? string.Empty);
            PlayerPrefs.Save();
        }
    }

    public static int WordCount
    {
        get => PlayerPrefs.GetInt(WordCountKey, DefaultWordCount);
        set
        {
            PlayerPrefs.SetInt(WordCountKey, value);
            PlayerPrefs.Save();
        }
    }

    //Every sound in the game goes through the one AudioListener.
    private static void ApplyVolume()
        => AudioListener.volume = Muted ? 0f : Volume;

    public static void Save()
        => PlayerPrefs.Save();

    private static void Load()
    {
        if (_loaded)
            return;

        _loaded = true;
        var theme = PlayerPrefs.GetInt(ThemeKey, (int)DefaultTheme);
        _theme = Enum.IsDefined(typeof(ThemeMode), theme) ? (ThemeMode)theme : DefaultTheme;
        _volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
        _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;

        foreach (var key in RetiredKeys)
            PlayerPrefs.DeleteKey(key);
    }

    private static void RaiseChanged()
        => Changed?.Invoke();
}
