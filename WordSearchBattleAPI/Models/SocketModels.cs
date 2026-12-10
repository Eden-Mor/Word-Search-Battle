using System.Drawing;
using System.Text;
using WordSearchBattleShared.Enums;

namespace WordSearchBattleAPI.Models
{


    public class SessionData
    {
        public SocketDataType DataType { get; set; }
        public string? Data { get; set; }

        public override string ToString()
            => $"DataType: {DataType}, Data: {Data}";
    }

    public class GameSettingsItem
    {
        public int WordCount { get; set; } = 0;
        public string Theme { get; set; } = string.Empty;

        public override string ToString()
            => $"Words: {WordCount}, Theme: {Theme}";
    }

    public class GameStartItem
    {
        public List<string>? WordList { get; set; }
        public string? LetterGrid { get; set; }
        public List<PlayerInfo>? PlayerList { get; set; }
        //Words already found this round. Empty when a round starts; filled when a player rejoins mid-round so they can redraw the highlights.
        public List<WordItem> FoundWords { get; set; } = [];
        //The round's theme, as in DataWords.xml (e.g. FantasyCreatures), for the players' headers.
        public string? Theme { get; set; }
    }

    public class GameEndingItem
    {
        public int SecondsRemaining { get; set; }
    }

    public class EndDataItem(List<PlayerResultInfo> playerResultInfos)
    {
        public List<PlayerResultInfo> PlayerResultList { get; set; } = playerResultInfos;
        public List<int> WinnerIds { get; set; } = [];
        public List<string> WinnerNames { get; set; } = [];
        public bool IsTie { get; set; }
    }

    public class WordItem
    {
        public string? Word { get; set; }
        public int StartX { get; set; }
        public int StartY { get; set; }
        public DirectionEnum Direction { get; set; }
        public int PlayerId { get; set; }
        public KnownColor? Color { get; set; }
    }

    public class ColorPickerItem
    {
        public KnownColor OldColor { get; set; }
        public KnownColor NewColor { get; set; }
        public int PlayerId { get; set; }
    }

    public class PlayerJoinedInfo
    {
        public int PlayerCount { get; set; }
        public string? PlayerName { get; set; }
        public int PlayerId { get; set; }
    }

    public class PlayerInfo
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public KnownColor ColorEnum { get; set; } = KnownColor.Transparent;
        public string RoomCode { get; set; } = string.Empty;
        //True while the player's socket is gone but their seat is kept for them to rejoin.
        public bool Disconnected { get; set; }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Player Id: {PlayerId}");
            sb.AppendLine($"Player Name: {PlayerName}");
            sb.AppendLine($"Color: {ColorEnum}");
            sb.AppendLine($"Room Code: {RoomCode}");
            return sb.ToString();
        }
    }

    //Sent only to the player it describes: the token lets them rejoin their seat after losing the connection.
    public class PlayerDetailsItem : PlayerInfo
    {
        public string RejoinToken { get; set; } = string.Empty;
    }

    //A player lost their connection (their seat is kept for a while) or came back.
    public class PlayerConnectionItem
    {
        public int PlayerId { get; set; }
        public bool Disconnected { get; set; }
    }

    public class PlayerListItem
    {
        public List<PlayerInfo> PlayerList { get; set; } = [];
    }

    public class PlayerResultInfo : PlayerInfo
    {
        public int WordsCorrect { get; set; } = 0;
    }

    public class JoinRequestInfo
    {
        public string? PlayerName { get; set; }
        public string? RoomCode { get; set; }
        //Only used when creating a room (no room code). Public rooms are listed by GetPublicGames; private ones are joined by code only.
        public bool IsPublic { get; set; } = true;
        //Set together to take back a seat after the connection dropped, from the PlayerDetails the server sent on join.
        public int PlayerId { get; set; }
        public string? RejoinToken { get; set; }
    }

    //One room in the GET WordSearch/GetPublicGames response.
    public class PublicGameInfo
    {
        public string RoomCode { get; set; } = string.Empty;
        public List<string> PlayerNames { get; set; } = [];
        public int PlayerCount { get; set; }
        public int MaxPlayers { get; set; }
    }

    public enum SocketDataType
    {
        Error = 0,
        Start = 1,
        End = 2,
        WordCompleted = 3,
        PlayerJoined = 4,
        ColorChanged = 5,
        PlayerDetails = 6,
        PlayerLeft = 7,
        PlayerList = 8,
        Ending = 9,
        //Client to server: the player is leaving on purpose, remove them now instead of keeping their seat.
        Leave = 10,
        PlayerConnection = 11,
    }
}
