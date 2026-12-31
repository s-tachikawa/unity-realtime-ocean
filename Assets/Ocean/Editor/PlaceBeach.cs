using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// oceanwater.FBX をビーチとして配置する（ネム）
public static class PlaceBeach
{
    static StringBuilder Log;
    const string ScenePath = "Assets/Ocean/Scenes/OceanCompare.unity";
    const string FbxPath = "Assets/Ocean/LocalAssets/ocean_water/oceanwater.FBX";

    public static void Place()
    {
        Log = new StringBuilder();
        try { PlaceInner(); }
        catch (System.Exception e) { Log.AppendLine("EXC " + e); Debug.LogError(e); }
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\place_beach.log.txt", Log.ToString());
        Debug.Log("[PlaceBeach] done");
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        return b;
    }

    static void PlaceInner()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var common = GameObject.Find("Common");
        var old = common.transform.Find("Beach");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        Log.AppendLine("prefab=" + (prefab != null ? prefab.name : "null"));
        var beach = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        beach.name = "Beach";
        beach.transform.SetParent(common.transform, false);
        PrefabUtility.UnpackPrefabInstance(beach, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        foreach (var t in beach.GetComponentsInChildren<Transform>(true))
        {
            var r = t.GetComponent<Renderer>();
            string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "-";
            string bounds = r != null ? r.bounds.size.ToString("F2") + "@" + r.bounds.center.ToString("F2") : "-";
            Log.AppendLine("child " + t.name + " pos=" + t.position.ToString("F2") + " scale=" + t.lossyScale.ToString("F2") + " bounds=" + bounds + " mat=" + mat);
        }
        var b0 = WorldBounds(beach);
        Log.AppendLine("total bounds size=" + b0.size.ToString("F2") + " center=" + b0.center.ToString("F2"));

        // hide the FBX's own water plane (our sea replaces it)
        foreach (var t in beach.GetComponentsInChildren<Transform>(true))
            if (t.name == "Plane002") t.gameObject.SetActive(false);

        // assign textures manually: FBX material nodes are not wired to base color
        Material MakeMat(string name, string basePath, string normalPath, Color tint, float smoothness)
        {
            var path = "Assets/Ocean/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("HDRP/Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            if (basePath != null)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                Log.AppendLine(name + " base=" + (tex != null ? tex.name : "null"));
                m.SetTexture("_BaseColorMap", tex);
            }
            if (normalPath != null)
            {
                var ntex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (ntex != null) { m.SetTexture("_NormalMap", ntex); m.EnableKeyword("_NORMALMAP"); }
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }
        var sandMat = MakeMat("BeachSand", "Assets/Ocean/LocalAssets/ocean_water/MAPS/aerial_beach_02_diff_4k.jpg", null, Color.white, 0.15f);
        var pebbleMat = MakeMat("BeachPebbles", "Assets/Ocean/LocalAssets/ocean_water/MAPS/Pebbles02_4K_BaseColor.png", "Assets/Ocean/LocalAssets/ocean_water/MAPS/Pebbles02_4K_Normal.png", Color.white, 0.3f);
        var stoneMat = MakeMat("BeachStone", "Assets/Ocean/LocalAssets/beach_rock/textures/vdymaajqx_8K_Albedo.jpg", "Assets/Ocean/LocalAssets/beach_rock/textures/vdymaajqx_8K_Normal_LOD0.jpg", new Color(0.8f,0.85f,0.8f), 0.25f);
        foreach (var r in beach.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            if (n == "Plane001") r.sharedMaterial = sandMat;
            else if (n == "Object002") r.sharedMaterial = pebbleMat;
            else if (n != "Plane002") r.sharedMaterial = stoneMat;
        }

        // rotate so the long axis runs along the shoreline (x), scale x15
        beach.transform.rotation = Quaternion.Euler(0, 0, 0);
        beach.transform.localScale = Vector3.one * 100f;
        var b1 = WorldBounds(beach);
        Log.AppendLine("scaled size=" + b1.size.ToString("F2") + " center=" + b1.center.ToString("F2"));
        var sand = beach.transform.Find("Plane001").GetComponent<Renderer>();
        Log.AppendLine("sand bounds size=" + sand.bounds.size.ToString("F2") + " center=" + sand.bounds.center.ToString("F2") + " max=" + sand.bounds.max.ToString("F2"));
        beach.transform.position += new Vector3(20f - b1.center.x, 0.6f - sand.bounds.max.y, -120f - b1.center.z);
        var b2 = WorldBounds(beach);
        Log.AppendLine("placed bounds size=" + b2.size.ToString("F2") + " center=" + b2.center.ToString("F2") + " min=" + b2.min.ToString("F2") + " max=" + b2.max.ToString("F2"));

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Log.AppendLine("saved");
    }
}
