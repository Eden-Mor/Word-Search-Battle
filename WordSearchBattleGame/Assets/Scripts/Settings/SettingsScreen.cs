using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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

        screen.AddText("Sound", 44, 60);
        screen.AddVolumeRow();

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
        var text = CreateText(value, transform, fontSize);
        text.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return text;
    }

    //Every text on this screen follows the font color.
    private TextMeshProUGUI CreateText(string value, Transform parent, float fontSize)
    {
        var rect = NewRect(value, parent);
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

    //A volume slider, the volume in percent, and a mute toggle.
    private void AddVolumeRow()
    {
        var row = AddRow("Volume", 80, 30);

        var sliderObject = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sliderObject.name = "VolumeSlider";
        var sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.SetParent(row, false);
        sliderRect.sizeDelta = new Vector2(560, 40);

        var slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(SettingsManager.Volume);
        slider.onValueChanged.AddListener(value => SettingsManager.Volume = value);
        slider.handleRect.sizeDelta = new Vector2(30, 0);
        sliderObject.transform.Find("Background").GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
        var fill = slider.fillRect.GetComponent<Image>();

        //The volume is saved once the drag ends, not on every frame of it.
        var trigger = sliderObject.AddComponent<EventTrigger>();
        var pointerUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        pointerUp.callback.AddListener(_ => SettingsManager.Save());
        trigger.triggers.Add(pointerUp);

        var percent = CreateText("VolumePercent", row, 40);
        percent.rectTransform.sizeDelta = new Vector2(130, 60);

        var toggleRect = NewRect("Mute", row);
        toggleRect.sizeDelta = new Vector2(200, 60);

        var box = NewRect("Box", toggleRect);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0f, 0.5f);
        box.sizeDelta = new Vector2(50, 50);
        var boxImage = box.gameObject.AddComponent<Image>();

        var check = NewRect("Check", box);
        Inset(check, 10);
        var checkImage = check.gameObject.AddComponent<Image>();
        checkImage.color = new Color(0.15f, 0.15f, 0.15f);
        checkImage.raycastTarget = false;

        var label = CreateText("Mute", toggleRect, 40);
        label.alignment = TextAlignmentOptions.Left;
        label.raycastTarget = true; //Clicking the word toggles it too.
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(66, 0);
        label.rectTransform.offsetMax = Vector2.zero;

        var toggle = toggleRect.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = boxImage;
        toggle.graphic = checkImage;
        toggle.SetIsOnWithoutNotify(SettingsManager.Muted);
        toggle.onValueChanged.AddListener(muted => SettingsManager.Muted = muted);

        _refreshers.Add(() =>
        {
            slider.SetValueWithoutNotify(SettingsManager.Volume);
            toggle.SetIsOnWithoutNotify(SettingsManager.Muted);
            percent.text = SettingsManager.Muted ? "Off" : $"{Mathf.RoundToInt(SettingsManager.Volume * 100)}%";
            fill.color = SettingsManager.FontColor;
        });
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
