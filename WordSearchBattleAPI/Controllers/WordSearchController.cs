using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WordSearchBattleAPI.Database;
using WordSearchBattleAPI.Managers;
using WordSearchBattleAPI.Models;
using WordSearchBattleAPI.Services;
using WordSearchBattleShared.Enums;

namespace WordSearchBattleAPI.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class WordSearchController(IConfiguration config, GameContext context, IClaimReader claims, GameServerManager gameServerManager) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet(nameof(GetPublicGames), Name = nameof(GetPublicGames))]
        public async Task<ActionResult<List<PublicGameInfo>>> GetPublicGames(CancellationToken token)
        {
            //A completed room is still open: its players wait in it for the master to start the next round.
            GameSessionStatus[] listedStatuses = [GameSessionStatus.WaitingForPlayers, GameSessionStatus.Starting, GameSessionStatus.InProgress, GameSessionStatus.Completed];

            var sessions = await context.GameSessions
                                        .Where(x => x.IsPublic && !string.IsNullOrEmpty(x.RoomCode) && listedStatuses.Contains(x.GameSessionStatusCode))
                                        .Select(x => new { x.GameSessionId, RoomCode = x.RoomCode!, x.MaxPlayers, x.Theme, x.WordCount })
                                        .ToListAsync(token);

            var sessionIds = sessions.Select(x => x.GameSessionId).ToList();
            var players = await context.PlayerGameSessions
                                       .Where(x => sessionIds.Contains(x.GameSessionId))
                                       .OrderBy(x => x.PlayerGameSessionId)
                                       .Select(x => new { x.GameSessionId, x.PlayerName })
                                       .ToListAsync(token);
            var playerNamesBySession = players.ToLookup(x => x.GameSessionId, x => x.PlayerName ?? string.Empty);

            var result = sessions
                        //Rows left behind by an API restart have no room to join.
                        .Where(x => gameServerManager.GameSessions.ContainsKey(x.RoomCode))
                        .Select(x =>
                        {
                            var playerNames = playerNamesBySession[x.GameSessionId].ToList();
                            return new PublicGameInfo
                            {
                                RoomCode = x.RoomCode,
                                PlayerNames = playerNames,
                                PlayerCount = playerNames.Count,
                                MaxPlayers = x.MaxPlayers,
                                Theme = x.Theme,
                                WordCount = x.WordCount,
                            };
                        })
                        //Rooms with a free seat first.
                        .OrderBy(x => x.PlayerCount >= x.MaxPlayers)
                        .ThenBy(x => x.RoomCode)
                        .ToList();

            return Ok(result);
        }
    }
}
