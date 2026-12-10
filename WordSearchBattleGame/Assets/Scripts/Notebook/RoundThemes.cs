using System.Text.RegularExpressions;

//The word list themes the server knows (the element names in the API's Resources/DataWords.xml),
//in the order the lobby lists them, and how they are shown.
public static class RoundThemes
{
    public static readonly string[] All =
    {
        "Animals", "Countries",
        "Dinosaurs", "FantasyCreatures",
        "Flowers", "Foods",
        "Instruments", "Mammals",
        "Minerals", "Occupations",
        "Technology", "Trees",
    };

    public static readonly int[] WordCounts = { 8, 10, 12, 15 };

    public static string Display(string theme)
    {
        if (string.IsNullOrWhiteSpace(theme))
            return string.Empty;

        if (theme == "FantasyCreatures")
            return "Fantasy";

        //"SomeTheme" -> "Some theme", for themes added to the server later.
        var words = Regex.Replace(theme, "(?<=[a-z])(?=[A-Z])", " ");
        return words.Length > 1 ? words[0] + words.Substring(1).ToLowerInvariant() : words;
    }
}
