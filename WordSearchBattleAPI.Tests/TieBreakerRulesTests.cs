using WordSearchBattleAPI.Managers;
using WordSearchBattleAPI.Models;

namespace WordSearchBattleAPI.Tests
{
    public class TieBreakerRulesTests
    {
        private static PlayerResultInfo Player(int id, int words)
            => new() { PlayerId = id, PlayerName = $"P{id}", WordsCorrect = words };

        //CAT along the top, DOG down the right side, the rest filler.
        private static char[,] Board()
            => TieBreakerRules.ParseGrid("CATQQD|QQQQQO|QQQQQG|QQQQQQ|QQQQQQ|QQQQQQ");

        private static readonly string[] Listed = ["CAT", "DOG"];

        [Fact]
        public void PlayersSharingTheMostWordsAreTied()
            => Assert.Equal(new[] { 1, 3 }, TieBreakerRules.FindTiedPlayers([Player(3, 4), Player(2, 1), Player(1, 4)]));

        [Fact]
        public void OneWinnerIsNoTie()
            => Assert.Empty(TieBreakerRules.FindTiedPlayers([Player(1, 4), Player(2, 3), Player(3, 3)]));

        [Fact]
        public void NoWordsFoundIsNoTie()
            => Assert.Empty(TieBreakerRules.FindTiedPlayers([Player(1, 0), Player(2, 0)]));

        [Fact]
        public void APlayerAloneIsNoTie()
            => Assert.Empty(TieBreakerRules.FindTiedPlayers([Player(1, 2)]));

        [Fact]
        public void ParseGridReadsRowsThenColumns()
        {
            var grid = TieBreakerRules.ParseGrid("AB|CD|EF");

            Assert.Equal(3, grid.GetLength(0));
            Assert.Equal(2, grid.GetLength(1));
            Assert.Equal('D', grid[1, 1]);
        }

        [Fact]
        public void ListedWordsLockTheirCells()
        {
            var locked = TieBreakerRules.FindWordCells(Board(), Listed);

            Assert.True(locked[0, 0] && locked[0, 1] && locked[0, 2]);
            Assert.True(locked[0, 5] && locked[1, 5] && locked[2, 5]);
            Assert.False(locked[0, 3]);
            Assert.False(locked[3, 3]);
        }

        [Fact]
        public void APalindromeReadsInOnePlace()
            => Assert.Equal(1, TieBreakerRules.CountPlaces(TieBreakerRules.ParseGrid("QQQ|ABA|QQQ"), "ABA"));

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void TheNewWordsAreHiddenWithoutBreakingTheListedOnes(int seed)
        {
            var grid = Board();
            var board = TieBreakerRules.Build(grid, Listed, ["CAT", "DOG", "BIRD", "FISH", "MOLE"], new Random(seed));

            Assert.NotNull(board);
            Assert.Equal(grid.GetLength(0), board.Grid.GetLength(0));
            Assert.Equal(grid.GetLength(1), board.Grid.GetLength(1));

            //The listed words keep their letters.
            for (var i = 0; i < 3; i++)
            {
                Assert.Equal(grid[0, i], board.Grid[0, i]);
                Assert.Equal(grid[i, 5], board.Grid[i, 5]);
            }

            Assert.InRange(board.Words.Count, 1, TieBreakerRules.ExtraWords);
            Assert.Contains(board.Target, board.Words);
            Assert.DoesNotContain(board.Target, Listed);
            Assert.Equal(1, TieBreakerRules.CountPlaces(board.Grid, board.Target));
            foreach (var word in board.Words)
                Assert.True(TieBreakerRules.CountPlaces(board.Grid, word) >= 1);
        }

        [Fact]
        public void NoTieBreakerWhenTheThemeHasNoOtherWord()
            => Assert.Null(TieBreakerRules.Build(Board(), Listed, ["cat", "DOG"], new Random(1)));

        [Fact]
        public void NoTieBreakerWhenNoNewWordFits()
            => Assert.Null(TieBreakerRules.Build(Board(), Listed, ["ELEPHANTS"], new Random(1)));
    }
}
