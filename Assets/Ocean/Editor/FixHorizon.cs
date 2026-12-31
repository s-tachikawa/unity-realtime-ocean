using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// 水平線の暗い帯と深度フェードの境目を直す（ネム）
public static class FixHorizon
{
    static StringBuilder Log;
    const string ScenePath = "Assets/Ocean/Scenes/OceanCompare.unity";

    public static void Fix()
    {
        Log = new StringBuilder();
        try { FixInner(); }
        catch (System.Exception e) { Log.AppendLine("EXC " + e); Debug.LogError(e); }
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\fix_horizon.log.txt", Log.ToString());
        Debug.Log("[FixHorizon] done");
    }

    static Mesh RingMesh(float inner, float outer, int segments)
    {
        float[] radii = { inner, 160f, 320f, 700f, outer };
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int r = 0; r < radii.Length; r++)
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radii[r], 0, Mathf.Sin(a) * radii[r]));
                uvs.Add(new Vector2(Mathf.Cos(a) * radii[r] * 0.01f, Mathf.Sin(a) * radii[r] * 0.01f));
            }
        int ring = segments + 1;
        for (int r = 0; r < radii.Length - 1; r++)
            for (int i = 0; i < segments; i++)
            {
                int a = r * ring + i, b = a + 1, c = a + ring, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        var mesh = new Mesh { name = "FarSeaRing" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void FixInner()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var common = GameObject.Find("Common");
        var root = GameObject.Find("OceanRoot");

        // seabed far extension: big dark disc under everything
        var seabed = common.transform.Find("Seabed");
        Log.AppendLine("seabed scale=" + seabed.localScale + " pos=" + seabed.position);
        var far = common.transform.Find("FarSeabed");
        if (far != null) Object.DestroyImmediate(far.gameObject);
        var farGo = new GameObject("FarSeabed");
        farGo.transform.SetParent(common.transform, false);
        farGo.transform.position = new Vector3(0, -9f, 0);
        var mf = farGo.AddComponent<MeshFilter>();
        mf.sharedMesh = RingMesh(0f, 3000f, 48);
        var mr = farGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = seabed.GetComponent<MeshRenderer>().sharedMaterial;

        // HDRP water: infinite geometry if available
        var hdrp = root.transform.Find("HDRP_Water").gameObject;
        var water = hdrp.GetComponent<WaterSurface>();
        Log.AppendLine("water geometryType=" + water.geometryType + " repetition=" + water.repetitionSize);
        try
        {
            var gtProp = typeof(WaterSurface).GetField("geometryType");
            Log.AppendLine("geometry enum=" + gtProp.FieldType.FullName + " names=" + string.Join(",", System.Enum.GetNames(gtProp.FieldType)));
            gtProp.SetValue(water, System.Enum.Parse(gtProp.FieldType, "Infinite"));
            Log.AppendLine("water geometryType now=" + water.geometryType);
        }
        catch (System.Exception e) { Log.AppendLine("infinite fail " + e.Message); }

        // custom far sea ring with same material
        var custom = root.transform.Find("Custom_Water").gameObject;
        var customMat = custom.GetComponent<MeshRenderer>().sharedMaterial;
        var oldRing = custom.transform.Find("FarSea");
        if (oldRing != null) Object.DestroyImmediate(oldRing.gameObject);
        var ringGo = new GameObject("FarSea");
        ringGo.transform.SetParent(custom.transform, false);
        ringGo.transform.position = new Vector3(0, -0.01f, 0);
        ringGo.AddComponent<MeshFilter>().sharedMesh = RingMesh(96f, 3000f, 72);
        var farMat = new Material(customMat) { name = "OceanCustomFar" };
        if (farMat.HasProperty("_DepthParams")) farMat.SetVector("_DepthParams", new Vector4(9f, 1f, 1f, 0.93f));
        var existingFar = AssetDatabase.LoadAssetAtPath<Material>("Assets/Ocean/Materials/OceanCustomFar.mat");
        if (existingFar != null) { EditorUtility.CopySerialized(farMat, existingFar); farMat = existingFar; }
        else AssetDatabase.CreateAsset(farMat, "Assets/Ocean/Materials/OceanCustomFar.mat");
        ringGo.AddComponent<MeshRenderer>().sharedMaterial = farMat;
        Log.AppendLine("far sea ring added mat=" + customMat.name);

        // depth fade softer + seabed tint darker
        if (customMat.HasProperty("_DepthParams"))
        {
            var dp = customMat.GetVector("_DepthParams");
            Log.AppendLine("depthParams before=" + dp);
            customMat.SetVector("_DepthParams", new Vector4(9f, 0.35f, 0.97f, 0.93f));
            EditorUtility.SetDirty(customMat);
        }
        var seabedMat = seabed.GetComponent<MeshRenderer>().sharedMaterial;
        if (seabedMat.HasProperty("_BaseColor"))
        {
            seabedMat.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.58f));
            EditorUtility.SetDirty(seabedMat);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Log.AppendLine("saved");
    }
}
