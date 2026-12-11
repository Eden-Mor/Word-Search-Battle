using System;
using System.Drawing;
using WordSearchBattleShared.Models;

namespace WordSearchBattle.Scripts
{
    public abstract class UserActionEvents
    {
        public abstract event Action<bool> LoginToSocketClicked;
        public abstract event Action StartGameClicked;
        public abstract event Action<KnownColor> ColorPicked;
    }

    public abstract class GameView
    {
        public abstract void AddPlayerJoinedText(string text);
        public abstract void StartGame();
        //timeUp: the round ran out of time, rather than the last word being found.
        public abstract void GameEnding(int seconds, bool timeUp);
        public abstract void GameLost(EndData result);
        public abstract void GameTie(EndData result);
        public abstract void GameWon(EndData result);
    }
}