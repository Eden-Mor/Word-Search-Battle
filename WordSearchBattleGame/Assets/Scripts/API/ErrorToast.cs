using TMPro;
using UnityEngine;
using UnityEngine.UI;

//What the server refused (board NotebookStates): a pink sticky note with a title, the message and "Got it",
//on its own canvas above every screen, so it shows on whatever screen we land on. It stays until dismissed,
//and only the note itself takes clicks.
public class ErrorToast : MonoBehaviour
{
    private const float Width = 380f;

    private static ErrorToast _instance;

    private TextMeshProUGUI _title;
    private TextMeshProUGUI _message;

    public static void Show(string message, string title = null)
    {
        if (_instance == null)
            _instance = Create();

        _instance._title.text = string.IsNullOrWhiteSpace(title) ? "Something went wrong" : title;
        _instance._message.text = message;
        _instance.gameObject.SetActive(true);
    }

    private static ErrorToast Create()
    {
        var canvas = NotebookUI.CreateOverlayCanvas("ErrorToast", 1001);
        var page = NbUI.Page(canvas.transform, "Page");

        //Right of centre, where the board puts it; it grows downwards with the message.
        var sticky = NbUI.Sticky(page, "Note", Tok.ErrorSticky, 1.5f);
        sticky.anchorMin = sticky.anchorMax = new Vector2(0f, 1f);
        sticky.pivot = new Vector2(0.5f, 1f);
        sticky.anchoredPosition = new Vector2(NbUI.PageWidth - 56f - Width / 2f, -170f);
        sticky.sizeDelta = new Vector2(Width, 200f);
        foreach (Transform child in sticky)
            child.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var column = NbUI.Column(sticky, 6f);
        column.padding = new RectOffset(24, 24, 22, 24);
        sticky.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        //The note takes clicks, so nothing under it is pressed by mistake.
        var hit = sticky.gameObject.AddComponent<Image>();
        hit.color = Color.clear;

        var tape = NbUI.Tape(sticky);
        tape.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        tape.rectTransform.anchorMin = tape.rectTransform.anchorMax = new Vector2(0.4f, 1f);
        tape.rectTransform.pivot = new Vector2(0f, 0.5f);
        tape.rectTransform.sizeDelta = new Vector2(90f, 26f);
        tape.rectTransform.anchoredPosition = new Vector2(0f, 1f);
        tape.rectTransform.Rotate(4f);

        var toast = canvas.gameObject.AddComponent<ErrorToast>();
        toast._title = NbUI.Text(sticky, "", NbFont.HandBold, 28f, NbUI.OnMarker, TextAlignmentOptions.TopLeft, "Title");
        toast._title.enableWordWrapping = true;
        toast._message = NbUI.Text(sticky, "", NbFont.Hand, 20f, NbUI.OnMarker, TextAlignmentOptions.TopLeft, "Message");
        toast._message.enableWordWrapping = true;
        toast._message.lineSpacing = 8f;

        var buttonRow = NbUI.Rect("Buttons", sticky).Layout(preferredHeight: 52f);
        NbUI.Button(buttonRow, "Got it", NbButtonStyle.OnSticky, 18f, radius: 10f)
            .OnClick(() => toast.gameObject.SetActive(false))
            .Rect.Place(0f, 8f, 96f, 44f);

        canvas.gameObject.SetActive(false);
        return toast;
    }
}
