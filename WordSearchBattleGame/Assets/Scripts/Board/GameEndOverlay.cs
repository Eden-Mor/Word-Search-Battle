using System.Collections;
using TMPro;
using UnityEngine;

//Built at runtime on top of the Game canvas. Shows the 3-2-1 countdown before the game ends.
public class GameEndOverlay : MonoBehaviour
{
    private TextMeshProUGUI _countdownText;
    private Coroutine _countdown;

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

    public void Hide()
    {
        StopCountdown();
        gameObject.SetActive(false);
    }

    private void Show()
    {
        StopCountdown();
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
