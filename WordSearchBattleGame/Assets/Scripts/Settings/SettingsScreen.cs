using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

//The Settings screen (board NotebookSettings): the paper (Day, Night, Match my device) and the sound.
//Built at runtime inside the Game Settings canvas state.
public class SettingsScreen : MonoBehaviour
{
    private readonly List<Action> _refreshers = new();

    public static SettingsScreen Create(Transform parent)
    {
        var page = NbUI.Page(parent, "SettingsScreen");
        var screen = page.gameObject.AddComponent<SettingsScreen>();

        //Header: ← Back, Settings.
        NbUI.Button(page, "Back", NbButtonStyle.Secondary, 18f, radius: 10f).WithBackArrow()
            .OnClick(CanvasStateController.DisplayLanding)
            .Rect.Place(120f, 57f, 108f, 44f);
        NbUI.Text(page, "Settings", NbFont.HandBold, 52f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Title")
            .rectTransform.Place(252f, 40f, 400f, 78f);

        screen.BuildPaper(page);
        screen.BuildSound(page);
        return screen;
    }

    private void OnEnable()
    {
        SettingsManager.Changed += Refresh;
        NotebookTheme.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        SettingsManager.Changed -= Refresh;
        NotebookTheme.Changed -= Refresh;
        SettingsManager.Save();
    }

    private void Refresh()
    {
        foreach (var refresh in _refreshers)
            refresh();
    }

    //---- Paper ----

    private void BuildPaper(RectTransform page)
    {
        NbUI.Text(page, "Paper", NbFont.HandBold, 30f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "PaperHeading")
            .rectTransform.Place(120f, 146f, 300f, 45f);

        AddPaperCard(page, 120f, ThemeMode.Day, "Day", "White graph paper, dark ink.");
        AddPaperCard(page, 336f, ThemeMode.Night, "Night", "Navy paper, pale ink. Easy on the eyes.");
        AddPaperCard(page, 552f, ThemeMode.MatchDevice, "Match my device", "Follows the system light or dark setting.");

        var note = NbUI.Text(page, "Player marker colours stay the same on both papers, so everyone still knows whose find is whose.",
                             NbFont.Hand, 19f, Tok.Muted, TextAlignmentOptions.TopLeft, "Note");
        note.enableWordWrapping = true;
        note.rectTransform.Place(120f, 506f, 628f, 64f);
    }

    private void AddPaperCard(RectTransform page, float x, ThemeMode mode, string name, string note)
    {
        const float w = 196f, h = 278f;
        var root = NbUI.Rect(name, page).Place(x, 207f, w, h);

        NbUI.Image(root, "Shadow", NbSprites.Rounded(10f), Tok.Shadow).rectTransform.Stretch(4f, 5f, -4f, -5f);
        NbUI.Image(root, "Fill", NbSprites.Rounded(10f), Tok.Card).rectTransform.Stretch();
        var border = NbUI.Image(root, "Border", NbSprites.RoundedOutline(10f, 2f), Tok.Border);
        border.rectTransform.Stretch();
        var ring = NbUI.Image(root, "Selected", NbSprites.RoundedOutline(10f, 3f), Tok.Pen);
        ring.rectTransform.Stretch();

        var preview = NbUI.Rect("Preview", root).Place(14f, 14f, w - 28f, 150f);
        BuildPreview(preview, mode);

        NbUI.Text(root, name, NbFont.HandBold, 22f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Name")
            .rectTransform.Place(14f, 172f, w - 28f, 34f);
        var noteText = NbUI.Text(root, note, NbFont.Sans, 14f, Tok.Muted, TextAlignmentOptions.TopLeft, "Note");
        noteText.enableWordWrapping = true;
        noteText.lineSpacing = 6f;
        noteText.rectTransform.Place(14f, 210f, w - 28f, 56f);

        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = hit;
        button.onClick.AddListener(() => NotebookTheme.Mode = mode);

        _refreshers.Add(() =>
        {
            var selected = NotebookTheme.Mode == mode;
            ring.enabled = selected;
            border.enabled = !selected;
        });
    }

    //A small page in that paper's colours: grid, margin, a marker stroke, two lines of ink and a box.
    private static void BuildPreview(RectTransform preview, ThemeMode mode)
    {
        var day = NotebookTheme.Day;
        var night = NotebookTheme.Night;
        var palette = mode == ThemeMode.Night ? night : day;

        NbUI.Image(preview, "Paper", NbSprites.Rounded(6f), palette[Tok.Paper]).rectTransform.Stretch();

        if (mode == ThemeMode.MatchDevice)
        {
            var dark = NbUI.Image(preview, "NightHalf", NbSprites.DiagonalHalf(), night[Tok.Paper]);
            dark.rectTransform.Stretch(1.5f, 1.5f, 1.5f, 1.5f);
        }
        else
        {
            var grid = NbUI.Rect("Grid", preview).Stretch(1.5f, 1.5f, 1.5f, 1.5f).gameObject.AddComponent<RawImage>();
            grid.texture = NbSprites.GridTile(palette[Tok.Paper], palette[Tok.Grid], 14);
            grid.uvRect = new Rect(0f, 0f, 165f / 14f, 147f / 14f);
            grid.raycastTarget = false;
        }

        var ink = mode == ThemeMode.MatchDevice ? day[Tok.Muted] : palette[Tok.Ink];
        NbUI.Image(preview, "Margin", null, palette[Tok.Margin]).rectTransform.Place(22f, 0f, 2f, 150f);
        NbUI.Image(preview, "Marker", NbSprites.Rounded(3f), NbUI.WithAlpha(NbButton.Yellow, 0.85f)).rectTransform.Place(36f, 30f, 110f, 14f);
        NbUI.Image(preview, "Line1", NbSprites.Rounded(2f), NbUI.WithAlpha(ink, 0.8f)).rectTransform.Place(36f, 58f, 120f, 8f);
        NbUI.Image(preview, "Line2", NbSprites.Rounded(2f), NbUI.WithAlpha(ink, 0.5f)).rectTransform.Place(36f, 76f, 96f, 8f);
        NbUI.Image(preview, "Box", NbSprites.RoundedOutline(4f, 2f), ink).rectTransform.Place(36f, 104f, 70f, 20f);
        NbUI.Image(preview, "Edge", NbSprites.RoundedOutline(6f, 1.5f), Tok.Rule).rectTransform.Stretch();
    }

    //---- Sound ----

    private void BuildSound(RectTransform page)
    {
        const float x = 796f, y = 146f, w = 420f, h = 330f;
        var card = NbUI.Card(page, "Sound", 6f, new Vector2(5f, 6f)).Place(x, y, w, h);

        NbUI.Text(card, "Sound", NbFont.HandBold, 30f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Heading")
            .rectTransform.Place(30f, 26f, w - 60f, 45f);

        NbUI.Text(card, "Volume", NbFont.Hand, 22f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "VolumeLabel")
            .rectTransform.Place(30f, 93f, 200f, 33f);
        var percent = NbUI.Text(card, "80%", NbFont.MonoBold, 18f, Tok.Muted, TextAlignmentOptions.MidlineRight, "VolumePercent");
        percent.rectTransform.Place(w - 30f - 120f, 93f, 120f, 33f);

        var slider = BuildSlider(card);
        ((RectTransform)slider.transform).Place(30f, 138f, w - 60f, 44f);

        var mute = NbUI.Checkbox(card, "Mute all sounds", 26f, 22f, "Mute");
        mute.Rect().Place(30f, 204f, 260f, 33f);
        mute.OnChanged(muted => SettingsManager.Muted = muted);

        var note = NbUI.Text(card, "Word-found and countdown cues. Saved on this device.", NbFont.Sans, 14f, Tok.Muted, TextAlignmentOptions.TopLeft, "Note");
        note.enableWordWrapping = true;
        note.lineSpacing = 8f;
        note.rectTransform.Place(30f, 259f, w - 60f, 44f);

        _refreshers.Add(() =>
        {
            slider.SetValueWithoutNotify(SettingsManager.Volume);
            mute.IsOn = SettingsManager.Muted;
            percent.text = SettingsManager.Muted ? "Off" : $"{Mathf.RoundToInt(SettingsManager.Volume * 100)}%";
        });
    }

    //A ruled track with a blue marker fill and a card handle.
    private static Slider BuildSlider(Transform parent)
    {
        var root = NbUI.Rect("VolumeSlider", parent);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        var track = NbUI.Rect("Track", root);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(0f, 16f);
        root.gameObject.AddComponent<SliderTicks>().Track = track;
        NbUI.Image(track, "Border", NbSprites.RoundedOutline(4f, 2f), Tok.Border).rectTransform.Stretch();

        var fillArea = NbUI.Rect("Fill Area", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(-4f, 12f);
        var fill = NbUI.Image(fillArea, "Fill", NbSprites.Rounded(3f), NbUI.WithAlpha(NbUI.Hex("#93C5FD"), 0.9f));
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = NbUI.Rect("Handle Slide Area", root).Stretch(14f, 0f, 14f, 0f);
        var handle = NbUI.Rect("Handle", handleArea);
        handle.sizeDelta = new Vector2(28f, -8f);
        NbUI.Image(handle, "Shadow", NbSprites.Rounded(8f), Tok.Shadow).rectTransform.Stretch(2f, 3f, -2f, -3f);
        NbUI.Image(handle, "Fill", NbSprites.Rounded(8f), Tok.Card).rectTransform.Stretch();
        NbUI.Image(handle, "Border", NbSprites.RoundedOutline(8f, 2f), Tok.Border).rectTransform.Stretch();
        var handleHit = handle.gameObject.AddComponent<Image>();
        handleHit.color = Color.clear;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.targetGraphic = handleHit;
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(SettingsManager.Volume);
        slider.onValueChanged.AddListener(value => SettingsManager.Volume = value);

        //The volume is saved once the drag ends, not on every frame of it.
        var trigger = root.gameObject.AddComponent<EventTrigger>();
        var pointerUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        pointerUp.callback.AddListener(_ => SettingsManager.Save());
        trigger.triggers.Add(pointerUp);
        return slider;
    }
}

//The faint ruler marks along the volume track, every 18 px.
public class SliderTicks : MonoBehaviour
{
    public RectTransform Track;
    private float _width;

    private void LateUpdate()
    {
        var width = Track.rect.width;
        if (Mathf.Approximately(width, _width))
            return;

        _width = width;
        foreach (Transform child in Track)
            if (child.name == "Tick")
                Destroy(child.gameObject);

        for (var x = 18f; x < width - 2f; x += 18f)
        {
            var tick = NbUI.Image(Track, "Tick", null, Tok.Rule);
            tick.rectTransform.anchorMin = new Vector2(0f, 0f);
            tick.rectTransform.anchorMax = new Vector2(0f, 1f);
            tick.rectTransform.sizeDelta = new Vector2(1.5f, -4f);
            tick.rectTransform.anchoredPosition = new Vector2(x, 0f);
            tick.transform.SetAsFirstSibling();
        }
    }
}

public static class NbComponentExtensions
{
    public static RectTransform Rect(this Component component)
        => (RectTransform)component.transform;
}
