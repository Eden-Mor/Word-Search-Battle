using Assets.Helpers;
using System;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using WordSearchBattle.Scripts;
using WordSearchBattleShared.Models;

//Passes the round's moments to the Notebook screens (built by NotebookUI); the screens draw the rest from GameDataObject.
[Serializable]
public class BoardView : GameView
{
    private GameEndOverlay _gameEndOverlay;

    public void Initialize()
    {
    }

    public override void AddPlayerJoinedText(string text)
    {
    }

    public override void StartGame()
    {
        if (_gameEndOverlay != null)
            _gameEndOverlay.Hide();
        BattleScreen.Instance?.HideCountdown();
    }

    public override void GameEnding(int seconds)
        => BattleScreen.Instance?.ShowCountdown(seconds);

    private GameEndOverlay GetGameEndOverlay()
    {
        if (_gameEndOverlay == null)
            _gameEndOverlay = GameEndOverlay.Create(CanvasStateController.Instance().game.transform, NbFonts.Get(NbFont.HandBold));

        return _gameEndOverlay;
    }

    public override void GameWon(EndData result)
    {
        SoundCues.PlayGameOver(won: true);
        GameEnd(result, "You win!");
    }

    public override void GameLost(EndData result)
    {
        SoundCues.PlayGameOver(won: false);
        GameEnd(result, $"{result.WinnerNames.FirstOrDefault()} wins!");
    }

    public override void GameTie(EndData result)
    {
        SoundCues.PlayGameOver(won: false);
        GameEnd(result, $"Tie between {string.Join(" and ", result.WinnerNames)}!");
    }

    private void GameEnd(EndData result, string title)
    {
        BattleScreen.Instance?.HideCountdown();
        var overlay = GetGameEndOverlay();
        overlay.ShowResults(GetPlayerResultsText(result));
        overlay.TitleText.text = title;
        overlay.TitleText.enabled = true;
    }

    //One line per player, most words first, with the name in the player's color.
    private static string GetPlayerResultsText(EndData result)
    {
        var sb = new StringBuilder();
        foreach (var player in result.PlayerResultList.OrderByDescending(x => x.WordsCorrect))
        {
            var color = ColorUtility.ToHtmlStringRGB(MarkerPalette.ToColor(player.ColorEnum));
            var words = player.WordsCorrect == 1 ? "word" : "words";
            sb.AppendLine($"<color=#{color}>{player.PlayerName}</color>  {player.WordsCorrect} {words}");
        }

        return sb.ToString();
    }
}
