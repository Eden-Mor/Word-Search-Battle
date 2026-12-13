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

        //The longest word any round may have, whatever the host picks (issue #36). The word list's column fits about
        //this many letters, and the board, which grows to fit its longest word, stays near the size of a 20-word
        //round. Longer words (a few countries and dinosaurs, up to 28 letters) are never picked.
        public const int WordLengthCeiling = 18;

        //The letters in each of the theme's words a round may pick (none over WordLengthCeiling), shortest first.
        public static int[] WordLengthsFor(string theme)
            => [.. DataHandler.GetWordLengths(theme).Where(x => x <= WordLengthCeiling)];

        //The most words a round of this theme can have. For a random theme, the most every theme can give.
        public static int MaxWordCountFor(string theme, IReadOnlyList<string> themes)
        {
            var available = string.IsNullOrEmpty(theme)
                ? (themes.Count == 0 ? 0 : themes.Min(x => WordLengthsFor(x).Length))
                : WordLengthsFor(theme).Length;

            return Math.Max(MinWordCount, Math.Min(MaxWordCount, available));
        }

        //The shortest longest-word cap that still leaves wordCount words, from a theme's word lengths (shortest
        //first): the length of its wordCount-th shortest word. 0 when the theme has no words.
        public static int ShortestCapFor(IReadOnlyList<int> sortedLengths, int wordCount)
            => sortedLengths.Count == 0 ? 0 : sortedLengths[Math.Clamp(wordCount, 1, sortedLengths.Count) - 1];

        //The longest a cap can usefully be: the theme's longest word. A cap there is no cap.
        public static int LongestCapFor(IReadOnlyList<int> sortedLengths)
            => sortedLengths.Count == 0 ? 0 : sortedLengths[^1];

        //The range the longest word setting may take for this theme and word count. For a random theme, a cap must
        //leave enough words in every theme, and is no cap only past every theme's longest word.
        public static (int Min, int Max) WordLengthRangeFor(string theme, int wordCount, IReadOnlyList<string> themes)
        {
            List<int[]> lengths = string.IsNullOrEmpty(theme)
                ? themes.Select(x => WordLengthsFor(x)).ToList()
                : [WordLengthsFor(theme)];

            if (lengths.Count == 0)
                return (0, 0);

            return (lengths.Max(x => ShortestCapFor(x, wordCount)), lengths.Max(x => LongestCapFor(x)));
        }

        //The longest word setting a request becomes, given its allowed range: raised to the shortest cap that leaves
        //enough words (the word count wins over the cap), and 0, no cap, when it asks for none or for the longest.
        public static int ClampMaxWordLength(int requested, int min, int max)
        {
            if (requested <= 0)
                return 0;

            var capped = Math.Max(requested, min);
            return capped >= max ? 0 : capped;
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
            //Clamped against the theme chosen in the same request, so a theme with fewer words brings the count down.
            var wordCount = Math.Clamp(requested.WordCount, MinWordCount, MaxWordCountFor(theme, themes));
            //Clamped against that theme and count, so more words or another theme can raise the cap or lift it.
            var (minLength, maxLength) = WordLengthRangeFor(theme, wordCount, themes);
            var timeLimit = TimeLimitOptions.Contains(requested.TimeLimitSeconds)
                ? requested.TimeLimitSeconds
                : TimeLimitOptions.Contains(current.TimeLimitSeconds) ? current.TimeLimitSeconds : 0;

            return new RoomSettingsItem
            {
                Theme = theme,
                WordCount = wordCount,
                MaxWordLength = ClampMaxWordLength(requested.MaxWordLength, minLength, maxLength),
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
            var (minLength, maxLength) = WordLengthRangeFor(theme, session.WordCount, themes);

            return new RoomSettingsItem
            {
                WordCount = session.WordCount,
                Theme = theme,
                MaxWordLength = session.MaxWordLength,
                MaxPlayers = session.MaxPlayers,
                IsPublic = session.IsPublic,
                TimeLimitSeconds = session.TimeLimitSeconds,
                TieBreaker = session.TieBreaker,
                MasterPlayerId = masterPlayerId,
                ThemeOptions = [.. themes],
                MinWordCount = MinWordCount,
                MaxWordCount = MaxWordCountFor(theme, themes),
                MinMaxWordLength = minLength,
                MaxMaxWordLength = maxLength,
                MinMaxPlayers = MinMaxPlayersFor(seatCount),
                MaxMaxPlayers = MaxMaxPlayers,
                TimeLimitOptions = [.. TimeLimitOptions],
            };
        }

        //The theme, word count and longest word a round starts with. Checked again here for rows an older API wrote:
        //an unknown or empty theme becomes a random one, the count fits the theme, and the longest word leaves the
        //count enough words. The longest word is always a length here: no cap becomes WordLengthCeiling.
        public static (string Theme, int WordCount, int MaxWordLength) ForRound(GameSession session, IReadOnlyList<string> themes)
        {
            var theme = MatchTheme(session.Theme, themes);
            if (string.IsNullOrEmpty(theme))
                theme = themes[Random.Shared.Next(themes.Count)];

            var lengths = WordLengthsFor(theme);
            var wordCount = session.WordCount <= 0 ? DefaultWordCount : session.WordCount;
            wordCount = Math.Clamp(wordCount, 1, Math.Max(1, Math.Min(MaxWordCount, lengths.Length)));

            var maxWordLength = session.MaxWordLength <= 0 ? WordLengthCeiling : Math.Min(session.MaxWordLength, WordLengthCeiling);
            maxWordLength = Math.Max(maxWordLength, ShortestCapFor(lengths, wordCount));

            return (theme, wordCount, maxWordLength);
        }
    }
}
