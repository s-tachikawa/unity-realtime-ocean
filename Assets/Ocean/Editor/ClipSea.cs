using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// 海ポリゴンをビーチモデルの輪郭（XZ投影）で切り取り、波を高くする（ネム）
public static class ClipSea
{
    public static void Clip()
    {
        var log = new StringBuilder();
        // backup current scene file before touching it
        var scenePath = "Assets/Ocean/Scenes/OceanCompare.unity";
        var backup = @"D:\NemuWorkspace\outbox\unity_realtime_ocean\OceanCompare_backup_20261230.unity";
        File.Copy(scenePath, backup, true);
        log.AppendLine("backup " + backup);

        EditorSceneManager.OpenScene(scenePath);
        var common = GameObject.Find("Common");
        var beach = common.transform.Find("Beach");
        log.AppendLine("beach found=" + (beach != null));

        // collect XZ triangles of beach ground meshes (sand + pebbles)
        var tris = new List<Vector2[]>();
        var bounds = new Bounds();
        bool first = true;
        foreach (var mf in beach.GetComponentsInChildren<MeshFilter>())
        {
            var name = mf.gameObject.name;
            if (name != "Plane001" && name != "Object002") continue;
            var mesh = mf.sharedMesh;
            var verts = mesh.vertices;
            var idx = mesh.triangles;
            var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < idx.Length; i += 3)
            {
                var tri = new Vector2[3];
                for (int k = 0; k < 3; k++)
                {
                    var w = m.MultiplyPoint3x4(verts[idx[i + k]]);
                    tri[k] = new Vector2(w.x, w.z);
                    var p = new Vector3(w.x, 0f, w.z);
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
                tris.Add(tri);
            }
            log.AppendLine("ground mesh " + name + " tris=" + (idx.Length / 3));
        }
        log.AppendLine("beach bounds center=" + bounds.center + " size=" + bounds.size);

        // grid over bounds, keep triangles whose centre is inside the footprint
        float step = 1.0f;
        int nx = Mathf.CeilToInt(bounds.size.x / step);
        int nz = Mathf.CeilToInt(bounds.size.z / step);
        var vertsOut = new List<Vector3>();
        var idxOut = new List<int>();
        var vertMap = new Dictionary<long, int>();
        System.Func<int, int, int> vertAt = (ix, iz) =>
        {
            long key = ((long)ix << 32) | (uint)iz;
            if (vertMap.TryGetValue(key, out var vi)) return vi;
            float x = bounds.min.x + ix * step;
            float z = bounds.min.z + iz * step;
            vertsOut.Add(new Vector3(x, 0f, z));
            vi = vertsOut.Count - 1;
            vertMap[key] = vi;
            return vi;
        };
        int kept = 0;
        for (int iz = 0; iz < nz; iz++)
        for (int ix = 0; ix < nx; ix++)
        {
            var c = new Vector2(bounds.min.x + (ix + 0.5f) * step, bounds.min.z + (iz + 0.5f) * step);
            if (!InsideFootprint(c, tris)) continue;
            int a = vertAt(ix, iz), b = vertAt(ix + 1, iz), d = vertAt(ix, iz + 1), e = vertAt(ix + 1, iz + 1);
            idxOut.Add(a); idxOut.Add(d); idxOut.Add(b);
            idxOut.Add(b); idxOut.Add(d); idxOut.Add(e);
            kept++;
        }
        log.AppendLine("grid " + nx + "x" + nz + " keptCells=" + kept + " verts=" + vertsOut.Count);

        var seaMesh = new Mesh { name = "CustomSeaClipped" };
        seaMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        seaMesh.SetVertices(vertsOut);
        seaMesh.SetTriangles(idxOut, 0);
        seaMesh.RecalculateNormals();
        seaMesh.RecalculateBounds();
        Directory.CreateDirectory("Assets/Ocean/Meshes");
        var meshPath = "Assets/Ocean/Meshes/CustomSeaClipped.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(seaMesh, meshPath);

        var root = GameObject.Find("OceanRoot");
        var custom = root.transform.Find("Custom_Water");
        custom.position = Vector3.zero;
        custom.rotation = Quaternion.identity;
        custom.localScale = Vector3.one;
        custom.GetComponent<MeshFilter>().sharedMesh = seaMesh;
        var farSea = custom.Find("FarSea");
        if (farSea != null) farSea.gameObject.SetActive(false);
        var farSeabed = common.transform.Find("FarSeabed");
        if (farSeabed != null) farSeabed.gameObject.SetActive(false);

        // HDRP water: try custom mesh geometry so both modes share the clipped shape
        var hdrp = root.transform.Find("HDRP_Water");
        var water = hdrp.GetComponent<WaterSurface>();
        hdrp.position = new Vector3(bounds.center.x, 0f, bounds.center.z);
        var gt = typeof(WaterSurface).GetField("geometryType");
        gt.SetValue(water, System.Enum.Parse(gt.FieldType, "Custom"));
        bool meshSet = false;
        foreach (var f in typeof(WaterSurface).GetFields())
            if (f.FieldType == typeof(Mesh)) { f.SetValue(water, seaMesh); meshSet = true; log.AppendLine("hdrp mesh field " + f.Name); }
        foreach (var p in typeof(WaterSurface).GetProperties())
            if (p.PropertyType == typeof(Mesh) && p.CanWrite) { p.SetValue(water, seaMesh); meshSet = true; log.AppendLine("hdrp mesh prop " + p.Name); }
        log.AppendLine("hdrp custom mesh set=" + meshSet);
        // higher waves on HDRP side
        SetFloat(water, "distantWindSpeed", 30f, log);
        SetFloat(water, "simulationFoamAmount", 0.25f, log);

        // higher waves on custom side: amplitude multiplier 1 -> 2.2
        foreach (var matName in new[] { "OceanCustom", "OceanCustomFar" })
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Ocean/Materials/" + matName + ".mat");
            if (mat == null) continue;
            var g = mat.GetVector("_WaveGlobal");
            g.x = 2.2f;
            mat.SetVector("_WaveGlobal", g);
            EditorUtility.SetDirty(mat);
            log.AppendLine(matName + " _WaveGlobal=" + g);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\clip_sea.log.txt", log.ToString());
    }

