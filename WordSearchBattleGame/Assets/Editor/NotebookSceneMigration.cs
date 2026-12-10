using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-off: removes the pre-Notebook UI from GameScene (the Notebook screens are built in code, see NotebookUI)
// and makes the font assets. Safe to run again. Batchmode:
//
//   Unity.exe -batchmode -quit -projectPath <this project> -executeMethod NotebookSceneMigration.Run
public static class NotebookSceneMigration
{
    private const string ScenePath = "Assets/Scenes/GameScene.unity";

    // Old UI objects, by path from the scene root.
    private static readonly string[] Remove =
    {
        "GameCanvas/Game Settings/CloseSettings",
    };

    [MenuItem("Tools/Notebook/Migrate scene")]
    public static void Run()
    {
        NotebookFontAssets.Create();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var changed = false;

        foreach (var path in Remove)
        {
            var target = Find(scene, path);
            if (target == null)
                continue;

            Object.DestroyImmediate(target);
            Debug.Log($"NotebookSceneMigration: removed {path}.");
            changed = true;
        }

        if (changed)
            EditorSceneManager.SaveScene(scene);
    }

    private static GameObject Find(UnityEngine.SceneManagement.Scene scene, string path)
    {
        var parts = path.Split(new[] { '/' }, 2);
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != parts[0])
                continue;

            if (parts.Length == 1)
                return root;

            var child = root.transform.Find(parts[1]);
            if (child != null)
                return child.gameObject;
        }

        return null;
    }
}
