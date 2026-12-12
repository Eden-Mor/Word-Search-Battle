using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Models;

//Battle (board NotebookBattle), in the Game canvas state: the letter board on a card, the round's theme and progress,
//the word list (found words on the finder's marker, struck through, with their name) and the tally of finds.
//Also the 3-2-1 before results (board NotebookStates): a circled number over the dimmed board, and the time left
//when the host set a time limit. The same circle counts 3-2-1-Go when a round is dealt, over a blank board: the
//letters appear and unlock on Go, when the server starts taking words, so nobody gets a head start.
public class BattleScreen : MonoBehaviour
{
    public static BattleScreen Instance { get; private set; }

    private const float BoardSize = 616f;
    private const float BoardInset = 20f;
    private const float Right = 780f;
    private const float RightWidth = 452f;
    private const float WordRow = 42f;
    private const float WordColumn = 192f;
    private const float WordGap = 24f;
    private const float TallyRow = 44f;
    private const float NumberSize = 150f;
    private const float GoSize = 112f;
    //How long "Go!" stays up after the board unlocks.
    private const float GoSeconds = 0.6f;

    private GameClient _client;
    private GameDataObject _data;

    private TextMeshProUGUI _title;
    private TextMeshProUGUI _progress;
    private TextMeshProUGUI _timer;
    private int _timerShown = -1;
    private RectTransform _wordCard;
    private RectTransform _words;
    private RectTransform _tally;

    private CanvasGroup _letters;
    private RectTransform _countdown;
    private CanvasGroup _countdownGroup;
    private TextMeshProUGUI _countdownMessage;
    private TextMeshProUGUI _countdownNumber;
    private float _countdownEnd = -1f;

    //The 3-2-1 covers the board for the last OverlaySeconds of the ending. Before that (the server gives the last
    //word a longer ending) the board stays at full strength, so everyone sees the last stroke land.
    private const float OverlaySeconds = 3f;
    //While the round ends after the last word: that word circled in pen on the list, and who found it under the board.
    private Image _lastWordCircle;
    private TextMeshProUGUI _lastWordNote;
    private string _lastWord;
    //The start countdown is up; _startShown is the number on it, and _goUntil when "Go!" comes down (-1 before Go).
    private bool _startCountdown;
    private int _startShown = -1;
    private float _goUntil = -1f;

    public static BattleScreen Create(Transform parent, GameClient client, GameDataObject data)
    {
        var page = NbUI.Page(parent, "BattleScreen");
        //Built inactive, so OnEnable first runs once everything exists.
        page.gameObject.SetActive(false);
        var screen = page.gameObject.AddComponent<BattleScreen>();
        screen._client = client;
        screen._data = data;

        screen.BuildBoard(page, parent.Find("Word Grid"));
        screen.BuildHeader(page);

        screen._wordCard = NbUI.Card(page, "Words", 6f, Vector2.zero);
        screen._words = NbUI.Rect("List", screen._wordCard);
        screen._words.Stretch();
        screen._tally = NbUI.Rect("Tally", page);
        screen.BuildLastWord(page);

        data.RoundStarted += screen.OnRoundStarted;
        data.WordFound += _ => screen.Refresh();
        data.OnPlayerListChanged.AddListener((_, _) => screen.Refresh());
        data.RoomCodeChanged.AddListener(_ => screen.Refresh());
        ThemeListener.Add(page.gameObject, screen.Refresh);

        Instance = screen;
        page.gameObject.SetActive(true);
        return screen;
    }

    private void OnEnable()
        => Refresh();

    private void Update()
    {
        UpdateTimer();
        UpdateStartCountdown();

        if (_countdownEnd < 0f)
            return;

        UpdateLastWordCircle();
        var remaining = _countdownEnd - Time.unscaledTime;
        if (!_countdown.gameObject.activeSelf && remaining <= OverlaySeconds)
            ShowCountdownOverlay();

        //Holds at 1 until the results arrive.
        var left = Mathf.Max(1, Mathf.CeilToInt(remaining));
        _countdownNumber.text = left.ToString();
    }

