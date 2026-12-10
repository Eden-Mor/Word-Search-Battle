using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Built at runtime on top of the Game canvas. Shows the 3-2-1 countdown before the game ends, then the results.
public class GameEndOverlay : MonoBehaviour
{
    private TextMeshProUGUI _countdownText;
    private Coroutine _countdown;

    private GameObject _resultsPanel;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _resultsText;

    public TextMeshProUGUI TitleText => _titleText;

    public static GameEndOverlay Create(Transform parent, TMP_FontAsset font)
    {
        var root = NewRect("GameEndOverlay", parent);
        Stretch(root);

        var overlay = root.gameObject.AddComponent<GameEndOverlay>();

        overlay._countdownText = NewText("Countdown", root, font, 300);
        Stretch(overlay._countdownText.rectTransform);
        overlay._countdownText.fontStyle = FontStyles.Bold;
        overlay._countdownText.outlineWidth = 0.2f;
        overlay._countdownText.outlineColor = Color.black;

        //A centered box, so the restart and leave buttons on the side stay clickable.
        var panel = NewRect("Results", root);
        panel.sizeDelta = new Vector2(800, 560);
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
        overlay._resultsPanel = panel.gameObject;

        overlay._titleText = NewText("Title", panel, font, 80);
        overlay._titleText.fontStyle = FontStyles.Bold;
        ShrinkToFit(overlay._titleText, 36);
        SetTopArea(overlay._titleText.rectTransform, top: 30, height: 120);

        overlay._resultsText = NewText("PlayerResults", panel, font, 44);
        overlay._resultsText.alignment = TextAlignmentOptions.Top;
        ShrinkToFit(overlay._resultsText, 20);
        SetTopArea(overlay._resultsText.rectTransform, top: 170, height: 360);

        overlay.Hide();
        return overlay;
    }

    public void ShowCountdown(int seconds)
    {
        Show();
        _countdownText.gameObject.SetActive(true);

        //Coroutines only run while the Game canvas is active.
        if (isActiveAndEnabled)
            _countdown = StartCoroutine(Countdown(seconds));
    }

    public void ShowResults(string resultsText)
    {
        Show();
        _resultsText.text = resultsText;
        _resultsPanel.SetActive(true);
    }

    public void Hide()
    {
        StopCountdown();
        _resultsPanel.SetActive(false);
        gameObject.SetActive(false);
    }

    private void Show()
    {
        StopCountdown();
        _resultsPanel.SetActive(false);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    private void StopCountdown()
    {
        if (_countdown != null)
            StopCoroutine(_countdown);

        _countdown = null;
        _countdownText.gameObject.SetActive(false);
    }

    private IEnumerator Countdown(int seconds)
    {
        for (var i = seconds; i > 0; i--)
        {
            _countdownText.text = i.ToString();
            SoundCues.PlayCountdownTick();

            //Each number pops in big and shrinks to its normal size.
            for (var t = 0f; t < 1f; t += Time.deltaTime)
            {
                _countdownText.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Mathf.Clamp01(t * 4f));
                yield return null;
            }
        }

        _countdownText.gameObject.SetActive(false);
        _countdown = null;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    //Stretch horizontally (with a margin) and sit at a fixed distance from the parent's top.
    private static void SetTopArea(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(1, 1);
        rect.pivot = new Vector2(0.5f, 1);
        rect.offsetMin = new Vector2(30, -top - height);
        rect.offsetMax = new Vector2(-30, -top);
    }

    //Long tie announcements or many players shrink the text instead of overflowing the box.
    private static void ShrinkToFit(TextMeshProUGUI text, float minFontSize)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = minFontSize;
        text.enableAutoSizing = true;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float fontSize)
    {
        var text = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;

        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false; //Players can still find duplicate words during the countdown.
        return text;
    }
}
