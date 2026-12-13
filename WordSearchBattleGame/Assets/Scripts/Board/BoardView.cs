using System;
using WordSearchBattle.Scripts;
using WordSearchBattleShared.Models;

//Passes the round's moments to the Notebook screens (built by NotebookUI); the screens draw the rest from GameDataObject.
[Serializable]
public class BoardView : GameView
{
    public void Initialize()
    {
    }

    public override void AddPlayerJoinedText(string text)
    {
    }

    //The battle screen puts up the start countdown (or takes down the last one) itself, when the round's data arrives.
    public override void StartGame()
        => ResultsScreen.Instance?.Hide();

    public override void GameEnding(int seconds, bool timeUp)
        => BattleScreen.Instance?.ShowCountdown(seconds, timeUp);

    public override void GameWon(EndData result)
        => GameEnd(result);

    public override void GameLost(EndData result)
        => GameEnd(result);

    public override void GameTie(EndData result)
        => GameEnd(result);

    //The results screen works out the winner itself (older servers do not send one).
    private static void GameEnd(EndData result)
    {
        BattleScreen.Instance?.HideCountdown();
        var won = ResultsScreen.Instance != null && ResultsScreen.Instance.Show(result);
        SoundCues.PlayGameOver(won);
    }
}
