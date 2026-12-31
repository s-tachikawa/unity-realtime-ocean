using System;
using System.IO;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

// パラメータ変更で見た目が変わるか検証（ネム）
public static class VerifyParams
{
    const string OutDir = @"D:\NemuWorkspace\outbox\unity_realtime_ocean";

    public static void Verify()
    {
        EditorSceneManager.OpenScene("Assets/Ocean/Scenes/OceanCompare.unity");
        var root = GameObject.Find("OceanRoot");
        Component tuner = null;
        foreach (var c in root.GetComponents<Component>())
            if (c.GetType().Name == "OceanTuner") tuner = c;
        var t = tuner.GetType();
        void Set(string field, float v) => t.GetField(field).SetValue(tuner, v);
        float Get(string field) => (float)t.GetField(field).GetValue(tuner);
        void Apply() => t.GetMethod("Apply").Invoke(tuner, null);
        var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
        cam.transform.position = new Vector3(0f, 85f, -30f);
        cam.transform.LookAt(new Vector3(0f, 26f, 70f));
        var hdrp = root.transform.Find("HDRP_Water")?.gameObject;
        var custom = root.transform.Find("Custom_Water")?.gameObject;
        var capture = typeof(NemuOceanBatch).GetMethod("Capture",
            BindingFlags.Static | BindingFlags.NonPublic);
        void Shot(string name)
        {
            Apply();
            capture.Invoke(null, new object[] { cam, hdrp, custom, false,
                Path.Combine(OutDir, name) });
        }
        float spec = Get("specularStrength"), refr = Get("refractionStrength"), caus = Get("causticsStrength");
        float idx = Get("refractionIndex"), maxd = Get("refractionMaxDepth");
        float cdens = Get("causticsDensity"), cspd = Get("causticsSpeed");
        Set("refractionIndex", 1.333f); Set("refractionMaxDepth", 4f);
        Set("causticsDensity", 0.55f); Set("causticsSpeed", 0.6f);
        float absorb = Get("absorbStrength");
        Set("absorbStrength", 0.001f); Shot("verify_abs0001.png");
        Set("absorbStrength", 10f); Shot("verify_abs10.png");
        Set("absorbStrength", 100f); Shot("verify_abs100.png");
        Set("absorbStrength", absorb);
        Set("specularStrength", 0f); Shot("verify_spec0.png");
        Set("specularStrength", 2f); Shot("verify_spec2.png");
        Set("specularStrength", spec);
        Set("refractionStrength", 0f); Shot("verify_refr0.png");
        Set("refractionStrength", 4f); Shot("verify_refr4.png");
        Set("refractionStrength", refr);
        Set("causticsStrength", 0f); Shot("verify_caus0.png");
        Set("causticsStrength", 2f); Shot("verify_caus2.png");
        Set("causticsStrength", caus);
        Set("refractionIndex", idx); Set("refractionMaxDepth", maxd);
        Set("causticsDensity", cdens); Set("causticsSpeed", cspd);
        Apply();
        var mat = custom.GetComponent<Renderer>().sharedMaterial;
        File.WriteAllText(Path.Combine(OutDir, "verify_params.log.txt"),
            "mat=" + mat.name + " refract=" + mat.GetVector("_RefractParams") + " caustic=" + mat.GetVector("_CausticParams") + " " +
            $"spec={spec} refr={refr} caus={caus}");
    }
}
