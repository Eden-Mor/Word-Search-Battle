using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum NbButtonStyle
{
    Primary,   //yellow marker fill, offset shadow ("Start a new room", "New page, same friends")
    Ready,     //green marker fill, offset shadow ("I'm ready!")
    Secondary, //card fill, border, ink text ("Join", "Leave", "Back")
    OnSticky,  //white fill and dark border on both papers (buttons on sticky notes)
}

//A Notebook button: a rounded body with a 2 px border, optionally over a hard offset shadow.
//Pressing pushes the body towards its shadow. Disabled buttons fade.
public class NbButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
{
    public static readonly Color Yellow = NbUI.Hex("#FDE047");
    public static readonly Color Green = NbUI.Hex("#86EFAC");

    public Button Button { get; private set; }
    public TextMeshProUGUI Label { get; private set; }
    public Image Fill { get; private set; }
    public Image Icon { get; private set; }

    private RectTransform _body;
    private Vector2 _pressOffset;
    private CanvasGroup _group;
    private bool _down;
    private bool _over;

    public bool Interactable
    {
        get => Button.interactable;
        set
        {
            Button.interactable = value;
            _group.alpha = value ? 1f : 0.45f;
            UpdateBody();
        }
    }

    public NbButton OnClick(Action action)
    {
        Button.onClick.AddListener(() => action());
        return this;
    }

    public RectTransform Rect => (RectTransform)transform;

    public static NbButton Create(Transform parent, string name, string label, NbButtonStyle style, float fontSize, float radius, Vector2? shadow)
    {
        var offset = shadow ?? (style is NbButtonStyle.Primary or NbButtonStyle.Ready ? new Vector2(4f, 5f) : Vector2.zero);
        var button = Build(parent, name, radius, offset, style);

        var labelColor = style == NbButtonStyle.Secondary ? (Color?)null : NbUI.OnMarker;
        var text = labelColor == null
            ? NbUI.Text(button._body, label, NbFont.HandBold, fontSize, Tok.Ink, TextAlignmentOptions.Center, "Label")
            : NbUI.Text(button._body, label, NbFont.HandBold, fontSize, labelColor.Value, TextAlignmentOptions.Center, "Label");
        text.rectTransform.Stretch(6f, 0f, 6f, 0f);
        text.alignment = TextAlignmentOptions.Center;
        text.ShrinkToFit(fontSize * 0.6f);
        button.Label = text;
        return button;
    }

    public static NbButton CreateIcon(Transform parent, string name, Sprite icon, float diameter, bool onSticky)
    {
        var button = Build(parent, name, diameter / 2f, Vector2.zero, onSticky ? NbButtonStyle.OnSticky : NbButtonStyle.Secondary, circle: true, transparent: onSticky);
        button.Rect.sizeDelta = new Vector2(diameter, diameter);

        var image = onSticky
            ? NbUI.Image(button._body, "Icon", icon, NbUI.OnMarker)
            : NbUI.Image(button._body, "Icon", icon, Tok.Ink);
        image.rectTransform.sizeDelta = new Vector2(20f, 20f);
        button.Icon = image;
        return button;
    }

    //Prepends a drawn left arrow to the label ("← Back"), since Kalam has no arrow glyph.
    public NbButton WithBackArrow()
    {
        var arrow = Label.color == NbUI.OnMarker
            ? NbUI.Image(_body, "Arrow", NbSprites.ArrowLeft(), NbUI.OnMarker)
            : NbUI.Image(_body, "Arrow", NbSprites.ArrowLeft(), Tok.Ink);
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        arrow.rectTransform.sizeDelta = new Vector2(18f, 18f);
        arrow.rectTransform.anchoredPosition = new Vector2(16f + 9f, 0f);
        Label.rectTransform.Stretch(16f + 18f + 6f, 0f, 14f, 0f);
        return this;
    }

