using System;
using System.Runtime.InteropServices;
using UnityEngine;

public enum ThemeMode
{
    Day = 0,
    Night = 1,
    MatchDevice = 2,
}

//The colour roles of the Notebook design. Each paper (Day, Night) gives every role a colour.
public enum Tok
{
    Paper,
    Grid,
    Margin,
    Holes,
    Ink,
    Soft,
    Muted,
    Faint,
    Letter,
    Card,
    Rule,
    Border,
    Shadow,
    Sticky,
    StickyRule,
    Tape,
    TapeInk,
    Pen,
    Ok,
    Empty,
    OnMarker,
    ErrorSticky,
    Lift,
}

public sealed class NotebookPalette
{
    private readonly Color[] _colors;

    public bool Dark { get; }

    //Opacity of the highlighter strokes on the board: stronger on the dark paper.
    public float MarkerAlpha { get; }

    public NotebookPalette(bool dark, float markerAlpha, params (Tok tok, string hex, float alpha)[] colors)
    {
        Dark = dark;
        MarkerAlpha = markerAlpha;
        _colors = new Color[Enum.GetValues(typeof(Tok)).Length];

        foreach (var (tok, hex, alpha) in colors)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            color.a = alpha;
            _colors[(int)tok] = color;
        }
    }

    public Color this[Tok tok] => _colors[(int)tok];
}

//The paper the whole UI is drawn on. Themed components (ThemedGraphic, PaperBackground) follow Changed.
public static class NotebookTheme
{
    public static readonly NotebookPalette Day = new(false, 0.7f,
        (Tok.Paper, "#FBFCFE", 1f),
        (Tok.Grid, "#E3EBF5", 1f),
        (Tok.Margin, "#F2A0A0", 1f),
        (Tok.Holes, "#E9EDF3", 1f),
        (Tok.Ink, "#1F2A44", 1f),
        (Tok.Soft, "#3E4A66", 1f),
        (Tok.Muted, "#556079", 1f),
        (Tok.Faint, "#7A849B", 1f),
        (Tok.Letter, "#1F2A44", 1f),
        (Tok.Card, "#FFFFFF", 1f),
        (Tok.Rule, "#C9D6E8", 1f),
        (Tok.Border, "#1F2A44", 1f),
        (Tok.Shadow, "#1F2A44", 1f),
        (Tok.Sticky, "#FFF6C2", 1f),
        (Tok.StickyRule, "#E5D88A", 1f),
        (Tok.Tape, "#D6E1F0", 0.85f),
        (Tok.TapeInk, "#1F2A44", 1f),
        (Tok.Pen, "#2F5BEA", 1f),
        (Tok.Ok, "#15803D", 1f),
        (Tok.Empty, "#EEF2F7", 1f),
        (Tok.OnMarker, "#1F2A44", 1f),
        (Tok.ErrorSticky, "#FBC4C4", 1f),
        (Tok.Lift, "#1F2A44", 0.15f));

    public static readonly NotebookPalette Night = new(true, 0.9f,
        (Tok.Paper, "#151B27", 1f),
        (Tok.Grid, "#202939", 1f),
        (Tok.Margin, "#7A3946", 1f),
        (Tok.Holes, "#0D1119", 1f),
        (Tok.Ink, "#E7ECF5", 1f),
        (Tok.Soft, "#B8C2D6", 1f),
        (Tok.Muted, "#93A0B8", 1f),
        (Tok.Faint, "#76839B", 1f),
        (Tok.Letter, "#D5DCEA", 1f),
        (Tok.Card, "#1C2433", 1f),
        (Tok.Rule, "#2C3748", 1f),
        (Tok.Border, "#C9D2E3", 1f),
        (Tok.Shadow, "#3A4660", 1f),
        (Tok.Sticky, "#E9D98A", 1f),
        (Tok.StickyRule, "#CDBE6E", 1f),
        (Tok.Tape, "#96A5BE", 0.9f),
        (Tok.TapeInk, "#151B27", 1f),
        (Tok.Pen, "#8FB0FF", 1f),
        (Tok.Ok, "#6EE7A0", 1f),
        (Tok.Empty, "#263042", 1f),
        (Tok.OnMarker, "#1F2A44", 1f),
        (Tok.ErrorSticky, "#FBC4C4", 1f),
        (Tok.Lift, "#000000", 0.5f));

    //Raised when the paper changes: the player picked another mode, or the device switched light/dark.
    public static event Action Changed;

    private static bool _deviceDark;
    private static bool _watching;
    private static NotebookPalette _current;

    public static ThemeMode Mode
    {
        get => SettingsManager.Theme;
        set
        {
            SettingsManager.Theme = value;
            Apply();
        }
    }

    public static NotebookPalette Current
    {
        get
        {
            if (_current == null)
            {
                StartWatchingDevice();
                _current = Pick();
            }

            return _current;
        }
    }

    public static Color Get(Tok tok)
        => Current[tok];

    public static bool IsDark => Current.Dark;

    //Whether the device (browser) prefers dark. Day in the editor and on other platforms.
    public static bool DeviceDark => _deviceDark;

    private static NotebookPalette Pick()
        => Mode switch
        {
            ThemeMode.Day => Day,
            ThemeMode.Night => Night,
            _ => _deviceDark ? Night : Day,
        };

    private static void Apply()
    {
        var next = Pick();
        if (next == _current)
            return;

        _current = next;
        Changed?.Invoke();
    }

    //Called by DeviceColorScheme when the browser's prefers-color-scheme changes.
    internal static void SetDeviceDark(bool dark)
    {
        _deviceDark = dark;
        Apply();
    }

    private static void StartWatchingDevice()
    {
        if (_watching)
            return;

        _watching = true;
        _deviceDark = DeviceColorScheme.PrefersDark();
        DeviceColorScheme.Watch();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _current = null;
        _watching = false;
        Changed = null;
    }
}

//Reads the browser's prefers-color-scheme through Plugins/WebGL/NotebookDevice.jslib, and hears when it changes.
public static class DeviceColorScheme
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int NbPrefersDark();
    [DllImport("__Internal")] private static extern void NbWatchColorScheme(Action<int> onChange);
#endif

    public static bool PrefersDark()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try
        {
            return NbPrefersDark() == 1;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Could not read the device colour scheme: {ex.Message}");
        }
#endif
        return false;
    }

    public static void Watch()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try
        {
            NbWatchColorScheme(OnColorSchemeChanged);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Could not watch the device colour scheme: {ex.Message}");
        }
#endif
    }

    //Called from JavaScript with 1 (dark) or 0 (light).
    [AOT.MonoPInvokeCallback(typeof(Action<int>))]
    private static void OnColorSchemeChanged(int dark)
        => NotebookTheme.SetDeviceDark(dark == 1);
}
