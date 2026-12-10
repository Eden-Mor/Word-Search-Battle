using System.Drawing;
using Assets.Helpers;
using WordSearchBattleShared.Global;
using Color = UnityEngine.Color;

//How a player's colour (a KnownColor, as the server keeps it) is drawn: one of six highlighter markers.
//Every player colour on screen goes through ToColor.
public static class MarkerPalette
{
    public static readonly KnownColor[] Markers = MarkerColors.All;

    public static string Name(KnownColor color)
        => color switch
        {
            KnownColor.Yellow => "Yellow",
            KnownColor.LightGreen => "Green",
            KnownColor.HotPink => "Pink",
            KnownColor.LightSkyBlue => "Blue",
            KnownColor.Orange => "Orange",
            KnownColor.MediumPurple => "Purple",
            _ => color.ToString(),
        };

    public static bool HasColor(KnownColor color)
        => color != KnownColor.Transparent && color != 0;

    public static Color ToColor(KnownColor color)
        => color switch
        {
            KnownColor.Yellow => NbUI.Hex("#FDE047"),
            KnownColor.LightGreen => NbUI.Hex("#86EFAC"),
            KnownColor.HotPink => NbUI.Hex("#F9A8D4"),
            KnownColor.LightSkyBlue => NbUI.Hex("#93C5FD"),
            KnownColor.Orange => NbUI.Hex("#FDBA74"),
            KnownColor.MediumPurple => NbUI.Hex("#C4B5FD"),
            //Any other colour (e.g. from an older server): the System.Drawing colour, lightened like a highlighter.
            _ => HasColor(color)
                ? Color.Lerp(System.Drawing.Color.FromKnownColor(color).ToUnityColor(), Color.white, 0.45f)
                : NotebookTheme.Get(Tok.Empty),
        };
}
