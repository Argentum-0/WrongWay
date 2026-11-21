using UnityEngine;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;
public static class FixFinishInput
{
    public static string Apply()
    {
        var scene=EditorSceneManager.OpenScene("Assets/WrongWay/Scenes/StraightTrack.unity");
        var systems=Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        if(systems.Length!=1)throw new System.Exception("Expected exactly one EventSystem.");
        systems[0].transform.SetParent(null,true);systems[0].gameObject.SetActive(true);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        return "EventSystem restored to active scene root.";
    }
}
