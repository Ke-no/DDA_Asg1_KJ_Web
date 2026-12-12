using System.Linq;
using UnityEditor;
using UnityEngine.SceneManagement;

// Editor-only: when a scene unloads in Play mode, drop any destroyed objects
// from the selection so the Inspector stops throwing MissingReferenceException
// while trying to draw components that no longer exist.
[InitializeOnLoad]
public static class ClearDestroyedSelection
{
    static ClearDestroyedSelection()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private static void OnSceneUnloaded(Scene scene)
    {
        var objects = Selection.objects;
        if (objects.Length == 0 || objects.All(o => o != null))
            return;

        Selection.objects = objects.Where(o => o != null).ToArray();
        ActiveEditorTracker.sharedTracker.ForceRebuild();
    }
}
