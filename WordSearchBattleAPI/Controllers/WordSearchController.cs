using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WordSearchBattleAPI.Database;
using WordSearchBattleAPI.Managers;
using WordSearchBattleAPI.Services;

namespace WordSearchBattleAPI.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class WordSearchController(IConfiguration config, GameContext context, IClaimReader claims, GameServerManager gameServerManager) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet(nameof(GetPublicGames), Name = nameof(GetPublicGames))]
        public async Task<ActionResult<Dictionary<string, int>>> GetPublicGames(CancellationToken token)
        {
            var result = await context.GameSessions
                                      .Where(x => x.IsPublic && !string.IsNullOrEmpty(x.RoomCode))
                                      .GroupJoin(context.PlayerGameSessions,
                                                 gameSession => gameSession.GameSessionId,
                                                 playerGameSession => playerGameSession.GameSessionId,
                                                 (gameSession, playerGameSessions) => new
                                                 {
                                                     RoomCode = gameSession.RoomCode ?? "",
                                                     PlayerCount = playerGameSessions.Count()
                                                 })
                                      .ToDictionaryAsync(x => x.RoomCode, x => x.PlayerCount, token);
            return Ok(result);
        }
    }
}
