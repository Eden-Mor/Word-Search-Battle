using WordSearchBattleShared.API;
using Assets.Scripts.API;
using Assets.Scripts.GameData;
using UnityEngine;
using UnityEngine.UI;

//Builds the Notebook screens into the scene's canvas states when the scene loads. The scene keeps the managers
//and the board's logic objects; everything the player sees is built here, in code.
public static class NotebookUI
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Build()
    {
        if (!CanvasStateController.Exists())
            return;

        var states = CanvasStateController.Instance();
        var canvas = states.landing.GetComponentInParent<Canvas>();
        if (canvas == null || canvas.GetComponentInChildren<PaperBackground>(true) != null)
            return;

        //Lay out at the boards' size, and keep the whole page on screen whatever the window's shape.
        if (canvas.TryGetComponent<CanvasScaler>(out var scaler))
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(NbUI.PageWidth, NbUI.PageHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        //TMP's shaders do not convert gamma vertex colours themselves, so let the canvas convert every colour
        //(otherwise text comes out lighter than the boards' ink in this linear colour space project).
        canvas.vertexColorAlwaysGammaSpace = false;

        PaperBackground.Create(canvas.transform);
        SettingsScreen.Create(states.gameSettings.transform);

        var client = Object.FindObjectOfType<GameClient>(true);
        var data = Object.FindObjectOfType<GameDataObject>(true);
        var api = Object.FindObjectOfType<GameApiService>(true);
        HomeScreen.Create(states.landing.transform, client, data, api);
        LobbyScreen.Create(states.roomSetup.transform, client, data);
        BattleScreen.Create(states.game.transform, client, data);
        ResultsScreen.Create(states.game.transform, client, data);
    }

    //Overlay canvases (toast, reconnect banner) are scaled the same way.
    public static Canvas CreateOverlayCanvas(string name, int sortingOrder)
    {
        var root = new GameObject(name, typeof(RectTransform));
        Object.DontDestroyOnLoad(root);

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        canvas.vertexColorAlwaysGammaSpace = false;

        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(NbUI.PageWidth, NbUI.PageHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        root.AddComponent<GraphicRaycaster>();
        return canvas;
    }
}
