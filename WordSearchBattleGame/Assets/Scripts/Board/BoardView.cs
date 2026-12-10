using System;
using System.Linq;
using TMPro;
using UnityEngine;
using WordSearchBattle.Scripts;

[Serializable]
public class BoardView : GameView
{
    [SerializeField] private TextMeshProUGUI _gameWonWinnerText;
    [SerializeField] private GameObject _startGameButton;
    [SerializeField] private TextMeshProUGUI _roomCodeText;

    private GameEndOverlay _gameEndOverlay;

    public void Initialize()
    {
        //ResetBoard();
        _startGameButton.SetActive(true);
    }

    public override void AddPlayerJoinedText(string text)
    {
        //_playerJoinedText.text += text + "\n";
    }

    private void ResetBoard()
    {
        //foreach (var boardTileView in _tiles)
        //{
        //    boardTileView.SetSprite(null);
        //}

        //The restart button stays visible so the host can restart a round at any time.
        if (_gameEndOverlay != null)
            _gameEndOverlay.Hide();
        //_gameWonWinnerText.enabled = false;
        //_currentTurnText.enabled = false;
    }
    
    public override void StartGame()
    {
        ResetBoard();
    }

    public override void GameEnding(int seconds)
    {
        GetGameEndOverlay().ShowCountdown(seconds);
    }

    //Created on first use, on top of the Game canvas, using the same font as the restart button.
    private GameEndOverlay GetGameEndOverlay()
    {
        if (_gameEndOverlay == null)
        {
            var font = _startGameButton.GetComponentInChildren<TMP_Text>(true)?.font;
            _gameEndOverlay = GameEndOverlay.Create(CanvasStateController.Instance().game.transform, font);
        }

        return _gameEndOverlay;
    }


    public override void GameWon()
    {
        GameEnd();
    }

    public override void GameLost()
    {
        GameEnd();
    }

    public override void GameTie()
    {
        GameEnd();
        _gameWonWinnerText.text = "Game Tie!";
    }

    private void GameEnd()
    {
        _startGameButton.gameObject.SetActive(true);
        _gameWonWinnerText.enabled = true;
    }
}
