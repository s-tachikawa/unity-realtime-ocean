using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// OceanGridMesh の上書きを止め、切り取りメッシュを戻し、Tuner値を再適用する（ネム）
public static class FixCustomSea2
{
    public static void Fix()
    {
        var scenePath = "Assets/Ocean/Scenes/OceanCompare.unity";
        File.Copy(scenePath, @"D:\NemuWorkspace\outbox\unity_realtime_ocean\OceanCompare_backup_sea2.unity", true);
        EditorSceneManager.OpenScene(scenePath);
        var root = GameObject.Find("OceanRoot");
        var custom = root.transform.Find("Custom_Water");
        var grid = custom.GetComponent("OceanGridMesh");
        if (grid != null) Object.DestroyImmediate(grid);
        var seaMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Ocean/Meshes/CustomSeaClipped.asset");
        custom.GetComponent<MeshFilter>().sharedMesh = seaMesh;
        var tuner = root.GetComponent<OceanTuner>();
        if (tuner != null) if (tuner.refractionStrength <= 0f) tuner.refractionStrength = 1f;
            if (tuner.absorbStrength < 1f) tuner.absorbStrength = 10f;
            tuner.Apply();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\fix_custom_sea2.log.txt",
            "gridRemoved=" + (grid != null) + " mesh=" + (seaMesh != null) +
            " waveWidth=" + (tuner != null ? tuner.waveWidth.ToString() : "null"));
    }
}
