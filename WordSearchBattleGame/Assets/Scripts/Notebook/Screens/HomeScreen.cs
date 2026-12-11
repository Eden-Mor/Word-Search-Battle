using System.Collections.Generic;
using Assets.Scripts.API;
using Assets.Scripts.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Models;

//Home (board NotebookHome): the old Landing and Server Select in one. Name, start a room, join by code,
//and the open (public) rooms on a sticky note.
public class HomeScreen : MonoBehaviour
{
    private const float StickyRowHeight = 64f;
    private static readonly Color StickySoft = NbUI.Hex("#3E4A66");

    private GameClient _client;
    private GameDataObject _data;
    private GameApiService _api;

    private TMP_InputField _name;
    private TMP_InputField _code;
    private NbCheckbox _private;
    private TextMeshProUGUI _nameHint;
    private TextMeshProUGUI _codeHint;
    private RectTransform _rooms;
    private TextMeshProUGUI _roomsMessage;

    public static HomeScreen Create(Transform parent, GameClient client, GameDataObject data, GameApiService api)
    {
        var page = NbUI.Page(parent, "HomeScreen");
        //Built inactive, so OnEnable first runs once everything exists.
        page.gameObject.SetActive(false);
        var screen = page.gameObject.AddComponent<HomeScreen>();
        screen._client = client;
        screen._data = data;
        screen._api = api;

        BuildHoles(page);
        screen.BuildLeft(page);
        screen.BuildRooms(page);

        NbUI.IconButton(page, "Settings", NbSprites.Sliders())
            .OnClick(CanvasStateController.DisplayGameSettings)
            .Rect.Place(NbUI.PageWidth - 28f - 44f, 24f, 44f, 44f);

        data.OnServerListChanged.AddListener(screen.ShowRooms);
        page.gameObject.SetActive(true);
        return screen;
    }

    private void OnEnable()
    {
        var saved = string.IsNullOrWhiteSpace(_data._playerName) ? SettingsManager.PlayerName : _data._playerName;
        if (!string.IsNullOrWhiteSpace(saved) && !string.Equals(saved, "default", System.StringComparison.OrdinalIgnoreCase))
            _name.SetTextWithoutNotify(saved);
        _data.SetPlayerName(_name.text.Trim());

        _nameHint.gameObject.SetActive(false);
        _codeHint.gameObject.SetActive(false);
        _private.IsOn = !_data._isPublicRoom;
        RefreshRooms();
    }

    //---- left column: title, name, start, join by code ----

    //The punched holes down the left edge of the page.
    private static void BuildHoles(RectTransform page)
    {
        for (var i = 0; i < 8; i++)
        {
            var y = 60f + i * (600f - 22f) / 7f;
            NbUI.Image(page, "Hole", NbSprites.Circle(22f), Tok.Holes).rectTransform.Place(30f, y, 22f, 22f);
            NbUI.Image(page, "HoleEdge", NbSprites.CircleOutline(22f, 2f), Tok.Lift).rectTransform.Place(30f, y, 22f, 22f);
        }
    }

