using WordSearchBattleAPI.Models;

namespace WordSearchBattleAPI.Managers
{
    //A tie breaker's board: the letters, the new words hidden in it, and the one of them to find.
    public sealed record TieBreakerBoard(char[,] Grid, List<string> Words, string Target);

    //The tie breaker (issue #37). When a round ends with two or more players sharing the most words and the host turned
    //it on, more words from the round's theme are hidden on the board, not on the list. One of them, picked at random, is
    //the word to find; the first tied player to find it wins. These are the parts that need no room: who is tied, and
    //the board with the new words in it.
    public static class TieBreakerRules
    {
        //How long the tied players have to find the word. Always limited, so a word nobody spots cannot hold the room.
        public const int Seconds = 60;
        //New words hidden on the board: the one to find, and one more that does not count.
        public const int ExtraWords = 2;

        //(row, column) steps of the eight directions a word can run in.
        private static readonly (int Row, int Col)[] Steps = [(0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)];

        //The players who share the most words, when two or more do and that is at least one word. Empty otherwise.
        public static List<int> FindTiedPlayers(IEnumerable<PlayerResultInfo> players)
        {
            var list = players.ToList();
            if (list.Count < 2)
                return [];

            var most = list.Max(x => x.WordsCorrect);
            if (most <= 0)
                return [];

            var tied = list.Where(x => x.WordsCorrect == most).Select(x => x.PlayerId).OrderBy(x => x).ToList();
            return tied.Count >= 2 ? tied : [];
        }

        //The letters of a GameSession.LetterGrid: rows split by '|', as [row, column].
        public static char[,] ParseGrid(string letterGrid)
        {
            var rows = letterGrid.Split('|');
            var columns = rows.Max(x => x.Length);
            var grid = new char[rows.Length, columns];

            for (var row = 0; row < rows.Length; row++)
                for (var col = 0; col < columns; col++)
                    grid[row, col] = col < rows[row].Length ? rows[row][col] : ' ';

            return grid;
        }

        //The board for a tie breaker, or null when no new word fits. The listed words keep their letters, so the
        //highlights of the words found stay where they are, and every other letter is drawn again: the new words do not
        //show as the only letters that changed.
        public static TieBreakerBoard? Build(char[,] grid, IEnumerable<string> listedWords, IEnumerable<string> themeWords, Random random)
        {
            var rows = grid.GetLength(0);
            var columns = grid.GetLength(1);
            var listed = new HashSet<string>(listedWords.Where(x => !string.IsNullOrEmpty(x)).Select(x => x.ToUpperInvariant()));
            var locked = FindWordCells(grid, listed);

            var board = new char[rows, columns];
            for (var row = 0; row < rows; row++)
                for (var col = 0; col < columns; col++)
                    board[row, col] = locked[row, col] ? grid[row, col] : (char)random.Next('A', 'Z' + 1);

            var candidates = themeWords.Where(x => !string.IsNullOrEmpty(x))
                                       .Select(x => x.ToUpperInvariant())
                                       .Where(x => x.Length > 1 && x.Length <= Math.Min(rows, columns) && !listed.Contains(x))
                                       .Distinct()
                                       .OrderBy(_ => random.Next())
                                       .ToList();

            var placed = new List<string>();
            foreach (var word in candidates)
            {
                if (placed.Count == ExtraWords)
                    break;

                if (TryPlace(board, locked, word, random))
                    placed.Add(word);
            }

            //The word to find must read in one place only, or a player could find it somewhere it was never put
            //(the new letters may happen to spell it).
            var targets = placed.Where(x => CountPlaces(board, x) == 1).ToList();
            if (targets.Count == 0)
                return null;

            return new TieBreakerBoard(board, placed, targets[random.Next(targets.Count)]);
        }

        //Every cell a listed word reads through, in any of the eight directions (both places, if a word reads twice).
        public static bool[,] FindWordCells(char[,] grid, IEnumerable<string> words)
        {
            var locked = new bool[grid.GetLength(0), grid.GetLength(1)];

            foreach (var word in words.Where(x => !string.IsNullOrEmpty(x)).Distinct())
                foreach (var (row, col, step) in FindWord(grid, word))
                    for (var i = 0; i < word.Length; i++)
                        locked[row + i * step.Row, col + i * step.Col] = true;

            return locked;
        }

        //How many places the word reads in, in any direction. A word read backwards over the same letters (a
        //palindrome) is one place.
        public static int CountPlaces(char[,] grid, string word)
        {
            var places = new HashSet<((int, int), (int, int))>();

            foreach (var (row, col, step) in FindWord(grid, word))
            {
                var start = (row, col);
                var end = (row + (word.Length - 1) * step.Row, col + (word.Length - 1) * step.Col);
                places.Add(start.CompareTo(end) <= 0 ? (start, end) : (end, start));
            }

            return places.Count;
        }

        //Every place the word reads: its first letter and the direction it runs in.
        private static List<(int Row, int Col, (int Row, int Col) Step)> FindWord(char[,] grid, string word)
        {
            var found = new List<(int Row, int Col, (int Row, int Col) Step)>();
            if (string.IsNullOrEmpty(word))
                return found;

            for (var row = 0; row < grid.GetLength(0); row++)
                for (var col = 0; col < grid.GetLength(1); col++)
                    foreach (var step in Steps)
                    {
                        if (!Fits(grid, word.Length, row, col, step))
                            continue;

                        var reads = true;
                        for (var i = 0; i < word.Length && reads; i++)
                            reads = grid[row + i * step.Row, col + i * step.Col] == word[i];

                        if (reads)
                            found.Add((row, col, step));
                    }

            return found;
        }

        //Puts the word where it fits: over letters that are not part of a word, or crossing one on the same letter, and
        //through at least one free cell, so it is not only read inside another word. Its cells are then locked, so the
        //next new word cannot break it.
        private static bool TryPlace(char[,] board, bool[,] locked, string word, Random random)
        {
            var options = new List<(int Row, int Col, (int Row, int Col) Step)>();

            for (var row = 0; row < board.GetLength(0); row++)
                for (var col = 0; col < board.GetLength(1); col++)
                    foreach (var step in Steps)
                    {
                        if (!Fits(board, word.Length, row, col, step))
                            continue;

                        var fits = true;
                        var free = false;
                        for (var i = 0; i < word.Length && fits; i++)
                        {
                            var (r, c) = (row + i * step.Row, col + i * step.Col);
                            if (!locked[r, c])
                                free = true;
                            else if (board[r, c] != word[i])
                                fits = false;
                        }

                        if (fits && free)
                            options.Add((row, col, step));
                    }

            if (options.Count == 0)
                return false;

            var (startRow, startCol, chosen) = options[random.Next(options.Count)];
            for (var i = 0; i < word.Length; i++)
            {
                var (r, c) = (startRow + i * chosen.Row, startCol + i * chosen.Col);
                board[r, c] = word[i];
                locked[r, c] = true;
            }

            return true;
        }

        //Whether a word of this length, starting in the grid at (row, col), ends inside it.
        private static bool Fits(char[,] grid, int length, int row, int col, (int Row, int Col) step)
        {
            var endRow = row + (length - 1) * step.Row;
            var endCol = col + (length - 1) * step.Col;
            return endRow >= 0 && endRow < grid.GetLength(0) && endCol >= 0 && endCol < grid.GetLength(1);
        }
    }
}
