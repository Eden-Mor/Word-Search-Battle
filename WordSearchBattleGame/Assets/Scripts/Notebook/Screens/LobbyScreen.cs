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

//The lobby (board NotebookLobby), in the Room Setup canvas state: the room code, the round's theme and word count,
//who is in the room, and the six markers. "I'm ready!" starts the round for everyone (the server has no ready state).
public class LobbyScreen : MonoBehaviour
{
    private const int Seats = 6;
    private const float RowHeight = 58f;

    private GameClient _client;
    private GameDataObject _data;

    private TextMeshProUGUI _roomLabel;
    private TextMeshProUGUI _code;
    private Image _codeMarker;
    private TextMeshProUGUI _visibility;

    private readonly List<NbCheckbox> _themeBoxes = new();
    private readonly List<(int count, TextMeshProUGUI text, Image circle)> _counts = new();
    private string _theme;
    private int _wordCount;

    private TextMeshProUGUI _playersCount;
    private readonly List<(Image swatch, ThemedGraphic swatchTheme, TextMeshProUGUI name, TextMeshProUGUI status)> _rows = new();
    private readonly List<(KnownColor color, CanvasGroup group, RectTransform body, TextMeshProUGUI tag, Button button)> _markers = new();

    private NbButton _ready;
    private float _readyAgainAt;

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
        page.gameObject.SetActive(true);
        return screen;
    }

    private void OnEnable()
    {
        _theme = RoundThemes.All.Contains(SettingsManager.RoundTheme)
            ? SettingsManager.RoundTheme
            : RoundThemes.All[Random.Range(0, RoundThemes.All.Length)];
        _wordCount = RoundThemes.WordCounts.Contains(SettingsManager.WordCount) ? SettingsManager.WordCount : SettingsManager.DefaultWordCount;
        //Kept, so the lobby shows the same choice next time and "New page" on Results asks for it too.
        SettingsManager.RoundTheme = _theme;
        SettingsManager.WordCount = _wordCount;
        _readyAgainAt = 0f;

        RefreshHeader();
        RefreshSettings();
        RefreshPlayers();
        NotebookTheme.Changed += MarkHeaderDirty;
    }

    private void OnDisable()
        => NotebookTheme.Changed -= MarkHeaderDirty;

    private void MarkHeaderDirty()
        => _headerDirty = true;

    private void Update()
    {
        //"I'm ready!" rests a moment after a click, so a double click does not start two rounds.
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

        //Only the player who made the room knows if it is listed.
        _visibility.text = !_data.CreatedRoom
            ? "share the code with friends"
            : _data._isPublicRoom ? "public · share the code with friends" : "private · share the code with friends";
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

    //---- left: theme and word count ----

    private void BuildSettings(RectTransform page)
    {
        NbUI.Text(page, "Theme", NbFont.HandBold, 28f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "ThemeHeading")
            .rectTransform.Place(120f, 102f, 330f, 42f);

        for (var i = 0; i < RoundThemes.All.Length; i++)
        {
            var theme = RoundThemes.All[i];
            var box = NbUI.Checkbox(page, RoundThemes.Display(theme), 18f, 19f, theme);
            box.Rect().Place(120f + (i % 2) * (157f + 16f), 152f + (i / 2) * 36f, 157f, 34f);
            box.Toggle.onValueChanged.RemoveAllListeners();
            box.Toggle.onValueChanged.AddListener(_ =>
            {
                //A checklist with one tick: picking a theme moves the tick there.
                _theme = theme;
                SettingsManager.RoundTheme = theme;
                RefreshSettings();
            });
            _themeBoxes.Add(box);
        }

        NbUI.Text(page, "How many words?", NbFont.HandBold, 28f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "CountHeading")
            .rectTransform.Place(120f, 384f, 330f, 42f);

        var x = 120f;
        foreach (var count in RoundThemes.WordCounts)
        {
            var label = count.ToString();
            var width = label.Length * 16f + 20f;
            var cell = NbUI.Rect($"Count{count}", page).Place(x, 434f, width, 44f);

            var circle = NbUI.Image(cell, "Circle", NbSprites.PenEllipse(width + 10f, 46f, 2.5f), Tok.Pen);
            circle.rectTransform.sizeDelta = new Vector2(width + 10f, 46f);
            circle.rectTransform.Rotate(-2f);

            var text = NbUI.Text(cell, label, NbFont.MonoBold, 26f, Tok.Ink, TextAlignmentOptions.Center, "Number");
            text.rectTransform.Stretch();

            var hit = cell.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = cell.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            var chosen = count;
            button.onClick.AddListener(() =>
            {
                _wordCount = chosen;
                SettingsManager.WordCount = chosen;
                RefreshSettings();
            });

            _counts.Add((count, text, circle));
            x += width + 18f;
        }
    }

    private void RefreshSettings()
    {
        for (var i = 0; i < _themeBoxes.Count; i++)
            _themeBoxes[i].IsOn = RoundThemes.All[i] == _theme;

        foreach (var (count, text, circle) in _counts)
        {
            var on = count == _wordCount;
            circle.enabled = on;
            text.GetComponent<ThemedGraphic>().Token = on ? Tok.Pen : Tok.Ink;
        }
    }

    //---- middle: the players ----

    private void BuildPlayers(RectTransform page)
    {
        const float w = 412f, h = 578f;
        var card = NbUI.Card(page, "Players", 6f, new Vector2(5f, 6f)).Place(486f, 102f, w, h);

        NbUI.Text(card, "Players", NbFont.HandBold, 28f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Heading")
            .rectTransform.Place(28f, 22f, 120f, 42f);
        _playersCount = NbUI.Text(card, "", NbFont.Hand, 20f, Tok.Muted, TextAlignmentOptions.MidlineLeft, "Count");
        _playersCount.rectTransform.Place(138f, 26f, 160f, 38f);

        for (var i = 0; i < Seats; i++)
        {
            var y = 72f + i * RowHeight;
            var row = NbUI.Rect($"Seat{i + 1}", card).Place(28f, y, w - 56f, RowHeight);

            var swatch = NbUI.Swatch(row, Color.white, 44f, 20f);
            swatch.rectTransform.Place(0f, (RowHeight - 20f) / 2f, 44f, 20f).Rotate(-4f);
            var swatchTheme = ThemedGraphic.Apply(swatch, Tok.Empty);

            var name = NbUI.Text(row, "", NbFont.Hand, 24f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Name").Ellipsis();
            name.rectTransform.Place(60f, 0f, w - 56f - 60f - 90f, RowHeight);

            var status = NbUI.Text(row, "", NbFont.HandBold, 19f, Tok.Muted, TextAlignmentOptions.MidlineRight, "Status");
            status.rectTransform.Place(w - 56f - 90f, 0f, 90f, RowHeight);

            NbUI.Image(row, "Rule", null, Tok.Rule).rectTransform.Place(0f, RowHeight - 1.5f, w - 56f, 1.5f);

            _rows.Add((swatch, swatchTheme, name, status));
        }
    }

    private void RefreshPlayers()
    {
        if (_rows.Count == 0)
            return;

        var players = _data._playerList ?? new List<PlayerInfo>();
        var selfId = _client.PlayerDetails.PlayerId;
        _playersCount.text = $"{players.Count} of {Seats}";

        for (var i = 0; i < _rows.Count; i++)
        {
            var (swatch, themedSwatch, name, status) = _rows[i];

            if (i >= players.Count)
            {
                themedSwatch.enabled = true;
                themedSwatch.Token = Tok.Empty;
                name.text = "empty seat";
                name.GetComponent<ThemedGraphic>().Token = Tok.Faint;
                status.text = string.Empty;
                continue;
            }

            var player = players[i];
            var hasColor = MarkerPalette.HasColor(player.ColorEnum);
            themedSwatch.enabled = !hasColor;
            if (hasColor)
                swatch.color = MarkerPalette.ToColor(player.ColorEnum);
            else
                themedSwatch.Token = Tok.Empty;

            name.text = player.PlayerId == selfId ? $"{player.PlayerName} (you)" : player.PlayerName;
            name.GetComponent<ThemedGraphic>().Token = player.Disconnected ? Tok.Faint : Tok.Ink;
            status.text = player.Disconnected ? "away…" : string.Empty;
        }

        RefreshMarkers(players, selfId);
    }

    //---- right: pick your marker, I'm ready! ----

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

        _ready = NbUI.Button(page, "I'm ready!", NbButtonStyle.Ready, 28f, radius: 14f, name: "Ready")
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

    private void PickMarker(KnownColor color)
    {
        var players = _data._playerList ?? new List<PlayerInfo>();
        if (players.Any(x => x.ColorEnum == color))
            return;

        _client.SendColorPickRequest(color);
    }

    private void Ready()
    {
        _readyAgainAt = Time.unscaledTime + 2f;
        _ready.Interactable = false;
        //The server may not say which theme it chose (servers before this redesign); we know what we asked for.
        _data.RequestedTheme = _theme;
        _client.SendGameStart(_theme, _wordCount);
    }
}
