using System.Drawing;

namespace WordSearchBattleShared.Global
{
    //The six highlighter markers players pick from, one per seat. The client draws each in its own marker colour
    //(MarkerPalette); the server hands out a free one to a player who has not picked when a round starts.
    //Keep this file the same in WordSearchBattleAPI/Shared-COPIED and the Unity project's SharedProject.
    public static class MarkerColors
    {
        public static readonly KnownColor[] All =
        {
            KnownColor.Yellow,
            KnownColor.LightGreen,
            KnownColor.HotPink,
            KnownColor.LightSkyBlue,
            KnownColor.Orange,
            KnownColor.MediumPurple,
        };
    }
}