    private void OnRoundStarted()
    {
        HideCountdown();
        _timerShown = -1;
        //Also when we join or rejoin during the countdown: it shows what is left of it.
        if (_data.IsCountingIn)
            ShowStartCountdown();
        Refresh();
    }

    //"2:34 left", in pen for the last 30 seconds. Hidden when the round has no time limit.
    private void UpdateTimer()
    {
        if (_timer == null)
            return;

        var endsAt = _data.RoundEndsAt;
        if (endsAt < 0f)
        {
            if (_timer.gameObject.activeSelf)
                _timer.gameObject.SetActive(false);
            return;
        }

        //The whole limit while the start countdown runs: it counts from when play begins.
        var left = Mathf.Max(0, Mathf.CeilToInt(endsAt - Mathf.Max(Time.unscaledTime, _data.RoundStartsAt)));
        if (left == _timerShown && _timer.gameObject.activeSelf)
            return;

        _timerShown = left;
        _timer.gameObject.SetActive(true);
        _timer.text = $"{left / 60}:{left % 60:00} left";
        _timer.GetComponent<ThemedGraphic>().Token = left <= 30 ? Tok.Pen : Tok.Ink;
    }

    //---- the board: the scene's Word Grid (letters, strokes, pen loop) on a card ----

    private void BuildBoard(RectTransform page, Transform wordGrid)
    {
        var card = NbUI.Card(page, "Board", 6f, new Vector2(6f, 7f)).Place(120f, 32f, BoardSize, BoardSize);
        var inner = NbUI.Rect("Inner", card);
        inner.Stretch(BoardInset, BoardInset, BoardInset, BoardInset);

        if (wordGrid != null)
        {
            var grid = (RectTransform)wordGrid;
            grid.SetParent(inner, false);
            grid.localRotation = Quaternion.identity;
            grid.localScale = Vector3.one;
            grid.Stretch();
            foreach (RectTransform child in grid)
                child.Stretch();

            _letters = grid.TryGetComponent<CanvasGroup>(out var group) ? group : grid.gameObject.AddComponent<CanvasGroup>();
        }

        //The countdown: over the board, which shows through at 30%.
        _countdown = NbUI.Rect("Countdown", card);
        _countdown.Stretch();
        _countdownGroup = _countdown.gameObject.AddComponent<CanvasGroup>();

        const float messageHeight = 44f, circleW = 210f, circleH = 190f, gap = 6f;
        var top = (BoardSize - (messageHeight + gap + circleH)) / 2f;

        NbUI.Image(_countdown, "MessagePaper", NbSprites.Rounded(4f), Tok.Card).rectTransform
            .Place((BoardSize - 440f) / 2f, top, 440f, messageHeight);
        _countdownMessage = NbUI.Text(_countdown, "Last word found! Results in…", NbFont.HandBold, 30f, Tok.Ink, TextAlignmentOptions.Center, "Message");
        _countdownMessage.rectTransform.Place(0f, top, BoardSize, messageHeight);

        var circleTop = top + messageHeight + gap;
        var paper = NbUI.Image(_countdown, "CirclePaper", NbSprites.Circle(190f), Tok.Card);
        paper.rectTransform.Place((BoardSize - circleW) / 2f, circleTop, circleW, circleH).Rotate(-4f);
        var circle = NbUI.PenCircle(_countdown, circleW, circleH, 4f, -4f);
        circle.rectTransform.Place((BoardSize - circleW) / 2f, circleTop, circleW, circleH).Rotate(-4f);
        _countdownNumber = NbUI.Text(_countdown, "3", NbFont.HandBold, NumberSize, Tok.Pen, TextAlignmentOptions.Center, "Number");
        _countdownNumber.rectTransform.Place((BoardSize - circleW) / 2f, circleTop + 8f, circleW, circleH);

        _countdown.gameObject.SetActive(false);
    }

    //timeUp: the round ran out of time, rather than the last word being found.
    public void ShowCountdown(int seconds, bool timeUp = false)
    {
        _startCountdown = false;
        _countdownGroup.blocksRaycasts = true;
        _countdownNumber.fontSize = NumberSize;
        _countdownMessage.text = timeUp ? "Time's up! Results in…" : "Last word found! Results in…";
        _countdownEnd = Time.unscaledTime + Mathf.Max(1, seconds);
        _countdownNumber.text = Mathf.Max(1, seconds).ToString();
        if (!timeUp)
            ShowLastWord();
        //A longer ending keeps the board clear at first: Update brings the 3-2-1 up when OverlaySeconds are left.
        if (seconds <= OverlaySeconds)
            ShowCountdownOverlay();
    }

