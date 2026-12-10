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
        Ending = 9
    }
}
