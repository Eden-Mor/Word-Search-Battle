using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using System.Linq;

public class WordListManager : MonoBehaviour
{
    public GameObject textPrefab; // Assign the Text prefab in the Inspector

    private RectTransform m_rectTrans;
    private RectTransform rectTrans => m_rectTrans ??= GetComponent<RectTransform>();


    private List<string> wordList;
    private readonly List<TextMeshPro> wordTexts = new();
    private readonly HashSet<int> foundIndexes = new();


    private void OnEnable()
    {
        SettingsManager.Changed += ApplyColors;
        ApplyColors();
    }

    private void OnDisable()
        => SettingsManager.Changed -= ApplyColors;

    public void PopulateList(List<string> strings)
    {
        // Clear existing children
        foreach (Transform child in rectTrans)
            Destroy(child.gameObject);

        wordList = strings;
        wordTexts.Clear();
        foundIndexes.Clear();

        // Add new strings
        foreach (string str in strings)
        {
            GameObject newText = Instantiate(textPrefab, rectTrans);
            var tmp = newText.GetComponent<TextMeshPro>();
            tmp.text = str;
            wordTexts.Add(tmp);
        }

        ApplyColors();
    }

    public void MarkWordCompleted(string word, string playerName)
    {
        int index = wordList.IndexOf(word);

        if (index != -1)
        {
            var tmp = wordTexts[index];

            foundIndexes.Add(index);
            tmp.color = SettingsManager.HighlightColor;
            tmp.text = "(" + playerName + ") " + tmp.text;
        }
    }

    //Words still to find use the font color; found words use a color that stands out from it.
    private void ApplyColors()
    {
        for (int i = 0; i < wordTexts.Count; i++)
            if (wordTexts[i] != null)
                wordTexts[i].color = foundIndexes.Contains(i) ? SettingsManager.HighlightColor : SettingsManager.FontColor;
    }

}
