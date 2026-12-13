using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Models;

//Results (board NotebookResults), shown over the Game canvas state when a round ends: the winner circled in pen,
//a bar per player (72 px a word), the words each player found, round notes on a sticky, and what to do next.
public class ResultsScreen : MonoBehaviour
{
    public static ResultsScreen Instance { get; private set; }

    private const float Left = 120f;
    private const float LeftWidth = 640f;
    private const float Right = 816f;
    private const float RightWidth = 400f;
    private const float NameWidth = 150f;
    //Characters of the words line that fit in one line (474 px of 14 px mono, about 8.9 px each), and its line height.
    private const int WordsPerLine = 52;
    private const float WordsLineHeight = 20f;
    private const float PerWord = 72f;
    //The heading line: 84 pt, the circle's padding either side of the circled text, the gap before "wins!", and room for
    //the circle's tilt. The circled text and "wins!" shrink together to fit the left column.
    private const float HeadingSize = 84f;
    private const int CirclePadding = 22;
    private const float HeadingSpacing = 18f;
    private const float HeadingSlack = 8f;
    //Tied names are circled down to this size; a tie any longer (long names, three or more players) is circled as
    //"Tie!" with who tied wrapped beside it (two lines at 28 pt, down to four at 14 pt for ten 16-character names).
    private const float MinTieSize = 52f;
    private const float TiedNamesSize = 30f;
    private const float TiedNamesMinSize = 14f;
    //The longest list of names the round notes give for a tie for second; a longer one is given as a count.
    private const int SecondNamesLength = 32;

    private GameClient _client;
    private GameDataObject _data;

    private TextMeshProUGUI _subtitle;
    private TextMeshProUGUI _winner;
    private TextMeshProUGUI _wins;
    private TextMeshProUGUI _tiedNames;
    private LayoutElement _tiedNamesLayout;
    //What the heading says, fitted a frame late (TMP cannot measure before it is awake): the circled text, the word after
    //it, and who tied (null without a tie).
    private string _circled = string.Empty;
    private string _tail = string.Empty;
    private List<string> _tied;
    private bool _headingDirty;
    private RectTransform _rows;
    private RectTransform _notes;
    private TextMeshProUGUI _notesText;
    private NbButton _newPage;
    private NbButton _backToLobby;
    //Under the buttons: how many are ready (for the host), or who the others wait for.
    private TextMeshProUGUI _nextNote;

    public static ResultsScreen Create(Transform parent, GameClient client, GameDataObject data)
    {
        var page = NbUI.Page(parent, "ResultsScreen");
        page.gameObject.SetActive(false);
        var screen = page.gameObject.AddComponent<ResultsScreen>();
        screen._client = client;
        screen._data = data;

        screen.BuildLeft(page);
        screen.BuildRight(page);

        data.RoundStarted += screen.Hide;
        data.RoomSettingsChanged += screen.RefreshNewPage;
        data.OnPlayerListChanged.AddListener((_, _) => screen.RefreshNewPage());
        Instance = screen;
        return screen;
    }

    //---- left: who won, and a bar per player ----

