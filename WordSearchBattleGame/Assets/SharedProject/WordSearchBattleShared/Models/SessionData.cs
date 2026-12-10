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

    [Serializable]
    public struct GameSettingsItem
    {
        public int WordCount;
        public string Theme;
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
    }

    [Serializable]
    public struct EndData
    {
        public List<PlayerResultInfo> PlayerResultList;
        public List<int> WinnerIds;
        public List<string> WinnerNames;
        public bool IsTie;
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
        PlayerConnection = 11
    }
}
