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
        "GameCanvas/Landing/Title",
        "GameCanvas/Landing/FullScreen",
        "GameCanvas/Landing/Play",
        "GameCanvas/Landing/Settings",
        "GameCanvas/Server Select",
        "GameCanvas/FullScreenButton",
        "GameCanvas/Room Setup/ColorPickerMenu",
        "GameCanvas/Room Setup/Ready Button",
        "GameCanvas/Room Setup/Player List Container",
        "GameCanvas/Room Setup/Chat",
        "GameCanvas/Room Setup/GameSettings",
        "GameCanvas/Room Setup/RoomCode",
        "GameCanvas/Room Setup/Leave",
        "GameCanvas/Game/Word List",
        "GameCanvas/Game/Menu Items",
    };

    // Persistent listeners that call a screen that no longer exists, and what they call now.
    private static readonly (string from, string to)[] Renamed =
    {
        ("DisplayServerSelect", "DisplayLanding"),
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

        //Components whose scripts were deleted (MaintainSquare on the Word Grid: the board card sizes it now).
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            var removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            if (removed > 0)
            {
                Debug.Log($"NotebookSceneMigration: removed {removed} missing script(s) on {t.name}.");
                changed = true;
            }
        }

        changed |= FixPersistentCalls(scene);

        if (changed)
            EditorSceneManager.SaveScene(scene);
    }

    // Drops listeners whose target was removed above, and points renamed ones at their new method.
    private static bool FixPersistentCalls(UnityEngine.SceneManagement.Scene scene)
    {
        var changed = false;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null)
                continue;

            var serialized = new SerializedObject(behaviour);
            var lists = new System.Collections.Generic.List<SerializedProperty>();
            var it = serialized.GetIterator();
            while (it.Next(true))
                if (it.isArray && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls"))
                    lists.Add(it.Copy());

            foreach (var calls in lists)
            {
                for (var i = calls.arraySize - 1; i >= 0; i--)
                {
                    var call = calls.GetArrayElementAtIndex(i);
                    var method = call.FindPropertyRelative("m_MethodName");
                    if (call.FindPropertyRelative("m_Target").objectReferenceValue == null)
                    {
                        Debug.Log($"NotebookSceneMigration: dropped {behaviour.name}.{calls.propertyPath} -> {method.stringValue}.");
                        calls.DeleteArrayElementAtIndex(i);
                        continue;
                    }

                    foreach (var (from, to) in Renamed)
                        if (method.stringValue == from)
                        {
                            Debug.Log($"NotebookSceneMigration: {behaviour.name}.{calls.propertyPath} now calls {to}.");
                            method.stringValue = to;
                        }
                }
            }

            changed |= serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        return changed;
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
