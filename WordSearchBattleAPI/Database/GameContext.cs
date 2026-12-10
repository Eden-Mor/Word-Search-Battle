using Microsoft.EntityFrameworkCore;
using WordSearchBattleAPI.Helper;
using WordSearchBattleAPI.Models;

namespace WordSearchBattleAPI.Database
{
    public class GameContext(IConfiguration configuration) : BaseContext(configuration)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            var schemaName = Configuration.GetSection("Database")["GameSchemaName"];
            modelBuilder.HasDefaultSchema(schemaName);
        }

        public DbSet<GameSession> GameSessions { get; set; }
        public DbSet<PlayerGameSession> PlayerGameSessions { get; set; }
        public DbSet<Player> Players { get; set; }
        public DbSet<WordListItem> WordList { get; set; }


        public async Task DeletePlayerGameSessionAsync(GameSession gameSession, CancellationToken cancellationToken)
        {
            //A set-based delete: a player leaving at the same moment may already have removed their own row.
            await PlayerGameSessions.Where(x => x.GameSessionId == gameSession.GameSessionId)
                                    .ExecuteDeleteAsync(cancellationToken);
        }

        public async Task DeleteWordDataAsync(GameSession gameSession, CancellationToken cancellationToken)
        {
            var wordListEntries = WordList.Where(x => x.GameSessionId == gameSession.GameSessionId);
            WordList.RemoveRange(wordListEntries);
            await SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteGameSessionAsync(GameSession gameSession, CancellationToken cancellationToken)
        {
            GameSessions.Remove(gameSession);
            await SaveChangesAsync(cancellationToken);
        }


        public async Task RemoveGameSessionChildrenAsync(GameSession gameSession, CancellationToken cancellationToken)
        {
            await DeletePlayerGameSessionAsync(gameSession, cancellationToken);
            await DeleteWordDataAsync(gameSession, cancellationToken);
            await DeleteGameSessionAsync(gameSession, cancellationToken);
        }
    }
}