    //The circled number over the board, which shows through at 30%.
    private void ShowCountdownOverlay()
    {
        _countdown.gameObject.SetActive(true);
        if (_letters != null)
            _letters.alpha = 0.3f;
    }

    public void HideCountdown()
    {
        _countdownEnd = -1f;
        _startCountdown = false;
        _goUntil = -1f;
        if (_countdown != null)
        {
            _countdown.gameObject.SetActive(false);
            _countdownGroup.blocksRaycasts = true;
            _countdownNumber.fontSize = NumberSize;
        }
        LockLetters(false);

        _lastWord = null;
        if (_lastWordCircle != null)
            _lastWordCircle.gameObject.SetActive(false);
        if (_lastWordNote != null)
            _lastWordNote.gameObject.SetActive(false);
    }

    //---- the last word, while the round ends: circled on the list, and who found it under the board ----

    private void BuildLastWord(RectTransform page)
    {
        //Over the word list's entries (a later sibling of the list), placed on the word's entry by UpdateLastWordCircle.
        _lastWordCircle = NbUI.PenCircle(_wordCard, WordColumn + 18f, 54f, 3f, -2f);
        _lastWordCircle.gameObject.SetActive(false);

        //In the strip between the board card (top 32) and the bottom of the page.
        _lastWordNote = NbUI.Text(page, "", NbFont.HandBold, 28f, Tok.Pen, TextAlignmentOptions.Center, "LastWord");
        _lastWordNote.ShrinkToFit(18f).rectTransform.Place(120f, 32f + BoardSize + 14f, BoardSize, 40f).Rotate(-1f);
        _lastWordNote.gameObject.SetActive(false);
    }

    //The word whose find ended the round is the newest one when the ending arrives.
    private void ShowLastWord()
    {
        var found = _data.FoundWords;
        if (found.Count == 0)
            return;

        var last = found[found.Count - 1];
        _lastWord = last.Word;
        _lastWordNote.text = string.IsNullOrEmpty(last.PlayerName)
            ? $"{last.Word} was the last word!"
            : $"{last.PlayerName} found the last word: {last.Word}!";
        _lastWordNote.gameObject.SetActive(true);
        UpdateLastWordCircle();
    }

    //Keeps the circle on the word's entry, which moves when the list is redrawn (e.g. a player leaves).
    private void UpdateLastWordCircle()
    {
        if (_lastWordCircle == null)
            return;

        var entry = string.IsNullOrEmpty(_lastWord) ? null : _words.Find(_lastWord) as RectTransform;
        _lastWordCircle.gameObject.SetActive(entry != null);
        if (entry == null)
            return;

        var rect = _lastWordCircle.rectTransform;
        rect.anchorMin = entry.anchorMin;
        rect.anchorMax = entry.anchorMax;
        rect.anchoredPosition = entry.anchoredPosition;
    }

    //The letters are hidden as well as locked while the start countdown runs, so nobody can look for words early.
    private void LockLetters(bool locked)
    {
        if (_letters == null)
            return;

        _letters.alpha = locked ? 0f : 1f;
        _letters.blocksRaycasts = !locked;
    }

    private void ShowStartCountdown()
    {
        _countdownEnd = -1f;
        _startCountdown = true;
        _startShown = -1;
        _goUntil = -1f;
        _countdownMessage.text = "Pens ready…";
        _countdownNumber.fontSize = NumberSize;
        _countdownGroup.blocksRaycasts = true;
        _countdown.gameObject.SetActive(true);
        LockLetters(true);
        UpdateStartCountdown();
    }

