using System;
using System.Collections.Generic;
using System.Drawing;
using UnityEngine;
using UnityEngine.Events;
using WordSearchBattleShared.Models;

namespace Assets.Scripts.GameData
{
    //A word someone found this round, in the order they were found (as far as this client saw them).
    public struct FoundWord
    {
        public string Word;
        public int PlayerId;
        public string PlayerName;
        public KnownColor Color;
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

        //This round's finds, oldest first. Cleared when a round starts.
        public List<FoundWord> FoundWords { get; } = new();

        //When the round runs out of time (Time.unscaledTime), or -1 when it has no time limit.
        public float RoundEndsAt { get; private set; } = -1f;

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

        //secondsRemaining: 0 when the round has no time limit.
        public void StartRound(List<string> wordList, char[,] letterGrid, string theme, int secondsRemaining = 0)
        {
            _wordList = wordList ?? new();
            _letterGrid = letterGrid;
            RoundTheme = theme ?? string.Empty;
            RoundEndsAt = secondsRemaining > 0 ? Time.unscaledTime + secondsRemaining : -1f;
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

        public void AddFoundWord(FoundWord found)
        {
            //A word is found once; the server may repeat it (e.g. after a rejoin).
            if (FoundWords.Exists(x => x.Word == found.Word))
                return;

            FoundWords.Add(found);
            WordFound?.Invoke(found);
        }
    }
}
