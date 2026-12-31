using UnityEngine;
using System.IO;
using UnityEngine.Rendering.HighDefinition;

// カスタム海の見た目を Inspector で調整するためのコンポーネント（ネム）
// OceanRoot に付ける。値を変えると OceanCustom マテリアルへ即反映される。
[ExecuteAlways]
public class OceanTuner : MonoBehaviour
{
    [Header("確認表示")]
    [Tooltip("0=通常 1=水深 2=透過率 3=屈折後の背景 4=ゆがみ量 5=コースティクス")]
    [Range(0, 5)] public int debugView = 0;

    [Header("海の色（HDRP水と同じ意味）")]
    [Tooltip("HDRP水の Refraction Color。透過して見える色")]
    public Color refractionColor = new Color(0f, 0.45f, 0.65f);
    [Tooltip("HDRP水の Scattering Color。水そのものの色")]
    public Color scatteringColor = new Color(0f, 0.27f, 0.23f);
    [Tooltip("深い所の水の色")]
    public Color deepColor = new Color(0f, 0.14f, 0.16f);
    [Tooltip("水の色の明るさ")]
    [Range(0f, 3f)] public float scatterIntensity = 1f;
    [Tooltip("この水深[m]で完全に deepColor になる")]
    [Range(0.2f, 20f)] public float deepDepth = 3f;
    [Tooltip("カメラからこの距離[m]より奥が deepColor に変わり始める")]
    [Range(0f, 200f)] public float deepStartDistance = 8f;
    [Tooltip("この距離[m]で完全に deepColor になる")]
    [Range(1f, 400f)] public float deepEndDistance = 35f;

    [Header("なじませ方")]
    [Tooltip("空の反射量（Thickness を Ambient Occlusion に接続すると効く）")]
    [Range(0f, 1f)] public float skyReflection = 0.3f;
    [Tooltip("視線の角度で透明度が変わる量。浅い角度ほど水底が見えにくい")]
    [Range(0f, 1f)] public float angleTransparency = 0.7f;
    [Tooltip("水面からこの水深[m]くらいまでは、遠くや浅い角度でも水中がはっきり見える")]
    [Range(0.05f, 5f)] public float shallowClearDepth = 1.2f;
    [Tooltip("境界をなじませる水深[m]。大きいほど広くぼける")]
    [Range(0.01f, 3f)] public float edgeSoftness = 1f;
    [Tooltip("境界の白波を出す。オフでは水がそのまま背景になじむ")]
    public bool useFoam = false;

    [Header("スペキュラ")]
    [Tooltip("太陽の反射の強さ・締まり。大きいほど強く鋭い")]
    [Range(0f, 2f)] public float specularStrength = 1f;
    [Tooltip("太陽の反射が広がる範囲。小さいほど反射の道に集まる")]
    [Range(0f, 1f)] public float specularArea = 0.35f;
    [Tooltip("太陽の Directional Light。空欄なら自動で探す")]
    public Light sun;

    [Header("フレネル／反射のゆがみ")]
    [Tooltip("細波法線による反射のゆがみ量。大きいほど反射が散る")]
    [Range(0f, 10f)] public float fresnelDistortion = 1f;
    [Tooltip("フレネルの強さ。浅い角度で反射色へ寄る量")]
    [Range(0f, 3f)] public float fresnelStrength = 1f;
    [Tooltip("フレネルの鋭さ。大きいほど浅い角度だけ反射する")]
    [Range(0.5f, 8f)] public float fresnelPower = 3f;
    [Tooltip("カメラ角度による色味の変化量")]
    [Range(0f, 2f)] public float viewColorShift = 1f;
    [Tooltip("スペキュラ／反射の色")]
    public Color specularColor = new Color(0.81f, 0.91f, 1f);
    [Tooltip("細波の細かさ")]
    [Range(0.5f, 8f)] public float detailDensity = 3.5f;

    [Header("波")]
    [Tooltip("波の幅（波長の倍率）。大きいほど波が広い")]
    [Range(0.3f, 3f)] public float waveWidth = 1f;
    [Tooltip("波の進行方向の回転[度]")]
    [Range(-180f, 180f)] public float waveDirection = 0f;
    [Tooltip("波の高さ（振幅の倍率）")]
    [Range(0f, 4f)] public float waveHeight = 2.2f;
    [Tooltip("波頭のとがり")]
    [Range(0f, 1f)] public float waveSteepness = 0.35f;
    [Tooltip("波の速さ")]
    [Range(0f, 3f)] public float waveSpeed = 1f;

    [Header("屈折")]
    [Tooltip("水底のゆがみの強さ")]
    [Range(0f, 4f)] public float refractionStrength = 1f;
    [Tooltip("屈折率")]
    [Range(1f, 2f)] public float refractionIndex = 1.333f;
    [Tooltip("ゆがみが最大になる水深[m]")]
    [Range(0.1f, 20f)] public float refractionMaxDepth = 4f;
    [Tooltip("吸収距離[m]。HDRPのAbsorption Distanceと同じで、小さいほど濃く、大きいほど透明")]
    [Range(0.001f, 100f)] public float absorbStrength = 10f;

    [Header("コースティクス")]
    [Tooltip("水底の光の網目の強さ")]
    [Range(0f, 2f)] public float causticsStrength = 0.35f;
    [Tooltip("網目の細かさ")]
    [Range(0.05f, 3f)] public float causticsDensity = 0.55f;
    [Tooltip("網目の速さ")]
    [Range(0f, 3f)] public float causticsSpeed = 0.6f;
    [Tooltip("コースティクスが出る水深[m]")]
    [Range(0.5f, 30f)] public float causticsDepth = 6f;