    private static NbButton Build(Transform parent, string name, float radius, Vector2 shadowOffset, NbButtonStyle style, bool circle = false, bool transparent = false)
    {
        var root = NbUI.Rect(name, parent);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        var shape = circle ? NbSprites.Circle(radius * 2f) : NbSprites.Rounded(radius);
        var outline = circle ? NbSprites.CircleOutline(radius * 2f, 2f) : NbSprites.RoundedOutline(radius, 2f);

        if (shadowOffset != Vector2.zero)
            NbUI.Image(root, "Shadow", shape, Tok.Shadow).rectTransform.Stretch(shadowOffset.x, shadowOffset.y, -shadowOffset.x, -shadowOffset.y);

        var body = NbUI.Rect("Body", root).Stretch();

        Image fill = null;
        if (!transparent)
        {
            fill = style switch
            {
                NbButtonStyle.Primary => NbUI.Image(body, "Fill", shape, Yellow),
                NbButtonStyle.Ready => NbUI.Image(body, "Fill", shape, Green),
                NbButtonStyle.OnSticky => NbUI.Image(body, "Fill", shape, NbUI.White),
                _ => NbUI.Image(body, "Fill", shape, Tok.Card),
            };
            fill.rectTransform.Stretch();
        }

        var border = style == NbButtonStyle.OnSticky
            ? NbUI.Image(body, "Border", outline, NbUI.OnMarker)
            : NbUI.Image(body, "Border", outline, Tok.Border);
        border.rectTransform.Stretch();

        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;

        var nb = root.gameObject.AddComponent<NbButton>();
        nb.Button = button;
        nb.Fill = fill;
        nb._body = body;
        nb._pressOffset = shadowOffset == Vector2.zero ? new Vector2(1f, 1.5f) : shadowOffset * 0.6f;
        nb._group = root.gameObject.AddComponent<CanvasGroup>();
        return nb;
    }

    private void OnDisable()
    {
        _down = false;
        _over = false;
        UpdateBody();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _down = true;
        UpdateBody();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _down = false;
        UpdateBody();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _over = true;
        UpdateBody();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _over = false;
        UpdateBody();
    }

    private void UpdateBody()
    {
        if (_body == null)
            return;

        var active = Button != null && Button.interactable;
        var offset = active && _down && _over ? _pressOffset : active && _over ? _pressOffset * 0.25f : Vector2.zero;
        _body.anchoredPosition = new Vector2(offset.x, -offset.y);
    }
}

//A hand-drawn checkbox with a label. Ticked boxes are filled with yellow marker.
public class NbCheckbox : MonoBehaviour
{
    public Toggle Toggle { get; private set; }
    public TextMeshProUGUI Label { get; private set; }

    private Image _fill;
    private Image _tick;

    public bool IsOn
    {
        get => Toggle.isOn;
        set
        {
            Toggle.SetIsOnWithoutNotify(value);
            Refresh();
        }
    }

    public NbCheckbox OnChanged(Action<bool> action)
    {
        Toggle.onValueChanged.AddListener(on => action(on));
        return this;
    }

    public static NbCheckbox Create(Transform parent, string name, string label, float box, float fontSize)
    {
        var root = NbUI.Rect(name, parent);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        var boxRect = NbUI.Rect("Box", root);
        boxRect.anchorMin = boxRect.anchorMax = new Vector2(0f, 0.5f);
        boxRect.pivot = new Vector2(0f, 0.5f);
        boxRect.sizeDelta = new Vector2(box, box);
        boxRect.anchoredPosition = Vector2.zero;

        var radius = Mathf.Max(3f, box / 5f);
        var fill = NbUI.Image(boxRect, "Fill", NbSprites.Rounded(radius), NbUI.White);
        fill.rectTransform.Stretch();
        NbUI.Image(boxRect, "Border", NbSprites.RoundedOutline(radius, 2f), Tok.Border).rectTransform.Stretch();
        var tick = NbUI.Image(boxRect, "Tick", NbSprites.Check(), NbUI.OnMarker);
        tick.rectTransform.Stretch(box * 0.12f, box * 0.12f, box * 0.12f, box * 0.12f);

        var text = NbUI.Text(root, label, NbFont.Hand, fontSize, Tok.Ink, TextAlignmentOptions.MidlineLeft, "Label");
        text.rectTransform.Stretch(box + box * 0.55f, 0f, 0f, 0f);

        var toggle = root.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = hit;
        toggle.transition = Selectable.Transition.None;
        toggle.graphic = null;

        var checkbox = root.gameObject.AddComponent<NbCheckbox>();
        checkbox.Toggle = toggle;
        checkbox.Label = text;
        checkbox._fill = fill;
        checkbox._tick = tick;
        toggle.onValueChanged.AddListener(_ => checkbox.Refresh());
        ThemeListener.Add(root.gameObject, checkbox.Refresh);
        return checkbox;
    }

    public void Refresh()
    {
        if (Toggle == null)
            return;

        var on = Toggle.isOn;
        _tick.enabled = on;
        _fill.color = on ? NbButton.Yellow : NotebookTheme.Get(Tok.Card);
    }
}
