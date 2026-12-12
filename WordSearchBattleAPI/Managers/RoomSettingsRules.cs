using WordSearchBattleAPI.Algorithm;
using WordSearchBattleAPI.Models;

namespace WordSearchBattleAPI.Managers
{
    //The room settings the host may choose (issue #19): their ranges and defaults, and how a request is made valid.
    public static class RoomSettingsRules
    {
#if DEBUG
        //Short rounds for local testing. Only the starting value of a new room; the host can still change it.
        public const int MinWordCount = 2;
        public const int InitialWordCount = 2;
#else
        public const int MinWordCount = 3;
        public const int InitialWordCount = DefaultWordCount;
#endif
        //Rows written before the setting existed get this (see the migration's column default).
        public const int DefaultWordCount = 10;
        //About 22x22 letters on the board; more and the word list needs scrolling.
        public const int MaxWordCount = 20;

        public const int MinMaxPlayers = 2;
        public const int MaxMaxPlayers = 10;

        //0 means no time limit.
        public static readonly IReadOnlyList<int> TimeLimitOptions = [0, 120, 180, 300, 600];

        //The most words a round of this theme can have. For a random theme, the most every theme can give.
        public static int MaxWordCountFor(string theme, IReadOnlyList<string> themes)
        {
            var available = string.IsNullOrEmpty(theme)
                ? (themes.Count == 0 ? 0 : themes.Min(DataHandler.CountDistinctWords))
                : DataHandler.CountDistinctWords(theme);

            return Math.Max(MinWordCount, Math.Min(MaxWordCount, available));
        }

        //The fewest players the room can be limited to: never below the seats taken now, so nobody is turned out.
        //A disconnected player's seat counts, as it does when someone joins.
        public static int MinMaxPlayersFor(int seatCount)
            => Math.Min(MaxMaxPlayers, Math.Max(MinMaxPlayers, seatCount));

        //The theme as DataWords.xml spells it, or empty for random. Null for a theme the server does not know.
        public static string? MatchTheme(string? theme, IReadOnlyList<string> themes)
        {
            if (string.IsNullOrWhiteSpace(theme))
                return string.Empty;

            return themes.FirstOrDefault(x => x.Equals(theme.Trim(), StringComparison.InvariantCultureIgnoreCase));
        }

        //What the room's settings become when the host asks for these. Out-of-range numbers are clamped; an unknown
        //theme or time limit keeps the current one. Fills only the editable fields.
        public static RoomSettingsItem Normalize(RoomSettingsItem requested, GameSession current, int seatCount, IReadOnlyList<string> themes)
        {
            var theme = MatchTheme(requested.Theme, themes) ?? MatchTheme(current.Theme, themes) ?? string.Empty;
            var timeLimit = TimeLimitOptions.Contains(requested.TimeLimitSeconds)
                ? requested.TimeLimitSeconds
                : TimeLimitOptions.Contains(current.TimeLimitSeconds) ? current.TimeLimitSeconds : 0;

            return new RoomSettingsItem
            {
                Theme = theme,
                //Clamped against the theme chosen in the same request, so a theme with fewer words brings the count down.
                WordCount = Math.Clamp(requested.WordCount, MinWordCount, MaxWordCountFor(theme, themes)),
                MaxPlayers = Math.Clamp(requested.MaxPlayers, MinMaxPlayersFor(seatCount), MaxMaxPlayers),
                IsPublic = requested.IsPublic,
                TimeLimitSeconds = timeLimit,
                TieBreaker = requested.TieBreaker,
            };
        }

        //The settings message the server sends: the room's settings, who may change them, and the allowed ranges.
        public static RoomSettingsItem Describe(GameSession session, int masterPlayerId, int seatCount, IReadOnlyList<string> themes)
        {
            var theme = MatchTheme(session.Theme, themes) ?? string.Empty;

            return new RoomSettingsItem
            {
                WordCount = session.WordCount,
                Theme = theme,
                MaxPlayers = session.MaxPlayers,
                IsPublic = session.IsPublic,
                TimeLimitSeconds = session.TimeLimitSeconds,
                TieBreaker = session.TieBreaker,
                MasterPlayerId = masterPlayerId,
                ThemeOptions = [.. themes],
                MinWordCount = MinWordCount,
                MaxWordCount = MaxWordCountFor(theme, themes),
                MinMaxPlayers = MinMaxPlayersFor(seatCount),
                MaxMaxPlayers = MaxMaxPlayers,
                TimeLimitOptions = [.. TimeLimitOptions],
            };
        }

        //The theme and word count a round starts with. Checked again here for rows an older API wrote:
        //an unknown or empty theme becomes a random one, and the count fits the theme.
        public static (string Theme, int WordCount) ForRound(GameSession session, IReadOnlyList<string> themes)
        {
            var theme = MatchTheme(session.Theme, themes);
            if (string.IsNullOrEmpty(theme))
                theme = themes[Random.Shared.Next(themes.Count)];

            var wordCount = session.WordCount <= 0 ? DefaultWordCount : session.WordCount;
            return (theme, Math.Clamp(wordCount, 1, Math.Max(1, Math.Min(MaxWordCount, DataHandler.CountDistinctWords(theme)))));
        }
    }
}
