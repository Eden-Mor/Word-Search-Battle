using UnityEngine;
using WordSearchBattle.Scripts;
using Assets.Scripts.API;
using Assets.Scripts.GameData;
using Assets.Scripts.Board;
using WordSearchBattleShared.Models;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Helpers;
using Assets.Helpers;
using System.Drawing;
using System.Linq;


//Turns the server's messages into game data (GameDataObject) and board marks. The Notebook screens draw
//themselves from the data's events.
public class GameBoardLogic
{
    #region Constructor
    private GameView _gameView;
    private UserActionEvents _userActionEvents;
    private GameApiService _gameAPI;
    private GameDataObject _gameDataObject;
    private GridManager _gridManager;
    private GameClient _gameClient;
    private HighlightManager _highlightManager;

    public GameBoardLogic(GameView gameView,
                          UserActionEvents userActionEvents,
                          GameApiService gameAPI,
                          GameDataObject gameDataObject,
                          GridManager gridManager,
                          GameClient _GameClient,
                          HighlightManager highlightManager)
    {
        _gameView = gameView;
        _userActionEvents = userActionEvents;
        _gameAPI = gameAPI;
        _gameDataObject = gameDataObject;
        _gridManager = gridManager;
        _gameClient = _GameClient;
        _highlightManager = highlightManager;
    }

#endregion

    public void Initialize()
    {
        // Subscribe to user action events
        _userActionEvents.LoginToSocketClicked += UserActionEvents_LoginClicked;
        _userActionEvents.ColorPicked += UserActionEvents_ColorPicked;

        _gridManager.OnWordSelect = CheckWordResult;

        _gameClient.OnGameStart = SetupGameFromString;
        _gameClient.OnPlayerJoined = OnPlayerJoined;
        _gameClient.OnPlayerLeft = PlayerLeft;
        _gameClient.OnPlayerList = PlayerListReceived;
        _gameClient.OnPlayerConnection = item => _gameDataObject.SetPlayerDisconnected(item.PlayerId, item.Disconnected);
        _gameClient.OnWordComplete = item => { if (IsShowingBoard()) MarkWord(item, playSound: true); };
        _gameClient.OnColorPicked = ColorPicked;
        _gameClient.OnGameEnding = item => { if (IsShowingBoard()) _gameView.GameEnding(item.SecondsRemaining, item.TimeUp); };
        _gameClient.OnRoomSettings = _gameDataObject.SetRoomSettings;
        _gameClient.OnTieBreaker = item => { if (IsShowingBoard()) StartTieBreaker(item); };
        _gameClient.OnGameComplete = result => { if (IsShowingBoard()) GameComplete(result); };
        _gameClient.OnPlayerReady = item => _gameDataObject.SetPlayerReady(item.PlayerId, item.IsReady);
        _gameClient.OnBackToLobby = BackToLobby;
    }

    //The host took everyone from the results back to the lobby. The server sends it only when no round is on.
    private void BackToLobby()
    {
        if (ResultsScreen.Instance != null)
            ResultsScreen.Instance.Hide();
        CanvasStateController.DisplayRoomSetup();
    }

    //A player who joins while a round is on has no board until the next round starts,
    //so the round's found words, countdown and results are not for them.
    private bool IsShowingBoard()
        => CanvasStateController.Instance().game.activeSelf && _gameDataObject._wordList != null && _gameDataObject._wordList.Count > 0;

    private void UserActionEvents_ColorPicked(KnownColor color)
        => _gameClient.SendColorPickRequest(color);


    private void ColorPicked(ColorPickerItem item)
    {
        if (item.PlayerId == _gameClient.PlayerDetails.PlayerId)
            _gameClient.PlayerDetails.ColorEnum = item.NewColor;

        _gameDataObject.SetPlayerColor(item.PlayerId, item.NewColor);
    }

    private void MarkWord(WordItem item, bool playSound)
    {
        //The finder may have left since (words redrawn after a rejoin).
        var player = _gameDataObject._playerList.FirstOrDefault(x => x.PlayerId == item.PlayerId);
        var isNew = _gameDataObject.AddFoundWord(new FoundWord
        {
            Word = item.Word,
            StartX = item.StartX,
            StartY = item.StartY,
            Direction = item.Direction,
            PlayerId = item.PlayerId,
            PlayerName = player.PlayerName ?? string.Empty,
            Color = item.Color,
        });
        //Already on the board (a repeat from the server).
        if (!isNew)
            return;

        if (playSound)
            SoundCues.PlayWordFound(item.PlayerId == _gameClient.PlayerDetails.PlayerId);
        Position start = new() { X = item.StartX, Y = item.StartY };

        var length = item.Word.Length - 1;
        var end = PositionHelper.GetEndPosition(start, length, item.Direction);

        _highlightManager.CreateHighlightBar(start, end, item.Color);
        _gridManager.MarkFound(start, end);
    }