    [Header("境界の白波")]
    [Tooltip("白波の色")]
    public Color foamColor = new Color(0.91f, 0.95f, 0.95f);
    [Tooltip("白波が出る範囲（水深[m]）。大きいほど広く出る")]
    [Range(0f, 3f)] public float foamRange = 0.25f;
    [Tooltip("白波の強さ")]
    [Range(0f, 2f)] public float foamStrength = 0.6f;
    [Tooltip("白波の不透明度")]
    [Range(0f, 1f)] public float foamAlpha = 1f;
    [Tooltip("白波の細かさ")]
    [Range(0.5f, 10f)] public float foamDensity = 3f;

    // 基準の波（方向[度], 波長[m], 振幅[m], 速度倍率）
    static readonly Vector4[] BaseWaves =
    {
        new Vector4(250f, 14f, 0.16f, 1f),
        new Vector4(285f, 9f, 0.11f, 1f),
        new Vector4(225f, 5.5f, 0.08f, 1f),
        new Vector4(305f, 3.2f, 0.05f, 1f),
    };

    Material[] _materials;

    void OnEnable() { Collect(); Apply(); }

    // シーンビューでも波が動くよう、実時間をマテリアルへ渡す
    void Update()
    {
        float t = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        ApplySun();
        Collect();
        if (_materials == null) return;
        foreach (var mat in _materials)
            if (mat != null && mat.HasProperty("_OceanTime")) mat.SetFloat("_OceanTime", t);
    }
    void OnValidate() { Collect(); Apply(); }

    void Collect()
    {
        if (_materials != null && _materials.Length > 0 && _materials[0] != null) return;
        var list = new System.Collections.Generic.List<Material>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.shader != null &&
                r.sharedMaterial.shader.name.Contains("OceanCustom"))
                list.Add(r.sharedMaterial);
        _materials = list.ToArray();
    }

    [ContextMenu("HDRP水の色を取り込む")]
    void CopyFromHdrpWater()
    {
        var water = FindFirstObjectByType<WaterSurface>(FindObjectsInactive.Include);
        if (water == null) { Debug.LogWarning("[Ocean] WaterSurface が見つかりません。", this); return; }
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Copy HDRP water colors");
#endif
        refractionColor = water.refractionColor;
        scatteringColor = water.scatteringColor;
        absorbStrength = water.absorptionDistance;
        Apply();
    }

    void ApplySun()
    {
        if (sun == null) sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun == null) return;
        Vector3 d = -sun.transform.forward;
        Shader.SetGlobalVector("_OceanSunDir", new Vector4(d.x, d.y, d.z, specularArea));
    }

    public void Apply()
    {
        ApplySun();
        Shader.SetGlobalFloat("_OceanDebugView", debugView);
        Collect();
        if (_materials == null) return;
        foreach (var mat in _materials)
        {
            if (mat == null) continue;
            for (int i = 0; i < 4; i++)
            {
                var w = BaseWaves[i];
                w.y *= waveWidth;
                mat.SetVector("_Wave" + i, w);
            }
            mat.SetVector("_WaveGlobal", new Vector4(waveHeight, waveSteepness, waveSpeed, waveDirection));

            var depth = mat.GetVector("_DepthParams");
            depth.w = Mathf.Clamp(0.9f + 0.05f * specularStrength, 0f, 0.99f); // Smoothness（1でHDRP水の0.95）
            depth.x = deepDepth;
            depth.y = angleTransparency;
            depth.z = edgeSoftness;
            mat.SetVector("_DepthParams", depth);
            // 透明になった所に反射が残らないようにする
            mat.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);

            var detail = mat.GetVector("_DetailParams");
            detail.x = 0.05f * fresnelDistortion;
            mat.SetVector("_TuneParams", new Vector4(fresnelPower, fresnelStrength, viewColorShift, specularStrength));
            mat.SetColor("_SpecularColor", specularColor);
            mat.SetVector("_FoamParams", new Vector4(foamRange, useFoam ? foamStrength : 0f, foamDensity, foamAlpha));
            mat.SetVector("_RefractParams", new Vector4(refractionStrength, refractionIndex, refractionMaxDepth, skyReflection));
            mat.SetVector("_AbsorbParams", new Vector4(1f - refractionColor.r, 1f - refractionColor.g, 1f - refractionColor.b, absorbStrength));
            // HDRP水と同じ数値がそのまま届くよう SetColor ではなく SetVector を使う
            // アルファには deepColor へ変わる距離を入れる
            Vector4 shallow = scatteringColor * scatterIntensity;
            Vector4 deep = deepColor * scatterIntensity;
            shallow.w = deepEndDistance;
            deep.w = deepStartDistance;
            mat.SetVector("_ShallowColor", shallow);
            mat.SetVector("_DeepColor", deep);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == mat) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color foam = foamColor;
            foam.a = shallowClearDepth;   // アルファは水面付近がよく見える水深
            mat.SetColor("_FoamColor", foam);
            mat.SetVector("_CausticParams", new Vector4(causticsStrength, causticsDensity, causticsSpeed, causticsDepth));
            detail.y = detailDensity;
            mat.SetVector("_DetailParams", detail);
        }
    }

    [ContextMenu("Play中の値を保存")]
    public void SavePlayValues()
    {
        var path = Path.Combine(Application.dataPath, "Ocean/TunerValues.json");
        File.WriteAllText(path, JsonUtility.ToJson(this, true));
        Debug.Log("[OceanTuner] saved " + path);
    }

    [ContextMenu("保存した値を読み込む")]
    public void LoadSavedValues()
    {
        var path = Path.Combine(Application.dataPath, "Ocean/TunerValues.json");
        if (!File.Exists(path)) return;
        JsonUtility.FromJsonOverwrite(File.ReadAllText(path), this);
        Apply();
    }
}
