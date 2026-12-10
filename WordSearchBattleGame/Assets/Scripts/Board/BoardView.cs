using Assets.Helpers;
using System;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using WordSearchBattle.Scripts;
using WordSearchBattleShared.Models;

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


    public override void GameWon(EndData result)
    {
        GameEnd(result);
        SoundCues.PlayGameOver(won: true);
        _gameWonWinnerText.text = "You win!";
    }

    public override void GameLost(EndData result)
    {
        GameEnd(result);
        SoundCues.PlayGameOver(won: false);
        _gameWonWinnerText.text = $"{result.WinnerNames.FirstOrDefault()} wins!";
    }

    public override void GameTie(EndData result)
    {
        GameEnd(result);
        SoundCues.PlayGameOver(won: false);
        _gameWonWinnerText.text = $"Tie between {string.Join(" and ", result.WinnerNames)}!";
    }

    private void GameEnd(EndData result)
    {
        var overlay = GetGameEndOverlay();

        //Not assigned in the scene: announce the winner on the end overlay.
        if (_gameWonWinnerText == null)
            _gameWonWinnerText = overlay.TitleText;

        overlay.ShowResults(GetPlayerResultsText(result));

        _startGameButton.gameObject.SetActive(true);
        _gameWonWinnerText.enabled = true;
    }

    //One line per player, most words first, with the name in the player's color.
    private static string GetPlayerResultsText(EndData result)
    {
        var sb = new StringBuilder();
        foreach (var player in result.PlayerResultList.OrderByDescending(x => x.WordsCorrect))
        {
            var color = ColorUtility.ToHtmlStringRGB(System.Drawing.Color.FromKnownColor(player.ColorEnum).ToUnityColor());
            var words = player.WordsCorrect == 1 ? "word" : "words";
            sb.AppendLine($"<color=#{color}>{player.PlayerName}</color>  {player.WordsCorrect} {words}");
        }

        return sb.ToString();
    }
}