    //3, 2, 1 with a tick each, then "Go!" as the board unlocks, which stays up a moment without blocking the board.
    private void UpdateStartCountdown()
    {
        if (!_startCountdown)
            return;

        var left = Mathf.CeilToInt(_data.RoundStartsAt - Time.unscaledTime);
        if (left > 0)
        {
            if (left == _startShown)
                return;

            _startShown = left;
            _countdownNumber.text = left.ToString();
            SoundCues.PlayCountdownTick();
            return;
        }

        if (_goUntil < 0f)
        {
            _goUntil = Time.unscaledTime + GoSeconds;
            _countdownMessage.text = "Find the words!";
            _countdownNumber.text = "Go!";
            _countdownNumber.fontSize = GoSize;
            _countdownGroup.blocksRaycasts = false;
            LockLetters(false);
            SoundCues.PlayCountdownGo();
            return;
        }

        if (Time.unscaledTime >= _goUntil)
            HideCountdown();
    }

    //---- header: theme, progress, Leave ----

    private void BuildHeader(RectTransform page)
    {
        _title = NbUI.Text(page, "", NbFont.HandBold, 46f, Tok.Ink, TextAlignmentOptions.TopLeft, "Theme");
        _title.ShrinkToFit(28f).rectTransform.Place(Right, 32f, RightWidth - 108f, 50f);

        _progress = NbUI.Text(page, "", NbFont.Hand, 20f, Tok.Muted, TextAlignmentOptions.TopLeft, "Progress");
        _progress.rectTransform.Place(Right, 86f, RightWidth - 130f, 28f);

        //Under Leave, when the host set a time limit.
        _timer = NbUI.Text(page, "", NbFont.HandBold, 22f, Tok.Ink, TextAlignmentOptions.TopRight, "Timer");
        _timer.rectTransform.Place(Right + RightWidth - 124f, 84f, 124f, 30f);
        _timer.gameObject.SetActive(false);

        NbUI.Button(page, "Leave", NbButtonStyle.Secondary, 18f, radius: 10f, shadow: Vector2.zero)
            .OnClick(() => _client.Disconnect())
            .Rect.Place(Right + RightWidth - 92f, 32f, 92f, 44f);
    }

    //---- everything that follows the round's data ----

    private void Refresh()
    {
        if (_title == null)
            return;

        var words = _data._wordList ?? new List<string>();
        var found = _data.FoundWords;

        _title.text = string.IsNullOrEmpty(_data.RoundTheme) ? "Find the words" : RoundThemes.Display(_data.RoundTheme);
        var room = string.IsNullOrEmpty(_data._roomCode) ? string.Empty : $" · room {_data._roomCode}";
        _progress.text = $"{found.Count} of {words.Count} found{room}";

        var listBottom = BuildWords(words, found);
        BuildTally(listBottom + 18f, found);
    }

