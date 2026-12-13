using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using WordSearchBattleShared.Enums;
using WordSearchBattleShared.Models;

namespace Assets.Scripts.GameData
{
    //A word someone found this round, in the order they were found (as far as this client saw them). A word that is
    //in the grid twice can be found twice, by the same player or by two, so a find is a word at a place on the board.
    public struct FoundWord
    {
        public string Word;
        public int StartX;
        public int StartY;
        public DirectionEnum Direction;
        public int PlayerId;
        public string PlayerName;
        public KnownColor Color;

        public bool SamePlace(FoundWord other)
            => Word == other.Word && StartX == other.StartX && StartY == other.StartY && Direction == other.Direction;
    }

    public class GameDataObject : MonoBehaviour
    {
        //NEEDS TO BE CHANGED TO SERIALIZEDOBJECT

        [SerializeField] public List<string> _wordList;
        [SerializeField] public char[,] _letterGrid;
        [SerializeField] public string _roomCode;
        [SerializeField] public string _playerName;
        //Whether a room created by this player is listed publicly (the Private room checkbox on Home).
        [SerializeField] public bool _isPublicRoom = true;
        [SerializeField] public List<PlayerInfo> _playerList = new();
        public UnityEvent<bool> OnServerListChanged;
        public UnityEvent<PlayerInfo?, bool> OnPlayerListChanged;

        public UnityEvent<string> RoomCodeChanged;
        public List<PublicGameInfo> ServerList { get; set; } = new();

        //Whether we made the current room (so we know if it is public or private).
        public bool CreatedRoom { get; set; }

        //The theme this player last asked for when starting a round (used if the server does not say which it chose).
        public string RequestedTheme { get; set; } = string.Empty;

        //The round's theme (server name, e.g. FantasyCreatures). Empty if the server did not say.
        public string RoundTheme { get; private set; } = string.Empty;

        //This round's finds, oldest first: every find, so a word in the grid twice can be here twice. Cleared when a
        //round starts.
        public List<FoundWord> FoundWords { get; } = new();

        //How many of the round's words have been found at least once.
        //The tie breaker's word is not on the list, so it is not counted.
        public int FoundWordCount => FoundWords.Select(x => x.Word).Where(x => _wordList != null && _wordList.Contains(x)).Distinct().Count();

        //When the round runs out of time (Time.unscaledTime), or -1 when it has no time limit.
        public float RoundEndsAt { get; private set; } = -1f;

        //When play begins (Time.unscaledTime): until then the board is locked under the start countdown.
        public float RoundStartsAt { get; private set; } = -1f;
        public bool IsCountingIn => Time.unscaledTime < RoundStartsAt;

        //The room settings as the server last sent them. Until they arrive (or from a server without room settings)
        //HasRoomSettings is false, and anyone may start a round.
        public RoomSettingsItem RoomSettings { get; private set; }
        public bool HasRoomSettings { get; private set; }
        public event Action RoomSettingsChanged;

        //The host's player id, or -1 when the server has not said.
        public int HostPlayerId => HasRoomSettings ? RoomSettings.MasterPlayerId : -1;

        //Whether this player may change the room settings and start rounds.
        public bool CanStart(int playerId)
            => !HasRoomSettings || RoomSettings.MasterPlayerId == playerId;

        //A new board arrived: the word list, letters and theme are set and FoundWords is empty.
        public event Action RoundStarted;

        //The round ended in a tie and went to a tie breaker: TieBreaker says who is in it and how long the hidden word
        //is, and the board has new letters. Cleared when a round starts.
        public bool InTieBreaker { get; private set; }
        public TieBreakerItem TieBreaker { get; private set; }
        public event Action TieBreakerStarted;

        //Whether this player may find the tie breaker's word.
        public bool IsInTieBreaker(int playerId)
            => InTieBreaker && TieBreaker.PlayerIds != null && TieBreaker.PlayerIds.Contains(playerId);
        public event Action<FoundWord> WordFound;

        public void ServerListChanged(bool resultOk, List<PublicGameInfo> serverRes)
        {
            ServerList = serverRes;
            OnServerListChanged?.Invoke(resultOk);
        }

        public void ChangePlayerList(List<PlayerInfo> playerList)
        {
            _playerList = playerList ?? new();
            OnPlayerListChanged?.Invoke(null, true);
        }

        public void AddPlayer(PlayerJoinedInfo player)
        {
            //Already known (e.g. from the player list sent on join).
            if (_playerList.Exists(x => x.PlayerId == player.PlayerId))
                return;

            var playerInfo = new PlayerInfo
            {
                PlayerId = player.PlayerId,
                PlayerName = player.PlayerName,
                ColorEnum = KnownColor.Transparent,
            };

            _playerList.Add(playerInfo);
            OnPlayerListChanged?.Invoke(playerInfo, true);
        }

