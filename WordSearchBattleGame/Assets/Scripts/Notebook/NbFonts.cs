using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum NbFont
{
    Hand,      //Kalam Regular: hand-lettered body and labels
    HandBold,  //Kalam Bold: headings and buttons
    Mono,      //IBM Plex Mono Medium: board letters
    MonoBold,  //IBM Plex Mono SemiBold: room codes, the word list
    Sans,      //Inter: small print
}

//The dynamic TMP font assets made by Editor/NotebookFontAssets from the TTFs under Assets/Fonts.
public static class NbFonts
{
    private static readonly Dictionary<NbFont, TMP_FontAsset> Cache = new();

    public static TMP_FontAsset Get(NbFont font)
    {
        if (Cache.TryGetValue(font, out var asset) && asset != null)
            return asset;

        var name = font switch
        {
            NbFont.Hand => "Kalam-Regular SDF",
            NbFont.HandBold => "Kalam-Bold SDF",
            NbFont.Mono => "IBMPlexMono-Medium SDF",
            NbFont.MonoBold => "IBMPlexMono-SemiBold SDF",
            _ => "Inter SDF",
        };

        asset = Resources.Load<TMP_FontAsset>("Notebook/" + name);
        if (asset == null)
        {
            Debug.LogWarning($"NbFonts: Resources/Notebook/{name} is missing, using the TMP default font.");
            asset = TMP_Settings.defaultFontAsset;
        }

        return Cache[font] = asset;
    }
}
