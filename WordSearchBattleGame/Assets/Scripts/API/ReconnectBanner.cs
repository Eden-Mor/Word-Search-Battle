using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Shown while we try to rejoin the room after losing the connection (board NotebookStates): a strip of tape pinned to
//the top of whatever screen is up, with the seconds left on our saved seat. It never takes clicks, so Leave still works.
public class ReconnectBanner : MonoBehaviour
{
    private TextMeshProUGUI _seconds;
    private float _deadline;
    private int _secondsShown = -1;

    public static ReconnectBanner Create()
    {
        var canvas = NotebookUI.CreateOverlayCanvas("ReconnectBanner", 1000);
        var page = NbUI.Page(canvas.transform, "Page");

        var strip = NbUI.Rect("Tape", page);
        strip.anchorMin = strip.anchorMax = new Vector2(0.5f, 1f);
        strip.pivot = new Vector2(0.5f, 1f);
        strip.anchoredPosition = new Vector2(0f, -20f);
        strip.Rotate(-1f);
        NbUI.Image(strip, "Fill", null, Tok.Tape).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        strip.GetChild(0).GetComponent<RectTransform>().Stretch();

        var row = NbUI.Row(strip, 16f);
        row.padding = new RectOffset(40, 40, 14, 14);
        var fitter = strip.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        NbUI.Image(strip, "Icon", NbSprites.Refresh(), Tok.TapeInk).Layout(26f, 26f);
        NbUI.Text(strip, "Lost the connection. Reconnecting…", NbFont.HandBold, 26f, Tok.TapeInk, TextAlignmentOptions.MidlineLeft, "Title");
        NbUI.Text(strip, "your seat is saved for", NbFont.Hand, 20f, Tok.TapeInk, TextAlignmentOptions.MidlineLeft, "Seat");

        var banner = canvas.gameObject.AddComponent<ReconnectBanner>();
        banner._seconds = NbUI.Text(strip, "0:30", NbFont.MonoBold, 20f, Tok.TapeInk, TextAlignmentOptions.MidlineLeft, "Seconds");

        foreach (var graphic in canvas.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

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
        _seconds.text = $"{seconds / 60}:{seconds % 60:00}";
    }
}
