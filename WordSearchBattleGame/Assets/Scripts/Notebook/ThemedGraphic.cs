using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Colours an Image, RawImage or TMP text with a theme role, and follows the paper when it changes.
[DisallowMultipleComponent]
[RequireComponent(typeof(Graphic))]
public class ThemedGraphic : MonoBehaviour
{
    [SerializeField] private Tok _token;
    [SerializeField, Range(0f, 1f)] private float _alpha = 1f;

    private Graphic _graphic;

    public Tok Token
    {
        get => _token;
        set
        {
            _token = value;
            Refresh();
        }
    }

    public float Alpha
    {
        get => _alpha;
        set
        {
            _alpha = value;
            Refresh();
        }
    }

    public static ThemedGraphic Apply(Graphic graphic, Tok token, float alpha = 1f)
    {
        if (!graphic.TryGetComponent<ThemedGraphic>(out var themed))
            themed = graphic is TMP_Text
                ? graphic.gameObject.AddComponent<ThemedText>()
                : graphic.gameObject.AddComponent<ThemedGraphic>();

        themed._graphic = graphic;
        themed._token = token;
        themed._alpha = alpha;
        themed.Refresh();
        return themed;
    }

    private void OnEnable()
    {
        NotebookTheme.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
        => NotebookTheme.Changed -= Refresh;

    public void Refresh()
    {
        if (_graphic == null)
            _graphic = GetComponent<Graphic>();

        var color = NotebookTheme.Get(_token);
        color.a *= _alpha;
        _graphic.color = color;
    }
}

//The same for TMP text. Kept as its own name so text roles read clearly in the hierarchy.
[RequireComponent(typeof(TMP_Text))]
public class ThemedText : ThemedGraphic
{
}

//Runs a callback now and whenever the paper changes, while its object is enabled.
//For things a single colour role cannot describe (board letters, marker strokes, the grid texture).
public class ThemeListener : MonoBehaviour
{
    private Action _refresh;

    public static ThemeListener Add(GameObject owner, Action refresh)
    {
        var listener = owner.AddComponent<ThemeListener>();
        listener._refresh = refresh;
        if (listener.isActiveAndEnabled)
            refresh();
        return listener;
    }

    private void OnEnable()
    {
        NotebookTheme.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
        => NotebookTheme.Changed -= Refresh;

    private void Refresh()
        => _refresh?.Invoke();
}
