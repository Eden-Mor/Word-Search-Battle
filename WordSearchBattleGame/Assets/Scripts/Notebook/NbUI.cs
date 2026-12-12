using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Builds the Notebook UI in code. Screens are laid out on a 1280 x 720 page (the size of the design boards),
//with positions given from the page's top left, as on the boards.
public static class NbUI
{
    public const float PageWidth = 1280f;
    public const float PageHeight = 720f;
    //The red margin line, from the page's left edge.
    public const float MarginX = 88f;

    //Text on any marker, sticky note or highlighter colour: the same dark ink on both papers.
    public static readonly Color OnMarker = Hex("#1F2A44");
    public static readonly Color White = Color.white;

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var color);
        return color;
    }

    public static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    //---- layout ----

    public static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    //A centred 1280 x 720 page inside a full-screen state, which every screen lays out on.
    public static RectTransform Page(Transform parent, string name = "Page")
    {
        var page = Rect(name, parent);
        page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
        page.sizeDelta = new Vector2(PageWidth, PageHeight);
        return page;
    }

    //Where a marker stroke sits behind a line of on-marker text, as fractions of the line from its top. Day uses the
    //board's band; at night dark ink above the stroke would vanish into the page, so the stroke covers the line.
    public static (float top, float bottom) MarkerBand(float dayTop, float dayBottom)
        => NotebookTheme.IsDark ? (0.1f, 0.95f) : (dayTop, dayBottom);

    //Places a rect at (x, y) from its parent's top left, w x h, pivot in the centre (so it rotates about its middle).
    public static RectTransform Place(this RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x + w / 2f, -(y + h / 2f));
        return rect;
    }

    //Fills the parent, inset by the given margins.
    public static RectTransform Stretch(this RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
        return rect;
    }

    public static RectTransform Rotate(this RectTransform rect, float degrees)
    {
        //CSS rotates clockwise for positive angles, Unity anticlockwise.
        rect.localRotation = Quaternion.Euler(0f, 0f, -degrees);
        return rect;
    }

    public static T Layout<T>(this T element, float preferredWidth = -1f, float preferredHeight = -1f, float flexibleWidth = -1f)
        where T : Component
    {
        var layout = element.GetComponent<LayoutElement>() ?? element.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = preferredWidth;
        layout.preferredHeight = preferredHeight;
        layout.flexibleWidth = flexibleWidth;
        return element;
    }

    public static VerticalLayoutGroup Column(RectTransform rect, float spacing, TextAnchor align = TextAnchor.UpperLeft)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = align;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    public static HorizontalLayoutGroup Row(RectTransform rect, float spacing, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = align;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return layout;
    }

    //---- graphics ----

    public static Image Image(Transform parent, string name, Sprite sprite, Tok token, float alpha = 1f)
    {
        var image = Image(parent, name, sprite, Color.white);
        ThemedGraphic.Apply(image, token, alpha);
        return image;
    }

    public static Image Image(Transform parent, string name, Sprite sprite, Color color)
    {
        var image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static TextMeshProUGUI Text(Transform parent, string value, NbFont font, float size, Tok token,
                                       TextAlignmentOptions align = TextAlignmentOptions.Left, string name = null)
    {
        var text = Text(parent, value, font, size, Color.white, align, name);
        ThemedGraphic.Apply(text, token);
        return text;
    }

    public static TextMeshProUGUI Text(Transform parent, string value, NbFont font, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Left, string name = null)
    {
        var text = Rect(name ?? "Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = NbFonts.Get(font);
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    //Shrinks long text to fit its box, down to minSize.
    public static TextMeshProUGUI ShrinkToFit(this TextMeshProUGUI text, float minSize)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = minSize;
        text.enableAutoSizing = true;
        return text;
    }

    public static TextMeshProUGUI Ellipsis(this TextMeshProUGUI text)
    {
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    //A card: fill, 2 px border and a hard offset shadow, like a piece of card stuck on the page.
    public static RectTransform Card(Transform parent, string name, float radius = 6f, Vector2? shadow = null, Tok fill = Tok.Card)
    {
        var root = Rect(name, parent);
        var offset = shadow ?? new Vector2(5f, 6f);
        if (offset != Vector2.zero)
            Image(root, "Shadow", NbSprites.Rounded(radius), Tok.Shadow).rectTransform.Stretch(offset.x, offset.y, -offset.x, -offset.y);

        Image(root, "Fill", NbSprites.Rounded(radius), fill).rectTransform.Stretch();
        Image(root, "Border", NbSprites.RoundedOutline(radius, 2f), Tok.Border).rectTransform.Stretch();
        return root;
    }

    //A sticky note: a softly shadowed square of paper, slightly turned. Text on it is always OnMarker.
    public static RectTransform Sticky(Transform parent, string name, Tok fill = Tok.Sticky, float rotation = 1.2f)
    {
        var root = Rect(name, parent);
        var shadow = Image(root, "Lift", NbSprites.SoftShadow(15f), Tok.Lift);
        shadow.rectTransform.Stretch(-15f, -15f + 14f, -15f, -15f - 14f);
        Image(root, "Paper", NbSprites.Rounded(4f), fill).rectTransform.Stretch();
        root.Rotate(rotation);
        return root;
    }

    //A strip of tape, placed by the caller.
    public static Image Tape(Transform parent, float alpha = 1f)
        => Image(parent, "Tape", null, Tok.Tape, alpha);

    //A loose pen circle around something, drawn over it.
    public static Image PenCircle(Transform parent, float w, float h, float thickness, float rotation = -3f)
    {
        var image = Image(parent, "PenCircle", NbSprites.PenEllipse(w, h, thickness), Tok.Pen);
        image.rectTransform.sizeDelta = new Vector2(w, h);
        image.rectTransform.Rotate(rotation);
        return image;
    }

    //A short highlighter swatch (a player's colour in lists), slightly tilted.
    public static Image Swatch(Transform parent, Color color, float w, float h, float rotation = -4f)
    {
        var image = Image(parent, "Swatch", NbSprites.Rounded(Mathf.Min(4f, h / 4f)), color);
        image.rectTransform.sizeDelta = new Vector2(w, h);
        image.rectTransform.Rotate(rotation);
        return image;
    }

    //---- widgets ----

    public static NbButton Button(Transform parent, string label, NbButtonStyle style, float fontSize, float radius = 12f, Vector2? shadow = null, string name = null)
        => NbButton.Create(parent, name ?? label, label, style, fontSize, radius, shadow);

    public static NbButton IconButton(Transform parent, string name, Sprite icon, float diameter = 44f, bool onSticky = false)
        => NbButton.CreateIcon(parent, name, icon, diameter, onSticky);

    public static NbCheckbox Checkbox(Transform parent, string label, float box, float fontSize, string name = null)
        => NbCheckbox.Create(parent, name ?? label, label, box, fontSize);

    //A text field. Underline: a line under the text (the name). Dashed: a dashed box on card (the room code).
    public static TMP_InputField Input(Transform parent, string name, NbInputStyle style, NbFont font, float fontSize, Tok textColor,
                                       string placeholder, int characterLimit)
    {
        var root = Rect(name, parent);
        root.gameObject.SetActive(false);

        float padX;
        if (style == NbInputStyle.Dashed)
        {
            padX = 18f;
            Image(root, "Fill", NbSprites.Rounded(12f), Tok.Card).rectTransform.Stretch();
            var dashes = root.gameObject.AddComponent<DashedBorder>();
            dashes.Radius = 12f;
        }
        else
        {
            padX = 6f;
            var line = Image(root, "Underline", null, Tok.Border);
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.sizeDelta = new Vector2(0f, 2f);
            line.rectTransform.anchoredPosition = Vector2.zero;
        }

        //Something to click on.
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        var area = Rect("Text Area", root).Stretch(padX, 0f, padX, 0f);
        area.gameObject.AddComponent<RectMask2D>().padding = new Vector4(-4f, 0f, -4f, 0f);

        var hint = Text(area, placeholder, font, fontSize, Tok.Faint, TextAlignmentOptions.Left, "Placeholder");
        hint.rectTransform.Stretch();
        hint.alignment = TextAlignmentOptions.MidlineLeft;

        var text = Text(area, string.Empty, font, fontSize, textColor, TextAlignmentOptions.Left, "Text");
        text.rectTransform.Stretch();
        text.alignment = TextAlignmentOptions.MidlineLeft;

        var input = root.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = hit;
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = hint;
        input.fontAsset = text.font;
        input.pointSize = fontSize;
        input.characterLimit = characterLimit;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.transition = Selectable.Transition.None;
        input.customCaretColor = true;
        input.caretWidth = 2;

        //Caret and selection in pen ink.
        ThemeListener.Add(root.gameObject, () =>
        {
            var pen = NotebookTheme.Get(Tok.Pen);
            input.caretColor = pen;
            input.selectionColor = WithAlpha(pen, 0.3f);
        });

#if UNITY_WEBGL && !UNITY_EDITOR
        //In a phone or tablet browser TMP never opens the on-screen keyboard (it keeps it hidden on WebGL), so tapping
        //the field gives the WebGLInput plugin's HTML input, which does. Added after the TMP_InputField, which its
        //Awake looks for. Desktop browsers type straight into TMP as before.
        if (Application.isMobilePlatform)
            root.gameObject.AddComponent<WebGLSupport.WebGLInput>();
#endif

        root.gameObject.SetActive(true);
        return input;
    }
}

public enum NbInputStyle
{
    Underline,
    Dashed,
}

//Redraws a dashed outline at the exact size of its rect (dashes cannot be 9-sliced).
public class DashedBorder : MonoBehaviour
{
    public float Radius = 12f;
    public float Thickness = 2f;

    private Image _image;
    private Vector2 _size;

    private void LateUpdate()
    {
        var size = ((RectTransform)transform).rect.size;
        if (size == _size || size.x < 1f || size.y < 1f)
            return;

        _size = size;
        if (_image == null)
        {
            _image = NbUI.Image(transform, "Dashes", null, Tok.Border);
            _image.rectTransform.Stretch();
        }

        _image.sprite = NbSprites.DashedOutline(size.x, size.y, Radius, Thickness, 9f, 6f);
    }
}

//Keeps a marker stroke as wide as the text it sits under (text can only be measured once TMP is awake and its
//font is loaded, which is not yet the case while a screen is being built), and on the band of the line that
//NbUI.MarkerBand gives for the theme. Its rect is anchored top-left with a left-middle pivot.
public class MarkerUnderText : MonoBehaviour
{
    public TMPro.TMP_Text Target;
    public float Padding = 16f;
    //The text's line: top (from the parent's top) and height.
    public float LineTop;
    public float LineHeight;
    //The board's band for this text in Day, as fractions of the line from its top.
    public float DayTop = 0.45f;
    public float DayBottom = 0.88f;
    //Whether the stroke covers the whole line at night (see NbUI.MarkerBand).
    public bool NightCoversLine = true;

    private RectTransform _rect;
    private string _measured;
    private bool? _dark;

    private void LateUpdate()
    {
        if (Target == null || (Target.text == _measured && _dark == NotebookTheme.IsDark))
            return;

        _rect ??= (RectTransform)transform;
        _measured = Target.text;
        _dark = NotebookTheme.IsDark;

        var (top, bottom) = NightCoversLine ? NbUI.MarkerBand(DayTop, DayBottom) : (DayTop, DayBottom);
        _rect.sizeDelta = new Vector2(Target.GetPreferredValues(Target.text).x + Padding, LineHeight * (bottom - top));
        _rect.anchoredPosition = new Vector2(_rect.anchoredPosition.x, -(LineTop + LineHeight * (top + bottom) / 2f));
    }
}
