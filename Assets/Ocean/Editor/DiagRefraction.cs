using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// 屈折まわりの診断と設定（ネム）
public static class DiagRefraction
{
    public static void Diag()
    {
        var log = new StringBuilder();
        var graphText = File.ReadAllText("Assets/Ocean/Shaders/OceanCustom.shadergraph");
        log.AppendLine("graph contains Thickness=" + graphText.Contains("Thickness"));
        log.AppendLine("graph contains Refraction=" + graphText.Contains("Refraction"));
        foreach (var line in graphText.Split('\n'))
            if (line.Contains("Refraction") || line.Contains("Thickness"))
                log.AppendLine("  " + line.Trim());

        foreach (var matName in new[] { "OceanCustom", "OceanCustomFar" })
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Ocean/Materials/" + matName + ".mat");
            if (mat == null) { log.AppendLine(matName + " null"); continue; }
            log.AppendLine(matName + " shader=" + mat.shader.name);
            int count = ShaderUtil.GetPropertyCount(mat.shader);
            for (int i = 0; i < count; i++)
            {
                var name = ShaderUtil.GetPropertyName(mat.shader, i);
                var type = ShaderUtil.GetPropertyType(mat.shader, i);
                if (name.ToLower().Contains("refract") || name.ToLower().Contains("thick") ||
                    name.ToLower().Contains("transmiss") || name.ToLower().Contains("ior") || name.Contains("Refract") || name.Contains("Caustic") || name.Contains("Absorb") || name.Contains("Tune"))
                {
                    string val = type == ShaderUtil.ShaderPropertyType.Float || type == ShaderUtil.ShaderPropertyType.Range
                        ? mat.GetFloat(name).ToString() : type.ToString();
                    log.AppendLine("  prop " + name + " = " + val);
                }
            }
            log.AppendLine("  keywords=" + string.Join(",", mat.shaderKeywords));
            // known HDRP refraction props
            foreach (var kv in new[] { ("_RefractionIndex", 1.33f), ("_Thickness", 2f),
                                       ("_RefractionWeight", 1f), ("_TransmissionWeight", 1f), ("_RefractionModel", 3f) })
            {
                if (mat.HasProperty(kv.Item1)) { mat.SetFloat(kv.Item1, kv.Item2); log.AppendLine("  set " + kv.Item1 + "=" + kv.Item2); }
            }
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\diag_refraction.log.txt", log.ToString());
    }
}
