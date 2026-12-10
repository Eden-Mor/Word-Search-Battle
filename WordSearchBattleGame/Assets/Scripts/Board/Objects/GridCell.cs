using TMPro;
using UnityEngine;
using WordSearchBattleShared.Models;

namespace Assets.Scripts.Board.Objects
{
    //One letter on the board. Letters under a found word switch to the marker ink (and a heavier weight),
    //so they stay readable on the strokes, on both papers.
    public class GridCell : MonoBehaviour, IPosition
    {
        public int debugX;
        public int debugY;
        public int X { get; set; }
        public int Y { get; set; }

        private TextMeshProUGUI textRenderer;
        private bool found;

        private void Awake()
            => textRenderer = GetComponent<TextMeshProUGUI>();

        private void OnEnable()
        {
            NotebookTheme.Changed += ApplyStyle;
            ApplyStyle();
        }

        private void OnDisable()
            => NotebookTheme.Changed -= ApplyStyle;

        public void Initialize(int x, int y, float fontSize)
        {
            X = x;
            Y = y;
            debugX = x; debugY = y;

            textRenderer.enableAutoSizing = false;
            textRenderer.fontSize = fontSize;
            textRenderer.alignment = TextAlignmentOptions.Center;
            ApplyStyle();
        }

        public bool Found
        {
            get => found;
            set
            {
                found = value;
                ApplyStyle();
            }
        }

        private void ApplyStyle()
        {
            if (textRenderer == null)
                return;

            textRenderer.font = NbFonts.Get(found ? NbFont.MonoBold : NbFont.Mono);
            textRenderer.color = NotebookTheme.Get(found ? Tok.OnMarker : Tok.Letter);
        }
    }

}