        public void RemovePlayer(PlayerInfo player)
        {
            var playerIndex = _playerList.FindIndex(0, x => x.PlayerId == player.PlayerId);
            if (playerIndex < 0)
                return;

            _playerList.RemoveAt(playerIndex);
            OnPlayerListChanged?.Invoke(player, false);
        }

        //A player lost their connection (their seat is kept for a while) or came back.
        public void SetPlayerDisconnected(int playerId, bool disconnected)
            => UpdatePlayer(playerId, player =>
            {
                player.Disconnected = disconnected;
                return player;
            });

        //A player picked a marker.
        public void SetPlayerColor(int playerId, KnownColor color)
            => UpdatePlayer(playerId, player =>
            {
                player.ColorEnum = color;
                return player;
            });

        //A player said whether they are ready for the next round.
        public void SetPlayerReady(int playerId, bool isReady)
            => UpdatePlayer(playerId, player =>
            {
                player.IsReady = isReady;
                return player;
            });

        public bool IsPlayerReady(int playerId)
            => _playerList.Exists(x => x.PlayerId == playerId && x.IsReady);

        //The players other than the host, and how many of them are ready. A player who is away does not count as ready.
        //None while the server has not said who the host is (servers without room settings have no ready state either).
        public (int ready, int others) ReadyCount()
        {
            if (!HasRoomSettings)
                return (0, 0);

            var hostId = HostPlayerId;
            var others = _playerList.Where(x => x.PlayerId != hostId).ToList();
            return (others.Count(x => x.IsReady && !x.Disconnected), others.Count);
        }

        //The host's name, or null when the server has not said who the host is.
        public string HostName()
        {
            var hostId = HostPlayerId;
            var index = _playerList.FindIndex(x => x.PlayerId == hostId);
            return index < 0 ? null : _playerList[index].PlayerName;
        }

        private void UpdatePlayer(int playerId, Func<PlayerInfo, PlayerInfo> change)
        {
            var playerIndex = _playerList.FindIndex(x => x.PlayerId == playerId);
            if (playerIndex < 0)
                return;

            _playerList[playerIndex] = change(_playerList[playerIndex]);
            OnPlayerListChanged?.Invoke(null, true);
        }

        public void SetRoomCode(string roomCode)
        {
            _roomCode = roomCode;
            RoomCodeChanged?.Invoke(roomCode);
        }

        public void SetPlayerName(string playerName)
            => _playerName = playerName;

        public void SetIsPublicRoom(bool isPublic)
            => _isPublicRoom = isPublic;

        public void SetRoomSettings(RoomSettingsItem settings)
        {
            RoomSettings = settings;
            HasRoomSettings = true;
            RoomSettingsChanged?.Invoke();
        }

        //Joining or making another room: the last room's settings and host no longer apply.
        public void ClearRoomSettings()
        {
            RoomSettings = default;
            HasRoomSettings = false;
            RoomSettingsChanged?.Invoke();
        }

        //secondsRemaining: seconds of play, from when play begins; 0 when the round has no time limit.
        //startsInMilliseconds: how long the start countdown has left; 0 when play has begun.
        public void StartRound(List<string> wordList, char[,] letterGrid, string theme, int secondsRemaining = 0, int startsInMilliseconds = 0)
        {
            _wordList = wordList ?? new();
            _letterGrid = letterGrid;
            RoundTheme = theme ?? string.Empty;
            RoundStartsAt = Time.unscaledTime + Mathf.Max(0, startsInMilliseconds) / 1000f;
            RoundEndsAt = secondsRemaining > 0 ? RoundStartsAt + secondsRemaining : -1f;
            FoundWords.Clear();
            InTieBreaker = false;
            TieBreaker = default;
            RoundStarted?.Invoke();
        }

        //letterGrid: the tie breaker's board, the same size as the round's.
        public void StartTieBreaker(TieBreakerItem tieBreaker, char[,] letterGrid)
        {
            _letterGrid = letterGrid;
            TieBreaker = tieBreaker;
            InTieBreaker = true;
            RoundEndsAt = tieBreaker.SecondsRemaining > 0 ? Time.unscaledTime + tieBreaker.SecondsRemaining : -1f;
            TieBreakerStarted?.Invoke();
        }

        //False when this find was already known: the server may repeat one (e.g. after a rejoin).
        public bool AddFoundWord(FoundWord found)
        {
            if (FoundWords.Exists(x => x.SamePlace(found)))
                return false;

            FoundWords.Add(found);
            WordFound?.Invoke(found);
            return true;
        }
    }
}
