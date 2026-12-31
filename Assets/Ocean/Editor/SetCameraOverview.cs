using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class SetCameraOverview
{
    public static void Set()
    {
        EditorSceneManager.OpenScene("Assets/Ocean/Scenes/OceanCompare.unity");
        var cam = GameObject.Find("Main Camera");
        cam.transform.position = new Vector3(115f, 95f, -265f);
        cam.transform.LookAt(new Vector3(20f, 0f, -110f));
        var c = cam.GetComponent<Camera>();
        c.farClipPlane = 5000f;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Ocean/Scenes/OceanCompare.unity");
    }
}
