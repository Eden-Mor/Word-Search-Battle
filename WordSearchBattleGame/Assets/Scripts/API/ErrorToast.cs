using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Built at runtime on its own canvas above every screen. Shows a short message, such as why the server refused us,
//on whatever screen we land on, then fades out. It never blocks clicks.
public class ErrorToast : MonoBehaviour
{
    private const float HoldSeconds = 4f;
    private const float FadeSeconds = 0.75f;

    private static ErrorToast _instance;

    private TextMeshProUGUI _text;
    private CanvasGroup _group;
    private float _shownAt;

    //The title is shown by the Notebook toast (phase 6); this toast shows the message alone.
    public static void Show(string message, string title = null)
    {
        if (_instance == null)
            _instance = Create();

        _instance.ShowMessage(message);
    }

    private static ErrorToast Create()
    {
        var root = new GameObject("ErrorToast", typeof(RectTransform));
        DontDestroyOnLoad(root);

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1001;

        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(root.transform, false);
        panel.anchorMin = new Vector2(0.5f, 0f);
        panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0, 60);
        panel.sizeDelta = new Vector2(900, 100);

        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var background = panel.gameObject.AddComponent<Image>();
        background.color = new Color(0.55f, 0.08f, 0.08f, 0.9f);
        background.raycastTarget = false;

        var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(panel, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(20, 10);
        text.rectTransform.offsetMax = new Vector2(-20, -10);
        text.fontSize = 44;
        text.fontSizeMax = 44;
        text.fontSizeMin = 20;
        text.enableAutoSizing = true;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;

        var toast = root.AddComponent<ErrorToast>();
        toast._text = text;
        toast._group = group;
        root.SetActive(false);
        return toast;
    }

    private void ShowMessage(string message)
    {
        _text.text = message;
        _group.alpha = 1f;
        _shownAt = Time.realtimeSinceStartup;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        var fadeTime = Time.realtimeSinceStartup - _shownAt - HoldSeconds;
        if (fadeTime <= 0f)
            return;

        _group.alpha = 1f - fadeTime / FadeSeconds;
        if (_group.alpha <= 0f)
            gameObject.SetActive(false);
    }
}
