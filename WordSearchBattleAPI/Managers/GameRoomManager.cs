using WordSearchBattleShared.Global;
using System.Text.Json;
using System.Text;
using WordSearchBattleAPI.Database;
using WordSearchBattleAPI.Models;
using System.Net.WebSockets;
using WordSearchBattleAPI.Helper;
using System.Collections.Concurrent;
using System.Drawing;
using WordSearchBattleShared.Enums;
using WordSearchBattleAPI.Algorithm;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace WordSearchBattleAPI.Managers
{
    public class GameRoomManager(JoinRequestInfo masterPlayerInfo, Func<string, CancellationToken, Task> removeRoomAsync, IServiceProvider serviceProvider)
    {
        //How long a player who lost their connection keeps their seat (name, color, score, master role) to rejoin it.
        public static readonly TimeSpan RejoinGracePeriod = TimeSpan.FromSeconds(30);

        //One seat per player, by player id. A seat outlives its socket while the player may still rejoin.
        private class PlayerSeat(PlayerResultInfo info, string rejoinToken)
        {
            public PlayerResultInfo Info { get; } = info;
            public string RejoinToken { get; } = rejoinToken;
            //Null while the player is disconnected.
            public WebSocket? Socket { get; set; }
            //Running while the player is disconnected; removes the seat when it runs out.
            public CancellationTokenSource? GraceTimer { get; set; }
            public bool IsConnected => Socket != null;
        }

        private readonly ConcurrentDictionary<int, PlayerSeat> seats = [];
        //Guards seat changes that must happen together: (dis)connecting, rejoining, removing and closing the room.
        private readonly object seatLock = new();
        private bool roomClosed = false;
        private CancellationToken roomToken = CancellationToken.None;

        //What a player rejoining mid-round needs to redraw the board.
        private readonly List<WordItem> foundWords = [];
        private readonly object foundWordsLock = new();
        private EndDataItem? lastEndData;
        //The theme of the round being played, sent again to players who rejoin mid-round.
        private string? roundTheme;
        //The longest word the round being played may have, so the tie breaker's words keep to it too.
        private int roundMaxWordLength = int.MaxValue;

        private SemaphoreSlim pickColorSemaphor = new(1, 1);
        private SemaphoreSlim wordCompleteSemaphor = new(1, 1);
        private SemaphoreSlim joinSemaphor = new(1, 1);
        private CancellationTokenSource gameFinishedCancellationTokenSource = new();
        private bool gameEnding = false;
        //How long a round takes to end, which the players see counted down. After the last word it is long enough to see
        //the word land and who found it before the 3-2-1 (clients count down the last 3 seconds over the board).
        //When time is up there is no last word to see, and words found meanwhile still count, so it stays short.
        private const int LastWordEndingSeconds = 5;
        private const int TimeUpEndingSeconds = 3;
        private int playerIdCounter = 0;

        //The player who may change the room settings and start rounds: the room's creator, then whoever it is handed to.
        //Changed under seatLock. -1 until the first seat is made.
        private int masterPlayerId = -1;
        //When play begins in the round being dealt: words found before it are ignored. See RoundClock.
        private DateTime? roundStartsAtUtc;
        //When the round being played runs out of time; null when it has no time limit or no round is on.
        //During a tie breaker, when the tie breaker runs out.
        private DateTime? roundEndsAtUtc;

        //This round's tie breaker (issue #37), or null when it has had none. Kept until the next round starts, so a
        //round has one at most. Started, decided and read for finds under wordCompleteSemaphor.
        private TieBreakerState? tieBreaker;

        private class TieBreakerState(List<int> playerIds, string target, TieBreakerItem item)
        {
            //The tied players: the only ones who may find the word.
            public List<int> PlayerIds { get; } = playerIds;
            public string Target { get; } = target;
            //What the players were sent, for those who rejoin.
            public TieBreakerItem Item { get; } = item;
            //Found, out of time, or down to one tied player: the results follow, and no more finds count.
            public bool Decided { get; set; }
            public int WinnerId { get; set; } = -1;
        }

        private IEnumerable<PlayerResultInfo> Players => seats.Values.Select(x => x.Info).OrderBy(x => x.PlayerId);

        private IEnumerable<WebSocket> ConnectedSockets => seats.Values.Select(x => x.Socket).OfType<WebSocket>();

        private PlayerSeat? FindSeat(WebSocket socket) => seats.Values.FirstOrDefault(x => x.Socket == socket);

        #region Startup

        public void Initialize(CancellationToken token)
        {
            roomToken = token;
            _ = CleanupSocketsAsync(token);
        }

        //Catches sockets that died without their read loop noticing.
        public async Task CleanupSocketsAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), token);

                    foreach (var socket in ConnectedSockets)
                        if (socket.State != WebSocketState.Open && socket.State != WebSocketState.Connecting)
                            SocketLost(socket);
                }
            }
            catch (OperationCanceledException)
            {
                //The room was removed.
            }
        }

        //Every way a socket can die (read loop ended, failed send, cleanup sweep) ends here, except a deliberate leave.
        //The seat is kept for RejoinGracePeriod so the player can come back with their rejoin token.
        private void SocketLost(WebSocket socket)
        {
            PlayerSeat? seat;
            CancellationTokenSource graceTimer;

            lock (seatLock)
            {
                //Already handled, or the seat was taken back by a newer socket.
                seat = FindSeat(socket);
                if (seat == null)
                    return;

                seat.Socket = null;
                seat.Info.Disconnected = true;
                StopGraceTimer(seat);
                graceTimer = CancellationTokenSource.CreateLinkedTokenSource(roomToken);
                seat.GraceTimer = graceTimer;
            }

            ConsoleLog.WriteLine($"Player {seat.Info.PlayerName} lost connection to room {masterPlayerInfo.RoomCode}, keeping their seat for {RejoinGracePeriod.TotalSeconds}s.");

            _ = SendOutPlayerConnectionAsync(seat.Info, CancellationToken.None);
            _ = RemoveSeatAfterGracePeriodAsync(seat, graceTimer.Token);
        }

        private async Task RemoveSeatAfterGracePeriodAsync(PlayerSeat seat, CancellationToken token)
        {
            try
            {
                await Task.Delay(RejoinGracePeriod, token);
            }
            catch (OperationCanceledException)
            {
                //The player rejoined, or the room was removed.
                return;
            }

            if (RemoveSeat(seat, () => !seat.IsConnected && !token.IsCancellationRequested))
                ConsoleLog.WriteLine($"Player {seat.Info.PlayerName} did not rejoin room {masterPlayerInfo.RoomCode} in time.");
        }

        //A deliberate leave: the seat goes at once.
        private void PlayerLeft(WebSocket socket)
        {
            PlayerSeat? seat;
            lock (seatLock)
                seat = FindSeat(socket);

            if (seat != null && RemoveSeat(seat, () => seat.Socket == socket))
                ConsoleLog.WriteLine($"Player {seat.Info.PlayerName} left room {masterPlayerInfo.RoomCode}.");
        }

        //Removes the seat for good. Removes the room when it was the last seat.
        private bool RemoveSeat(PlayerSeat seat, Func<bool> stillApplies)
        {
            bool roomIsEmpty;
            bool masterChanged = false;
            //The new host, when they had said they were ready: the host has no ready mark.
            PlayerInfo? newMasterNoLongerReady = null;

            lock (seatLock)
            {
                if (!stillApplies() || !seats.TryRemove(new KeyValuePair<int, PlayerSeat>(seat.Info.PlayerId, seat)))
                    return false;

                seat.Socket = null;
                StopGraceTimer(seat);

                roomIsEmpty = seats.IsEmpty;
                if (roomIsEmpty)
                    roomClosed = true;
                //Hand the master role to someone else, preferring a connected player.
                else if (seat.Info.PlayerId == masterPlayerId)
                {
                    masterPlayerId = seats.Values.OrderBy(x => !x.IsConnected).ThenBy(x => x.Info.PlayerId).First().Info.PlayerId;
                    masterChanged = true;

                    var newMaster = seats[masterPlayerId].Info;
                    if (newMaster.IsReady)
                    {
                        newMaster.IsReady = false;
                        newMasterNoLongerReady = newMaster;
                    }
                }
            }

            if (roomIsEmpty)
            {
                //We do not want this to get cancelled. The room's removal deletes all its player rows.
                _ = removeRoomAsync?.Invoke(masterPlayerInfo.RoomCode!, CancellationToken.None);
                return true;
            }

            if (masterChanged)
                ConsoleLog.WriteLine($"Player {masterPlayerId} is now the host of room {masterPlayerInfo.RoomCode}.");

            _ = RemovePlayerGameSessionAsync(seat.Info);
            _ = SendOutPlayerLeftAndSettingsAsync(seat.Info, newMasterNoLongerReady);
            _ = TieBreakerPlayerLeftAsync(seat.Info.PlayerId);
            return true;
        }

        //The settings go out after the player left, so a new host and the smaller seat count reach everyone.
        private async Task SendOutPlayerLeftAndSettingsAsync(PlayerInfo player, PlayerInfo? noLongerReady)
        {
            await SendOutPlayerLeftAsync(player, CancellationToken.None);
            await SendOutRoomSettingsAsync(CancellationToken.None);
            if (noLongerReady != null)
                await SendOutPlayerReadyAsync(noLongerReady, CancellationToken.None);
        }

        private static void StopGraceTimer(PlayerSeat seat)
        {
            seat.GraceTimer?.Cancel();
            seat.GraceTimer?.Dispose();
            seat.GraceTimer = null;
        }


        public async Task AddClientAsync(WebSocket socket, PlayerResultInfo info, CancellationToken token)
        {
            //Wait until we are fully connected before sending data to prevent race conditions
            while (socket.State == WebSocketState.Connecting)
                await Task.Delay(100, token);

            //One join at a time, so two players cannot both take the last seat or the same name.
            //A disconnected player's seat still counts: it is theirs until they rejoin or the grace period ends.
            bool roomIsFull = false;
            PlayerSeat seat;
            await joinSemaphor.WaitAsync(token);
            try
            {
                using var scope = serviceProvider.CreateScope();
                var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
                var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
                var maxPlayers = gameSession?.MaxPlayers ?? GameSession.DefaultMaxPlayers;

                lock (seatLock)
                {
                    if (roomClosed || seats.Count >= maxPlayers)
                    {
                        roomIsFull = true;
                        seat = null!;
                    }
                    else
                    {
                        info.PlayerId = GetNextPlayerId();
                        FindAndReplacePlayerName(info);

                        seat = new PlayerSeat(info, Guid.NewGuid().ToString("N")) { Socket = socket };
                        if (!seats.TryAdd(info.PlayerId, seat))
                        {
                            ConsoleLog.WriteLine($"Socket was not added to game session {masterPlayerInfo.RoomCode}.");
                            return;
                        }

                        //The first seat is the room's creator.
                        if (masterPlayerId == -1)
                            masterPlayerId = info.PlayerId;
                    }
                }

                //Only the room list reads these rows, so a failure here must not stop the player from playing.
                if (!roomIsFull)
                {
                    try
                    {
                        if (gameSession != null)
                        {
                            gameContext.PlayerGameSessions.Add(new PlayerGameSession
                            {
                                GameSessionId = gameSession.GameSessionId,
                                PlayerId = info.PlayerId,
                                PlayerName = info.PlayerName,
                            });
                            await gameContext.SaveChangesAsync(token);
                        }
                    }
                    catch (Exception ex)
                    {
                        ConsoleLog.WriteLine($"Could not add player {info.PlayerName} to room {masterPlayerInfo.RoomCode} in the database: {ex.Message}");
                    }
                }
            }
            finally
            {
                joinSemaphor.Release();
            }

            if (roomIsFull)
            {
                ConsoleLog.WriteLine($"Room {masterPlayerInfo.RoomCode} is full, player {info.PlayerName} was turned away.");
                await RefuseSocketAsync(socket, "Room is full.");
                return;
            }

            ConsoleLog.WriteLine($"Socket added to game session {masterPlayerInfo.RoomCode}.");

            await SendPlayerJoinedDataAsync(info, token);
            await SendPlayerDetails(seat, socket, token);
            await SendPlayerListAsync(socket, token);
            //To everyone: the joiner needs the settings, and the others the new lowest player limit.
            await SendOutRoomSettingsAsync(token);
            await DealInDuringCountdownAsync(seat, socket, token);
            await ReadStreamRecursivelyAsync(socket, info, token);
        }

        //Puts a player back in the seat they lost, if the id and token match a seat in this room.
        public async Task RejoinClientAsync(WebSocket socket, int playerId, string rejoinToken, CancellationToken token)
        {
            while (socket.State == WebSocketState.Connecting)
                await Task.Delay(100, token);

            PlayerSeat? seat;
            WebSocket? oldSocket = null;
            bool wasReady = false;

            lock (seatLock)
            {
                if (roomClosed || !seats.TryGetValue(playerId, out seat) || !TokensMatch(seat.RejoinToken, rejoinToken))
                    seat = null;
                else
                {
                    //The old socket may not have noticed it is dead yet; the seat moves to the new one either way.
                    oldSocket = seat.Socket;
                    seat.Socket = socket;
                    seat.Info.Disconnected = false;
                    StopGraceTimer(seat);

                    //Coming back, the player says again when they are ready.
                    wasReady = seat.Info.IsReady;
                    seat.Info.IsReady = false;
                }
            }

            if (seat == null)
            {
                ConsoleLog.WriteLine($"Player {playerId} could not rejoin room {masterPlayerInfo.RoomCode}: no matching seat.");
                await RefuseSocketAsync(socket, "Could not rejoin the room.");
                return;
            }

            //Its read loop then ends, and finds the seat no longer belongs to it.
            if (oldSocket != null)
                try { oldSocket.Abort(); } catch { }

            ConsoleLog.WriteLine($"Player {seat.Info.PlayerName} rejoined room {masterPlayerInfo.RoomCode}.");

            await SendPlayerDetails(seat, socket, token);
            await SendPlayerListAsync(socket, token);
            await SendRoomSettingsAsync(socket, token);
            await SendGameStateAsync(socket, token);
            await SendOutPlayerConnectionAsync(seat.Info, token);
            if (wasReady)
                await SendOutPlayerReadyAsync(seat.Info, token);
            await ReadStreamRecursivelyAsync(socket, seat.Info, token);
        }

        private static bool TokensMatch(string expected, string actual)
            => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));

        //Tells a socket why it cannot play here, then closes it.
        public static async Task RefuseSocketAsync(WebSocket socket, string reason)
        {
            try
            {
                var sessionData = new SessionData { DataType = SocketDataType.Error, Data = JsonSerializer.Serialize(reason) };
                var data = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(sessionData));
                await socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None);
                await socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, reason, CancellationToken.None);
            }
            catch (Exception ex)
            {
                ConsoleLog.WriteLine($"Could not refuse socket ({reason}): {ex.Message}");
            }
        }

        private void FindAndReplacePlayerName(PlayerResultInfo info)
        {
            FindAndReplacePlayerName(info, 0);

            void FindAndReplacePlayerName(PlayerResultInfo info, int dupCount)
            {
                if (dupCount == 0)
                {
                    if (Players.Any(x => x.PlayerName == info.PlayerName))
                        FindAndReplacePlayerName(info, dupCount + 1);
                    else
                        return;
                }
                else
                {
                    if (Players.Any(x => x.PlayerName == info.PlayerName + " " + dupCount))
                        FindAndReplacePlayerName(info, dupCount + 1);
                    else
                        info.PlayerName += " " + (dupCount + 1);
                }
            }
        }
        #endregion

        private async Task RemovePlayerGameSessionAsync(PlayerInfo player)
        {
            try
            {
                using var scope = serviceProvider.CreateScope();
                var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();

                await gameContext.PlayerGameSessions
                                 .Where(x => x.PlayerId == player.PlayerId &&
                                             gameContext.GameSessions.Any(s => s.GameSessionId == x.GameSessionId && s.RoomCode == masterPlayerInfo.RoomCode))
                                 .ExecuteDeleteAsync();
            }
            catch (Exception ex)
            {
                ConsoleLog.WriteLine($"Could not remove player {player.PlayerName} from room {masterPlayerInfo.RoomCode} in the database: {ex.Message}");
            }
        }

        public int GetNextPlayerId()
        {
            playerIdCounter++;
            return playerIdCounter - 1;
        }

        #region Socket Read/Write
        private async Task SendDataToUserAsync(SocketDataType dataType, object dataToSend, WebSocket socket, CancellationToken token)
            => await SendDataToSocketsAsync(dataType, dataToSend, [socket], token);

        private async Task SendDataToUsersAsync(SocketDataType dataType, object dataToSend, CancellationToken token)
            => await SendDataToSocketsAsync(dataType, dataToSend, ConnectedSockets.ToList(), token);

        private async Task SendDataToSocketsAsync(SocketDataType dataType, object dataToSend, IEnumerable<WebSocket> sockets, CancellationToken token)
        {
            SessionData sessionData = new()
            {
                DataType = dataType,
                Data = JsonSerializer.Serialize(dataToSend)
            };

            byte[] data = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(sessionData));
            List<WebSocket> lostSockets = [];

            foreach (var socket in sockets)
            {
                try
                {
                    //State is never 'Connecting' here, we previously await for it to be open.
                    if (socket.State != WebSocketState.Open)
                    {
                        lostSockets.Add(socket);
                        continue;
                    }

                    await socket.SendAsync(new ArraySegment<byte>(data, 0, data.Length),
                                               WebSocketMessageType.Text,
                                               true,
                                               token);
                }
                catch (Exception ex)
                {
                    ConsoleLog.WriteLine($"Send failed in room {masterPlayerInfo.RoomCode}: {ex.Message}");
                    //Ends the socket's read loop too.
                    try { socket.Abort(); } catch { }
                    lostSockets.Add(socket);
                }
            }

            foreach (var socket in lostSockets)
                SocketLost(socket);
        }


        public async Task ReadStreamRecursivelyAsync(WebSocket socket, PlayerResultInfo playerInfo, CancellationToken token)
        {
            //A Leave message, or a normal close from the client, removes the player at once. Anything else keeps their seat.
            bool leftOnPurpose = false;

            try
            {
                WebSocketReceiveResult receiveResult = new(0, WebSocketMessageType.Text, true);

                while (!token.IsCancellationRequested && !receiveResult.CloseStatus.HasValue)
                {
                    byte[] buffer = new byte[1024];

                    receiveResult = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);

                    if (receiveResult.MessageType == WebSocketMessageType.Close)
                    {
                        leftOnPurpose = receiveResult.CloseStatus == WebSocketCloseStatus.NormalClosure;
                        ConsoleLog.WriteLine($"Socket closed by client ({receiveResult.CloseStatus}) in room {masterPlayerInfo.RoomCode}, player {playerInfo.PlayerName}.");
                        break;
                    }

                    if (socket.State != WebSocketState.Open || receiveResult.Count == 0)
                    {
                        ConsoleLog.WriteLine($"Socket disconnected from room {masterPlayerInfo.RoomCode}, player {playerInfo.PlayerName}.");
                        break;
                    }

                    var message = Encoding.UTF8.GetString(buffer, 0, receiveResult.Count);

                    var result = JsonSerializer.Deserialize<SessionData>(message);
                    if (result?.DataType == SocketDataType.Leave)
                    {
                        leftOnPurpose = true;
                        break;
                    }

                    if (result != null)
                        _ = HandleServerReceivedMessageAsync(result, playerInfo, socket, token);
                }
            }
            catch (Exception ex)
            {
                ConsoleLog.WriteLine($"Error reading from socket: {ex.Message}, room {masterPlayerInfo.RoomCode}, player {playerInfo.PlayerName}");
            }
            finally
            {
                if (leftOnPurpose)
                    PlayerLeft(socket);
                else
                    SocketLost(socket);

                try
                {
                    if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None);
                }
                catch (Exception ex)
                {
                    ConsoleLog.WriteLine($"Error closing socket: {ex.Message}");
                }

                ConsoleLog.WriteLine($"Closed socket. Room {masterPlayerInfo.RoomCode}, Player {playerInfo.PlayerName}.");
            }
        }
        #endregion



        private async Task HandleServerReceivedMessageAsync(SessionData? result, PlayerResultInfo playerInfo, WebSocket socket, CancellationToken token)
        {
            ConsoleLog.WriteLine($"Request made in room {masterPlayerInfo.RoomCode} by player {playerInfo.PlayerName}, {result}.");

            if (result == null)
                return;

            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
            var session = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode) ?? throw new Exception("Session does not exist, how did we get here?.");


            //Block "word complete" request when the game is already over.
            if (session.GameSessionStatusCode == GameSessionStatus.Completed && result.DataType == SocketDataType.WordCompleted)
            {
                ConsoleLog.WriteLine($"Request was denied. Room {masterPlayerInfo.RoomCode}, Session Status {session.GameSessionStatusCode}, Request type {result.DataType}.");
                return;
            }


            switch (result.DataType)
            {
                case SocketDataType.Start:
                    await StartRequestedAsync(result.Data, playerInfo, token);
                    break;
                case SocketDataType.WordCompleted:
                    await WordCompleteAsync(result.Data, playerInfo, token);
                    break;
                case SocketDataType.ColorChanged:
                    await PickedColorAsync(result.Data, playerInfo, token);
                    break;
                case SocketDataType.RoomSettings:
                    await RoomSettingsChangeAsync(result.Data, playerInfo, socket, token);
                    break;
                case SocketDataType.PlayerReady:
                    await PlayerReadyRequestedAsync(result.Data, playerInfo, socket, token);
                    break;
                case SocketDataType.BackToLobby:
                    await BackToLobbyRequestedAsync(playerInfo, token);
                    break;
            }
        }



        //Send the player collection to show counts of word completed and winner.
        private async Task SendOutGameCompletedAsync(EndDataItem endData, CancellationToken token)
            => await SendDataToUsersAsync(SocketDataType.End, endData, token);

        //Tell players the last word was found (or time is up) and the game ends in a few seconds.
        private async Task SendOutGameEndingAsync(CancellationToken token, bool timeUp = false)
            => await SendDataToUsersAsync(SocketDataType.Ending, new GameEndingItem { SecondsRemaining = EndingSeconds(timeUp), TimeUp = timeUp }, token);

        private static int EndingSeconds(bool timeUp)
            => timeUp ? TimeUpEndingSeconds : LastWordEndingSeconds;

        private async Task SendOutWordCompletedAsync(WordItem data, CancellationToken token)
            => await SendDataToUsersAsync(SocketDataType.WordCompleted, data, token);

        //Only the player themselves gets their rejoin token.
        private async Task SendPlayerDetails(PlayerSeat seat, WebSocket socket, CancellationToken token)
        {
            var details = new PlayerDetailsItem
            {
                PlayerId = seat.Info.PlayerId,
                PlayerName = seat.Info.PlayerName,
                ColorEnum = seat.Info.ColorEnum,
                RoomCode = seat.Info.RoomCode,
                Disconnected = seat.Info.Disconnected,
                RejoinToken = seat.RejoinToken,
            };

            await SendDataToUserAsync(SocketDataType.PlayerDetails, details, socket, token);
        }

        //Send the current roster (with colors) to a newly joined or rejoined player.
        private async Task SendPlayerListAsync(WebSocket socket, CancellationToken token)
            => await SendDataToUserAsync(SocketDataType.PlayerList, new PlayerListItem { PlayerList = Players.Select(x => (PlayerInfo)x).ToList() }, socket, token);

        private async Task SendOutPlayerConnectionAsync(PlayerInfo player, CancellationToken token)
            => await SendDataToUsersAsync(SocketDataType.PlayerConnection, new PlayerConnectionItem { PlayerId = player.PlayerId, Disconnected = player.Disconnected }, token);

        //For a rejoined player: the board and the words found so far if a round is on, or the results if it just ended.
        private async Task SendGameStateAsync(WebSocket socket, CancellationToken token)
        {
            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
            var gameSession = gameContext.GameSessions.AsNoTracking().FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
            if (gameSession == null)
                return;

            if (gameSession.GameSessionStatusCode == GameSessionStatus.InProgress && gameSession.WordList != null && gameSession.LetterGrid != null)
            {
                List<WordItem> wordsFound;
                lock (foundWordsLock)
                    wordsFound = [.. foundWords];

                await SendDataToUserAsync(SocketDataType.Start, new GameStartItem
                {
                    WordList = gameSession.WordList,
                    LetterGrid = gameSession.LetterGrid,
                    PlayerList = Players.Select(x => (PlayerInfo)x).ToList(),
                    FoundWords = wordsFound,
                    Theme = roundTheme,
                    SecondsRemaining = RoundClock.SecondsRemaining(roundStartsAtUtc, roundEndsAtUtc, DateTime.UtcNow),
                    StartsInMilliseconds = RoundClock.StartsInMilliseconds(roundStartsAtUtc, DateTime.UtcNow),
                }, socket, token);

                //The board above already has the tie breaker's words; this says who is in it and how long is left.
                var tieBreakerItem = DescribeTieBreaker();
                if (tieBreakerItem != null)
                    await SendDataToUserAsync(SocketDataType.TieBreaker, tieBreakerItem, socket, token);
            }
            else if (gameSession.GameSessionStatusCode == GameSessionStatus.Completed && lastEndData != null)
                await SendDataToUserAsync(SocketDataType.End, lastEndData, socket, token);
            //The host took the room back to the lobby while this player was away (or no round was played yet).
            else if (gameSession.GameSessionStatusCode == GameSessionStatus.WaitingForPlayers)
                await SendDataToUserAsync(SocketDataType.BackToLobby, string.Empty, socket, token);
        }

        //The tie breaker being played, with the seconds left in it, or null when none is on.
        private TieBreakerItem? DescribeTieBreaker()
        {
            var state = tieBreaker;
            if (state == null || state.Decided)
                return null;

            return new TieBreakerItem
            {
                LetterGrid = state.Item.LetterGrid,
                PlayerIds = [.. state.Item.PlayerIds],
                PlayerNames = [.. state.Item.PlayerNames],
                WordLength = state.Item.WordLength,
                SecondsRemaining = RoundClock.SecondsRemaining(roundStartsAtUtc, roundEndsAtUtc, DateTime.UtcNow),
            };
        }

        //A player who joins during the start countdown has missed nothing, so they play the round: they get a marker
        //(and everyone hears which) and the board with the count that is left.
        private async Task DealInDuringCountdownAsync(PlayerSeat seat, WebSocket socket, CancellationToken token)
        {
            if (RoundClock.StartsInMilliseconds(roundStartsAtUtc, DateTime.UtcNow) <= 0)
                return;

            if (seat.Info.ColorEnum == KnownColor.Transparent)
            {
                await pickColorSemaphor.WaitAsync(token);
                try
                {
                    AssignRandomPlayerColor(seat.Info);
                }
                finally
                {
                    pickColorSemaphor.Release();
                }

                await SendOutColorChangedAsync(new ColorPickerItem { OldColor = KnownColor.Transparent, NewColor = seat.Info.ColorEnum, PlayerId = seat.Info.PlayerId }, token);
            }

            ConsoleLog.WriteLine($"Player {seat.Info.PlayerName} joined room {masterPlayerInfo.RoomCode} during the start countdown and plays this round.");
            await SendGameStateAsync(socket, token);
        }

        //The room settings as they are now, who the host is and the allowed ranges.
        private RoomSettingsItem? DescribeRoomSettings()
        {
            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
            var gameSession = gameContext.GameSessions.AsNoTracking().FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
            if (gameSession == null)
                return null;

            int masterId, seatCount;
            lock (seatLock)
            {
                masterId = masterPlayerId;
                seatCount = seats.Count;
            }

            return RoomSettingsRules.Describe(gameSession, masterId, seatCount, WordSearch.GetThemes());
        }

        private async Task SendRoomSettingsAsync(WebSocket socket, CancellationToken token)
        {
            var settings = DescribeRoomSettings();
            if (settings != null)
                await SendDataToUserAsync(SocketDataType.RoomSettings, settings, socket, token);
        }

        private async Task SendOutRoomSettingsAsync(CancellationToken token)
        {
            var settings = DescribeRoomSettings();
            if (settings != null)
                await SendDataToUsersAsync(SocketDataType.RoomSettings, settings, token);
        }

        //The host asks for new room settings. They are made valid, saved and sent to everyone. A request that is
        //not taken (not the host, a round is on, or unreadable) gets the current settings back, to that player only,
        //so their screen shows what the settings really are. Never an error: that would disconnect them.
        private async Task RoomSettingsChangeAsync(string? data, PlayerResultInfo playerInfo, WebSocket socket, CancellationToken token)
        {
            RoomSettingsItem? requested = null;
            try
            {
                requested = JsonSerializer.Deserialize<RoomSettingsItem>(data ?? string.Empty);
            }
            catch (JsonException ex)
            {
                ConsoleLog.WriteLine($"Unreadable room settings from player {playerInfo.PlayerName} in room {masterPlayerInfo.RoomCode}: {ex.Message}");
            }

            var changed = false;
            //The same lock a join holds while it counts the seats, so lowering the player limit cannot race a join for the last seat.
            await joinSemaphor.WaitAsync(token);
            try
            {
                using var scope = serviceProvider.CreateScope();
                var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
                var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);

                int masterId, seatCount;
                lock (seatLock)
                {
                    masterId = masterPlayerId;
                    seatCount = seats.Count;
                }

                if (requested == null || gameSession == null)
                    return;

                if (playerInfo.PlayerId != masterId)
                    ConsoleLog.WriteLine($"Room settings from player {playerInfo.PlayerName}, who is not the host of room {masterPlayerInfo.RoomCode}, were ignored.");
                else if (gameSession.GameSessionStatusCode == GameSessionStatus.InProgress)
                    ConsoleLog.WriteLine($"Room settings for room {masterPlayerInfo.RoomCode} were ignored: a round is on.");
                else
                {
                    var settings = RoomSettingsRules.Normalize(requested, gameSession, seatCount, WordSearch.GetThemes());
                    gameSession.WordCount = settings.WordCount;
                    gameSession.Theme = settings.Theme;
                    gameSession.MaxWordLength = settings.MaxWordLength;
                    gameSession.MaxPlayers = settings.MaxPlayers;
                    gameSession.IsPublic = settings.IsPublic;
                    gameSession.TimeLimitSeconds = settings.TimeLimitSeconds;
                    gameSession.TieBreaker = settings.TieBreaker;
                    await gameContext.SaveChangesAsync(token);
                    changed = true;

                    ConsoleLog.WriteLine($"Room {masterPlayerInfo.RoomCode} settings changed by {playerInfo.PlayerName}: {settings}.");
                }
            }
            finally
            {
                joinSemaphor.Release();

                //Sent once the lock is free. On a refusal (including one that returned early above) only the sender hears back.
                if (changed)
                    await SendOutRoomSettingsAsync(token);
                else
                    await SendRoomSettingsAsync(socket, token);
            }
        }

        private async Task SendOutColorChangedAsync(ColorPickerItem data, CancellationToken token)
            => await SendDataToUsersAsync(SocketDataType.ColorChanged, data, token);

        private async Task SendOutPlayerLeftAsync(PlayerInfo data, CancellationToken token)
            => await SendDataToUsersAsync(SocketDataType.PlayerLeft, data, token);

        private async Task SendOutPlayerReadyAsync(PlayerInfo player, CancellationToken token)
            => await SendDataToUsersAsync(SocketDataType.PlayerReady, new PlayerReadyItem { PlayerId = player.PlayerId, IsReady = player.IsReady }, token);

        //A player who is not the host says whether they are ready for the next round, in the lobby or on the results.
        //A request that is not taken (from the host, during a round, or unreadable) gets the player's ready state back,
        //to them only, so their button shows what the server has. Never an error: that would disconnect them.
        private async Task PlayerReadyRequestedAsync(string? data, PlayerResultInfo playerInfo, WebSocket socket, CancellationToken token)
        {
            PlayerReadyItem? requested = null;
            try
            {
                requested = JsonSerializer.Deserialize<PlayerReadyItem>(data ?? string.Empty);
            }
            catch (JsonException ex)
            {
                ConsoleLog.WriteLine($"Unreadable ready state from player {playerInfo.PlayerName} in room {masterPlayerInfo.RoomCode}: {ex.Message}");
            }

            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
            var gameSession = gameContext.GameSessions.AsNoTracking().FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
            var roundIsOn = gameSession?.GameSessionStatusCode == GameSessionStatus.InProgress;

            var changed = false;
            lock (seatLock)
            {
                if (requested != null && !roundIsOn && playerInfo.PlayerId != masterPlayerId && playerInfo.IsReady != requested.IsReady)
                {
                    playerInfo.IsReady = requested.IsReady;
                    changed = true;
                }
            }

            if (changed)
            {
                ConsoleLog.WriteLine($"Player {playerInfo.PlayerName} is {(playerInfo.IsReady ? "ready" : "not ready")} in room {masterPlayerInfo.RoomCode}.");
                await SendOutPlayerReadyAsync(playerInfo, token);
            }
            else
                await SendDataToUserAsync(SocketDataType.PlayerReady, new PlayerReadyItem { PlayerId = playerInfo.PlayerId, IsReady = playerInfo.IsReady }, socket, token);
        }

        //The host takes the room from the results back to the lobby, and everyone with them. Ready states are kept:
        //"ready for another" on the results still means ready in the lobby. Ignored from anyone else, during a round,
        //and when the room is already in the lobby. A player who rejoins afterwards is sent to the lobby too.
        private async Task BackToLobbyRequestedAsync(PlayerResultInfo playerInfo, CancellationToken token)
        {
            int masterId;
            lock (seatLock)
                masterId = masterPlayerId;
            if (playerInfo.PlayerId != masterId)
                return;

            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
            var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
            if (gameSession == null || gameSession.GameSessionStatusCode != GameSessionStatus.Completed)
                return;

            gameSession.GameSessionStatusCode = GameSessionStatus.WaitingForPlayers;
            await gameContext.SaveChangesAsync(token);
            lastEndData = null;

            ConsoleLog.WriteLine($"Room {masterPlayerInfo.RoomCode} went back to the lobby, by player {playerInfo.PlayerName}.");
            await SendDataToUsersAsync(SocketDataType.BackToLobby, string.Empty, token);
        }

        private async Task PickedColorAsync(string? data, PlayerResultInfo playerInfo, CancellationToken token)
        {
            await pickColorSemaphor.WaitAsync(token);
            try
            {
                if (data == null || !int.TryParse(data, out var knownColorInt))
                    return;

                var colorEnum = (KnownColor)knownColorInt;
                if (!Enum.IsDefined(typeof(KnownColor), colorEnum))
                    return;

                if (Players.Any(x => x.ColorEnum == colorEnum))
                    return;

                var currentColor = playerInfo.ColorEnum;
                playerInfo.ColorEnum = colorEnum;

                await SendOutColorChangedAsync(new ColorPickerItem() { OldColor = currentColor, NewColor = colorEnum, PlayerId = playerInfo.PlayerId }, token);
            }
            finally
            {
                pickColorSemaphor.Release();
            }
        }


        private async Task WordCompleteAsync(string? data, PlayerResultInfo playerInfo, CancellationToken token)
        {
            await wordCompleteSemaphor.WaitAsync(token);
            try
            {
                var wordItem = JsonSerializer.Deserialize<WordItem>(data ?? string.Empty);
                if (wordItem == null)
                    return;

                //During a tie breaker only its word counts, and only for the tied players.
                if (tieBreaker != null)
                {
                    await TieBreakerWordFoundAsync(wordItem, playerInfo, token);
                    return;
                }

                using var scope = serviceProvider.CreateScope();
                var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();

                var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
                //Only words of the round being played. Before the first round there is no word list at all.
                if (gameSession == null || gameSession.GameSessionStatusCode != GameSessionStatus.InProgress || gameSession.WordList?.Contains(wordItem.Word ?? string.Empty) != true)
                    return;

                //Still counting down to the start: nobody gets a head start (older clients show the board at once).
                if (!RoundClock.HasBegun(roundStartsAtUtc, DateTime.UtcNow))
                {
                    ConsoleLog.WriteLine($"Word '{wordItem.Word}' from {playerInfo.PlayerName} was ignored: room {masterPlayerInfo.RoomCode} has not begun yet.");
                    return;
                }

                var wordLocationWasFound = gameContext.WordList.Any(x => x.GameSessionId == gameSession.GameSessionId &&
                                                                         x.StartX == wordItem.StartX &&
                                                                         x.StartY == wordItem.StartY &&
                                                                         x.Direction == wordItem.Direction &&
                                                                         x.Word == wordItem.Word);
                if (wordLocationWasFound)
                    return;

                ConsoleLog.WriteLine($"Word '{wordItem.Word}' completed by user {wordItem.PlayerId}.");

                playerInfo.WordsCorrect++;
                wordItem.PlayerId = playerInfo.PlayerId;
                wordItem.Color = playerInfo.ColorEnum;

                //This is where you would check if the wordLocationWasFound is actually on the grid in that specific location (or above this method).

                WordListItem completedWord = new()
                {
                    Direction = wordItem.Direction,
                    GameSessionId = gameSession.GameSessionId,
                    Word = wordItem.Word,
                    StartX = wordItem.StartX,
                    StartY = wordItem.StartY
                };

                gameContext.WordList.Add(completedWord);
                await gameContext.SaveChangesAsync(token);

                lock (foundWordsLock)
                    foundWords.Add(wordItem);

                await SendOutWordCompletedAsync(wordItem, token);

                var distinctWordCount = gameContext.WordList
                                            .Where(item => item.GameSessionId == gameSession.GameSessionId)
                                            .Select(item => item.Word)
                                            .Distinct()
                                            .Count();

                //Count down a few seconds, so players see the last word and can select any dupes if any.
                //Only once: a dupe found during the countdown must not restart it.
                if (!gameEnding && gameSession.WordList?.Count == distinctWordCount)
                {
                    gameEnding = true;
                    await SendOutGameEndingAsync(token);
                    _ = WaitAndCallbackAsync(EndingSeconds(timeUp: false) * 1000, GameFinishedAsync, gameFinishedCancellationTokenSource.Token);
                }
            }
            finally
            {
                wordCompleteSemaphor.Release();
            }
        }

        public async Task WaitAndCallbackAsync(int milliseconds, Func<CancellationToken, Task> asyncMethod, CancellationToken token)
        {
            try
            {
                await Task.Delay(milliseconds, token);
            }
            catch (OperationCanceledException)
            {
                //A new round started, or the room was removed.
                return;
            }

            await asyncMethod(token);
        }

        //The round's time limit ran out: it ends the way it does when the last word is found, with the same countdown.
        //Words not found stay unfound; the winners are still whoever found the most.
        private async Task TimeUpAsync(CancellationToken token)
        {
            await wordCompleteSemaphor.WaitAsync(token);
            try
            {
                //The last word was found first, and the round is already ending.
                if (gameEnding)
                    return;

                gameEnding = true;
            }
            finally
            {
                wordCompleteSemaphor.Release();
            }

            ConsoleLog.WriteLine($"Time is up in room {masterPlayerInfo.RoomCode}.");
            await SendOutGameEndingAsync(token, timeUp: true);
            await WaitAndCallbackAsync(EndingSeconds(timeUp: true) * 1000, GameFinishedAsync, token);
        }

        private async Task GameFinishedAsync(CancellationToken token)
        {
            //A tie, with the tie breaker on: the tied players play it first, and the results come once it is decided.
            if (await TryStartTieBreakerAsync(token))
                return;

            ConsoleLog.WriteLine($"Game completed. Room: '{masterPlayerInfo.RoomCode}'.");

            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();

            var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
            if (gameSession == null)
                return;

            gameSession.GameSessionStatusCode = GameSessionStatus.Completed;
            roundStartsAtUtc = null;
            roundEndsAtUtc = null;
            await gameContext.SaveChangesAsync(token);

            //Incase they continue to replay in the room, just delete the word data.
            //We can use token here since we delete the word list when we start the room and or the room gets destroyed
            await gameContext.DeleteWordDataAsync(gameSession, token);

            var endData = GetGameResults();
            lastEndData = endData;
            ConsoleLog.WriteLine($"Game results. Room: '{masterPlayerInfo.RoomCode}', {(endData.IsTie ? "tie between" : "winner")}: {string.Join(", ", endData.WinnerNames)}.");

            await SendOutGameCompletedAsync(endData, token);
        }

        //The winners are the players who found the most words. More than one winner is a tie. The tie breaker's word
        //counts as a word found, so its finder is the one winner; when nobody found it, the tie stands.
        private EndDataItem GetGameResults()
        {
            var results = Players.ToList();
            var mostWords = results.Count > 0 ? results.Max(x => x.WordsCorrect) : 0;
            var winners = results.Where(x => x.WordsCorrect == mostWords).ToList();
            var state = tieBreaker;

            return new EndDataItem(results)
            {
                WinnerIds = winners.Select(x => x.PlayerId).ToList(),
                WinnerNames = winners.Select(x => x.PlayerName).ToList(),
                IsTie = winners.Count > 1,
                TieBreaker = state != null,
                TieBreakerWord = state?.Target ?? string.Empty,
                TieBreakerWinnerId = state?.WinnerId ?? -1,
            };
        }

        #region Tie breaker

        //Starts the tie breaker in place of the results, when the host turned it on, the round is a tie and a new word
        //fits on the board. Returns whether it started. A round has one at most: the results follow it either way.
        private async Task<bool> TryStartTieBreakerAsync(CancellationToken token)
        {
            TieBreakerItem item;
            string target;

            await wordCompleteSemaphor.WaitAsync(token);
            try
            {
                if (tieBreaker != null)
                    return false;

                using var scope = serviceProvider.CreateScope();
                var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();
                var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
                if (gameSession == null || !gameSession.TieBreaker || gameSession.GameSessionStatusCode != GameSessionStatus.InProgress ||
                    string.IsNullOrEmpty(gameSession.LetterGrid) || gameSession.WordList == null || string.IsNullOrEmpty(roundTheme))
                    return false;

                var tied = TieBreakerRules.FindTiedPlayers(Players);
                if (tied.Count < 2)
                    return false;

                var board = TieBreakerRules.Build(TieBreakerRules.ParseGrid(gameSession.LetterGrid), gameSession.WordList,
                                                  DataHandler.GetThemeWords(roundTheme).Where(x => x.Length <= roundMaxWordLength),
                                                  Random.Shared);
                if (board == null)
                {
                    ConsoleLog.WriteLine($"No tie breaker in room {masterPlayerInfo.RoomCode}: no new {roundTheme} word fits on the board.");
                    return false;
                }

                //Saved, so a player who rejoins gets the new board.
                gameSession.LetterGrid = ConvertCharArrayToStringGrid(board.Grid);
                await gameContext.SaveChangesAsync(token);

                var names = tied.Select(id => seats.TryGetValue(id, out var seat) ? seat.Info.PlayerName : string.Empty).ToList();
                item = new TieBreakerItem
                {
                    LetterGrid = gameSession.LetterGrid,
                    PlayerIds = tied,
                    PlayerNames = names,
                    WordLength = board.Target.Length,
                    SecondsRemaining = TieBreakerRules.Seconds,
                };

                target = board.Target;
                tieBreaker = new TieBreakerState(tied, target, item);
                roundEndsAtUtc = DateTime.UtcNow.AddSeconds(TieBreakerRules.Seconds);
            }
            finally
            {
                wordCompleteSemaphor.Release();
            }

            ConsoleLog.WriteLine($"Tie breaker in room {masterPlayerInfo.RoomCode} between {string.Join(", ", item.PlayerNames)}: find {target}.");

            //The token is the round's, so a new round stops this timer.
            _ = WaitAndCallbackAsync(TieBreakerRules.Seconds * 1000, TieBreakerTimeUpAsync, token);
            await SendDataToUsersAsync(SocketDataType.TieBreaker, item, token);
            return true;
        }

        //Called under wordCompleteSemaphor. Anything but the tie breaker's word from a tied player is ignored, the other
        //new word included. The first to find it wins, and the results follow the same countdown as a round's.
        private async Task TieBreakerWordFoundAsync(WordItem wordItem, PlayerResultInfo playerInfo, CancellationToken token)
        {
            var state = tieBreaker;
            if (state == null || state.Decided || !state.PlayerIds.Contains(playerInfo.PlayerId) ||
                !string.Equals(wordItem.Word, state.Target, StringComparison.Ordinal))
                return;

            state.Decided = true;
            state.WinnerId = playerInfo.PlayerId;
            playerInfo.WordsCorrect++;
            wordItem.PlayerId = playerInfo.PlayerId;
            wordItem.Color = playerInfo.ColorEnum;

            lock (foundWordsLock)
                foundWords.Add(wordItem);

            ConsoleLog.WriteLine($"Tie breaker in room {masterPlayerInfo.RoomCode} won by {playerInfo.PlayerName}.");

            await SendOutWordCompletedAsync(wordItem, token);
            await SendOutGameEndingAsync(token);
            _ = WaitAndCallbackAsync(EndingSeconds(timeUp: false) * 1000, GameFinishedAsync, gameFinishedCancellationTokenSource.Token);
        }

        //Nobody found the word in time: the tie stands.
        private async Task TieBreakerTimeUpAsync(CancellationToken token)
        {
            await wordCompleteSemaphor.WaitAsync(token);
            try
            {
                if (tieBreaker == null || tieBreaker.Decided)
                    return;

                tieBreaker.Decided = true;
            }
            finally
            {
                wordCompleteSemaphor.Release();
            }

            ConsoleLog.WriteLine($"Time is up for the tie breaker in room {masterPlayerInfo.RoomCode}.");
            await SendOutGameEndingAsync(token, timeUp: true);
            await WaitAndCallbackAsync(EndingSeconds(timeUp: true) * 1000, GameFinishedAsync, token);
        }

        //A tied player left for good. When one tied player is left they win, as they now have the most words; when none
        //is, the results are those of the players still here.
        private async Task TieBreakerPlayerLeftAsync(int playerId)
        {
            var token = gameFinishedCancellationTokenSource.Token;
            try
            {
                await wordCompleteSemaphor.WaitAsync(token);
                try
                {
                    var state = tieBreaker;
                    if (state == null || state.Decided || !state.PlayerIds.Contains(playerId))
                        return;

                    var stillHere = state.PlayerIds.Where(seats.ContainsKey).ToList();
                    if (stillHere.Count > 1)
                        return;

                    state.Decided = true;
                    state.WinnerId = stillHere.Count == 1 ? stillHere[0] : -1;
                }
                finally
                {
                    wordCompleteSemaphor.Release();
                }

                ConsoleLog.WriteLine($"The tie breaker in room {masterPlayerInfo.RoomCode} is over: the other tied players left.");
                await SendOutGameEndingAsync(token);
                await WaitAndCallbackAsync(EndingSeconds(timeUp: false) * 1000, GameFinishedAsync, token);
            }
            catch (OperationCanceledException)
            {
                //A new round started, or the room was removed.
            }
        }

        #endregion


        private async Task StartRequestedAsync(string? data, PlayerResultInfo playerInfo, CancellationToken token)
        {
            //Only the host can (re)start. Checked first so another player's request cannot cancel the ending countdown.
            int masterId;
            lock (seatLock)
                masterId = masterPlayerId;
            if (playerInfo.PlayerId != masterId)
                return;

            //if the game was about to be finished, cancel sending out the finished request.
            gameFinishedCancellationTokenSource.Cancel();
            gameFinishedCancellationTokenSource = new();
            gameEnding = false;

            using var scope = serviceProvider.CreateScope();
            var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();

            var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
            if (gameSession == null)
                return;

            //Delete word data if game is a rerun
            await gameContext.DeleteWordDataAsync(gameSession, token);

            //The Start message's own settings (sent by older clients) are ignored: a round uses the room settings.
            ConsoleLog.WriteLine($"Game started {masterPlayerInfo.RoomCode} by player {playerInfo.PlayerName}.");

            await StartGameAsync(token);
        }


        private async Task SendPlayerJoinedDataAsync(PlayerResultInfo client, CancellationToken token)
        {
            PlayerJoinedInfo playerJoinedInfo = new()
            {
                PlayerCount = seats.Count,
                PlayerName = client.PlayerName,
                PlayerId = client.PlayerId,
            };

            await SendDataToUsersAsync(SocketDataType.PlayerJoined, playerJoinedInfo, token);
        }


        //A player who has not picked a marker gets a free one of the six. Only if all six are taken (more players than
        //markers) does it fall back to any colour.
        private void AssignRandomPlayerColors()
        {
            foreach (var player in Players.Where(x => x.ColorEnum == KnownColor.Transparent).ToList())
                AssignRandomPlayerColor(player);
        }

        private void AssignRandomPlayerColor(PlayerResultInfo player)
        {
            var freeMarkers = MarkerColors.All.Where(color => !Players.Any(x => x.ColorEnum == color)).ToList();
            if (freeMarkers.Count > 0)
            {
                player.ColorEnum = freeMarkers[Random.Shared.Next(freeMarkers.Count)];
                return;
            }

            while (true)
            {
                var randomColor = Random.Shared.Next((int)KnownColor.AliceBlue, (int)KnownColor.RebeccaPurple);
                if (Players.Any(x => x.ColorEnum != KnownColor.Transparent && (int)x.ColorEnum == randomColor))
                    continue;

                player.ColorEnum = (KnownColor)randomColor;
                break;
            }
        }


        public async Task StartGameAsync(CancellationToken token)
        {
            try
            {
                ClearPlayerWordCounts();
                ClearReadyStates();
                lastEndData = null;
                tieBreaker = null;
                lock (foundWordsLock)
                    foundWords.Clear();

                using var scope = serviceProvider.CreateScope();
                var gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();

                var gameSession = gameContext.GameSessions.FirstOrDefault(x => x.RoomCode == masterPlayerInfo.RoomCode);
                if (gameSession == null) //|| gameSession.GameSessionStatusCode != GameSessionStatus.WaitingForPlayers)
                    return;

                AssignRandomPlayerColors();

                //A random theme is picked again each round.
                var (theme, wordCount, maxWordLength) = RoomSettingsRules.ForRound(gameSession, WordSearch.GetThemes());
                var timeLimitSeconds = Math.Max(0, gameSession.TimeLimitSeconds);

                WordSearch wordSearch = new();
                wordSearch.HandleSetupWords(theme, wordCount, maxWordLength);
                roundTheme = theme;
                roundMaxWordLength = maxWordLength;
                wordSearch.HandleSetupGrid();

                gameSession.WordList = [.. wordSearch.Words];
                gameSession.LetterGrid = ConvertCharArrayToStringGrid(wordSearch.Grid);


                //The item we send out to the players
                var gameData = new GameStartItem
                {
                    WordList = gameSession.WordList,
                    LetterGrid = gameSession.LetterGrid,
                    PlayerList = Players.Select(x => (PlayerInfo)x).ToList(),
                    Theme = theme,
                    SecondsRemaining = timeLimitSeconds,
                };

                //Play begins after the start countdown, and the time limit counts from then. Set before the round
                //is saved as in progress, so no word is taken for it before play begins.
                var (startsAt, endsAt) = RoundClock.Schedule(DateTime.UtcNow, timeLimitSeconds);
                roundStartsAtUtc = startsAt;
                roundEndsAtUtc = endsAt;

                gameSession.GameSessionStatusCode = GameSessionStatus.InProgress;

                await gameContext.SaveChangesAsync(token);

                //The restart already cancelled the last round's timer with its token.
                if (endsAt != null)
                    _ = WaitAndCallbackAsync((int)Math.Max(0, (endsAt.Value - DateTime.UtcNow).TotalMilliseconds), TimeUpAsync, gameFinishedCancellationTokenSource.Token);

                //What is left of the countdown once saving is done, so no client unlocks the board before play begins.
                gameData.StartsInMilliseconds = RoundClock.StartsInMilliseconds(startsAt, DateTime.UtcNow);
                await SendDataToUsersAsync(SocketDataType.Start, gameData, token);

                ConsoleLog.WriteLine($"Game session {masterPlayerInfo.RoomCode} started for all players: {theme}, {wordCount} words of up to {maxWordLength} letters{(timeLimitSeconds > 0 ? $", {timeLimitSeconds}s" : string.Empty)}, play begins in {RoundClock.StartCountdownSeconds}s.");
            }
            catch (Exception ex)
            {
                ConsoleLog.WriteLine($"Start Game session Error: {ex.Message}.");
            }
        }


        private static string ConvertCharArrayToStringGrid(char[,] array)
        {
            int rows = array.GetLength(0);
            int cols = array.GetLength(1);
            StringBuilder sb = new();

            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                    sb.Append(array[i, j]);

                if (i != rows - 1)
                    sb.Append('|');
            }

            return sb.ToString();
        }

        private void ClearPlayerWordCounts()
        {
            foreach (var player in Players)
                player.WordsCorrect = 0;
        }

        //A new round is on: nobody is ready for the next one yet. The Start message's player list tells the players.
        private void ClearReadyStates()
        {
            lock (seatLock)
                foreach (var player in Players)
                    player.IsReady = false;
        }

        public int GetPlayerCount()
            => seats.Count;

        public string GetRoomCode()
            => masterPlayerInfo.RoomCode ?? string.Empty;
    }
}