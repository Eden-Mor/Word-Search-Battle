using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using WordSearchBattleShared.Models;

namespace Assets.Scripts.GameData
{
    public class GameDataObject : MonoBehaviour
    {
        //NEEDS TO BE CHANGED TO SERIALIZEDOBJECT

        [SerializeField] public List<string> _wordList;
        [SerializeField] public char[,] _letterGrid;
        [SerializeField] public string _roomCode;
        [SerializeField] public string _playerName;
        //Whether a room created by this player is listed publicly (set by the Public Room toggle).
        [SerializeField] public bool _isPublicRoom = true;
        [SerializeField] public List<PlayerInfo> _playerList = new();
        public UnityEvent<bool> OnServerListChanged;
        public UnityEvent<PlayerInfo?, bool> OnPlayerListChanged;

        public UnityEvent<string> RoomCodeChanged;
        public List<PublicGameInfo> ServerList { get; set; } = new();

        public void ServerListChanged(bool resultOk, List<PublicGameInfo> serverRes)
        {
            ServerList = serverRes;
            OnServerListChanged?.Invoke(resultOk);
        }

        public void ChangePlayerList(List<PlayerInfo> playerList)
        {
            _playerList = playerList;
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
        {
            var playerIndex = _playerList.FindIndex(x => x.PlayerId == playerId);
            if (playerIndex < 0)
                return;

            var player = _playerList[playerIndex];
            player.Disconnected = disconnected;
            _playerList[playerIndex] = player;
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
    }
}
