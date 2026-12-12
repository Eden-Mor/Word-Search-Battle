using System.Drawing;
using Assets.Scripts.Board;
using UnityEngine;
using WordSearchBattleShared.Models;


namespace WordSearchBattle.Scripts
{
    //The highlighter strokes over found words. Sits under the letters, the same size as the letter grid.
    public class HighlightManager : MonoBehaviour
    {
        private GridManager _grid;

        private GridManager Grid
            => _grid != null ? _grid : _grid = transform.parent.GetComponentInChildren<GridManager>(true);

        public void ResetHighlights()
        {
            if (transform == null)
                return;

            foreach (Transform child in transform)
                Destroy(child.gameObject);
        }

        //startLetter is the word's first letter and endLetter its last: the stroke draws from one to the other,
        //in whichever of the 8 directions the word runs (a word written backwards is stroked right to left).
        public void CreateHighlightBar(IPosition startLetter, IPosition endLetter, KnownColor color)
        {
            var stroke = NbUI.Image(transform, "Stroke", NbSprites.MarkerStroke(), MarkerPalette.ToColor(color));
            var controller = stroke.gameObject.AddComponent<HighlightBarController>();

            controller.Setup(Grid.CellCenter(startLetter), Grid.CellCenter(endLetter), Grid.GetCellSize());
        }
    }
}
