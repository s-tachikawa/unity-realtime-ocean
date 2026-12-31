using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// 岩FBX・HDRI・浜辺テクスチャをシーンへ配置する（ネム）
public static class PlaceAssets
{
    static StringBuilder Log;
    const string ScenePath = "Assets/Ocean/Scenes/OceanCompare.unity";

    public static void Place()
    {
        Log = new StringBuilder();
        try { PlaceInner(); }
        catch (System.Exception e) { Log.AppendLine("EXC " + e); Debug.LogError(e); }
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\place_assets.log.txt", Log.ToString());
        Debug.Log("[PlaceAssets] done");
    }

    static void PlaceInner()
    {
        // HDRI import as cubemap
        string hdriPath = "Assets/Ocean/LocalAssets/hdri/Sky 15.hdr";
        var importer = AssetImporter.GetAtPath(hdriPath) as TextureImporter;
        if (importer != null)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureShape = TextureImporterShape.TextureCube;
            settings.generateCubemap = TextureImporterGenerateCubemap.FullCubemap;
            importer.SetTextureSettings(settings);
            importer.sRGBTexture = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            Log.AppendLine("importer settings: " + string.Join(", ", typeof(TextureImporterSettings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Select(f => f.Name + "=" + f.GetValue(settings))));
            importer.SaveAndReimport();
            Log.AppendLine("hdri reimported as cube");
        }
        var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(hdriPath);
        Log.AppendLine("cubemap=" + (cubemap != null));
        if (cubemap != null)
        {
            Log.AppendLine(" cubemap size=" + cubemap.width + "x" + cubemap.height + " format=" + cubemap.graphicsFormat);
            try {
                var px = cubemap.GetPixels(CubemapFace.PositiveZ, 4);
                double r=0,g=0,b=0; foreach (var c in px) { r+=c.r; g+=c.g; b+=c.b; }
                Log.AppendLine(" avgRGB=" + (r/px.Length).ToString("F3") + "," + (g/px.Length).ToString("F3") + "," + (b/px.Length).ToString("F3"));
            } catch (System.Exception e) { Log.AppendLine(" getpixels fail " + e.Message); }
        }

        EditorSceneManager.OpenScene(ScenePath);
        var common = GameObject.Find("Common");
        if (common == null) { Log.AppendLine("Common missing"); return; }

        // hide placeholder rocks
        foreach (var name in new[] { "Rock_A", "Rock_B", "Rock_C" })
        {
            var t = common.transform.Find(name);
            if (t != null) t.gameObject.SetActive(false);
        }

        // beach rock FBX
        string fbxPath = "Assets/Ocean/LocalAssets/beach_rock/Beach-Rock.fbx";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Log.AppendLine("fbx prefab=" + (prefab != null));
        var existing = common.transform.Find("BeachRock");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        if (prefab != null)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, common.transform);
            root.name = "BeachRock";
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var child in root.GetComponentsInChildren<Transform>(true).Skip(1).ToList())
            {
                var r = child.GetComponent<MeshRenderer>();
                Log.AppendLine(" child " + child.name + " renderer=" + (r != null) +
                    (r != null ? " bounds=" + r.bounds.size.ToString("F2") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "null") : ""));
                if (child.GetComponent<Camera>() != null || child.GetComponent<Light>() != null)
                    child.gameObject.SetActive(false);
            }
            // pick three variants, hide the rest
            var keep = new System.Collections.Generic.Dictionary<string, (Vector3 pos, float scale, float rotY)>
            {
                { "Lrock68", (new Vector3(-3.5f, 0.1f, 0f), 1f, 20f) },
                { "Grock2", (new Vector3(3f, 0f, 3f), 0.8f, 110f) },
                { "Lrock53", (new Vector3(5f, 0.05f, -2f), 0.6f, 230f) },
            };
            foreach (var child in root.GetComponentsInChildren<Transform>(true).Skip(1).ToList())
            {
                if (child.GetComponent<MeshRenderer>() == null) continue;
                if (keep.TryGetValue(child.name, out var cfg))
                {
                    child.gameObject.SetActive(true);
                    // normalize: scale so bounds height ~1.6m * cfg.scale
                    var r = child.GetComponent<MeshRenderer>();
                    float h = Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z, 0.01f);
                    float s = child.localScale.x * 3.2f * cfg.scale / h;
                    child.localScale = Vector3.one * s;
                    child.rotation = Quaternion.Euler(0, cfg.rotY, 0);
                    child.position = cfg.pos;
                    Log.AppendLine(" placed " + child.name + " scale=" + s.ToString("F4") + " newBounds=" + r.bounds.size.ToString("F2"));
                }
                else child.gameObject.SetActive(false);
            }
        }

        // seabed textures
        var seabed = common.transform.Find("Seabed");
        if (seabed != null)
        {
            var mat = seabed.GetComponent<MeshRenderer>().sharedMaterial;
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Ocean/LocalAssets/ocean_water/MAPS/aerial_beach_02_diff_4k.jpg");
            var rough = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Ocean/LocalAssets/ocean_water/MAPS/aerial_beach_02_rough_4k.jpg");
            Log.AppendLine("seabed diff=" + (diff != null) + " rough=" + (rough != null));
            if (diff != null && mat.HasProperty("_BaseColorMap"))
            {
                mat.SetTexture("_BaseColorMap", diff);
                mat.SetTextureScale("_BaseColorMap", new Vector2(24, 24));
                mat.SetColor("_BaseColor", Color.white);
            }
            EditorUtility.SetDirty(mat);
        }

        // HDRI sky in volume profile
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Ocean/Settings/OceanVolume.asset");
        if (profile != null && cubemap != null)
        {
            if (profile.TryGet<VisualEnvironment>(out var env))
            {
                env.skyType.Override((int)SkyType.PhysicallyBased);
                Log.AppendLine("env fields: " + string.Join(", ", typeof(VisualEnvironment).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Select(f => f.Name + "=" + f.GetValue(env))));
                try { env.skyAmbientMode.Override(SkyAmbientMode.Dynamic); } catch (System.Exception e) { Log.AppendLine("ambient mode fail " + e.Message); }
                Log.AppendLine("SkyType names=" + string.Join(",", System.Enum.GetNames(typeof(SkyType))) + " HDRI=" + (int)SkyType.HDRI);
            }
            if (!profile.TryGet<HDRISky>(out var hdriSky))
            {
                hdriSky = profile.Add<HDRISky>();
                hdriSky.name = "HDRISky";
                AssetDatabase.AddObjectToAsset(hdriSky, profile);
            }
            hdriSky.hdriSky.Override(cubemap);
            foreach (var f in typeof(HDRISky).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                Log.AppendLine(" HDRISky field " + f.Name + " = " + f.GetValue(hdriSky));
            hdriSky.exposure.Override(14f); hdriSky.multiplier.Override(30f);
            hdriSky.rotation.Override(0f);
            EditorUtility.SetDirty(profile);
            Log.AppendLine("hdri sky set");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Log.AppendLine("saved");
    }
}
