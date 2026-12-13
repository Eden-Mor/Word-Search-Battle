using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using WordSearchBattleAPI.Managers;
using WordSearchBattleShared.Enums;

namespace WordSearchBattleAPI.Models
{
    public class GameSession
    {
        public const int DefaultMaxPlayers = 6;

        public GameSession() { }
        public GameSession(GameSessionStatus statusCode, string roomCode)
        {
            GameSessionStatusCode = statusCode;
            RoomCode = roomCode;
        }

        [Key]
        public int GameSessionId { get; set; }
        public GameSessionStatus GameSessionStatusCode { get; set; }
        public string? RoomCode { get; set; }
        public string? LetterGrid { get; set; }
        public List<string>? WordList { get; set; }
        public bool IsPublic { get; set; } = true;
        public int MaxPlayers { get; set; } = DefaultMaxPlayers;
        //Room settings the host chooses in the lobby (see RoomSettingsRules). Read when a round starts.
        public int WordCount { get; set; } = RoomSettingsRules.DefaultWordCount;
        //A theme from DataWords.xml, or empty for a random theme each round.
        public string Theme { get; set; } = string.Empty;
        //The most letters a round's words may have; 0 means no cap (see RoomSettingsRules).
        public int MaxWordLength { get; set; }
        //0 means no time limit.
        public int TimeLimitSeconds { get; set; }
        //A round that ends in a tie goes to a tie breaker (see TieBreakerRules) instead of straight to the results.
        public bool TieBreaker { get; set; }
    }

    //One row per player in a live room. Removed when the player leaves or the room is removed.
    public class PlayerGameSession
    {
        [Key]
        public int PlayerGameSessionId { get; set; }
        public int GameSessionId { get; set; }
        //The player's id within the room (PlayerInfo.PlayerId), not Player.PlayerId.
        public int PlayerId { get; set; }
        public string? PlayerName { get; set; }
    }

    public class Player
    {
        [Key]
        public int PlayerId { get; set; }
        public string? Name { get; set; }
        public int GamesPlayed { get; set; }
        public int WinCount { get; set; }
    }

    public class WordListItem
    {
        [Key]
        public int WordListId { get; set; }
        public int GameSessionId { get; set; }
        public string? Word { get; set; }
        public int StartX { get; set; }
        public int StartY { get; set; }
        public DirectionEnum Direction { get; set; }
    }
}
