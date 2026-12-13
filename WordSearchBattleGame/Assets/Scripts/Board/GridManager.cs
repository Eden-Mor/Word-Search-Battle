using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using Assets.Scripts.Board.Objects;
using Assets.Scripts.GameData;
using TMPro;
using System.Text;
using System;
using WordSearchBattleShared.Enums;
using WordSearchBattleShared.Models;
using System.Linq;
using WordSearchBattleShared.Helpers;
using UnityEngine.UI;

namespace Assets.Scripts.Board
{
    public class GridManager : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        [SerializeField] private GameDataObject _gameData;

        public Action<WordItem> OnWordSelect;
        public int rows;
        public int columns;
        public GameObject cellPrefab;
        private GridCell[,] grid;
        private GridCell firstCell = null;
        private GridCell lastCell = null;
        private float cellWidth;
        private float cellHeight;
        private float parentWidth;
        private float parentHeight;

        //The pen loop drawn around the letters being dragged over. Lives next to the grid, under its letters.
        private Image selectionLoop;

        private RectTransform m_parentTransform;
        private RectTransform parentTransform => m_parentTransform ??= GetComponent<RectTransform>();


        public void CreateGrid()
        {
            // Clear existing children
            foreach (Transform child in parentTransform)
                Destroy(child.gameObject);

            grid = new GridCell[rows, columns];
            firstCell = null;
            lastCell = null;

            GridLayoutGroup gl = GetComponent<GridLayoutGroup>();
            parentWidth = parentTransform.rect.width;
            parentHeight = parentTransform.rect.height;
            cellWidth = parentWidth / columns;
            cellHeight = parentHeight / rows;

            gl.cellSize = new(cellWidth, cellHeight);
            gl.spacing = Vector2.zero;
            gl.padding = new RectOffset();

            //19 px letters in 36 px cells, as on the board.
            var fontSize = Mathf.Min(cellWidth, cellHeight) * 19f / 36f;

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    GameObject cellObj = Instantiate(cellPrefab, this.transform);
                    var cellCol = cellObj.GetComponent<BoxCollider2D>();
                    var cellText = cellObj.GetComponent<TextMeshProUGUI>();

                    cellText.text = _gameData._letterGrid[x, y].ToString();

                    cellCol.size = new Vector2(cellWidth, cellHeight);

                    GridCell cell = cellObj.GetComponent<GridCell>();
                    cell.Initialize(x, y, fontSize);
                    grid[x, y] = cell;
                }
            }

            HideSelection();
        }

        //Shows the letters of _letterGrid again on the cells already made (the tie breaker's new board), keeping
        //which letters are under a found word.
        public void RefreshLetters()
        {
            if (grid == null || _gameData._letterGrid == null)
                return;

            var letterColumns = _gameData._letterGrid.GetLength(0);
            var letterRows = _gameData._letterGrid.GetLength(1);
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    if (x >= letterColumns || y >= letterRows || grid[x, y] == null)
                        continue;

                    grid[x, y].GetComponent<TextMeshProUGUI>().text = _gameData._letterGrid[x, y].ToString();
                }
            }
        }

        public GameObject GetCellAtPosition(IPosition position)
            => GetComponent<RectTransform>().GetChild(position.Y * rows + position.X).gameObject;


        public Vector2 GetCellSize()
        {
            return new Vector2(cellWidth, cellHeight);
        }

        //The centre of a cell in this grid's local space (pivot in the middle), from its column and row.
        public Vector2 CellCenter(IPosition position)
        {
            var rect = parentTransform.rect;
            return new Vector2(rect.xMin + (position.X + 0.5f) * cellWidth,
                               rect.yMax - (position.Y + 0.5f) * cellHeight);
        }

        //Letters under a found word.
        public void MarkFound(IPosition start, IPosition end)
        {
            if (grid == null)
                return;

            var selection = GetCellSelection(grid[start.X, start.Y], grid[end.X, end.Y]);
            if (selection == null)
                return;

            foreach (var cell in selection.Item1)
                cell.Found = true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            GridCell cell = GetCellUnderPointer(eventData);
            if (cell == null)
                return;

            firstCell = cell;
            lastCell = null;
            ShowSelection(cell, cell);
        }


        public void OnDrag(PointerEventData eventData)
        {
            GridCell cell = GetCellUnderPointer(eventData);

            if (cell == null || firstCell == null)
                return;

            if (!PositionHelper.IsValidSelection(firstCell, cell))
                return;

            lastCell = cell;
            ShowSelection(firstCell, cell);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            HideSelection();
            StringBuilder sb = new();

            var selectionData = GetCellSelection(firstCell, lastCell);
            firstCell = null;
            lastCell = null;
            if (selectionData == null)
                return;

            foreach (var cell in selectionData.Item1)
                sb.Append(_gameData._letterGrid[cell.X, cell.Y]);

            WordItem wordItem = new()
            {
                Word = sb.ToString(),
                Direction = selectionData.Item2,
                StartX = selectionData.Item1.FirstOrDefault().X,
                StartY = selectionData.Item1.FirstOrDefault().Y
            };

            OnWordSelect?.Invoke(wordItem);
        }


        private GridCell GetCellUnderPointer(PointerEventData eventData)
        {
            // Convert screen point to world point and get the cell
            Vector2 worldPoint = Camera.main.ScreenToWorldPoint(eventData.position);
            RaycastHit2D hit = Physics2D.Raycast(worldPoint, Vector2.zero);
            if (hit.collider != null)
                return hit.collider.GetComponent<GridCell>();

            return null;
        }

        //A pen loop from the first to the last letter, as wide as a letter.
        private void ShowSelection(IPosition start, IPosition end)
        {
            var loop = GetSelectionLoop();
            if (loop == null)
                return;

            var from = CellCenter(start);
            var to = CellCenter(end);
            var height = Mathf.Min(cellWidth, cellHeight) * 0.95f;
            var delta = to - from;

            loop.sprite = NbSprites.PillOutline(Mathf.Round(height), 2.5f);
            var rect = loop.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(delta.magnitude + height * 1.1f, height);
            rect.anchoredPosition = (from + to) / 2f + (Vector2)parentTransform.localPosition;
            rect.localRotation = Quaternion.Euler(0f, 0f, delta == Vector2.zero ? -2f : Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 2f);
            loop.enabled = true;
        }

        private void HideSelection()
        {
            if (selectionLoop != null)
                selectionLoop.enabled = false;
        }

        private Image GetSelectionLoop()
        {
            if (selectionLoop != null)
                return selectionLoop;

            var parent = parentTransform.parent;
            if (parent == null)
                return null;

            selectionLoop = NbUI.Image(parent, "SelectionLoop", NbSprites.PillOutline(34f, 2.5f), Tok.Pen);
            selectionLoop.transform.SetSiblingIndex(parentTransform.GetSiblingIndex());
            selectionLoop.enabled = false;
            return selectionLoop;
        }

        private Tuple<List<GridCell>, DirectionEnum> GetCellSelection(GridCell startCell, GridCell endCell)
        {
            if (grid == null)
                throw new Exception("Grid was not created in GridManager before it was attempted to be used.");

            if (startCell == null)
                return null;

            List<GridCell> values = new();
            DirectionEnum direction = DirectionEnum.Center;

            if (endCell == null)
            {
                values.Add(startCell);
                return new Tuple<List<GridCell>, DirectionEnum>(values, direction);
            }

            direction = PositionHelper.GetDirection(startCell, endCell);
            var length = PositionHelper.Length(startCell, endCell);

            for (int t = 0; t <= length; t++)
            {
                var cell = PositionHelper.GetEndPosition(startCell, t, direction);

                if (rows > cell.X && columns > cell.Y && cell.X >= 0 && cell.Y >= 0)
                    values.Add(grid[cell.X, cell.Y]);
                else
                    Debug.Log("Fix this later, not sure how we got here.");
            }

            return new Tuple<List<GridCell>, DirectionEnum>(values, direction);
        }

    }

}
