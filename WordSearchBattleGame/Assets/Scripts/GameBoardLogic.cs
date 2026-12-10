using UnityEngine;
using WordSearchBattle.Scripts;
using Assets.Scripts.API;
using Assets.Scripts.GameData;
using Assets.Scripts.Board;
using System.Text;
using WordSearchBattleShared.Models;
using WordSearchBattleShared.API;
using WordSearchBattleShared.Helpers;
using Assets.Helpers;
using System.Drawing;
using System.Linq;


public class GameBoardLogic
{
    #region Constructor
    private GameView _gameView;
    private UserActionEvents _userActionEvents;
    private GameApiService _gameAPI;
    private GameDataObject _gameDataObject;
    private GridManager _gridManager;
    private WordListManager _wordListManager;
    private GameClient _gameClient;
    private HighlightManager _highlightManager;
    private ColorPickerManager _colorPickerManager;

    public GameBoardLogic(GameView gameView,
                          UserActionEvents userActionEvents,
                          GameApiService gameAPI,
                          GameDataObject gameDataObject,
                          GridManager gridManager,
                          WordListManager wordListManager,
                          GameClient _GameClient,
                          HighlightManager highlightManager,
                          ColorPickerManager colorPickerManager)
    {
        _gameView = gameView;
        _userActionEvents = userActionEvents;
        _gameAPI = gameAPI;
        _gameDataObject = gameDataObject;
        _gridManager = gridManager;
        _wordListManager = wordListManager;
        _gameClient = _GameClient;
        _highlightManager = highlightManager;
        _colorPickerManager = colorPickerManager;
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
        _gameClient.OnGameEnding = item => { if (IsShowingBoard()) _gameView.GameEnding(item.SecondsRemaining); };
        _gameClient.OnGameComplete = result => { if (IsShowingBoard()) GameComplete(result); };
        _gameClient.OnSocketClose.AddListener(OnSocketClosed); 
    }

    //A player who joins while a round is on has no board until the next round starts,
    //so the round's found words, countdown and results are not for them.
    private bool IsShowingBoard()
        => CanvasStateController.Instance().game.activeSelf && _gameDataObject._wordList != null && _gameDataObject._wordList.Count > 0;

    private void OnSocketClosed()
    {
        _colorPickerManager?.ClearColors();
    }


    private void UserActionEvents_ColorPicked(KnownColor color)
        => _gameClient.SendColorPickRequest(color);


    private void ColorPicked(ColorPickerItem item)
    {
        var isSelf = item.PlayerId == _gameClient.PlayerDetails.PlayerId;
        _colorPickerManager.ColorChosen(item.NewColor, isSelf);
        _colorPickerManager.ColorUnChosen(item.OldColor);
    }

    private void MarkWord(WordItem item, bool playSound)
    {
        //The finder may have left since (words redrawn after a rejoin).
        var player = _gameDataObject._playerList.FirstOrDefault(x => x.PlayerId == item.PlayerId);
        _wordListManager.MarkWordCompleted(item.Word, player.PlayerName ?? string.Empty);
        if (playSound)
            SoundCues.PlayWordFound(item.PlayerId == _gameClient.PlayerDetails.PlayerId);
        Position start = new() { X = item.StartX, Y = item.StartY };

        var length = item.Word.Length - 1;
        var end = PositionHelper.GetEndPosition(start, length, item.Direction);

        var color = System.Drawing.Color.FromKnownColor(item.Color);
        _highlightManager.CreateHighlightBar(start,
                                             end,
                                             size: _gridManager.rows,
                                             color.ToUnityColor());
    }


    private void OnPlayerJoined(PlayerJoinedInfo info)
    {
        _gameDataObject.AddPlayer(info);
    }

    //Sent only to us when we join: the existing players and the colors they already picked.
    private void PlayerListReceived(PlayerListItem item)
    {
        var players = item.PlayerList ?? new();
        _gameDataObject.ChangePlayerList(players);

        _colorPickerManager.ClearColors();
        foreach (var player in players)
            _colorPickerManager.ColorChosen(player.ColorEnum, player.PlayerId == _gameClient.PlayerDetails.PlayerId);
    }

    private void PlayerLeft(PlayerInfo info)
    {
        _gameDataObject.RemovePlayer(info);
        _colorPickerManager.ColorUnChosen(info.ColorEnum);
    }

    private void GameComplete(EndData result)
    {
        if (result.IsTie)
            _gameView.GameTie(result);
        else if (result.WinnerIds.Contains(_gameClient.PlayerDetails.PlayerId))
            _gameView.GameWon(result);
        else
            _gameView.GameLost(result);
    }

    private void CheckWordResult(WordItem value)
    {
        //Uncomment to show debug green highlights.
        //Position start = new() { X = value.StartX, Y = value.StartY };
        //var length = value.Word.Length - 1;
        //var end = PositionHelper.GetEndPosition(start, length, value.Direction);
        //_highlightManager.CreateHighlightBar(start, end, size: _gridManager.rows, System.Drawing.Color.Green.ToUnityColor());

        if (!_gameDataObject._wordList.Contains(value.Word))
            return;

        value.PlayerId = _gameClient.PlayerDetails.PlayerId;
        _gameClient.SendWordFound(value);
    }


    private void SetupGame()
    {
        if (_gameDataObject._wordList.Count <= 0)
            return;

        _highlightManager.ResetHighlights();

        var size = (int)Mathf.Sqrt(_gameDataObject._letterGrid.Length);
        _gridManager.columns = size;
        _gridManager.rows = size;
        _gridManager.CreateGrid();

        _wordListManager.PopulateList(_gameDataObject._wordList);

        CanvasStateController.DisplayGame();
    }

    private void SetupGameFromString(GameStartItem gameStartInfo)
    {
        _gameDataObject._wordList = gameStartInfo.WordList;
        _gameDataObject._letterGrid = GridArrayHelper.ConvertToCharArray(gameStartInfo.LetterGrid, '|');
        _gameDataObject.ChangePlayerList(gameStartInfo.PlayerList);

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