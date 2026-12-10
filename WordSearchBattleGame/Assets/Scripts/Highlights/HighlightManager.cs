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

        public void CreateHighlightBar(IPosition startLetter, IPosition endLetter, KnownColor color)
        {
            var stroke = NbUI.Image(transform, "Stroke", NbSprites.MarkerStroke(), MarkerPalette.ToColor(color));
            var controller = stroke.gameObject.AddComponent<HighlightBarController>();

            //Draw from the top-left end, so strokes go the way a hand would draw them.
            if (endLetter.Y < startLetter.Y || (endLetter.Y == startLetter.Y && endLetter.X < startLetter.X))
                (endLetter, startLetter) = (startLetter, endLetter);

            controller.Setup(Grid.CellCenter(startLetter), Grid.CellCenter(endLetter), Grid.GetCellSize());
        }
    }
}
