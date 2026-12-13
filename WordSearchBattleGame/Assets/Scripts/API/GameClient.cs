using WordSearchBattleShared.Models;
using System;
using System.Text;
using UnityEngine;
using NativeWebSocket;
using System.Collections;
using System.Linq;
using System.Drawing;
using Assets.Helpers;
using UnityEngine.Events;
using Assets.Scripts.GameData;
using Assets.Scripts.API;

namespace WordSearchBattleShared.API
{
    public class GameClient : MonoBehaviour
    {
        //The server keeps our seat this long after the connection drops.
        private const float RejoinSeconds = 30f;
        //How long one rejoin attempt may take to connect, and the pause between attempts.
        private const float RejoinAttemptTimeoutSeconds = 5f;
        private const float RejoinRetryDelaySeconds = 2f;

        private WebSocket socket;
        private JoinRequestInfo playerJoinInfo;
        private bool local;

        //Set once the server gave us a seat. The token lets us take it back if the connection drops.
        private bool hasSeat;
        private string rejoinToken;
        //Set by Disconnect: the coming close is on purpose, so we do not try to rejoin.
        private bool leaving;

        private Coroutine reconnecting;
        private bool attemptClosed;
        private bool attemptRefused;
        private ReconnectBanner reconnectBanner;

        public Action<GameStartItem> OnGameStart;
        public Action<PlayerJoinedInfo> OnPlayerJoined;
        public Action<WordItem> OnWordComplete;
        public Action<ColorPickerItem> OnColorPicked; 
        public Action<PlayerInfo> OnPlayerLeft;
        public Action<PlayerListItem> OnPlayerList;
        public Action<PlayerConnectionItem> OnPlayerConnection;
        public Action<GameEndingItem> OnGameEnding;
        public Action<EndData> OnGameComplete;
        public Action<RoomSettingsItem> OnRoomSettings;
        public Action<TieBreakerItem> OnTieBreaker;
        public Action<PlayerReadyItem> OnPlayerReady;
        //The host took the room back to the lobby (or we rejoined a room that is in the lobby).
        public Action OnBackToLobby;
        public PlayerInfo PlayerDetails = new();

        [SerializeField]
        private GameDataObject _gameDataObject;


        //The scene shows Room Setup on open and Server Select on close. Neither is raised while we rejoin:
        //a rejoin keeps the current screen, and only giving up on it raises OnSocketClose.
        public UnityEvent OnSocketOpen = new();
        public UnityEvent OnSocketClose = new();



        void Update()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            socket?.DispatchMessageQueue();
#endif
        }

        private void OnApplicationQuit()
        {
            Disconnect();
        }

        public void JoinRoomCode(bool local = false)
        {
            if (_gameDataObject != null)
                _gameDataObject.CreatedRoom = false;

            this.playerJoinInfo = new()
            {
                RoomCode = _gameDataObject?._roomCode,
                PlayerName = string.IsNullOrEmpty(_gameDataObject?._playerName) ? "default" : _gameDataObject?._playerName,
                IsPublic = true //Ignored by the server when joining an existing room.
            };
            ConnectToServer(local);
        }

        public void CreateRoom(bool local = false)
        {
            if (_gameDataObject != null)
                _gameDataObject.CreatedRoom = true;

            this.playerJoinInfo = new()
            {
                RoomCode = string.Empty,
                PlayerName = string.IsNullOrEmpty(_gameDataObject?._playerName) ? "default" : _gameDataObject?._playerName,
                IsPublic = _gameDataObject == null || _gameDataObject._isPublicRoom
            };
            ConnectToServer(local);
        }

        private void ConnectToServer(bool local)
        {
            try
            {
                Disconnect();
                this.local = local;
                if (_gameDataObject != null)
                    _gameDataObject.ClearRoomSettings();
                OpenSocket(rejoin: false);
                SendJoinRequest(playerJoinInfo);
            }
            catch (Exception ex)
            {
                Debug.LogError($"Connection error: {ex.Message}");
            }
        }

