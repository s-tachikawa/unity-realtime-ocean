using UnityEditor;
using UnityEngine;
public static class TuneSpecular
{
    public static void Tune()
    {
        foreach (var path in new[]{"Assets/Ocean/Materials/OceanCustom.mat","Assets/Ocean/Materials/OceanCustomFar.mat"})
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) continue;
            if (m.HasProperty("_DetailParams")) m.SetVector("_DetailParams", new Vector4(0.05f, 3.5f, 0.45f, 60f));
            if (m.HasProperty("_DepthParams")) { var d=m.GetVector("_DepthParams"); m.SetVector("_DepthParams", new Vector4(d.x,d.y,d.z,0.82f)); }
            if (m.HasProperty("_WaveGlobal")) { var w=m.GetVector("_WaveGlobal"); m.SetVector("_WaveGlobal", new Vector4(w.x,0.35f,w.z,w.w)); }
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
    }
}