    //Two columns of words; a found word is struck through on the finder's marker, with their name after it.
    private float BuildWords(List<string> words, List<FoundWord> found)
    {
        foreach (Transform child in _words)
            Destroy(child.gameObject);

        var rows = Mathf.Max(1, Mathf.CeilToInt(words.Count / 2f));
        var height = rows * WordRow + 28f;
        _wordCard.Place(Right, 132f, RightWidth, height);

        for (var i = 0; i < words.Count; i++)
        {
            var column = i / rows;
            var row = i % rows;
            var entry = NbUI.Rect(words[i], _words).Place(22f + column * (WordColumn + WordGap), 14f + row * WordRow, WordColumn, WordRow);
            NbUI.Image(entry, "Rule", null, Tok.Rule).rectTransform.Place(0f, WordRow - 1.5f, WordColumn, 1.5f);

            var finder = found.FirstOrDefault(x => x.Word == words[i]);
            var isFound = !string.IsNullOrEmpty(finder.Word);

            Image mark = null;
            if (isFound)
            {
                mark = NbUI.Image(entry, "Mark", null, MarkerPalette.ToColor(finder.Color));
                mark.rectTransform.Place(0f, 0f, 100f, WordRow);
                mark.rectTransform.pivot = new Vector2(0f, 0.5f);
                mark.rectTransform.anchoredPosition = new Vector2(0f, mark.rectTransform.anchoredPosition.y);
            }

            var text = isFound
                ? NbUI.Text(entry, words[i], NbFont.MonoBold, 15f, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Word")
                : NbUI.Text(entry, words[i], NbFont.MonoBold, 15f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Word");
            text.characterSpacing = 6.5f;
            text.rectTransform.Place(4f, 0f, WordColumn - 4f, WordRow);
            if (!isFound)
                continue;

            text.fontStyle = FontStyles.Strikethrough;
            var follow = mark.gameObject.AddComponent<MarkerUnderText>();
            follow.Target = text;
            follow.Padding = 8f;
            follow.LineTop = 0f;
            follow.LineHeight = WordRow;
            follow.DayTop = 0.22f;
            follow.DayBottom = 0.78f;
            follow.NightCoversLine = false;

            var by = NbUI.Text(entry, finder.PlayerName, NbFont.Hand, 15f, Tok.Muted, TextAlignmentOptions.MidlineLeft, "By");
            by.Ellipsis().rectTransform.Place(0f, 0f, 90f, WordRow);
            by.rectTransform.pivot = new Vector2(0f, 0.5f);
            var after = by.gameObject.AddComponent<RightOf>();
            after.Target = mark.rectTransform;
            after.Gap = 8f;
            after.Limit = WordColumn;
        }

        return 132f + height;
    }

    //Words per player, as tally marks; two columns when more than three people play.
    private void BuildTally(float top, List<FoundWord> found)
    {
        foreach (Transform child in _tally)
            Destroy(child.gameObject);

        var players = _data._playerList ?? new List<PlayerInfo>();
        var twoColumns = players.Count > 3;
        var rows = twoColumns ? Mathf.CeilToInt(players.Count / 2f) : players.Count;
        var columnWidth = twoColumns ? RightWidth / 2f : RightWidth;
        var nameWidth = twoColumns ? 96f : 130f;

        _tally.Place(Right, top, RightWidth, 40f + rows * (TallyRow + 6f));
        NbUI.Text(_tally, "Tally", NbFont.HandBold, 26f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Heading")
            .rectTransform.Place(0f, 0f, 200f, 34f);

        var selfId = _client.PlayerDetails.PlayerId;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            var x = twoColumns ? (i / rows) * columnWidth : 0f;
            var y = 40f + (twoColumns ? i % rows : i) * (TallyRow + 6f);
            var row = NbUI.Rect(player.PlayerName ?? "Player", _tally).Place(x, y, columnWidth, TallyRow);

            NbUI.Swatch(row, MarkerPalette.ToColor(player.ColorEnum), 36f, 16f).rectTransform.Place(0f, 14f, 36f, 16f).Rotate(-4f);

            var name = player.PlayerId == selfId ? $"{player.PlayerName} (you)" : player.PlayerName;
            NbUI.Text(row, name, NbFont.Hand, 22f, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Name")
                .ShrinkToFit(15f).rectTransform.Place(50f, 0f, nameWidth, TallyRow);

            var marks = NbUI.Text(row, Marks(found.Count(w => w.PlayerId == player.PlayerId)), NbFont.HandBold, 30f, Tok.Ink,
                                  TextAlignmentOptions.MidlineLeft, "Marks");
            marks.characterSpacing = 10f;
            marks.rectTransform.Place(50f + nameWidth + 14f, 0f, columnWidth - nameWidth - 64f, TallyRow);
        }
    }

    //Tally marks: fives struck through.
    public static string Marks(int count)
    {
        var groups = Enumerable.Repeat("<s>||||</s>", count / 5).ToList();
        if (count % 5 > 0)
            groups.Add(new string('|', count % 5));
        return string.Join(" ", groups);
    }
}

//Keeps a rect just right of another one in the same parent (both with left pivots), e.g. a name after a
//marker that is sized from its text.
public class RightOf : MonoBehaviour
{
    public RectTransform Target;
    public float Gap = 8f;
    //The right edge it must stay inside (in the parent).
    public float Limit = float.MaxValue;

    private void LateUpdate()
    {
        if (Target == null)
            return;

        var rect = (RectTransform)transform;
        var left = Target.anchoredPosition.x + Target.sizeDelta.x + Gap;
        rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(Mathf.Max(0f, Limit - left), rect.sizeDelta.y);
    }
}