        private void OpenSocket(bool rejoin)
        {
            leaving = false;

            //Events from a socket we already replaced are ignored.
            var ws = new WebSocket($"wss://{(local ? Constants.LOCAL_SERVER_URI : Constants.SERVER_URI)}/ws");
            socket = ws;

            ws.OnMessage += (e) =>
            {
                if (ws != socket)
                    return;

                try
                {
                    var message = System.Text.Encoding.UTF8.GetString(e);
                    ReadSocketData(message);
                    //UnityMainThreadDispatcher.Instance().Enqueue(ReadSocketData(e.Data));
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            };

            ws.OnOpen += () =>
            {
                if (ws != socket || rejoin)
                    return;

                try
                {
                    OnSocketOpen?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                } 
            };

            ws.OnClose += (closeCode) =>
            {
                if (ws != socket)
                    return;

                try
                {
                    SocketClosed(closeCode);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            };

            ws.Connect();
        }

        private void SocketClosed(WebSocketCloseCode closeCode)
        {
            //A rejoin attempt failed; the rejoin loop decides what comes next.
            if (reconnecting != null)
            {
                attemptClosed = true;
                return;
            }

            //Lost the connection while in a room: the server keeps our seat for a while, so try to take it back.
            if (hasSeat && !leaving)
            {
                Debug.LogWarning($"Connection lost ({closeCode}), trying to rejoin room {PlayerDetails.RoomCode}.");
                reconnecting = StartCoroutine(Rejoin());
                return;
            }

            hasSeat = false;
            leaving = false;
            OnSocketClose?.Invoke();
        }

        private IEnumerator Rejoin()
        {
            var deadline = Time.realtimeSinceStartup + RejoinSeconds;
            GetReconnectBanner().Show(deadline);

            while (Time.realtimeSinceStartup < deadline)
            {
                attemptClosed = false;
                attemptRefused = false;

                try
                {
                    OpenSocket(rejoin: true);
                    SendJoinRequest(new JoinRequestInfo
                    {
                        RoomCode = PlayerDetails.RoomCode,
                        PlayerName = PlayerDetails.PlayerName,
                        PlayerId = PlayerDetails.PlayerId,
                        RejoinToken = rejoinToken,
                    });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Rejoin attempt failed: {ex.Message}");
                    attemptClosed = true;
                }

                //Success (our details arrive) stops this coroutine from ReceivedPlayerDetails.
                //Once connected we wait for the server's answer rather than drop a socket it may have given our seat to.
                var attemptEnd = Time.realtimeSinceStartup + RejoinAttemptTimeoutSeconds;
                yield return new WaitUntil(() => attemptClosed || attemptRefused ||
                                                 Time.realtimeSinceStartup >= deadline ||
                                                 (Time.realtimeSinceStartup >= attemptEnd && socket?.State != WebSocketState.Open));

                //The room or our seat is gone: no point trying again.
                if (attemptRefused)
                    break;

                AbandonSocket();

                var retryAt = Mathf.Min(deadline, Time.realtimeSinceStartup + RejoinRetryDelaySeconds);
                yield return new WaitUntil(() => Time.realtimeSinceStartup >= retryAt);
            }

            Debug.LogWarning($"Could not rejoin room {PlayerDetails.RoomCode}.");
            //A refusal already showed the server's reason.
            if (!attemptRefused)
                ErrorToast.Show("Could not get back into the room. Join it again with its code.", "Lost the room");
            AbandonSocket();
            reconnecting = null;
            reconnectBanner.Hide();
            hasSeat = false;
            OnSocketClose?.Invoke();
        }

        private void RejoinSucceeded()
        {
            Debug.Log($"Rejoined room {PlayerDetails.RoomCode}.");
            StopReconnecting();
        }

        //Returns whether a rejoin was running.
        private bool StopReconnecting()
        {
            if (reconnectBanner != null)
                reconnectBanner.Hide();

            if (reconnecting == null)
                return false;

            StopCoroutine(reconnecting);
            reconnecting = null;
            return true;
        }

        //Drops the current socket without raising its close event.
        private void AbandonSocket()
        {
            var ws = socket;
            socket = null;

            try
            {
                if (ws != null && (ws.State == WebSocketState.Open || ws.State == WebSocketState.Connecting))
                    ws.Close();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Could not close socket: {ex.Message}");
            }
        }

        private ReconnectBanner GetReconnectBanner()
        {
            if (reconnectBanner == null)
                reconnectBanner = ReconnectBanner.Create();

            return reconnectBanner;
        }

        //Leaving on purpose (the Leave buttons, quitting, a server error): the server frees our seat at once.
        public void Disconnect()
        {
            hasSeat = false;

            //An unanswered rejoin attempt may be still connecting (and so never raise a close event), so go to Server Select now.
            //Its first message must stay the join request, so no Leave message: the normal close tells the server we left.
            if (StopReconnecting())
            {
                AbandonSocket();
                OnSocketClose?.Invoke();
                return;
            }

            var ws = socket;
            if (ws != null && (ws.State == WebSocketState.Open || ws.State == WebSocketState.Connecting))
            {
                leaving = true;
                LeaveAndClose(ws);
            }
        }

        private async void LeaveAndClose(WebSocket ws)
        {
            try
            {
                if (ws.State == WebSocketState.Open)
                    await ws.Send(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new SessionData { DataType = SocketDataType.Leave })));

                await ws.Close();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private IEnumerator SendData(string dataString)
        {
            var ws = socket;
            if (ws == null)
                yield break;

            if (ws.State == WebSocketState.Connecting)
                yield return new WaitUntil(() => ws.State != WebSocketState.Connecting);

            //The close event handles a socket that never opened or dropped.
            if (ws.State != WebSocketState.Open)
            {
                Debug.LogWarning("Not connected, message not sent.");
                yield break;
            }

            try
            {
                byte[] data = Encoding.UTF8.GetBytes(dataString);
                ws.Send(data); //may use async to do an "On complete"
            }
            catch (Exception ex)
            {
                Debug.LogError($"Send data error: {ex.Message}");
            }
        }

        //While rejoining, the join request must be the first message on the socket, and the server would drop the rest anyway.
        private void SendGameData(string dataString)
        {
            if (reconnecting != null)
            {
                Debug.LogWarning("Rejoining the room, message not sent.");
                return;
            }

            StartCoroutine(SendData(dataString));
        }

        //The server's reason, in the words the Notebook boards use where they differ.
        private static string ErrorMessage(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return "The server closed the connection.";

            return reason == "Room not found."
                ? "That room doesn't exist any more. Check the code, or pick an open room."
                : reason;
        }

        //What the server refused: joining or making a room, or something once we were in one.
        private string ErrorTitle()
        {
            if (reconnecting != null)
                return "Lost the room";

            if (hasSeat)
                return "Something went wrong";

            var code = playerJoinInfo.RoomCode;
            return string.IsNullOrEmpty(code) ? "Can't start a room" : $"Can't join {code}";
        }

        private void ReadSocketData(string data)
        {
            try
            {
                var result = JsonUtility.FromJson<SessionData>(data);

                HandleSocketReceivedMessage(result);
            }
            catch (Exception ex)
            {
                Debug.LogError($"Unexpected error: {ex.Message}");
                Disconnect();
            }
        }

        private void SendJoinRequest(JoinRequestInfo joinInfo)
        {
            var data = JsonUtility.ToJson(joinInfo);
            StartCoroutine(SendData(data));
        }

        public void SendColorPickRequest(KnownColor color)
        {
            SessionData sessionData = new()
            {
                DataType = SocketDataType.ColorChanged,
                Data = color.ToIntString()
            };

            var data = JsonUtility.ToJson(sessionData);
            SendGameData(data);
        }

        public void SendWordFound(WordItem wordItem)
        {
            SessionData sessionData = new()
            {
                DataType = SocketDataType.WordCompleted,
                Data = JsonUtility.ToJson(wordItem)
            };

            var data = JsonUtility.ToJson(sessionData);
            SendGameData(data);
        }

        //Starts a round for everyone in the room, with the room settings. Only the host may; the server ignores anyone else.
        //The theme and word count are sent for servers without room settings; newer ones ignore them.
        public void SendGameStart()
        {
            var settings = _gameDataObject != null && _gameDataObject.HasRoomSettings ? _gameDataObject.RoomSettings : default;
            SendGameStart(settings.Theme, settings.WordCount);
        }

        //A server without room settings picks a random theme for an unknown one, and 10 words for a count of 0.
        private void SendGameStart(string theme, int wordCount)
        {
            GameSettingsItem gameSettings = new()
            {
                WordCount = wordCount,
                Theme = theme ?? string.Empty
            };

            SessionData sessionData = new()
            {
                DataType = SocketDataType.Start,
                Data = JsonUtility.ToJson(gameSettings)
            };

            var data = JsonUtility.ToJson(sessionData);
            SendGameData(data);
        }

        //Asks for new room settings (the host only). Nothing changes here until the server sends the settings back,
        //so the screen always shows what the server has.
        public void SendRoomSettings(RoomSettingsItem settings)
        {
            //Only the settings a host chooses; the server works out the rest.
            var request = new RoomSettingsItem
            {
                WordCount = settings.WordCount,
                Theme = settings.Theme ?? string.Empty,
                MaxWordLength = settings.MaxWordLength,
                MaxPlayers = settings.MaxPlayers,
                IsPublic = settings.IsPublic,
                TimeLimitSeconds = settings.TimeLimitSeconds,
                TieBreaker = settings.TieBreaker,
            };

            SessionData sessionData = new()
            {
                DataType = SocketDataType.RoomSettings,
                Data = JsonUtility.ToJson(request)
            };

            SendGameData(JsonUtility.ToJson(sessionData));
        }

        //Says whether we are ready for the next round (players who are not the host). Nothing changes here until the
        //server sends our ready state back.
        public void SendReady(bool isReady)
        {
            SessionData sessionData = new()
            {
                DataType = SocketDataType.PlayerReady,
                Data = JsonUtility.ToJson(new PlayerReadyItem { PlayerId = PlayerDetails.PlayerId, IsReady = isReady })
            };

            SendGameData(JsonUtility.ToJson(sessionData));
        }

        //Takes everyone from the results back to the lobby (the host only; the server ignores anyone else).
        public void SendBackToLobby()
            => SendGameData(JsonUtility.ToJson(new SessionData { DataType = SocketDataType.BackToLobby, Data = string.Empty }));

        private void HandleSocketReceivedMessage(SessionData message)
        {
            switch (message.DataType)
            {
                case SocketDataType.Start:
                    ReceiveGameStart(message.Data);
                    break;

                case SocketDataType.Ending:
                    ReceivedGameEnding(message.Data);
                    break;

                case SocketDataType.End:
                    ReceivedGameComplete(message.Data);
                    break;

                case SocketDataType.Error:
                    //The server sends a reason, e.g. "Room is full.", as a JSON string. It shows over Server Select, where we land.
                    var reason = message.Data?.Trim('"');
                    Debug.LogWarning($"Server error: {reason}");
                    ErrorToast.Show(ErrorMessage(reason), ErrorTitle());
                    //Our rejoin was refused: the rejoin loop gives up.
                    if (reconnecting != null)
                        attemptRefused = true;
                    else
                        Disconnect();
                    break;

                case SocketDataType.WordCompleted:
                    ReceivedWordCompleted(message.Data);
                    break;

                case SocketDataType.PlayerJoined:
                    ReceivedPlayerJoined(message.Data);
                    break;

                case SocketDataType.ColorChanged:
                    ReceivedColorChanged(message.Data);
                    break;

                case SocketDataType.PlayerDetails:
                    ReceivedPlayerDetails(message.Data);
                    break;

                case SocketDataType.PlayerLeft:
                    ReceivedPlayerLeft(message.Data);
                    break;

                case SocketDataType.PlayerList:
                    ReceivedPlayerList(message.Data);
                    break;

                case SocketDataType.PlayerConnection:
                    ReceivedPlayerConnection(message.Data);
                    break;

                case SocketDataType.RoomSettings:
                    OnRoomSettings?.Invoke(JsonUtility.FromJson<RoomSettingsItem>(message.Data));
                    break;

                case SocketDataType.TieBreaker:
                    OnTieBreaker?.Invoke(JsonUtility.FromJson<TieBreakerItem>(message.Data));
                    break;

                case SocketDataType.PlayerReady:
                    OnPlayerReady?.Invoke(JsonUtility.FromJson<PlayerReadyItem>(message.Data));
                    break;

                case SocketDataType.BackToLobby:
                    OnBackToLobby?.Invoke();
                    break;
            }
        }
        private void ReceivedGameComplete(string data)
        {
            //https://discussions.unity.com/t/how-to-deserialize-json-data-into-list/185912/2

            var result = JsonUtility.FromJson<EndData>(data);
            Debug.Log((result.IsTie ? "Tie between " : "Winner: ") + string.Join(", ", result.WinnerNames));

            OnGameComplete?.Invoke(result);
        }

        private void ReceivedGameEnding(string data)
            => OnGameEnding?.Invoke(JsonUtility.FromJson<GameEndingItem>(data));

        private void ReceivedPlayerDetails(string data)
        {
            var details = JsonUtility.FromJson<PlayerDetailsItem>(data);
            this.PlayerDetails = new PlayerInfo
            {
                PlayerId = details.PlayerId,
                PlayerName = details.PlayerName,
                ColorEnum = details.ColorEnum,
                RoomCode = details.RoomCode,
            };
            rejoinToken = details.RejoinToken;
            hasSeat = !string.IsNullOrEmpty(rejoinToken);

            _gameDataObject.SetRoomCode(this.PlayerDetails.RoomCode);
            _gameDataObject.SetPlayerName(this.PlayerDetails.PlayerName);

            //The server sends the player list and, mid-round, the board right after this.
            if (reconnecting != null)
                RejoinSucceeded();
        }

        private void ReceivedColorChanged(string data)
            => OnColorPicked?.Invoke(JsonUtility.FromJson<ColorPickerItem>(data));

        private void ReceiveGameStart(string data)
            => OnGameStart?.Invoke(JsonUtility.FromJson<GameStartItem>(data));

        private void ReceivedWordCompleted(string data)
            => OnWordComplete?.Invoke(JsonUtility.FromJson<WordItem>(data));

        private void ReceivedPlayerJoined(string data)
            => OnPlayerJoined?.Invoke(JsonUtility.FromJson<PlayerJoinedInfo>(data));

        private void ReceivedPlayerList(string data)
            => OnPlayerList?.Invoke(JsonUtility.FromJson<PlayerListItem>(data));

        private void ReceivedPlayerLeft(string data)
            => OnPlayerLeft?.Invoke(JsonUtility.FromJson<PlayerInfo>(data));

        private void ReceivedPlayerConnection(string data)
            => OnPlayerConnection?.Invoke(JsonUtility.FromJson<PlayerConnectionItem>(data));

    }

}
