using System.Collections;
using UnityEngine;
using UnityEngine.UI;


namespace WordSearchBattle.Scripts
{
    //One highlighter stroke over a found word: from the first letter to the last, slightly tilted (±1°),
    //drawn on with a quick swipe. Its strength follows the paper (stronger on Night).
    [RequireComponent(typeof(Image))]
    public class HighlightBarController : MonoBehaviour
    {
        private const float DrawSeconds = 0.35f;

        private Image image;
        private RectTransform rectTransform;
        private float length;

        private void Awake()
        {
            image = GetComponent<Image>();
            rectTransform = GetComponent<RectTransform>();
        }

        private void OnEnable()
        {
            NotebookTheme.Changed += ApplyAlpha;
            ApplyAlpha();
        }

        private void OnDisable()
            => NotebookTheme.Changed -= ApplyAlpha;

        private void ApplyAlpha()
        {
            if (image == null)
                return;

            var color = image.color;
            color.a = NotebookTheme.Current.MarkerAlpha;
            image.color = color;
        }

        //from and to are letter centres in the parent's local space.
        public void Setup(Vector2 from, Vector2 to, Vector2 cellSize)
        {
            var cell = Mathf.Min(cellSize.x, cellSize.y);
            var delta = to - from;
            var direction = delta == Vector2.zero ? Vector2.right : delta.normalized;

            //Covers whole letters (half a cell past each end), 28 px tall in a 36 px cell, as on the board.
            length = delta.magnitude + cell;
            var height = cell * 28f / 36f;
            var start = from - direction * (cell / 2f);

            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0f, 0.5f);
            rectTransform.anchoredPosition = start;
            rectTransform.sizeDelta = new Vector2(0f, height);

            var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + Random.Range(-1f, 1f);
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

            ApplyAlpha();
            StartCoroutine(Draw());
        }

        private IEnumerator Draw()
        {
            for (var t = 0f; t < DrawSeconds; t += Time.deltaTime)
            {
                var eased = 1f - Mathf.Pow(1f - t / DrawSeconds, 3f);
                rectTransform.sizeDelta = new Vector2(length * eased, rectTransform.sizeDelta.y);
                yield return null;
            }

            rectTransform.sizeDelta = new Vector2(length, rectTransform.sizeDelta.y);
        }
    }
}
