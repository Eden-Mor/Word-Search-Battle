using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Assets.Scripts.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Models;
using Color = UnityEngine.Color;

//The lobby (board NotebookLobby), in the Room Setup canvas state: the room code, the room settings (theme, word count,
//player limit, longest word, time limit, listed or not), who is in the room, and the six markers. The settings are
//the server's: only the host can change them, and a change shows once the server sends it back. Only the host starts
//the round; the others say "I'm ready!", which everyone sees next to their name.
public class LobbyScreen : MonoBehaviour
{
    //Seats shown before the server says how many the room has.
    private const int DefaultSeats = 6;
    //Seat rows built: the most players a room can have.
    private const int MostSeats = 10;
    private const float PlayersCardHeight = 578f;
    private const float SeatsTop = 72f;
    private const float RowHeight = 58f;
    private const float SettingsLeft = 120f;
    private const float SettingsWidth = 330f;
    //"Any theme": the server picks a theme at random each round.
    private const string AnyTheme = "";

    private GameClient _client;
    private GameDataObject _data;

    private TextMeshProUGUI _roomLabel;
    private TextMeshProUGUI _code;
    private Image _codeMarker;
    private TextMeshProUGUI _visibility;

    private readonly List<(string theme, NbCheckbox box)> _themeBoxes = new();
    private readonly List<(int count, Button button, CanvasGroup group, TextMeshProUGUI text, Image circle)> _counts = new();
    //Shows a word count that is not one of the circled choices (e.g. 2 in a DEBUG server's new room).
    private (RectTransform cell, TextMeshProUGUI text, Image circle) _otherCount;
    private Stepper _maxPlayers;
    private Stepper _maxWordLength;
    private Stepper _timeLimit;
    private NbCheckbox _listed;
    private NbCheckbox _tieBreaker;
    private TextMeshProUGUI _hostNote;

    private TextMeshProUGUI _playersCount;
    private RectTransform _playersCard;
    private readonly List<SeatRow> _rows = new();
    private readonly List<(KnownColor color, CanvasGroup group, RectTransform body, TextMeshProUGUI tag, Button button)> _markers = new();

    private NbButton _ready;
    private float _readyAgainAt;

    private class SeatRow
    {
        public RectTransform Row;
        public Image Swatch;
        public ThemedGraphic SwatchTheme;
        public TextMeshProUGUI Name;
        public TextMeshProUGUI Status;
        public Image Rule;
    }

    //A label with "-" and "+" either side of a value. The buttons are hidden for players who are not the host.
    private class Stepper
    {
        public TextMeshProUGUI Label;
        public TextMeshProUGUI Value;
        public NbButton Minus;
        public NbButton Plus;
    }

    public static LobbyScreen Create(Transform parent, GameClient client, GameDataObject data)
    {
        var page = NbUI.Page(parent, "LobbyScreen");
        //Built inactive, so OnEnable first runs once everything exists.
        page.gameObject.SetActive(false);
        var screen = page.gameObject.AddComponent<LobbyScreen>();
        screen._client = client;
        screen._data = data;

        screen.BuildHeader(page);
        screen.BuildSettings(page);
        screen.BuildPlayers(page);
        screen.BuildMarkers(page);

        data.OnPlayerListChanged.AddListener((_, _) => screen.RefreshPlayers());
        data.RoomCodeChanged.AddListener(_ => screen.RefreshHeader());
        data.RoomSettingsChanged += screen.RefreshAll;
        page.gameObject.SetActive(true);
        return screen;
    }

    private void OnEnable()
    {
        _readyAgainAt = 0f;
        RefreshAll();
        NotebookTheme.Changed += MarkHeaderDirty;
    }

    private void OnDisable()
        => NotebookTheme.Changed -= MarkHeaderDirty;

    private void MarkHeaderDirty()
        => _headerDirty = true;

