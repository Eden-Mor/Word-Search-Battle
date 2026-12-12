using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Models;

//Battle (board NotebookBattle), in the Game canvas state: the letter board on a card, the round's theme and progress,
//the word list (found words struck through on their finders' markers, with the finders' names in small writing
//above) and the tally of finds.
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
    private const float WordColumn = 192f;
    private const float WordGap = 24f;
    private const float WordFontSize = 15f;
    private const float WordMinFontSize = 9f;

    //The word list starts under the header and, with the tally under it, ends by PageBottom. Its rows are as tall as
    //that leaves room for, between MinWordRow (20 words and ten players) and MaxWordRow.
    private const float ListTop = 132f;
    private const float PageBottom = 700f;
    private const float ListPadTop = 12f;
    private const float ListPadBottom = 14f;
    private const float MaxWordRow = 46f;
    private const float MinWordRow = 32f;
    //Below this the tally is drawn smaller, so the words keep room for their finders' names.
    private const float RoomyWordRow = 40f;

    //The tally, as drawn when there is room, and smaller.
    private static readonly TallyLayout FullTally = new(gap: 18f, heading: 40f, headingSize: 26f, row: 44f, rowGap: 6f, nameSize: 22f, marksSize: 30f, swatchH: 16f);
    private static readonly TallyLayout SmallTally = new(gap: 12f, heading: 32f, headingSize: 22f, row: 30f, rowGap: 4f, nameSize: 18f, marksSize: 24f, swatchH: 12f);

    private readonly struct TallyLayout
    {
        public readonly float Gap, Heading, HeadingSize, Row, RowGap, NameSize, MarksSize, SwatchH;

        public TallyLayout(float gap, float heading, float headingSize, float row, float rowGap, float nameSize, float marksSize, float swatchH)
        {
            Gap = gap;
            Heading = heading;
            HeadingSize = headingSize;
            Row = row;
            RowGap = rowGap;
            NameSize = nameSize;
            MarksSize = marksSize;
            SwatchH = swatchH;
        }

        public float Height(int rows) => Heading + rows * (Row + RowGap);
    }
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
        //While hidden there is nothing to draw, and text is only measured once it is awake: OnEnable redraws.
        if (_title == null || !isActiveAndEnabled)
            return;

        var words = _data._wordList ?? new List<string>();
        var found = _data.FoundWords;

        _title.text = string.IsNullOrEmpty(_data.RoundTheme) ? "Find the words" : RoundThemes.Display(_data.RoundTheme);
        var room = string.IsNullOrEmpty(_data._roomCode) ? string.Empty : $" · room {_data._roomCode}";
        _progress.text = $"{_data.FoundWordCount} of {words.Count} found{room}";

        var players = _data._playerList ?? new List<PlayerInfo>();
        var wordRows = Mathf.Max(1, Mathf.CeilToInt(words.Count / 2f));
        var tallyRows = TallyRows(players.Count);

        //The words get what the tally leaves; if that is cramped, the tally is drawn smaller.
        var space = PageBottom - ListTop - ListPadTop - ListPadBottom;
        var tally = FullTally;
        var rowHeight = (space - tally.Gap - tally.Height(tallyRows)) / wordRows;
        if (rowHeight < RoomyWordRow)
        {
            tally = SmallTally;
            rowHeight = (space - tally.Gap - tally.Height(tallyRows)) / wordRows;
        }
        rowHeight = Mathf.Floor(Mathf.Clamp(rowHeight, MinWordRow, MaxWordRow));

        var listBottom = BuildWords(words, found, wordRows, rowHeight);
        BuildTally(listBottom + tally.Gap, found, players, tally);
    }

    //Two columns of words. A found word is struck through on its finders' markers (one stripe each when several
    //players found it, since a word can be in the grid twice), and their names sit above it in small writing.
    private float BuildWords(List<string> words, List<FoundWord> found, int rows, float rowHeight)
    {
        foreach (Transform child in _words)
            Destroy(child.gameObject);

        var height = ListPadTop + rows * rowHeight + ListPadBottom;
        _wordCard.Place(Right, ListTop, RightWidth, height);

        //The names' line, then the word's.
        var nameLine = Mathf.Clamp(Mathf.Round(rowHeight * 0.36f), 12f, 16f);
        var wordLine = rowHeight - nameLine;
        var wordSize = wordLine >= 26f ? WordFontSize : 13f;
        var nameSize = nameLine >= 15f ? 13f : 11.5f;

        for (var i = 0; i < words.Count; i++)
        {
            var column = i / rows;
            var row = i % rows;
            var entry = NbUI.Rect(words[i], _words).Place(22f + column * (WordColumn + WordGap), ListPadTop + row * rowHeight, WordColumn, rowHeight);
            NbUI.Image(entry, "Rule", null, Tok.Rule).rectTransform.Place(0f, rowHeight - 1.5f, WordColumn, 1.5f);

            //Each player once, in the order they found it.
            var finders = found.Where(x => x.Word == words[i]).GroupBy(x => x.PlayerId).Select(x => x.First()).ToList();
            var isFound = finders.Count > 0;

            var marks = new List<Image>();
            foreach (var finder in finders)
            {
                var mark = NbUI.Image(entry, "Mark", null, MarkerPalette.ToColor(finder.Color));
                mark.rectTransform.Place(0f, nameLine, 100f, wordLine);
                mark.rectTransform.pivot = new Vector2(0f, 0.5f);
                mark.rectTransform.anchoredPosition = new Vector2(0f, mark.rectTransform.anchoredPosition.y);
                marks.Add(mark);
            }

            var text = isFound
                ? NbUI.Text(entry, words[i], NbFont.MonoBold, wordSize, NbUI.OnMarker, TextAlignmentOptions.MidlineLeft, "Word")
                : NbUI.Text(entry, words[i], NbFont.MonoBold, wordSize, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Word");
            text.characterSpacing = 6.5f;
            text.rectTransform.Place(4f, nameLine, WordColumn - 4f, wordLine);
            FitWidth(text, WordColumn - 8f, WordMinFontSize);
            if (!isFound)
                continue;

            text.fontStyle = FontStyles.Strikethrough;
            //The board's band, shared out between the finders' markers.
            const float bandTop = 0.22f, bandBottom = 0.78f;
            var stripe = (bandBottom - bandTop) / marks.Count;
            for (var m = 0; m < marks.Count; m++)
            {
                var follow = marks[m].gameObject.AddComponent<MarkerUnderText>();
                follow.Target = text;
                follow.Padding = 8f;
                follow.LineTop = nameLine;
                follow.LineHeight = wordLine;
                follow.DayTop = bandTop + m * stripe;
                follow.DayBottom = bandTop + (m + 1) * stripe;
                follow.NightCoversLine = false;
            }

            BuildFinders(entry, finders, nameLine, nameSize);
        }

        return ListTop + height;
    }

    //The finders over a word: a dash of their marker and their name, side by side. Names are cut short (with …)
    //only when they do not all fit the column, the longest first.
    private static void BuildFinders(RectTransform entry, List<FoundWord> finders, float nameLine, float nameSize)
    {
        const float swatchW = 12f, swatchGap = 4f, finderGap = 10f, left = 4f;
        var swatchH = Mathf.Round(nameLine * 0.45f);
        //Taller than the line, so the hand font's ascenders and descenders are not cut off.
        var textHeight = Mathf.Ceil(nameSize * 1.8f);

        var names = new List<TextMeshProUGUI>();
        var wanted = new List<float>();
        foreach (var finder in finders)
        {
            var name = string.IsNullOrEmpty(finder.PlayerName) ? "Player" : finder.PlayerName;
            var text = NbUI.Text(entry, name, NbFont.Hand, nameSize, Tok.Muted, TextAlignmentOptions.MidlineLeft, "By");
            text.Ellipsis();
            names.Add(text);
            wanted.Add(Mathf.Ceil(text.GetPreferredValues(name).x) + 1f);
        }

        var room = WordColumn - left - finders.Count * (swatchW + swatchGap) - (finders.Count - 1) * finderGap;
        var widths = ShareOut(wanted, Mathf.Max(0f, room));

        var x = left;
        for (var i = 0; i < finders.Count; i++)
        {
            NbUI.Swatch(entry, MarkerPalette.ToColor(finders[i].Color), swatchW, swatchH, -6f)
                .rectTransform.Place(x, (nameLine - swatchH) / 2f + 1f, swatchW, swatchH);
            x += swatchW + swatchGap;

            names[i].rectTransform.Place(x, (nameLine - textHeight) / 2f, widths[i], textHeight);
            x += widths[i] + finderGap;
        }
    }

    //Shares room between items that want the given widths: each gets what it wants if all fit, else the short ones
    //keep theirs and the rest split what is left evenly.
    private static List<float> ShareOut(List<float> wanted, float room)
    {
        var widths = new List<float>(wanted);
        var order = Enumerable.Range(0, wanted.Count).OrderBy(i => wanted[i]).ToList();
        var left = room;
        for (var k = 0; k < order.Count; k++)
        {
            var share = left / (order.Count - k);
            var width = Mathf.Min(wanted[order[k]], share);
            widths[order[k]] = width;
            left -= width;
        }
        return widths;
    }

    //Sets the text's font size down from its current one until its single line fits the width, but not below
    //minSize. Unlike TextMeshPro's auto size, the size is set before layout, so MarkerUnderText measures the size
    //drawn.
    private static void FitWidth(TextMeshProUGUI text, float width, float minSize)
    {
        var wanted = text.GetPreferredValues(text.text).x;
        if (wanted <= width || wanted <= 0f)
            return;

        text.fontSize = Mathf.Max(minSize, Mathf.Floor(text.fontSize * width / wanted * 2f) / 2f);
    }

    private static int TallyRows(int players)
        => players > 3 ? Mathf.CeilToInt(players / 2f) : players;

    //Words per player, as tally marks; two columns when more than three people play.
    private void BuildTally(float top, List<FoundWord> found, List<PlayerInfo> players, TallyLayout layout)
    {
        foreach (Transform child in _tally)
            Destroy(child.gameObject);

        var twoColumns = players.Count > 3;
        var rows = TallyRows(players.Count);
        var columnWidth = twoColumns ? RightWidth / 2f : RightWidth;
        var nameWidth = twoColumns ? 96f : 130f;

        _tally.Place(Right, top, RightWidth, layout.Height(rows));
        NbUI.Text(_tally, "Tally", NbFont.HandBold, layout.HeadingSize, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Heading")
            .rectTransform.Place(0f, 0f, 200f, layout.Heading - 6f);

        var selfId = _client.PlayerDetails.PlayerId;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            var x = twoColumns ? (i / rows) * columnWidth : 0f;
            var y = layout.Heading + (twoColumns ? i % rows : i) * (layout.Row + layout.RowGap);
            var row = NbUI.Rect(player.PlayerName ?? "Player", _tally).Place(x, y, columnWidth, layout.Row);

            NbUI.Swatch(row, MarkerPalette.ToColor(player.ColorEnum), 36f, layout.SwatchH).rectTransform
                .Place(0f, (layout.Row - layout.SwatchH) / 2f, 36f, layout.SwatchH).Rotate(-4f);

            var name = player.PlayerId == selfId ? $"{player.PlayerName} (you)" : player.PlayerName;
            NbUI.Text(row, name, NbFont.Hand, layout.NameSize, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Name")
                .ShrinkToFit(13f).rectTransform.Place(50f, 0f, nameWidth, layout.Row);

            //Every find counts, so a player who found both copies of a word has two marks for it, as the server counts.
            var marks = NbUI.Text(row, Marks(found.Count(w => w.PlayerId == player.PlayerId)), NbFont.HandBold, layout.MarksSize, Tok.Ink,
                                  TextAlignmentOptions.MidlineLeft, "Marks");
            marks.characterSpacing = 10f;
            marks.rectTransform.Place(50f + nameWidth + 14f, 0f, columnWidth - nameWidth - 64f, layout.Row);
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
