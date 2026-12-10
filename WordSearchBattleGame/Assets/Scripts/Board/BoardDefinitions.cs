using System;
using System.Drawing;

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
        public abstract void GameEnding(int seconds);
        public abstract void GameLost();
        public abstract void GameTie();
        public abstract void GameWon();
    }
}