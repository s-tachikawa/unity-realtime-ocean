using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// OceanTuner を OceanRoot に付けて保存する（ネム）
public static class SetupTuner
{
    public static void Setup()
    {
        var scenePath = "Assets/Ocean/Scenes/OceanCompare.unity";
        File.Copy(scenePath, @"D:\NemuWorkspace\outbox\unity_realtime_ocean\OceanCompare_backup_tuner.unity", true);
        EditorSceneManager.OpenScene(scenePath);
        var root = GameObject.Find("OceanRoot");
        var tuner = root.GetComponent<OceanTuner>();
        if (tuner == null) tuner = root.AddComponent<OceanTuner>();
        tuner.Apply();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\setup_tuner.log.txt",
            "tuner attached, rootY=" + root.transform.position.y);
    }
}
