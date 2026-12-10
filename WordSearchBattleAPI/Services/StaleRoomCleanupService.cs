using Microsoft.EntityFrameworkCore;
using WordSearchBattleAPI.Database;
using WordSearchBattleAPI.Helper;

namespace WordSearchBattleAPI.Services
{
    //Rooms only live in memory, so none survives an API restart or crash. Their GameSessions rows, and the
    //PlayerGameSessions and WordList rows under them, would stay in the database forever: delete them all on startup.
    //Hosted services start before the server listens, so no new room can be created while this runs.
    public class StaleRoomCleanupService(IServiceProvider serviceProvider) : IHostedService
    {
        private const int MaxAttempts = 3;
        private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeout.CancelAfter(AttemptTimeout);

                    var (sessions, players, words) = await DeleteAllRoomsAsync(timeout.Token);
                    ConsoleLog.WriteLine($"Removed rooms left over from the last run: {sessions} game sessions, {players} players, {words} words.");
                    return;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    var reason = ex is OperationCanceledException ? $"no answer from the database within {AttemptTimeout.TotalSeconds}s" : ex.Message;
                    ConsoleLog.WriteLine($"Could not remove leftover rooms (attempt {attempt} of {MaxAttempts}): {reason}");
                }

                if (attempt < MaxAttempts)
                    await Task.Delay(RetryDelay, cancellationToken);
            }

            //Not fatal: leftover rows are hidden from the public list and their room codes are not reused.
            ConsoleLog.WriteLine("Giving up on removing leftover rooms; starting anyway.");
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        private async Task<(int sessions, int players, int words)> DeleteAllRoomsAsync(CancellationToken token)
        {
            using var scope = serviceProvider.CreateScope();
            GameContext gameContext = scope.ServiceProvider.GetRequiredService<GameContext>();

            //Children first, so a failure part way leaves no child without its session. A later run finishes the job.
            int players = await gameContext.PlayerGameSessions.ExecuteDeleteAsync(token);
            int words = await gameContext.WordList.ExecuteDeleteAsync(token);
            int sessions = await gameContext.GameSessions.ExecuteDeleteAsync(token);

            return (sessions, players, words);
        }
    }
}
