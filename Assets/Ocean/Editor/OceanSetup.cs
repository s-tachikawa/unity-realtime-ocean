using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class OceanSetup
{
    const string Root = "Assets/Ocean";
    const string ScenePath = Root + "/Scenes/OceanCompare.unity";
    const string GraphPath = Root + "/Shaders/OceanCustom.shadergraph";

    [MenuItem("Tools/Ocean/Setup Comparison Scene")]
    static void Setup()
    {
        if (!(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset))
        {
            Debug.LogError("[Ocean] 現在のレンダーパイプラインがHDRPではありません。HDRPプロジェクトで実行してください。");
            return;
        }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // batchmode: no dialog (Nemu fix)

        foreach (var dir in new[] { "Scenes", "Materials", "Meshes", "Settings" })
            Directory.CreateDirectory($"{Root}/{dir}");
        AssetDatabase.Refresh();
        EnableWaterSupport();

        var scene = File.Exists(ScenePath)
            ? EditorSceneManager.OpenScene(ScenePath)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 既にあるオブジェクトは調整値を残すため作り直さない
        BuildEnvironment();
        BuildProps();
        BuildOcean();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Ocean] セットアップ完了: " + ScenePath);
    }

    static void EnableWaterSupport()
    {
        var assets = new System.Collections.Generic.HashSet<RenderPipelineAsset> { GraphicsSettings.currentRenderPipeline };
        if (GraphicsSettings.defaultRenderPipeline != null) assets.Add(GraphicsSettings.defaultRenderPipeline);
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            var a = QualitySettings.GetRenderPipelineAssetAt(i);
            if (a != null) assets.Add(a);
        }
        foreach (var asset in assets)
        {
            var so = new SerializedObject(asset);
            var prop = so.FindProperty("m_RenderPipelineSettings.supportWater");
            if (prop == null) { Debug.LogWarning($"[Ocean] {asset.name}: Waterを手動で有効化してください。", asset); continue; }
            if (prop.boolValue) continue;
            prop.boolValue = true;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(asset);
            Debug.Log($"[Ocean] {asset.name}: Water を有効化しました。", asset);
        }
    }

    static GameObject Find(string name, Transform parent)
    {
        if (parent != null) { var t = parent.Find(name); return t ? t.gameObject : null; }
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go;
        return null;
    }

    static GameObject GetOrCreate(string name, Transform parent, System.Action<GameObject> init = null)
    {
        var go = Find(name, parent);
        if (go != null) return go;
        go = new GameObject(name);
        go.transform.SetParent(parent, false);
        init?.Invoke(go);
        return go;
    }

    static void BuildEnvironment()
    {
        var common = GetOrCreate("Common", null).transform;

        GetOrCreate("Main Camera", common, go =>
        {
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.farClipPlane = 2000f;
            go.AddComponent<HDAdditionalCameraData>();
            go.AddComponent<AudioListener>();
            go.transform.position = new Vector3(0f, 3.5f, -13f);
            go.transform.rotation = Quaternion.Euler(14f, 0f, 0f);
        });

        GetOrCreate("Sun", common, go =>
        {
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            go.AddComponent<HDAdditionalLightData>();
            light.lightUnit = LightUnit.Lux;
            light.intensity = 100000f;
            light.shadows = LightShadows.Soft;
            // カメラの正面奥、高さ35度。海面に太陽の反射が出る向き
            go.transform.rotation = Quaternion.Euler(35f, 195f, 0f);
        });

        GetOrCreate("Sky and Volume", common, go =>
        {
            const string path = Root + "/Settings/OceanVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var env = AddOverride<VisualEnvironment>(profile);
                env.skyType.Override((int)SkyType.PhysicallyBased);
                AddOverride<PhysicallyBasedSky>(profile);
                var exposure = AddOverride<Exposure>(profile);
                exposure.mode.Override(ExposureMode.Fixed);
                exposure.fixedExposure.Override(14f);
                AddOverride<WaterRendering>(profile).enable.Override(true);
                EditorUtility.SetDirty(profile);
            }
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        });
    }

    static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    static Material LitMaterial(string name, Color color, float smoothness)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("HDRP/Lit"));
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler)
    {
        GetOrCreate(name, parent, go =>
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.transform.eulerAngles = euler;
        });
    }

    static void BuildProps()
    {
        var common = Find("Common", null).transform;
        var rockMat = LitMaterial("Rock", new Color(0.28f, 0.28f, 0.28f), 0.2f);
        var sandMat = LitMaterial("Seabed", new Color(0.55f, 0.5f, 0.38f), 0.1f);
        var rock = RockMesh();
        MeshObject("Rock_A", common, rock, rockMat, new Vector3(-3.5f, 0f, 0f), new Vector3(3f, 2.2f, 2.6f), new Vector3(0, 20, 8));
        MeshObject("Rock_B", common, rock, rockMat, new Vector3(3f, -0.1f, 3f), new Vector3(2f, 1.8f, 2.2f), new Vector3(5, 110, 0));
        MeshObject("Rock_C", common, rock, rockMat, new Vector3(5f, 0f, -2f), new Vector3(1.2f, 0.9f, 1.4f), new Vector3(0, 230, -6));
        MeshObject("Seabed", common, SeabedMesh(), sandMat, Vector3.zero, Vector3.one, Vector3.zero);
    }

    static Mesh SaveMesh(string name, System.Func<Mesh> build)
    {
        string path = $"{Root}/Meshes/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = build();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // 直径およそ1の変形球
    static Mesh RockMesh() => SaveMesh("Rock", () =>
    {
        const int lat = 24, lon = 32;
        var v = new Vector3[(lat + 1) * (lon + 1)];
        var tri = new int[lat * lon * 6];
        for (int y = 0; y <= lat; y++)
        for (int x = 0; x <= lon; x++)
        {
            float a = Mathf.PI * y / lat, b = 2f * Mathf.PI * (x % lon) / lon;
            var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
            float r = 0.5f * (1f + 0.18f * Mathf.Sin(5f * d.x + 2f * d.y) * Mathf.Sin(4f * d.z + 1f)
                                 + 0.08f * Mathf.Sin(11f * d.y + 7f * d.x));
            v[y * (lon + 1) + x] = d * r;
        }
        int t = 0;
        for (int y = 0; y < lat; y++)
        for (int x = 0; x < lon; x++)
        {
            int i = y * (lon + 1) + x, j = i + lon + 1;
            tri[t++] = i; tri[t++] = i + 1; tri[t++] = j;
            tri[t++] = i + 1; tri[t++] = j + 1; tri[t++] = j;
        }
        return new Mesh { vertices = v, triangles = tri };
    });

    // 岩の周りは水深0.8m、沖(+Z)へ向かって8mまで深くなる
    static Mesh SeabedMesh() => SaveMesh("Seabed", () =>
    {
        float[] zs = { -100f, -20f, 4f, 40f, 100f };
        float[] ys = { -0.5f, -0.6f, -1f, -8f, -8f };
        var v = new Vector3[zs.Length * 2];
        var tri = new int[(zs.Length - 1) * 6];
        for (int i = 0; i < zs.Length; i++)
        {
            v[i * 2] = new Vector3(-100f, ys[i], zs[i]);
            v[i * 2 + 1] = new Vector3(100f, ys[i], zs[i]);
        }
        for (int i = 0, t = 0; i < zs.Length - 1; i++)
        {
            int a = i * 2;
            tri[t++] = a; tri[t++] = a + 2; tri[t++] = a + 1;
            tri[t++] = a + 1; tri[t++] = a + 2; tri[t++] = a + 3;
        }
        return new Mesh { vertices = v, triangles = tri };
    });

    static void BuildOcean()
    {
        var root = GetOrCreate("OceanRoot", null);

        var hdrp = GetOrCreate("HDRP_Water", root.transform, go =>
        {
            var water = go.AddComponent<WaterSurface>();
            water.surfaceType = WaterSurfaceType.OceanSeaLake;
            water.geometryType = WaterGeometryType.Quad;
            go.transform.localScale = new Vector3(200f, 1f, 200f);
            water.repetitionSize = 200f;
            water.largeWindSpeed = 12f;       // km/h
            water.largeChaos = 0.8f;
            water.largeBand0Multiplier = 0.5f;
            water.largeBand1Multiplier = 0.5f;
            water.ripples = true;
            water.ripplesWindSpeed = 6f;
            water.foam = true;
            water.simulationFoamAmount = 0.1f;
            water.caustics = true;
        });

        var custom = GetOrCreate("Custom_Water", root.transform, go => go.AddComponent<OceanGridMesh>());
        AssignCustomMaterial(custom.GetComponent<MeshRenderer>());

        var switcher = root.GetComponent<OceanModeSwitcher>();
        if (switcher == null) switcher = root.AddComponent<OceanModeSwitcher>();
        switcher.Bind(hdrp, custom);
    }

    static void AssignCustomMaterial(MeshRenderer renderer)
    {
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(GraphPath);
        if (shader == null)
        {
            Debug.LogWarning($"[Ocean] {GraphPath} がありません。オレンジの仮マテリアルを割り当てます。READMEの手順で作成後、再実行してください。");
            renderer.sharedMaterial = LitMaterial("Placeholder_NoShaderGraph", new Color(1f, 0.4f, 0f), 0.2f);
            return;
        }

        const string path = Root + "/Materials/OceanCustom.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            void Vec(string n, float x, float y, float z, float w) => Set(mat, n, () => mat.SetVector(n, new Vector4(x, y, z, w)));
            Vec("_Wave0", 250f, 14f, 0.16f, 1f);
            Vec("_Wave1", 285f, 9f, 0.11f, 1f);
            Vec("_Wave2", 225f, 5.5f, 0.08f, 1f);
            Vec("_Wave3", 305f, 3.2f, 0.05f, 1f);
            Vec("_WaveGlobal", 1f, 0.6f, 1f, 0f);
            Vec("_DepthParams", 3f, 0.25f, 0.97f, 0.93f);
            Vec("_DetailParams", 0.12f, 1.6f, 0.45f, 120f);
            Vec("_FoamParams", 0.25f, 0.6f, 3f, 0f);
            Set(mat, "_DeepColor", () => mat.SetColor("_DeepColor", Hex("#063a5e")));
            Set(mat, "_ShallowColor", () => mat.SetColor("_ShallowColor", Hex("#2e9db8")));
            AssetDatabase.CreateAsset(mat, path);
        }
        renderer.sharedMaterial = mat;
    }

    static void Set(Material mat, string name, System.Action apply)
    {
        if (mat.HasProperty(name)) apply();
        else Debug.LogWarning($"[Ocean] Shader Graph にプロパティ {name} がありません。Reference名を確認してください。");
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }
}
