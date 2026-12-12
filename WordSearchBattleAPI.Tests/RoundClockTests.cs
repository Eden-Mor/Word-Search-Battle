using WordSearchBattleAPI.Managers;

namespace WordSearchBattleAPI.Tests
{
    public class RoundClockTests
    {
        private static readonly DateTime Dealt = new(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void PlayBeginsAfterTheCountdown()
        {
            var (startsAt, endsAt) = RoundClock.Schedule(Dealt, 0);

            Assert.Equal(Dealt.AddSeconds(RoundClock.StartCountdownSeconds), startsAt);
            Assert.Null(endsAt);
        }

        [Fact]
        public void TheTimeLimitCountsFromWhenPlayBegins()
        {
            var (startsAt, endsAt) = RoundClock.Schedule(Dealt, 120);

            Assert.Equal(startsAt.AddSeconds(120), endsAt);
        }

        [Fact]
        public void WordsAreNotTakenDuringTheCountdown()
        {
            var (startsAt, _) = RoundClock.Schedule(Dealt, 0);

            Assert.False(RoundClock.HasBegun(startsAt, Dealt));
            Assert.False(RoundClock.HasBegun(startsAt, startsAt.AddMilliseconds(-1)));
            Assert.True(RoundClock.HasBegun(startsAt, startsAt));
            Assert.True(RoundClock.HasBegun(startsAt, startsAt.AddMinutes(5)));
        }

        [Fact]
        public void ARoundWithNoStartTimeHasBegun()
            => Assert.True(RoundClock.HasBegun(null, Dealt));

        [Fact]
        public void APlayerArrivingDuringTheCountdownGetsWhatIsLeftOfIt()
        {
            var (startsAt, _) = RoundClock.Schedule(Dealt, 0);

            Assert.Equal(RoundClock.StartCountdownSeconds * 1000, RoundClock.StartsInMilliseconds(startsAt, Dealt));
            Assert.Equal(1800, RoundClock.StartsInMilliseconds(startsAt, Dealt.AddMilliseconds(RoundClock.StartCountdownSeconds * 1000 - 1800)));
            //Rounded up, so the board never unlocks before the server takes words.
            Assert.Equal(1, RoundClock.StartsInMilliseconds(startsAt, startsAt.AddTicks(-1)));
        }

        [Fact]
        public void NoCountdownIsLeftOncePlayHasBegun()
        {
            var (startsAt, _) = RoundClock.Schedule(Dealt, 0);

            Assert.Equal(0, RoundClock.StartsInMilliseconds(startsAt, startsAt));
            Assert.Equal(0, RoundClock.StartsInMilliseconds(startsAt, startsAt.AddSeconds(30)));
            Assert.Equal(0, RoundClock.StartsInMilliseconds(null, Dealt));
        }

        [Fact]
        public void TheWholeTimeLimitIsLeftDuringTheCountdown()
        {
            var (startsAt, endsAt) = RoundClock.Schedule(Dealt, 120);

            Assert.Equal(120, RoundClock.SecondsRemaining(startsAt, endsAt, Dealt));
            Assert.Equal(120, RoundClock.SecondsRemaining(startsAt, endsAt, Dealt.AddSeconds(2)));
        }

        [Fact]
        public void TheTimeLimitRunsDownOncePlayHasBegun()
        {
            var (startsAt, endsAt) = RoundClock.Schedule(Dealt, 120);

            Assert.Equal(120, RoundClock.SecondsRemaining(startsAt, endsAt, startsAt));
            Assert.Equal(90, RoundClock.SecondsRemaining(startsAt, endsAt, startsAt.AddSeconds(30)));
            Assert.Equal(1, RoundClock.SecondsRemaining(startsAt, endsAt, startsAt.AddSeconds(119.5)));
        }

        [Fact]
        public void AtLeastOneSecondIsLeftWhileALimitIsRunning()
        {
            var (startsAt, endsAt) = RoundClock.Schedule(Dealt, 120);

            //0 would read as no time limit to the client.
            Assert.Equal(1, RoundClock.SecondsRemaining(startsAt, endsAt, endsAt!.Value));
            Assert.Equal(1, RoundClock.SecondsRemaining(startsAt, endsAt, endsAt.Value.AddSeconds(2)));
        }

        [Fact]
        public void NoSecondsAreSentForARoundWithNoTimeLimit()
        {
            var (startsAt, endsAt) = RoundClock.Schedule(Dealt, 0);

            Assert.Equal(0, RoundClock.SecondsRemaining(startsAt, endsAt, Dealt));
            Assert.Equal(0, RoundClock.SecondsRemaining(startsAt, endsAt, startsAt.AddMinutes(3)));
        }
    }
}
