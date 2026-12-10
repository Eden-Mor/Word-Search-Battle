using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Built at runtime inside the Game Settings canvas, above its close button.
public class SettingsScreen : MonoBehaviour
{
    private const float SwatchSize = 90;

    private TMP_FontAsset _font;
    private readonly List<TMP_Text> _texts = new();
    private readonly List<Action> _refreshers = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInScene()
    {
        if (!CanvasStateController.Exists())
            return;

        var canvas = CanvasStateController.Instance().gameSettings;
        if (canvas == null || canvas.GetComponentInChildren<SettingsScreen>(true) != null)
            return;

        Create(canvas.transform);
    }

    public static SettingsScreen Create(Transform parent)
    {
        var root = NewRect("SettingsScreen", parent);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        //Leaves room for the close button at the bottom of the canvas.
        root.offsetMin = new Vector2(240, 220);
        root.offsetMax = new Vector2(-240, -40);

        var screen = root.gameObject.AddComponent<SettingsScreen>();
        //Same font as the close button.
        screen._font = parent.GetComponentInChildren<TMP_Text>(true)?.font;

        var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 16;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        screen.AddText("Settings", 80, 110).fontStyle = FontStyles.Bold;

        screen.AddText("Font color", 44, 60);
        screen.AddSwatchRow(SettingsManager.FontColorPresets,
                            () => SettingsManager.FontColor,
                            color => SettingsManager.FontColor = color);

        screen.AddText("Background color", 44, 60);
        screen.AddSwatchRow(SettingsManager.BackgroundColorPresets,
                            () => SettingsManager.BackgroundColor,
                            color => SettingsManager.BackgroundColor = color);

        screen.Refresh();
        return screen;
    }

    private void OnEnable()
    {
        SettingsManager.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        SettingsManager.Changed -= Refresh;
        SettingsManager.Save();
    }

    private void Refresh()
    {
        foreach (var text in _texts)
            text.color = SettingsManager.FontColor;

        foreach (var refresh in _refreshers)
            refresh();
    }

    private TextMeshProUGUI AddText(string value, float fontSize, float height)
    {
        var rect = NewRect(value, transform);
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null)
            text.font = _font;

        text.text = value;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        _texts.Add(text);
        return text;
    }

    private RectTransform AddRow(string name, float height, float spacing)
    {
        var row = NewRect(name, transform);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = spacing;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return row;
    }

    //One square button per preset. The chosen one gets a white and black frame.
    private void AddSwatchRow(Color[] presets, Func<Color> getColor, Action<Color> setColor)
    {
        var row = AddRow("Swatches", SwatchSize + 10, 18);

        foreach (var preset in presets)
        {
            var color = preset;

            var swatch = NewRect("Swatch", row);
            swatch.sizeDelta = Vector2.one * SwatchSize;
            var frame = swatch.gameObject.AddComponent<Image>();

            var gap = NewRect("Gap", swatch);
            Inset(gap, 5);
            var gapImage = gap.gameObject.AddComponent<Image>();
            gapImage.color = Color.black;
            gapImage.raycastTarget = false;

            var fill = NewRect("Color", swatch);
            Inset(fill, 9);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = color;
            fillImage.raycastTarget = false;

            var button = swatch.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = frame;
            button.onClick.AddListener(() => setColor(color));

            _refreshers.Add(() =>
            {
                var selected = SettingsManager.SameColor(getColor(), color);
                frame.color = selected ? Color.white : Color.clear;
                gapImage.enabled = selected;
            });
        }
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Inset(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = -Vector2.one * inset;
    }
}
