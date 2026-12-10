using UnityEngine;
using UnityEngine.UI;

//The graph paper behind every screen: a full-screen tiled grid (28 px cells, Grid lines on Paper) and the red margin
//line. The grid lines up with the centred 1280 x 720 page the screens are laid out on.
[RequireComponent(typeof(RawImage))]
public class PaperBackground : MonoBehaviour
{
    private const float Cell = 28f;

    private RawImage _paper;
    private Texture2D _tile;
    private Vector2 _size;

    public static PaperBackground Create(Transform canvas)
    {
        var rect = NbUI.Rect("Paper", canvas).Stretch();
        rect.SetAsFirstSibling();

        var raw = rect.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;

        //The margin line sits at x = 88 on the page, from the top of the screen to the bottom.
        var column = NbUI.Rect("PageColumn", rect);
        column.anchorMin = new Vector2(0.5f, 0f);
        column.anchorMax = new Vector2(0.5f, 1f);
        column.sizeDelta = new Vector2(NbUI.PageWidth, 0f);
        var margin = NbUI.Image(column, "Margin", null, Tok.Margin);
        margin.rectTransform.anchorMin = new Vector2(0f, 0f);
        margin.rectTransform.anchorMax = new Vector2(0f, 1f);
        margin.rectTransform.pivot = new Vector2(0f, 0.5f);
        margin.rectTransform.sizeDelta = new Vector2(2f, 0f);
        margin.rectTransform.anchoredPosition = new Vector2(NbUI.MarginX, 0f);

        return rect.gameObject.AddComponent<PaperBackground>();
    }

    private void Awake()
        => _paper = GetComponent<RawImage>();

    private void OnEnable()
    {
        NotebookTheme.Changed += Repaint;
        Repaint();
    }

    private void OnDisable()
        => NotebookTheme.Changed -= Repaint;

    private void OnDestroy()
    {
        if (_tile != null)
            Destroy(_tile);
    }

    private void Repaint()
    {
        var palette = NotebookTheme.Current;
        var old = _tile;
        _tile = NbSprites.GridTile(palette[Tok.Paper], palette[Tok.Grid], (int)Cell);
        _paper.texture = _tile;
        if (old != null)
            Destroy(old);

        //Seen only for a frame while loading, or around a canvas that does not fill the screen.
        var camera = Camera.main;
        if (camera != null)
            camera.backgroundColor = palette[Tok.Paper];

        _size = Vector2.zero;
    }

    private void LateUpdate()
    {
        var size = ((RectTransform)transform).rect.size;
        if (size == _size)
            return;

        _size = size;

        //Put a grid line on the page's top left corner. Tiles have their line on the top and left edges.
        var pageLeft = (size.x - NbUI.PageWidth) / 2f;
        var pageTopFromBottom = size.y - (size.y - NbUI.PageHeight) / 2f;
        _paper.uvRect = new Rect(-pageLeft / Cell, -pageTopFromBottom / Cell, size.x / Cell, size.y / Cell);
    }
}
