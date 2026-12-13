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

    //The Start payload of older clients. The server now ignores it and starts with the room settings.
    public class GameSettingsItem
    {
        public int WordCount { get; set; } = 0;
        public string Theme { get; set; } = string.Empty;

        public override string ToString()
            => $"Words: {WordCount}, Theme: {Theme}";
    }

    //The room settings, both ways (SocketDataType.RoomSettings). The host sends the whole editable set it wants
    //(the first block); the server answers everyone with what the settings now are, who the host is and the
    //allowed ranges. The server never answers a bad request with an error, which would disconnect the client.
    public class RoomSettingsItem
    {
        public int WordCount { get; set; }
        //A theme from ThemeOptions, or empty for a random theme each round.
        public string Theme { get; set; } = string.Empty;
        //The most letters a round's words may have. 0 means no cap, which older clients get by not sending it.
        public int MaxWordLength { get; set; }
        public int MaxPlayers { get; set; }
        public bool IsPublic { get; set; }
        //0 means no time limit.
        public int TimeLimitSeconds { get; set; }
        //A round that ends in a tie goes to a tie breaker. Older clients do not send it, which turns it off.
        public bool TieBreaker { get; set; }

        //Server to client only; ignored when a client sends them.
        public int MasterPlayerId { get; set; } = -1;
        public List<string> ThemeOptions { get; set; } = [];
        public int MinWordCount { get; set; }
        //Already capped at the number of words the chosen theme has.
        public int MaxWordCount { get; set; }
        //The range of MaxWordLength: from the shortest cap that still leaves WordCount words to the theme's longest
        //word (a cap there is no cap, sent as 0). Both 0 when there is nothing to choose.
        public int MinMaxWordLength { get; set; }
        public int MaxMaxWordLength { get; set; }
        //Never below the seats taken now.
        public int MinMaxPlayers { get; set; }
        public int MaxMaxPlayers { get; set; }
        public List<int> TimeLimitOptions { get; set; } = [];

        public override string ToString()
            => $"Words: {WordCount}, Theme: {(string.IsNullOrEmpty(Theme) ? "random" : Theme)}, Longest word: {(MaxWordLength > 0 ? MaxWordLength.ToString() : "no cap")}, Max players: {MaxPlayers}, Public: {IsPublic}, Time limit: {TimeLimitSeconds}s, Tie breaker: {(TieBreaker ? "on" : "off")}";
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
        //Seconds of play left in the round, counted from when play begins, or 0 when the round has no time limit.
        public int SecondsRemaining { get; set; }
        //How long until play begins: the board stays locked under a 3-2-1 until then. 0 once play has begun.
        //Older clients ignore it and show the board at once; the server ignores their finds until play begins.
        public int StartsInMilliseconds { get; set; }
    }

    public class GameEndingItem
    {
        public int SecondsRemaining { get; set; }
        //The round ran out of time, rather than the last word being found.
        public bool TimeUp { get; set; }
    }

    public class EndDataItem(List<PlayerResultInfo> playerResultInfos)
    {
        public List<PlayerResultInfo> PlayerResultList { get; set; } = playerResultInfos;
        public List<int> WinnerIds { get; set; } = [];
        public List<string> WinnerNames { get; set; } = [];
        public bool IsTie { get; set; }
        //The round went to a tie breaker. Its hidden word, and the tied player who found it first (-1 when nobody did,
        //or when they won because the other tied players left).
        public bool TieBreaker { get; set; }
        public string TieBreakerWord { get; set; } = string.Empty;
        public int TieBreakerWinnerId { get; set; } = -1;
    }

    //The round ended in a tie and the host turned the tie breaker on (SocketDataType.TieBreaker): one more word is
    //hidden on the board, not on the list, and the first tied player to find it wins. Sent when it starts, and again
    //to a tied or watching player who rejoins while it is on.
    public class TieBreakerItem
    {
        //The board with the new words in it: the same size, and the listed words where they were. The other letters
        //are drawn again, so the new words do not show as the only letters that changed.
        public string? LetterGrid { get; set; }
        //Only these players may find the word.
        public List<int> PlayerIds { get; set; } = [];
        public List<string> PlayerNames { get; set; } = [];
        //Letters in the hidden word, the one hint.
        public int WordLength { get; set; }
        //Seconds left to find it.
        public int SecondsRemaining { get; set; }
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
        //The player said they are ready for the next round. Never set for the host, and cleared when a round starts,
        //when the player rejoins and when they become the host.
        public bool IsReady { get; set; }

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

    //Both ways (SocketDataType.PlayerReady): a player who is not the host says whether they are ready (PlayerId is
    //ignored then); the server tells everyone a player's ready state, or only the sender when it did not take the request.
    public class PlayerReadyItem
    {
        public int PlayerId { get; set; }
        public bool IsReady { get; set; }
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
        //The host's settings: a theme, or empty for a random one each round, and the words per round.
        public string Theme { get; set; } = string.Empty;
        public int WordCount { get; set; }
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
        //Both ways: the host asks for room settings (RoomSettingsItem); the server sends everyone the settings as they now are.
        RoomSettings = 12,
        //Both ways (PlayerReadyItem): a player says whether they are ready; the server tells everyone.
        PlayerReady = 13,
        //Both ways, no data: the host takes the room from the results back to the lobby; the server tells everyone,
        //and tells a player who rejoins while the room is in the lobby.
        BackToLobby = 14,
        //Server to client: a tie breaker started (TieBreakerItem). Older clients ignore it and wait for the results.
        TieBreaker = 15,
    }
}
