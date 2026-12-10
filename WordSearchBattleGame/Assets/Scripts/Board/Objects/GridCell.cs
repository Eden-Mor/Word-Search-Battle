using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.Models;

namespace Assets.Scripts.Board.Objects
{
    public class GridCell : MonoBehaviour, IPosition
    {
        public int debugX;
        public int debugY;
        public int X { get; set; }
        public int Y { get; set; }

        private TextMeshProUGUI textRenderer;
        private bool highlighted;

        private void Awake()
            => textRenderer = GetComponent<TextMeshProUGUI>();

        private void OnEnable()
        {
            NotebookTheme.Changed += ApplyFontColor;
            ApplyFontColor();
        }

        private void OnDisable()
            => NotebookTheme.Changed -= ApplyFontColor;

        private void ApplyFontColor()
        {
            if (!highlighted)
                textRenderer.color = NotebookTheme.Get(Tok.Letter);
        }

        public void Initialize(int x, int y)
        {
            X = x;
            Y = y;
            debugX = x; debugY = y;
        }

        public void SetHighlight(Color color)
        {
            highlighted = true;
            textRenderer.color = color;
        }

        public void ClearHighlight()
        {
            highlighted = false;
            textRenderer.color = NotebookTheme.Get(Tok.Letter);
        }
    }

}