    private void OnPlayerJoined(PlayerJoinedInfo info)
    {
        _gameDataObject.AddPlayer(info);
    }

    //Sent only to us when we join: the existing players and the colors they already picked.
    private void PlayerListReceived(PlayerListItem item)
        => _gameDataObject.ChangePlayerList(item.PlayerList ?? new());

    private void PlayerLeft(PlayerInfo info)
        => _gameDataObject.RemovePlayer(info);

    private void GameComplete(EndData result)
    {
        if (result.IsTie)
            _gameView.GameTie(result);
        else if (result.WinnerIds.Contains(_gameClient.PlayerDetails.PlayerId))
            _gameView.GameWon(result);
        else
            _gameView.GameLost(result);
    }

    //The tie breaker's board: new letters on the same cells. The found words' strokes stay where they are.
    private void StartTieBreaker(TieBreakerItem item)
    {
        if (string.IsNullOrEmpty(item.LetterGrid))
            return;

        var letters = GridArrayHelper.ConvertToCharArray(item.LetterGrid, '|');
        var current = _gameDataObject._letterGrid;
        //Never happens with this server; a board of another size would need new cells, so it is not played here.
        if (current == null || letters.GetLength(0) != current.GetLength(0) || letters.GetLength(1) != current.GetLength(1))
        {
            Debug.LogWarning("The tie breaker's board is not the size of the round's.");
            return;
        }

        _gameDataObject.StartTieBreaker(item, letters);
        _gridManager.RefreshLetters();
    }

    private void CheckWordResult(WordItem value)
    {
        //The tie breaker's word is not on our list: a tied player sends any word of its length, and the server checks it.
        if (_gameDataObject.InTieBreaker)
        {
            if (!_gameDataObject.IsInTieBreaker(_gameClient.PlayerDetails.PlayerId) ||
                string.IsNullOrEmpty(value.Word) || value.Word.Length != _gameDataObject.TieBreaker.WordLength)
                return;

            value.PlayerId = _gameClient.PlayerDetails.PlayerId;
            _gameClient.SendWordFound(value);
            return;
        }

        //The board is locked until the start countdown ends; the server would ignore the word anyway.
        if (_gameDataObject.IsCountingIn || !_gameDataObject._wordList.Contains(value.Word))
            return;

        value.PlayerId = _gameClient.PlayerDetails.PlayerId;
        _gameClient.SendWordFound(value);
    }


    private void SetupGame()
    {
        if (_gameDataObject._wordList.Count <= 0)
            return;

        _highlightManager.ResetHighlights();

        //Shown first, so the board has its size before its cells are made.
        CanvasStateController.DisplayGame();

        var size = (int)Mathf.Sqrt(_gameDataObject._letterGrid.Length);
        _gridManager.columns = size;
        _gridManager.rows = size;
        _gridManager.CreateGrid();
    }

    private void SetupGameFromString(GameStartItem gameStartInfo)
    {
        _gameDataObject.ChangePlayerList(gameStartInfo.PlayerList);
        //Servers before the Notebook redesign do not send the theme; the player who started the round knows it.
        var theme = string.IsNullOrEmpty(gameStartInfo.Theme) ? _gameDataObject.RequestedTheme : gameStartInfo.Theme;
        _gameDataObject.StartRound(gameStartInfo.WordList,
                                   GridArrayHelper.ConvertToCharArray(gameStartInfo.LetterGrid, '|'),
                                   theme,
                                   gameStartInfo.SecondsRemaining,
                                   gameStartInfo.StartsInMilliseconds);

        _gameView.StartGame();
        SetupGame();

        //Only set when we rejoined mid-round: redraw what was found while we were away, quietly.
        foreach (var word in gameStartInfo.FoundWords ?? new())
            MarkWord(word, playSound: false);
    }

    private void UserActionEvents_LoginClicked(bool local)
    {
        _gameClient.CreateRoom(local);
    }

}