    private void RefreshAll()
    {
        if (_rows.Count == 0)
            return;

        RefreshHeader();
        RefreshSettings();
        RefreshPlayers();
    }

    private bool IsHost => _data.CanStart(_client.PlayerDetails.PlayerId);

    private void Update()
    {
        //The button rests a moment after a click, so a double click does not start two rounds (or undo "I'm ready!").
        //The host's starts the round; everyone else's says they are ready.
        var ready = Time.unscaledTime >= _readyAgainAt;
        if (_ready.Interactable != ready)
            _ready.Interactable = ready;
    }

    //---- header: ← Leave, Room CODE, public/private ----

    private void BuildHeader(RectTransform page)
    {
        NbUI.Button(page, "Leave", NbButtonStyle.Secondary, 18f, radius: 10f).WithBackArrow()
            .OnClick(() => _client.Disconnect())
            .Rect.Place(120f, 36f, 112f, 44f);

        var title = NbUI.Rect("Title", page).Place(340f, 28f, 600f, 60f);
        _roomLabel = NbUI.Text(title, "Room", NbFont.HandBold, 40f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Room");
        _codeMarker = NbUI.Image(title, "Marker", NbSprites.MarkerStroke(), NbButton.Yellow);
        _code = NbUI.Text(title, "", NbFont.MonoBold, 40f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Code");
        _code.characterSpacing = 20f;

        _visibility = NbUI.Text(page, "", NbFont.Hand, 20f, Tok.Soft, TextAlignmentOptions.MidlineRight, "Visibility");
        _visibility.rectTransform.Place(880f, 36f, 344f, 44f);
    }

    private void RefreshHeader()
    {
        if (_code == null)
            return;

        _code.text = string.IsNullOrEmpty(_data._roomCode) ? "····" : _data._roomCode;
        _headerDirty = true;

        //Servers without room settings do not say; then only the player who made the room knows.
        bool? isPublic = _data.HasRoomSettings ? _data.RoomSettings.IsPublic : _data.CreatedRoom ? _data._isPublicRoom : null;
        _visibility.text = isPublic == null
            ? "share the code with friends"
            : isPublic.Value ? "public · share the code with friends" : "private · share the code with friends";
    }

    //Text is measured a frame late: TMP cannot measure before it is awake.
    private bool _headerDirty;

    private void LateUpdate()
    {
        if (!_headerDirty)
            return;

        _headerDirty = false;
        var code = _code.text;
        //Centre "Room CODE" on the page, with the code on a stroke of yellow marker.
        var roomWidth = _roomLabel.GetPreferredValues("Room").x;
        var codeWidth = _code.GetPreferredValues(code).x;
        var total = roomWidth + 14f + codeWidth + 12f;
        var left = (600f - total) / 2f;
        _roomLabel.rectTransform.Place(left, 0f, roomWidth + 4f, 60f);
        var (top, bottom) = NbUI.MarkerBand(0.5f, 0.9f);
        _codeMarker.rectTransform.Place(left + roomWidth + 14f, 60f * top, codeWidth + 12f, 60f * (bottom - top));
        _code.rectTransform.Place(left + roomWidth + 20f, 0f, codeWidth + 10f, 60f);
    }

    //---- left: the room settings ----

    private void BuildSettings(RectTransform page)
    {
        NbUI.Text(page, "Theme", NbFont.HandBold, 28f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "ThemeHeading")
            .rectTransform.Place(SettingsLeft, 96f, SettingsWidth, 40f);

        //"Any theme" first, then the server's themes, two to a row.
        var themes = new[] { AnyTheme }.Concat(RoundThemes.All).ToArray();
        for (var i = 0; i < themes.Length; i++)
        {
            var theme = themes[i];
            var label = theme == AnyTheme ? "Any theme" : RoundThemes.Display(theme);
            var box = NbUI.Checkbox(page, label, 18f, 19f, theme == AnyTheme ? "AnyTheme" : theme);
            box.Rect().Place(SettingsLeft + (i % 2) * (157f + 16f), 138f + (i / 2) * 32f, 157f, 30f);
            box.Toggle.onValueChanged.RemoveAllListeners();
            box.Toggle.onValueChanged.AddListener(_ => ChangeSettings((ref RoomSettingsItem s) => s.Theme = theme));
            _themeBoxes.Add((theme, box));
        }

        NbUI.Text(page, "How many words?", NbFont.HandBold, 26f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "CountHeading")
            .rectTransform.Place(SettingsLeft, 368f, SettingsWidth, 38f);

        var x = SettingsLeft;
        foreach (var count in RoundThemes.WordCounts)
        {
            var (cell, text, circle) = CountCell(page, count.ToString(), x);
            var group = cell.gameObject.AddComponent<CanvasGroup>();
            var button = cell.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = cell.GetComponent<Image>();
            var chosen = count;
            button.onClick.AddListener(() => ChangeSettings((ref RoomSettingsItem s) => s.WordCount = chosen));

            _counts.Add((count, button, group, text, circle));
            x += cell.sizeDelta.x + 18f;
        }
        _otherCount = CountCell(page, "", x);

        _maxPlayers = BuildStepper(page, "Players", 458f,
            () => ChangeSettings((ref RoomSettingsItem s) => s.MaxPlayers--),
            () => ChangeSettings((ref RoomSettingsItem s) => s.MaxPlayers++));
        //The most letters a word may have. Its range follows the theme and word count; the top is no cap ("Any").
        _maxWordLength = BuildStepper(page, "Longest word", 502f,
            () => ChangeSettings((ref RoomSettingsItem s) => s.MaxWordLength = StepMaxWordLength(s, -1)),
            () => ChangeSettings((ref RoomSettingsItem s) => s.MaxWordLength = StepMaxWordLength(s, +1)));
        _timeLimit = BuildStepper(page, "Time limit", 546f,
            () => ChangeSettings((ref RoomSettingsItem s) => s.TimeLimitSeconds = StepTimeLimit(s, -1)),
            () => ChangeSettings((ref RoomSettingsItem s) => s.TimeLimitSeconds = StepTimeLimit(s, +1)));

        _listed = NbUI.Checkbox(page, "List in open rooms", 22f, 21f, "Listed");
        _listed.Rect().Place(SettingsLeft, 590f, SettingsWidth, 36f);
        _listed.Toggle.onValueChanged.RemoveAllListeners();
        _listed.Toggle.onValueChanged.AddListener(on => ChangeSettings((ref RoomSettingsItem s) => s.IsPublic = on));

        //A tied round goes to one more hidden word, which only the tied players may find.
        _tieBreaker = NbUI.Checkbox(page, "Tie breaker", 22f, 21f, "TieBreaker");
        _tieBreaker.Rect().Place(SettingsLeft, 628f, SettingsWidth, 36f);
        _tieBreaker.Toggle.onValueChanged.RemoveAllListeners();
        _tieBreaker.Toggle.onValueChanged.AddListener(on => ChangeSettings((ref RoomSettingsItem s) => s.TieBreaker = on));

        _hostNote = NbUI.Text(page, "", NbFont.Hand, 19f, Tok.Muted, TextAlignmentOptions.MidlineLeft, "HostNote");
        _hostNote.rectTransform.Place(SettingsLeft, 668f, SettingsWidth, 30f);
    }

    //A number with a pen circle around it when chosen.
    private static (RectTransform cell, TextMeshProUGUI text, Image circle) CountCell(RectTransform page, string label, float x)
    {
        //An empty label is the cell for other counts: room for two digits.
        var width = (label.Length == 0 ? 2 : label.Length) * 16f + 20f;
        var cell = NbUI.Rect($"Count{label}", page).Place(x, 410f, width, 42f);

        var circle = NbUI.Image(cell, "Circle", NbSprites.PenEllipse(width + 10f, 44f, 2.5f), Tok.Pen);
        circle.rectTransform.sizeDelta = new Vector2(width + 10f, 44f);
        circle.rectTransform.Rotate(-2f);

        var text = NbUI.Text(cell, label, NbFont.MonoBold, 26f, Tok.Ink, TextAlignmentOptions.Center, "Number");
        text.rectTransform.Stretch();

        var hit = cell.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        return (cell, text, circle);
    }

    private static Stepper BuildStepper(RectTransform page, string label, float y, Action minus, Action plus)
    {
        var labelText = NbUI.Text(page, label, NbFont.HandBold, 24f, Tok.Ink, TextAlignmentOptions.MidlineLeft, label + "Label")
            .ShrinkToFit(18f);
        labelText.rectTransform.Place(SettingsLeft, y, 136f, 38f);

        var stepper = new Stepper
        {
            Label = labelText,
            Minus = NbUI.Button(page, "-", NbButtonStyle.Secondary, 24f, radius: 8f, shadow: Vector2.zero, name: label + "Minus").OnClick(minus),
            Value = NbUI.Text(page, "", NbFont.MonoBold, 22f, Tok.Ink, TextAlignmentOptions.Center, label + "Value"),
            Plus = NbUI.Button(page, "+", NbButtonStyle.Secondary, 24f, radius: 8f, shadow: Vector2.zero, name: label + "Plus").OnClick(plus),
        };
        stepper.Minus.Rect.Place(SettingsLeft + 140f, y + 1f, 36f, 36f);
        stepper.Value.rectTransform.Place(SettingsLeft + 180f, y, 100f, 38f);
        stepper.Plus.Rect.Place(SettingsLeft + 284f, y + 1f, 36f, 36f);
        return stepper;
    }

    private static int StepTimeLimit(RoomSettingsItem settings, int step)
    {
        var options = settings.TimeLimitOptions;
        if (options == null || options.Count == 0)
            return settings.TimeLimitSeconds;

        var index = options.IndexOf(settings.TimeLimitSeconds);
        return options[Mathf.Clamp(index + step, 0, options.Count - 1)];
    }

    //0 is no cap, shown as the top of the range: one step down from it is a cap one letter under the theme's longest
    //word, and a step up to the top is no cap again. The server raises a cap that leaves too few words.
    private static int StepMaxWordLength(RoomSettingsItem settings, int step)
    {
        var max = settings.MaxMaxWordLength;
        if (max <= 0)
            return settings.MaxWordLength;

        var current = settings.MaxWordLength <= 0 ? max : settings.MaxWordLength;
        var next = Mathf.Clamp(current + step, Mathf.Min(settings.MinMaxWordLength, max), max);
        return next >= max ? 0 : next;
    }

    private static string TimeLimitText(int seconds)
        => seconds <= 0 ? "Off" : seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds / 60}:{seconds % 60:00}";

    private delegate void SettingsChange(ref RoomSettingsItem settings);

    //The host asks for the settings the server last sent with one thing changed. Nothing changes on screen until the
    //server sends them back, so the controls are put back to the server's settings straight away.
    private void ChangeSettings(SettingsChange change)
    {
        if (_data.HasRoomSettings && IsHost)
        {
            var settings = _data.RoomSettings;
            change(ref settings);
            _client.SendRoomSettings(settings);
        }

        RefreshSettings();
    }

    private void RefreshSettings()
    {
        if (_hostNote == null)
            return;

        var known = _data.HasRoomSettings;
        var settings = _data.RoomSettings;
        var canEdit = known && IsHost;

        foreach (var (theme, box) in _themeBoxes)
        {
            box.IsOn = known && (settings.Theme ?? AnyTheme) == theme;
            box.Toggle.interactable = canEdit;
        }

        var isPreset = false;
        foreach (var (count, button, group, text, circle) in _counts)
        {
            var on = known && count == settings.WordCount;
            isPreset |= on;
            circle.enabled = on;
            text.GetComponent<ThemedGraphic>().Token = on ? Tok.Pen : Tok.Ink;

            //A count the chosen theme has too few words for is faded.
            var allowed = !known || (count >= settings.MinWordCount && count <= settings.MaxWordCount);
            group.alpha = allowed ? 1f : 0.35f;
            button.interactable = canEdit && allowed;
        }

        var showOther = known && !isPreset && settings.WordCount > 0;
        _otherCount.cell.gameObject.SetActive(showOther);
        _otherCount.text.text = showOther ? settings.WordCount.ToString() : string.Empty;
        _otherCount.text.GetComponent<ThemedGraphic>().Token = Tok.Pen;

        RefreshStepper(_maxPlayers, known ? settings.MaxPlayers.ToString() : "-", canEdit,
                       known && settings.MaxPlayers > settings.MinMaxPlayers, known && settings.MaxPlayers < settings.MaxMaxPlayers);

        //Servers without the setting send no range: the row is hidden.
        var hasWordLength = known && settings.MaxMaxWordLength > 0;
        RefreshStepper(_maxWordLength, settings.MaxWordLength > 0 ? settings.MaxWordLength.ToString() : "Any", canEdit,
                       hasWordLength && (settings.MaxWordLength <= 0 ? settings.MinMaxWordLength < settings.MaxMaxWordLength : settings.MaxWordLength > settings.MinMaxWordLength),
                       hasWordLength && settings.MaxWordLength > 0);
        SetStepperShown(_maxWordLength, hasWordLength, canEdit);

        var options = settings.TimeLimitOptions ?? new List<int>();
        var limitIndex = options.IndexOf(settings.TimeLimitSeconds);
        RefreshStepper(_timeLimit, known ? TimeLimitText(settings.TimeLimitSeconds) : "-", canEdit,
                       limitIndex > 0, limitIndex >= 0 && limitIndex < options.Count - 1);

        _listed.IsOn = known && settings.IsPublic;
        _listed.Toggle.interactable = canEdit;
        _tieBreaker.IsOn = known && settings.TieBreaker;
        _tieBreaker.Toggle.interactable = canEdit;

        _hostNote.text = !known ? string.Empty : IsHost ? "You're the host: you pick the settings." : "Only the host can change these.";
    }

    private static void RefreshStepper(Stepper stepper, string value, bool canEdit, bool canGoDown, bool canGoUp)
    {
        stepper.Value.text = value;
        stepper.Minus.gameObject.SetActive(canEdit);
        stepper.Plus.gameObject.SetActive(canEdit);
        stepper.Minus.Interactable = canGoDown;
        stepper.Plus.Interactable = canGoUp;
    }

    private static void SetStepperShown(Stepper stepper, bool shown, bool canEdit)
    {
        stepper.Label.gameObject.SetActive(shown);
        stepper.Value.gameObject.SetActive(shown);
        stepper.Minus.gameObject.SetActive(shown && canEdit);
        stepper.Plus.gameObject.SetActive(shown && canEdit);
    }

    //---- middle: the players ----

    private void BuildPlayers(RectTransform page)
    {
        const float w = 412f;
        _playersCard = NbUI.Card(page, "Players", 6f, new Vector2(5f, 6f)).Place(486f, 102f, w, PlayersCardHeight);

        NbUI.Text(_playersCard, "Players", NbFont.HandBold, 28f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Heading")
            .rectTransform.Place(28f, 22f, 120f, 42f);
        _playersCount = NbUI.Text(_playersCard, "", NbFont.Hand, 20f, Tok.Muted, TextAlignmentOptions.MidlineLeft, "Count");
        _playersCount.rectTransform.Place(138f, 26f, 160f, 38f);

        for (var i = 0; i < MostSeats; i++)
        {
            var row = new SeatRow { Row = NbUI.Rect($"Seat{i + 1}", _playersCard) };
            row.Swatch = NbUI.Swatch(row.Row, Color.white, 44f, 20f);
            row.SwatchTheme = ThemedGraphic.Apply(row.Swatch, Tok.Empty);
            row.Name = NbUI.Text(row.Row, "", NbFont.Hand, 24f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Name").Ellipsis();
            row.Name.ShrinkToFit(16f);
            row.Status = NbUI.Text(row.Row, "", NbFont.HandBold, 19f, Tok.Muted, TextAlignmentOptions.MidlineRight, "Status");
            row.Rule = NbUI.Image(row.Row, "Rule", null, Tok.Rule);
            _rows.Add(row);
        }

        LayoutSeats(DefaultSeats);
    }

    //Shows as many seats as the room has, smaller when there are more than fit at full height.
    private void LayoutSeats(int seats)
    {
        const float w = 412f - 56f;
        var height = Mathf.Min(RowHeight, (PlayersCardHeight - SeatsTop - 18f) / seats);

        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            row.Row.gameObject.SetActive(i < seats);
            row.Row.Place(28f, SeatsTop + i * height, w, height);
            row.Swatch.rectTransform.Place(0f, (height - 20f) / 2f, 44f, 20f).Rotate(-4f);
            row.Name.rectTransform.Place(60f, 0f, w - 60f - 90f, height);
            row.Status.rectTransform.Place(w - 90f, 0f, 90f, height);
            row.Rule.rectTransform.Place(0f, height - 1.5f, w, 1.5f);
        }
    }

    private void RefreshPlayers()
    {
        if (_rows.Count == 0)
            return;

        var players = _data._playerList ?? new List<PlayerInfo>();
        var selfId = _client.PlayerDetails.PlayerId;
        var hostId = _data.HostPlayerId;
        var seats = Mathf.Clamp(Mathf.Max(_data.HasRoomSettings ? _data.RoomSettings.MaxPlayers : DefaultSeats, players.Count), 1, MostSeats);
        LayoutSeats(seats);
        _playersCount.text = $"{players.Count} of {seats}";

        for (var i = 0; i < seats; i++)
        {
            var row = _rows[i];

            if (i >= players.Count)
            {
                row.SwatchTheme.enabled = true;
                row.SwatchTheme.Token = Tok.Empty;
                row.Name.text = "empty seat";
                row.Name.GetComponent<ThemedGraphic>().Token = Tok.Faint;
                row.Status.text = string.Empty;
                continue;
            }

            var player = players[i];
            var hasColor = MarkerPalette.HasColor(player.ColorEnum);
            row.SwatchTheme.enabled = !hasColor;
            if (hasColor)
                row.Swatch.color = MarkerPalette.ToColor(player.ColorEnum);
            else
                row.SwatchTheme.Token = Tok.Empty;

            var tags = new List<string>();
            if (player.PlayerId == selfId)
                tags.Add("you");
            if (player.PlayerId == hostId)
                tags.Add("host");
            row.Name.text = tags.Count == 0 ? player.PlayerName : $"{player.PlayerName} ({string.Join(", ", tags)})";
            row.Name.GetComponent<ThemedGraphic>().Token = player.Disconnected ? Tok.Faint : Tok.Ink;
            //The host starts the round, so they have no ready mark.
            var ready = player.IsReady && player.PlayerId != hostId;
            row.Status.text = player.Disconnected ? "away…" : ready ? "ready!" : string.Empty;
            row.Status.GetComponent<ThemedGraphic>().Token = ready && !player.Disconnected ? Tok.Ok : Tok.Muted;
        }

        RefreshMarkers(players, selfId);
        RefreshReady();
    }

    //---- right: pick your marker, start ----

    private void BuildMarkers(RectTransform page)
    {
        NbUI.Text(page, "Pick your marker", NbFont.HandBold, 28f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "MarkerHeading")
            .rectTransform.Place(934f, 102f, 290f, 42f);

        for (var i = 0; i < MarkerPalette.Markers.Length; i++)
        {
            var color = MarkerPalette.Markers[i];
            var root = NbUI.Rect(MarkerPalette.Name(color), page).Place(934f, 158f + i * 54f, 290f, 44f);
            var group = root.gameObject.AddComponent<CanvasGroup>();

            //The cap, then the marker's body in its colour.
            NbUI.Image(root, "Cap", NbSprites.RoundedCorners(6f, 0f, 0f, 6f), Tok.Border).rectTransform.Place(0f, 7f, 30f, 30f);
            var body = NbUI.Rect("Body", root).Place(30f, 4f, 190f, 36f);
            NbUI.Image(body, "Fill", NbSprites.RoundedCorners(0f, 10f, 10f, 0f), MarkerPalette.ToColor(color)).rectTransform.Stretch();
            NbUI.Image(body, "Border", NbSprites.RoundedCorners(0f, 10f, 10f, 0f, 2f), Tok.Border).rectTransform.Stretch();
            var tag = NbUI.Text(body, "", NbFont.HandBold, 18f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Tag").Ellipsis();
            tag.rectTransform.Stretch(12f, 0f, 8f, 0f);

            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.onClick.AddListener(() => PickMarker(color));

            _markers.Add((color, group, body, tag, button));
        }

        _ready = NbUI.Button(page, "Start the round", NbButtonStyle.Ready, 28f, radius: 14f, name: "Ready")
            .OnClick(Ready);
        _ready.Rect.Place(934f, 616f, 290f, 64f);
    }

    private void RefreshMarkers(List<PlayerInfo> players, int selfId)
    {
        foreach (var (color, group, body, tag, button) in _markers)
        {
            var owner = players.FirstOrDefault(x => x.ColorEnum == color && MarkerPalette.HasColor(color));
            var taken = players.Any(x => x.ColorEnum == color);
            var mine = taken && owner.PlayerId == selfId;

            body.sizeDelta = new Vector2(mine ? 230f : 190f, body.sizeDelta.y);
            body.anchoredPosition = new Vector2(30f + body.sizeDelta.x / 2f, body.anchoredPosition.y);
            tag.text = mine ? "yours" : taken ? owner.PlayerName : string.Empty;
            group.alpha = taken && !mine ? 0.35f : 1f;
            button.interactable = !taken;
        }
    }

    //The host starts the round for everyone, whether or not all are ready, and sees how many are. The others say
    //they are ready, and can take it back.
    private void RefreshReady()
    {
        if (_ready == null)
            return;

        if (IsHost)
        {
            var (ready, others) = _data.ReadyCount();
            _ready.Label.text = others == 0 ? "Start the round"
                              : ready == others ? "Start · all ready!"
                              : $"Start · {ready} of {others} ready";
        }
        else
            _ready.Label.text = _data.IsPlayerReady(_client.PlayerDetails.PlayerId) ? "Ready! (tap to undo)" : "I'm ready!";
    }

    private void PickMarker(KnownColor color)
    {
        var players = _data._playerList ?? new List<PlayerInfo>();
        if (players.Any(x => x.ColorEnum == color))
            return;

        _client.SendColorPickRequest(color);
    }

    private void Ready()
    {
        if (!IsHost)
        {
            //Shows once the server sends our ready state back.
            _readyAgainAt = Time.unscaledTime + 0.4f;
            _ready.Interactable = false;
            _client.SendReady(!_data.IsPlayerReady(_client.PlayerDetails.PlayerId));
            return;
        }

        _readyAgainAt = Time.unscaledTime + 2f;
        _ready.Interactable = false;
        //The server may not say which theme it chose (servers before the Notebook redesign).
        _data.RequestedTheme = _data.HasRoomSettings ? _data.RoomSettings.Theme : string.Empty;
        _client.SendGameStart();
    }
}
