using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Built at runtime on its own canvas above every screen. Shown while we try to rejoin the room after losing the connection.
//It never blocks clicks, so the Leave button still works.
public class ReconnectBanner : MonoBehaviour
{
    private TextMeshProUGUI _text;
    private float _deadline;
    private int _secondsShown = -1;

    public static ReconnectBanner Create()
    {
        var root = new GameObject("ReconnectBanner", typeof(RectTransform));

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(root.transform, false);
        panel.anchorMin = new Vector2(0.5f, 1f);
        panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0, -20);
        panel.sizeDelta = new Vector2(900, 100);

        var background = panel.gameObject.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.8f);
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

        var banner = root.AddComponent<ReconnectBanner>();
        banner._text = text;
        banner.Hide();
        return banner;
    }

    //Counts down to deadline (in Time.realtimeSinceStartup).
    public void Show(float deadline)
    {
        _deadline = deadline;
        _secondsShown = -1;
        gameObject.SetActive(true);
        UpdateText();
    }

    public void Hide()
        => gameObject.SetActive(false);

    private void Update()
        => UpdateText();

    private void UpdateText()
    {
        var seconds = Mathf.Max(0, Mathf.CeilToInt(_deadline - Time.realtimeSinceStartup));
        if (seconds == _secondsShown)
            return;

        _secondsShown = seconds;
        _text.text = $"Connection lost. Reconnecting... {seconds}s";
    }
}