    private void BuildLeft(RectTransform page)
    {
        //"Word Search / Battle", turned slightly, with Battle on a stroke of yellow marker.
        var title = NbUI.Rect("Title", page).Place(120f, 48f, 520f, 152f);
        title.pivot = new Vector2(0f, 0.5f);
        title.anchoredPosition = new Vector2(120f, -(48f + 76f));
        title.Rotate(-2f);

        var line1 = NbUI.Text(title, "Word Search", NbFont.HandBold, 76f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Line1");
        line1.rectTransform.Place(0f, 0f, 520f, 76f);

        var battle = NbUI.Text(title, "Battle", NbFont.HandBold, 76f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Line2");
        var marker = NbUI.Image(title, "Marker", NbSprites.MarkerStroke(), NbButton.Yellow);
        marker.rectTransform.Place(0f, 76f + 76f * 0.45f, 220f, 76f * 0.43f);
        marker.rectTransform.pivot = new Vector2(0f, 0.5f);
        marker.rectTransform.anchoredPosition = new Vector2(0f, marker.rectTransform.anchoredPosition.y);
        var follow = marker.gameObject.AddComponent<MarkerUnderText>();
        follow.Target = battle;
        follow.LineTop = 76f;
        follow.LineHeight = 76f;
        battle.transform.SetAsLastSibling();
        battle.rectTransform.Place(8f, 76f, 512f, 76f);

        var blurb = NbUI.Text(page, "Same puzzle, everyone's pen on it at once. Circle a word before your friends do.",
                              NbFont.Sans, 18f, Tok.Soft, TextAlignmentOptions.TopLeft, "Blurb");
        blurb.enableWordWrapping = true;
        blurb.lineSpacing = 24f;
        blurb.rectTransform.Place(120f, 222f, 440f, 56f);

        //Name: a line to write on, in pen.
        NbUI.Text(page, "Name:", NbFont.Hand, 26f, Tok.Ink, TextAlignmentOptions.BottomLeft, "NameLabel")
            .rectTransform.Place(120f, 302f, 80f, 44f);
        _name = NbUI.Input(page, "Name", NbInputStyle.Underline, NbFont.Hand, 28f, Tok.Pen, "write your name here", 16);
        _name.Rect().Place(209f, 302f, 431f, 48f);
        _name.onValueChanged.AddListener(value =>
        {
            _data.SetPlayerName(value.Trim());
            if (!string.IsNullOrWhiteSpace(value))
                _nameHint.gameObject.SetActive(false);
        });
        _name.onEndEdit.AddListener(value => SettingsManager.PlayerName = value.Trim());

        _nameHint = NbUI.Text(page, "Write your name first, so friends know whose pen it is.", NbFont.Hand, 18f, Tok.Pen,
                              TextAlignmentOptions.TopLeft, "NameHint");
        _nameHint.rectTransform.Place(209f, 351f, 431f, 24f);

        NbUI.Button(page, "Start a new room", NbButtonStyle.Primary, 28f, radius: 14f)
            .OnClick(StartRoom)
            .Rect.Place(120f, 382f, 520f, 64f);

        _private = NbUI.Checkbox(page, "Private room (only people with the code can join)", 22f, 20f, "Private");
        _private.Rect().Place(120f, 460f, 520f, 30f);
        _private.OnChanged(on => _data.SetIsPublicRoom(!on));

        //Join by code: a dashed box for the four letters, and Join.
        _code = NbUI.Input(page, "RoomCode", NbInputStyle.Dashed, NbFont.MonoBold, 24f, Tok.Ink, "CODE", 4);
        _code.Rect().Place(120f, 506f, 356f, 56f);
        _code.textComponent.characterSpacing = 42f;
        ((TMP_Text)_code.placeholder).characterSpacing = 42f;
        _code.onValidateInput = (_, _, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
        _code.onSubmit.AddListener(_ => JoinByCode());
        _code.onValueChanged.AddListener(_ => _codeHint.gameObject.SetActive(false));

        NbUI.Button(page, "Join", NbButtonStyle.Secondary, 24f, radius: 12f, shadow: new Vector2(3f, 4f), name: "JoinCode")
            .OnClick(JoinByCode)
            .Rect.Place(490f, 506f, 150f, 56f);

        _codeHint = NbUI.Text(page, "Room codes have four letters.", NbFont.Hand, 18f, Tok.Pen, TextAlignmentOptions.TopLeft, "CodeHint");
        _codeHint.rectTransform.Place(120f, 568f, 520f, 24f);
    }

    private bool RequireName()
    {
        var name = _name.text.Trim();
        if (!string.IsNullOrEmpty(name))
        {
            _data.SetPlayerName(name);
            SettingsManager.PlayerName = name;
            return true;
        }

        _nameHint.gameObject.SetActive(true);
        _name.ActivateInputField();
        return false;
    }

    private void StartRoom()
    {
        if (!RequireName())
            return;

        _data.SetIsPublicRoom(!_private.IsOn);
        //A new room: its player list arrives once we are in.
        _data.ChangePlayerList(new());
        _client.CreateRoom();
    }

    private void JoinByCode()
    {
        var code = _code.text.Trim().ToUpperInvariant();
        if (code.Length != 4)
        {
            _codeHint.gameObject.SetActive(true);
            _code.ActivateInputField();
            return;
        }

        Join(code);
    }

    private void Join(string code)
    {
        if (!RequireName())
            return;

        _data.SetRoomCode(code);
        _data.ChangePlayerList(new());
        _client.JoinRoomCode();
    }

    //---- right: open rooms on a sticky note ----

    private void BuildRooms(RectTransform page)
    {
        const float w = 512f, h = 497f;
        var sticky = NbUI.Sticky(page, "OpenRooms", Tok.Sticky, 1.2f).Place(704f, 111f, w, h);

        var tape = NbUI.Tape(sticky);
        tape.rectTransform.Place(w / 2f - 60f, -16f, 120f, 30f).Rotate(-3f);

        NbUI.Text(sticky, "Open rooms", NbFont.HandBold, 34f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Heading")
            .rectTransform.Place(30f, 28f, 300f, 44f);
        NbUI.IconButton(sticky, "Refresh", NbSprites.Refresh(), 44f, onSticky: true)
            .OnClick(RefreshRooms)
            .Rect.Place(w - 30f - 44f, 28f, 44f, 44f);

        //A scrolling list, five rows tall.
        var viewport = NbUI.Rect("Rooms", sticky).Place(30f, 86f, w - 60f, h - 86f - 30f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        _rooms = NbUI.Rect("List", viewport);
        _rooms.anchorMin = new Vector2(0f, 1f);
        _rooms.anchorMax = new Vector2(1f, 1f);
        _rooms.pivot = new Vector2(0.5f, 1f);
        _rooms.sizeDelta = Vector2.zero;
        var column = NbUI.Column(_rooms, 14f);
        column.childForceExpandHeight = false;
        _rooms.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.content = _rooms;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        _roomsMessage = NbUI.Text(viewport, "", NbFont.Hand, 22f, StickySoft, TextAlignmentOptions.Center, "Message");
        _roomsMessage.rectTransform.Stretch(0f, 40f, 0f, 160f);
        _roomsMessage.enableWordWrapping = true;
    }

    private void RefreshRooms()
    {
        ClearRooms();
        _roomsMessage.text = "Looking for rooms…";
        _roomsMessage.gameObject.SetActive(true);
        _api.PopulatePublicServerList();
    }

    private void ClearRooms()
    {
        foreach (Transform child in _rooms)
            Destroy(child.gameObject);
    }

    private void ShowRooms(bool resultOk)
    {
        if (this == null)
            return;

        ClearRooms();
        var rooms = _data.ServerList ?? new List<PublicGameInfo>();

        _roomsMessage.gameObject.SetActive(!resultOk || rooms.Count == 0);
        _roomsMessage.text = resultOk
            ? "No open rooms right now.\nStart one, and friends can join from here."
            : "Couldn't reach the server.\nTry the refresh button.";

        foreach (var room in rooms)
            AddRoomRow(room);
    }

    private void AddRoomRow(PublicGameInfo room)
    {
        var row = NbUI.Rect(room.RoomCode, _rooms).Layout(preferredHeight: StickyRowHeight + 1f);

        NbUI.Image(row, "Rule", null, Tok.StickyRule).rectTransform.Place(0f, StickyRowHeight, 452f, 1f);

        var code = NbUI.Text(row, room.RoomCode, NbFont.MonoBold, 22f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Code");
        code.characterSpacing = 18f;
        code.rectTransform.Place(0f, 0f, 110f, StickyRowHeight);

        //The host's theme and word count over who is in the room. Servers without room settings send no word count:
        //then only the names.
        var names = room.PlayerNames == null ? string.Empty : string.Join(", ", room.PlayerNames);
        var hasSettings = room.WordCount > 0;
        var players = NbUI.Text(row, names, NbFont.Hand, hasSettings ? 16f : 20f, StickySoft, TextAlignmentOptions.MidlineLeft, "Players").Ellipsis();
        players.rectTransform.Place(124f, hasSettings ? 30f : 0f, 120f, hasSettings ? 28f : StickyRowHeight);

        if (hasSettings)
        {
            var theme = string.IsNullOrEmpty(room.Theme) ? "Any theme" : RoundThemes.Display(room.Theme);
            NbUI.Text(row, $"{theme} · {room.WordCount} words", NbFont.HandBold, 18f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Settings")
                .ShrinkToFit(12f).rectTransform.Place(124f, 6f, 124f, 28f);
        }

        NbUI.Text(row, $"{room.PlayerCount} of {room.MaxPlayers}", NbFont.Hand, 20f, StickySoft, TextAlignmentOptions.MidlineLeft, "Count")
            .rectTransform.Place(258f, 0f, 90f, StickyRowHeight);

        var full = room.PlayerCount >= room.MaxPlayers;
        var join = NbUI.Button(row, full ? "Full" : "Join", NbButtonStyle.OnSticky, 18f, radius: 10f, name: "Join");
        join.Rect.Place(362f, 10f, 90f, 44f);
        join.Interactable = !full;
        var roomCode = room.RoomCode;
        join.OnClick(() => Join(roomCode));
    }
}
