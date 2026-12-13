using System;
using System.Collections.Generic;
using System.Drawing;
using WordSearchBattleShared.Enums;

namespace WordSearchBattleShared.Models
{
    [Serializable]
    public struct SessionData
    {
        public SocketDataType DataType;
        public string Data;
    }

    //The Start payload. Servers with room settings ignore it and use those; older ones read it.
    [Serializable]
    public struct GameSettingsItem
    {
        public int WordCount;
        public string Theme;
    }

    //The room settings (RoomSettings messages). The host sends the first block, the whole set it wants;
    //the server sends everyone the settings as they now are, who the host is and the allowed ranges.
    [Serializable]
    public struct RoomSettingsItem
    {
        public int WordCount;
        //A theme from ThemeOptions (e.g. FantasyCreatures), or empty for a random theme each round.
        public string Theme;
        //The most letters a round's words may have; 0 means no cap. 0 from servers without it.
        public int MaxWordLength;
        public int MaxPlayers;
        public bool IsPublic;
        //0 means no time limit.
        public int TimeLimitSeconds;
        //A round that ends in a tie goes to a tie breaker. False from servers without it.
        public bool TieBreaker;

        //From the server only.
        public int MasterPlayerId;
        public List<string> ThemeOptions;
        public int MinWordCount;
        //Already capped at the words the chosen theme has.
        public int MaxWordCount;
        //The range of MaxWordLength: the shortest cap that leaves WordCount words, and the theme's longest word (a
        //cap there is no cap). Both 0 from servers without the setting.
        public int MinMaxWordLength;
        public int MaxMaxWordLength;
        //Never below the seats taken now.
        public int MinMaxPlayers;
        public int MaxMaxPlayers;
        public List<int> TimeLimitOptions;
    }

    [Serializable]
    public struct GameStartItem
    {
        public List<string> WordList;
        public string LetterGrid;
        public List<PlayerInfo> PlayerList;
        //Empty when a round starts; the words found so far when we rejoin mid-round.
        public List<WordItem> FoundWords;
        //The round's theme (e.g. FantasyCreatures). Empty from servers that do not send it.
        public string Theme;
        //Seconds of play left in the round, counted from when play begins; 0 when it has no time limit.
        public int SecondsRemaining;
        //How long until play begins (the 3-2-1 before the board unlocks); 0 once it has, or from servers without one.
        public int StartsInMilliseconds;
    }

    [Serializable]
    public struct WordItem
    {
        public string Word;
        public int StartX;
        public int StartY;
        public DirectionEnum Direction;
        public int PlayerId;
        public KnownColor Color;
    }

    [Serializable]
    public struct ColorPickerItem
    {
        public int PlayerId;
        public KnownColor OldColor;
        public KnownColor NewColor;
    }

    [Serializable]
    public struct PlayerJoinedInfo
    {
        public int PlayerCount;
        public string PlayerName;
        public int PlayerId;
    }

    [Serializable]
    public struct PlayerInfo
    {
        public int PlayerId;
        public string PlayerName;
        public KnownColor ColorEnum;
        public string RoomCode;
        //True while the player lost their connection and may still rejoin.
        public bool Disconnected;
        //The player said they are ready for the next round. Never set for the host; false from older servers.
        public bool IsReady;
    }

    //Our own details, sent on join and rejoin. The token lets us take our seat back after the connection drops.
    [Serializable]
    public struct PlayerDetailsItem
    {
        public int PlayerId;
        public string PlayerName;
        public KnownColor ColorEnum;
        public string RoomCode;
        public bool Disconnected;
        public string RejoinToken;
    }

    [Serializable]
    public struct PlayerConnectionItem
    {
        public int PlayerId;
        public bool Disconnected;
    }

    //PlayerReady messages: we say whether we are ready (PlayerId is not read); the server says a player's ready state.
    [Serializable]
    public struct PlayerReadyItem
    {
        public int PlayerId;
        public bool IsReady;
    }

    [Serializable]
    public struct PlayerListItem
    {
        public List<PlayerInfo> PlayerList;
    }

    [Serializable]
    public struct PlayerResultInfo
    {
        public string PlayerName;
        public KnownColor ColorEnum;
        public int WordsCorrect;
        public int PlayerId;
    }

    [Serializable]
    public struct GameEndingItem
    {
        public int SecondsRemaining;
        //The round ran out of time, rather than the last word being found.
        public bool TimeUp;
    }

    [Serializable]
    public struct EndData
    {
        public List<PlayerResultInfo> PlayerResultList;
        public List<int> WinnerIds;
        public List<string> WinnerNames;
        public bool IsTie;
        //The round went to a tie breaker: its hidden word, and the tied player who found it first (-1 when nobody
        //did, or when the other tied players left). False from servers without it.
        public bool TieBreaker;
        public string TieBreakerWord;
        public int TieBreakerWinnerId;
    }

    //A tie breaker started (TieBreaker messages): one more word is hidden on the board, not on the list, and the first
    //of these players to find it wins. Sent again when we rejoin while it is on.
    [Serializable]
    public struct TieBreakerItem
    {
        //The new board: the same size, the listed words where they were, the other letters drawn again.
        public string LetterGrid;
        public List<int> PlayerIds;
        public List<string> PlayerNames;
        //Letters in the hidden word.
        public int WordLength;
        public int SecondsRemaining;
    }

    [Serializable]
    public struct JoinRequestInfo
    {
        public string PlayerName;
        public string RoomCode;
        public bool IsPublic;
        //Set together to rejoin our seat after the connection dropped.
        public int PlayerId;
        public string RejoinToken;
    }

    //One room in the GET WordSearch/GetPublicGames response (REST, parsed with Newtonsoft).
    [Serializable]
    public struct PublicGameInfo
    {
        public string RoomCode;
        public List<string> PlayerNames;
        public int PlayerCount;
        public int MaxPlayers;
        //The host's settings: a theme, or empty for a random one each round, and the words a round has.
        //Empty and 0 from servers without room settings.
        public string Theme;
        public int WordCount;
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
        //We are leaving on purpose: remove us now instead of keeping our seat.
        Leave = 10,
        PlayerConnection = 11,
        //Both ways: the host asks for room settings; the server sends the settings as they now are.
        RoomSettings = 12,
        //Both ways: we say whether we are ready; the server says a player's ready state.
        PlayerReady = 13,
        //Both ways, no data: the host takes the room from the results back to the lobby; the server sends everyone there.
        BackToLobby = 14,
        //From the server: a tie breaker started.
        TieBreaker = 15
    }
}