    private void BuildLeft(RectTransform page)
    {
        _subtitle = NbUI.Text(page, "", NbFont.Hand, 22f, Tok.Muted, TextAlignmentOptions.MidlineLeft, "Subtitle");
        _subtitle.rectTransform.Place(Left, 48f, LeftWidth, 30f);

        //"<name> wins!": the name circled in pen. A row, so the circle follows the name's width.
        var heading = NbUI.Rect("Heading", page).Place(Left, 98f, LeftWidth, 92f);
        var row = NbUI.Row(heading, HeadingSpacing);
        row.childControlHeight = true;
        row.childForceExpandHeight = true;

        var holder = NbUI.Rect("Winner", heading);
        var holderRow = NbUI.Row(holder, 0f, TextAnchor.MiddleCenter);
        holderRow.padding = new RectOffset(CirclePadding, CirclePadding, 0, 0);
        holderRow.childForceExpandHeight = true;
        holder.Rotate(-3f);

        var circle = NbUI.Image(holder, "PenCircle", NbSprites.PenEllipse(320f, 92f, 3f), Tok.Pen);
        circle.rectTransform.Stretch(0f, 0f, 0f, 0f);
        circle.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        circle.gameObject.AddComponent<PenEllipseFit>().Thickness = 3f;

        _winner = NbUI.Text(holder, "", NbFont.HandBold, HeadingSize, Tok.Ink, TextAlignmentOptions.Center, "Name");
        _wins = NbUI.Text(heading, "wins!", NbFont.HandBold, HeadingSize, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Wins");

        //Beside a circled "Tie!": who tied, wrapped and shrunk to the heading's height (its width is set when fitted).
        _tiedNames = NbUI.Text(heading, "", NbFont.HandBold, TiedNamesSize, Tok.Ink, TextAlignmentOptions.Left, "TiedNames");
        _tiedNames.enableWordWrapping = true;
        _tiedNames.ShrinkToFit(TiedNamesMinSize).Ellipsis();
        _tiedNamesLayout = _tiedNames.gameObject.AddComponent<LayoutElement>();
        _tiedNames.gameObject.SetActive(false);

        _rows = NbUI.Rect("Players", page).Place(Left, 220f, LeftWidth, 470f);
    }

    //---- right: round notes and what next ----

    private void BuildRight(RectTransform page)
    {
        const float notesHeight = 196f, noteHeight = 30f, top = (NbUI.PageHeight - (notesHeight + 28f + 68f + 16f + 52f + 12f + noteHeight)) / 2f;

        _notes = NbUI.Sticky(page, "RoundNotes", Tok.Sticky, 1.5f).Place(Right, top, RightWidth, notesHeight);
        NbUI.Text(_notes, "Round notes", NbFont.HandBold, 28f, NbUI.OnMarker, TextAlignmentOptions.TopLeft, "Heading")
            .rectTransform.Place(28f, 22f, RightWidth - 56f, 38f);
        _notesText = NbUI.Text(_notes, "", NbFont.Hand, 21f, NbUI.OnMarker, TextAlignmentOptions.TopLeft, "Notes");
        _notesText.enableWordWrapping = true;
        _notesText.lineSpacing = 6f;
        //Long names can still make the notes too long for the sticky at 15 pt: cut them off on it, not over the buttons.
        _notesText.ShrinkToFit(15f).Ellipsis().rectTransform.Place(28f, 66f, RightWidth - 56f, notesHeight - 66f - 18f);

        var y = top + notesHeight + 28f;
        _newPage = NbUI.Button(page, "New page, same friends", NbButtonStyle.Primary, 30f, radius: 14f)
            .OnClick(NewPage);
        _newPage.Rect.Place(Right, y, RightWidth, 68f);

        y += 68f + 16f;
        var half = (RightWidth - 12f) / 2f;
        _backToLobby = NbUI.Button(page, "Back to lobby", NbButtonStyle.Secondary, 20f, radius: 12f, shadow: Vector2.zero)
            .OnClick(BackToLobby);
        _backToLobby.Rect.Place(Right, y, half, 52f);
        NbUI.Button(page, "Leave", NbButtonStyle.Secondary, 20f, radius: 12f, shadow: Vector2.zero)
            .OnClick(() => _client.Disconnect())
            .Rect.Place(Right + half + 12f, y, half, 52f);

        y += 52f + 12f;
        _nextNote = NbUI.Text(page, "", NbFont.Hand, 20f, Tok.Muted, TextAlignmentOptions.Center, "NextNote")
            .ShrinkToFit(14f).Ellipsis();
        _nextNote.rectTransform.Place(Right, y, RightWidth, noteHeight);
    }

    private void OnEnable()
        => RefreshNewPage();

    //Only the host starts the next round, and sees how many are ready for it. The others say they are ready for
    //another, and are told who they are waiting for.
    private void RefreshNewPage()
    {
        if (_newPage == null)
            return;

        var selfId = _client.PlayerDetails.PlayerId;
        if (_data.CanStart(selfId))
        {
            var (ready, others) = _data.ReadyCount();
            _newPage.Label.text = "New page, same friends";
            _backToLobby.Label.text = "Back to lobby";
            _nextNote.text = others == 0 ? string.Empty
                           : ready == others ? "Everyone's ready for another."
                           : $"{ready} of {others} ready for another.";
        }
        else
        {
            _newPage.Label.text = _data.IsPlayerReady(selfId) ? "Ready! (tap to undo)" : "I'm ready for another";
            _backToLobby.Label.text = "Wait in the lobby";
            _nextNote.text = $"Waiting for {_data.HostName() ?? "the host"} to start.";
        }
    }

    private void NewPage()
    {
        //Anyone but the host says they are ready (or no longer). It shows once the server sends it back.
        var selfId = _client.PlayerDetails.PlayerId;
        if (!_data.CanStart(selfId))
        {
            _client.SendReady(!_data.IsPlayerReady(selfId));
            return;
        }

        //With the room settings the host chose in the lobby.
        _data.RequestedTheme = _data.HasRoomSettings ? _data.RoomSettings.Theme : string.Empty;
        _client.SendGameStart();
    }

    //The host takes everyone back to the lobby: the server sends them all there (an older server does not, and the
    //host goes alone). Anyone else goes alone, to change their marker or say they are ready; the host's next round
    //still brings them in.
    private void BackToLobby()
    {
        if (_data.CanStart(_client.PlayerDetails.PlayerId))
            _client.SendBackToLobby();

        Hide();
        CanvasStateController.DisplayRoomSetup();
    }

    //---- showing a result ----

    //Returns whether this player won (or shares the win).
    public bool Show(EndData result)
    {
        var players = (result.PlayerResultList ?? new List<PlayerResultInfo>())
                      .OrderByDescending(x => x.WordsCorrect).ToList();
        var winners = result.WinnerNames ?? new List<string>();
        var winnerIds = result.WinnerIds ?? new List<int>();
        var isTie = result.IsTie;

        //Servers before the winner fields: the most words wins.
        if (winnerIds.Count == 0 && players.Count > 0)
        {
            var best = players[0].WordsCorrect;
            var top = players.Where(x => x.WordsCorrect == best).ToList();
            winnerIds = top.Select(x => x.PlayerId).ToList();
            winners = top.Select(x => x.PlayerName).ToList();
            isTie = top.Count > 1;
        }
        var found = _data.FoundWords;
        var total = _data._wordList?.Count ?? 0;

        var theme = string.IsNullOrEmpty(_data.RoundTheme) ? "This round" : RoundThemes.Display(_data.RoundTheme);
        var foundCount = _data.FoundWordCount;
        _subtitle.text = foundCount >= total && total > 0 ? $"{theme} · every word found" : $"{theme} · {foundCount} of {total} words found";
        if (result.TieBreaker)
            _subtitle.text += " · tie breaker";

        var selfWon = winnerIds.Contains(_client.PlayerDetails.PlayerId);
        if (isTie)
            SetHeading(JoinNames(winners), "tie!", winners);
        else if (selfWon)
            SetHeading("You", "win!");
        else
            SetHeading(winners.FirstOrDefault() ?? "Nobody", "wins!");

        BuildRows(players, found);
        _notesText.text = Notes(players, found);
        if (result.TieBreaker)
            _notesText.text = TieBreakerNote(result, players, found) + "\n" + _notesText.text;

        BattleScreen.Instance?.gameObject.SetActive(false);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        return selfWon;
    }

    private void SetHeading(string circled, string tail, List<string> tied = null)
    {
        _circled = circled;
        _tail = tail;
        _tied = tied;
        _winner.text = circled;
        _wins.text = tail;
        _headingDirty = true;
    }

    private void LateUpdate()
    {
        if (!_headingDirty)
            return;

        _headingDirty = false;
        FitHeading();
    }

    //Shrinks the circled text and the word after it together until the line fits the left column. A tie that would
    //shrink below MinTieSize is circled as "Tie!" at full size, with who tied wrapped beside it instead.
    private void FitHeading()
    {
        var room = LeftWidth - 2f * CirclePadding - HeadingSpacing - HeadingSlack;
        _winner.fontSize = _wins.fontSize = HeadingSize;
        var width = _winner.GetPreferredValues(_circled).x + _wins.GetPreferredValues(_tail).x;
        var size = width > room ? HeadingSize * room / width : HeadingSize;

        var beside = _tied != null && size < MinTieSize;
        _wins.gameObject.SetActive(!beside);
        _tiedNames.gameObject.SetActive(beside);
        if (!beside)
        {
            _winner.text = _circled;
            _wins.text = _tail;
            _winner.fontSize = _wins.fontSize = size;
            return;
        }

        _winner.text = "Tie!";
        var circle = _winner.GetPreferredValues(_winner.text).x + 2f * CirclePadding;
        _tiedNamesLayout.minWidth = _tiedNamesLayout.preferredWidth = LeftWidth - circle - HeadingSpacing - HeadingSlack;
        _tiedNames.text = $"{JoinNames(_tied)} share the win";
    }

    public void Hide()
    {
        gameObject.SetActive(false);
        if (BattleScreen.Instance != null)
            BattleScreen.Instance.gameObject.SetActive(true);
    }

    private void BuildRows(List<PlayerResultInfo> players, List<FoundWord> found)
    {
        foreach (Transform child in _rows)
            Destroy(child.gameObject);

        //72 px a word, as on the board, unless the longest bar would not fit.
        var most = Mathf.Max(1, players.Count == 0 ? 1 : players.Max(x => x.WordsCorrect));
        var perWord = Mathf.Min(PerWord, (LeftWidth - NameWidth - 16f - 60f) / most);
        var rowHeight = players.Count > 4 ? 62f : 72f;
        var y = 0f;

        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            var words = string.Join(" · ", found.Where(w => w.PlayerId == player.PlayerId).Select(w => w.Word));
            //A long list wraps onto a second line, as on the board (measured from the mono font's fixed advance).
            var lines = words.Length > WordsPerLine ? 2 : 1;
            var height = rowHeight + (lines - 1) * WordsLineHeight;
            var row = NbUI.Rect(player.PlayerName ?? "Player", _rows).Place(0f, y, LeftWidth, height);
            y += height;

            NbUI.Text(row, player.PlayerName, NbFont.HandBold, 26f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Name")
                .ShrinkToFit(16f).rectTransform.Place(0f, 0f, NameWidth, 34f);

            var barWidth = Mathf.Max(6f, player.WordsCorrect * perWord);
            NbUI.Image(row, "Bar", NbSprites.RoundedCorners(4f, 10f, 6f, 12f), MarkerPalette.ToColor(player.ColorEnum))
                .rectTransform.Place(NameWidth + 16f, 2f, barWidth, 30f).Rotate(-0.6f);

            NbUI.Text(row, player.WordsCorrect.ToString(), NbFont.HandBold, 30f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Count")
                .rectTransform.Place(NameWidth + 16f + barWidth + 16f, 0f, 60f, 34f);

            var list = NbUI.Text(row, words, NbFont.Mono, 14f, Tok.Soft, TextAlignmentOptions.TopLeft, "Words");
            list.characterSpacing = 3.5f;
            list.Ellipsis();
            list.enableWordWrapping = lines > 1;
            list.rectTransform.Place(NameWidth + 16f, 40f, LeftWidth - NameWidth - 16f, lines * WordsLineHeight);
        }
    }

    //Longest find, first find, and a tie for second place, worked out from the finds this client saw.
    private static string Notes(List<PlayerResultInfo> players, List<FoundWord> found)
    {
        var lines = new List<string>();
        if (found.Count > 0)
        {
            var longest = found.OrderByDescending(w => w.Word.Length).First();
            lines.Add($"Longest find: {longest.Word} ({longest.PlayerName})");
            var first = found[0];
            lines.Add($"First find: {first.Word} ({first.PlayerName})");
        }
        else
        {
            lines.Add("No words found this round.");
        }

        var counts = players.Select(x => x.WordsCorrect).Distinct().OrderByDescending(x => x).ToList();
        if (counts.Count > 1)
        {
            var second = players.Where(x => x.WordsCorrect == counts[1]).Select(x => x.PlayerName).ToList();
            if (second.Count > 1)
            {
                //Named while that fits a line of the sticky at its smallest size; counted when the names are too long.
                var names = JoinNames(second);
                lines.Add(names.Length <= SecondNamesLength ? $"{names} tied for second." : $"{second.Count} players tied for second.");
            }
        }

        return string.Join("\n", lines);
    }

    //Who broke the tie, and with which word: found first, the last tied player left, or nobody in time.
    private static string TieBreakerNote(EndData result, List<PlayerResultInfo> players, List<FoundWord> found)
    {
        var word = string.IsNullOrEmpty(result.TieBreakerWord) ? "the hidden word" : result.TieBreakerWord;
        var winner = players.FirstOrDefault(x => x.PlayerId == result.TieBreakerWinnerId);
        if (result.TieBreakerWinnerId < 0 || string.IsNullOrEmpty(winner.PlayerName))
            return $"Tie breaker: nobody found {word}.";

        return found.Exists(w => w.Word == result.TieBreakerWord)
            ? $"Tie breaker: {winner.PlayerName} found {word} first."
            : $"Tie breaker: {winner.PlayerName} was the last one in it. The word was {word}.";
    }

    private static string JoinNames(List<string> names)
        => names.Count <= 1
            ? names.FirstOrDefault() ?? string.Empty
            : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
}

//Redraws a pen ellipse at the exact size of its rect, so the line keeps its thickness (it cannot be 9-sliced).
public class PenEllipseFit : MonoBehaviour
{
    public float Thickness = 3f;

    private Vector2 _drawn;

    private void LateUpdate()
    {
        var size = ((RectTransform)transform).rect.size;
        size = new Vector2(Mathf.Round(size.x), Mathf.Round(size.y));
        if (size == _drawn || size.x < 8f || size.y < 8f)
            return;

        _drawn = size;
        GetComponent<Image>().sprite = NbSprites.PenEllipse(size.x, size.y, Thickness);
    }
}
