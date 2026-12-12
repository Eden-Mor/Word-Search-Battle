namespace WordSearchBattleAPI.Managers
{
    //When a round's play begins and ends. A round is dealt a few seconds before play begins, so every player sees
    //the same countdown and nobody gets a head start; the time limit counts from when play begins.
    public static class RoundClock
    {
        public const int StartCountdownSeconds = 3;

        //The round dealt at 'now': play begins after the countdown, and ends timeLimitSeconds later (null for no limit).
        public static (DateTime StartsAtUtc, DateTime? EndsAtUtc) Schedule(DateTime now, int timeLimitSeconds)
        {
            var startsAt = now.AddSeconds(StartCountdownSeconds);
            return (startsAt, timeLimitSeconds > 0 ? startsAt.AddSeconds(timeLimitSeconds) : null);
        }

        //Whether words may be found. No start time means no countdown (a round dealt before this existed).
        public static bool HasBegun(DateTime? startsAtUtc, DateTime now)
            => startsAtUtc == null || now >= startsAtUtc.Value;

        //How long until play begins, or 0 once it has. Rounded up, so a client never unlocks the board early.
        public static int StartsInMilliseconds(DateTime? startsAtUtc, DateTime now)
        {
            if (startsAtUtc == null || now >= startsAtUtc.Value)
                return 0;

            return (int)Math.Ceiling((startsAtUtc.Value - now).TotalMilliseconds);
        }

        //Seconds of play left, counted from when play begins (so the whole limit during the countdown), or 0 when the
        //round has no time limit. At least 1 while a limit is running, since 0 means no limit to the client.
        public static int SecondsRemaining(DateTime? startsAtUtc, DateTime? endsAtUtc, DateTime now)
        {
            if (endsAtUtc == null)
                return 0;

            var from = startsAtUtc != null && startsAtUtc.Value > now ? startsAtUtc.Value : now;
            return Math.Max(1, (int)Math.Ceiling((endsAtUtc.Value - from).TotalSeconds));
        }
    }
}
