using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Makes the dynamic TextMeshPro font assets the Notebook UI loads from Resources/Notebook (see NbFonts).
// Dynamic assets add glyphs as they are needed, from the TTFs under Assets/Fonts, so they stay small.
// Works in batchmode:
//
//   Unity.exe -batchmode -quit -projectPath <this project> -executeMethod NotebookFontAssets.Create
public static class NotebookFontAssets
{
    private const string OutputFolder = "Assets/Resources/Notebook";

    // Asset name (as NbFonts loads it) -> source TTF.
    private static readonly (string name, string source)[] Fonts =
    {
        ("Kalam-Regular SDF", "Assets/Fonts/Kalam/Kalam-Regular.ttf"),
        ("Kalam-Bold SDF", "Assets/Fonts/Kalam/Kalam-Bold.ttf"),
        ("IBMPlexMono-Medium SDF", "Assets/Fonts/IBMPlexMono/IBMPlexMono-Medium.ttf"),
        ("IBMPlexMono-SemiBold SDF", "Assets/Fonts/IBMPlexMono/IBMPlexMono-SemiBold.ttf"),
        ("Inter SDF", "Assets/Fonts/Inter/Inter-Variable.ttf"),
    };

    // Kalam and Plex lack some symbols (✓ ← … ·), which Inter has.
    private const string Fallback = "Inter SDF";

    [MenuItem("Tools/Notebook/Create font assets")]
    public static void Create()
    {
        Directory.CreateDirectory(OutputFolder);
        var assets = new Dictionary<string, TMP_FontAsset>();

        foreach (var (name, source) in Fonts)
        {
            var path = $"{OutputFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(source);
                if (font == null)
                {
                    Debug.LogError($"NotebookFontAssets: missing {source}.");
                    continue;
                }

                asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                asset.name = name;
                AssetDatabase.CreateAsset(asset, path);

                asset.atlasTextures[0].name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
                asset.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
                Debug.Log($"NotebookFontAssets: created {path}.");
            }

            assets[name] = asset;
        }

        if (assets.TryGetValue(Fallback, out var fallback))
        {
            foreach (var (name, asset) in assets)
            {
                if (name == Fallback)
                    continue;

                asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!asset.fallbackFontAssetTable.Contains(fallback))
                    asset.fallbackFontAssetTable.Add(fallback);

                EditorUtility.SetDirty(asset);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
}
