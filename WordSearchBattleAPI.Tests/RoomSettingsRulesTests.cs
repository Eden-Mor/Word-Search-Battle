using WordSearchBattleAPI.Managers;

namespace WordSearchBattleAPI.Tests
{
    //The longest word setting (issue #36): its range and how a request is made valid.
    public class RoomSettingsRulesTests
    {
        //Seven words: two of 3 letters, one of 4, three of 5 and one of 9.
        private static readonly int[] Lengths = [3, 3, 4, 5, 5, 5, 9];

        [Theory]
        [InlineData(1, 3)]
        [InlineData(2, 3)]
        [InlineData(3, 4)]
        [InlineData(4, 5)]
        [InlineData(6, 5)]
        [InlineData(7, 9)]
        public void TheShortestCapLeavesEnoughWords(int wordCount, int expected)
            => Assert.Equal(expected, RoomSettingsRules.ShortestCapFor(Lengths, wordCount));

        [Fact]
        public void MoreWordsThanTheThemeHasNeedItsLongestWord()
            => Assert.Equal(9, RoomSettingsRules.ShortestCapFor(Lengths, 50));

        [Fact]
        public void TheLongestCapIsTheLongestWord()
            => Assert.Equal(9, RoomSettingsRules.LongestCapFor(Lengths));

        [Fact]
        public void AThemeWithNoWordsHasNoRange()
        {
            Assert.Equal(0, RoomSettingsRules.ShortestCapFor([], 5));
            Assert.Equal(0, RoomSettingsRules.LongestCapFor([]));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public void NoCapStaysNoCap(int requested)
            => Assert.Equal(0, RoomSettingsRules.ClampMaxWordLength(requested, 5, 12));

        [Fact]
        public void ACapInTheRangeIsKept()
            => Assert.Equal(7, RoomSettingsRules.ClampMaxWordLength(7, 5, 12));

        [Fact]
        public void ACapThatLeavesTooFewWordsIsRaised()
            => Assert.Equal(5, RoomSettingsRules.ClampMaxWordLength(3, 5, 12));

        [Theory]
        [InlineData(12)]
        [InlineData(20)]
        public void ACapAtOrPastTheLongestWordIsNoCap(int requested)
            => Assert.Equal(0, RoomSettingsRules.ClampMaxWordLength(requested, 5, 12));

        [Fact]
        public void WhenOnlyTheLongestWordLeavesEnoughThereIsNoCap()
            => Assert.Equal(0, RoomSettingsRules.ClampMaxWordLength(4, 12, 12));
    }
}