    static void SetFloat(object obj, string name, float value, StringBuilder log)
    {
        var t = obj.GetType();
        var f = t.GetField(name);
        if (f != null && f.FieldType == typeof(float)) { f.SetValue(obj, value); log.AppendLine(name + "=" + value); return; }
        var p = t.GetProperty(name);
        if (p != null && p.CanWrite && p.PropertyType == typeof(float)) { p.SetValue(obj, value); log.AppendLine(name + "=" + value); return; }
        log.AppendLine(name + " NOT FOUND");
    }

    static bool InsideFootprint(Vector2 p, List<Vector2[]> tris)
    {
        foreach (var t in tris)
        {
            if (p.x < Mathf.Min(t[0].x, Mathf.Min(t[1].x, t[2].x)) || p.x > Mathf.Max(t[0].x, Mathf.Max(t[1].x, t[2].x))) continue;
            if (p.y < Mathf.Min(t[0].y, Mathf.Min(t[1].y, t[2].y)) || p.y > Mathf.Max(t[0].y, Mathf.Max(t[1].y, t[2].y))) continue;
            float d = (t[1].y - t[2].y) * (t[0].x - t[2].x) + (t[2].x - t[1].x) * (t[0].y - t[2].y);
            if (Mathf.Abs(d) < 1e-9f) continue;
            float a = ((t[1].y - t[2].y) * (p.x - t[2].x) + (t[2].x - t[1].x) * (p.y - t[2].y)) / d;
            float b = ((t[2].y - t[0].y) * (p.x - t[2].x) + (t[0].x - t[2].x) * (p.y - t[2].y)) / d;
            float c = 1f - a - b;
            if (a >= 0f && b >= 0f && c >= 0f) return true;
        }
        return false;
    }
}
