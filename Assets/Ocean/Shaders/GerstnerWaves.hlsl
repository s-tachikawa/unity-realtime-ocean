#ifndef OCEAN_GERSTNER_INCLUDED
#define OCEAN_GERSTNER_INCLUDED

// Wave = (進行方向[度], 波長[m], 振幅[m], 速度倍率)
// Global = (振幅の全体倍率, とがり 0..1, 速度の全体倍率, 未使用)
void AddWave(float4 wave, float4 global, float phase, float2 p, float time,
             inout float3 offset, inout float3 dx, inout float3 dz)
{
    float rad = radians(wave.x + global.w);
    float2 d = float2(cos(rad), sin(rad));
    float k = 6.2831853 / max(wave.y, 0.5);
    float a = wave.z * global.x;
    // 水平変位。4本合計でも面が裏返らないよう 1/(4k) で頭打ちにする
    float h = min(a * saturate(global.y) * 2.0, 0.06 / k);
    float theta = k * dot(d, p) - sqrt(9.81 * k) * wave.w * global.z * time + phase;
    float s, c;
    sincos(theta, s, c);

    offset += float3(d.x * h * c, a * s, d.y * h * c);
    dx += float3(-h * k * d.x * d.x * s, a * k * d.x * c, -h * k * d.x * d.y * s);
    dz += float3(-h * k * d.x * d.y * s, a * k * d.y * c, -h * k * d.y * d.y * s);
}

float OceanHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// x: 値 0..1, yz: 勾配
float3 OceanNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 du = 6.0 * f * (1.0 - f);
    float a = OceanHash(i), b = OceanHash(i + float2(1, 0));
    float c = OceanHash(i + float2(0, 1)), d = OceanHash(i + float2(1, 1));
    float k = a - b - c + d;
    float v = a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y;
    float2 g = du * float2(b - a + k * u.y, c - a + k * u.x);
    return float3(v, g);
}

void EvaluateWaves(float2 p, float time, float4 w0, float4 w1, float4 w2, float4 w3, float4 global,
                   out float3 offset, out float3 normal)
{
    // 位置をゆがめ、場所ごとに波の強さを変えて繰り返し感を消す
    float2 warp = float2(OceanNoise(p * 0.11 + time * 0.03).x,
                         OceanNoise(p * 0.11 + 37.2 - time * 0.025).x) - 0.5;
    p += warp * 3.0;
    float ampMod = 0.4 + 1.2 * OceanNoise(p * 0.07 - time * 0.05).x;

    offset = 0;
    float3 dx = float3(1, 0, 0);
    float3 dz = float3(0, 0, 1);
    float total = (w0.z + w1.z + w2.z + w3.z) * global.x * ampMod * 0.8;
    float widthScale = w0.y / 14.0;          // Tuner の waveWidth
    float ratio = 1.0;
    for (int i = 0; i < 16; i++)
    {
        float r1 = OceanHash(float2(i, 3.1)), r2 = OceanHash(float2(i, 11.7)), r3 = OceanHash(float2(i, 23.9));
        float len = 13.0 * ratio * (0.8 + 0.4 * r1) * widthScale;   // 整数比にならない波長
        float amp = total * ratio / 6.98;
        float dir = w0.x + 15.0 + (r2 - 0.5) * 110.0;               // 風向きを中心に散らす
        float4 g = float4(1.0, global.y, global.z, global.w);   // w = waveDirection
        AddWave(float4(dir, len, amp, w0.w), g, r3 * 6.2831853, p, time, offset, dx, dz);
        ratio *= 0.873;
    }
    normal = normalize(cross(dz, dx));
}

// 頂点ステージ用。メッシュは回転0・スケール1が前提
void OceanVertex_float(float3 PositionOS, float3 PositionWS, float Time,
    float4 Wave0, float4 Wave1, float4 Wave2, float4 Wave3, float4 WaveGlobal,
    out float3 OutPositionOS, out float3 OutNormalOS)
{
    float3 offset, normal;
    EvaluateWaves(PositionWS.xz, Time, Wave0, Wave1, Wave2, Wave3, WaveGlobal, offset, normal);
    OutPositionOS = PositionOS + offset;
    OutNormalOS = normal;
}

// DepthParams   = (散乱色が深色になる水深[m], 角度による透明度変化, 境界をなじませる水深[m], Smoothness)
// DetailParams  = (照明用の細波の強さ, 密度[1/m], 速さ, 細波が弱まる距離[m])
// FoamParams    = (泡が出る水深[m], 強さ, ノイズ密度, 不透明度)
// RefractParams = (ゆがみの強さ, 屈折率, ゆがみが最大になる水深[m], 空の反射量)
// AbsorbParams  = (1 - Refraction Color の RGB, 吸収距離[m]: 大きいほど透明)
// CausticParams = (強さ, 密度[1/m], 速さ, 消える水深[m])
// TuneParams    = (フレネルの鋭さ, フレネルの強さ, 角度による色変化, スペキュラ強さ)

float _OceanDebugView;   // OceanTuner が Shader.SetGlobalFloat で設定する
float4 _OceanSunDir;     // xyz = 太陽へ向かう方向, w = 反射の広がり 0..1

float OceanPath(float sceneEye, float surfaceEye, float3 v)
{
    float cosView = max(abs(dot(v, UNITY_MATRIX_V[2].xyz)), 0.05);
    return max(sceneEye - surfaceEye, 0.0) / cosView;
}

// 水底をゆがめる量[m]。見た目を強調するため照明用の法線とは分けている
float2 OceanShift(float2 p, float time, float3 waveNormal, float depth, float4 detail, float4 refractParams)
{
    float t = time * detail.z;
    float2 g = OceanNoise(p * 1.1 + float2(0.8, 0.6) * t).yz
             + OceanNoise(p * 2.3 + float2(-0.5, 0.9) * t * 1.4).yz * 0.5
             - waveNormal.xz * 1.5;
    float ior = saturate((refractParams.y - 1.0) / 0.333) + max(refractParams.y - 1.333, 0.0);
    float depthScale = saturate(depth / 0.25) * (0.5 + 0.5 * saturate(depth / max(refractParams.z, 0.1)));
    return g * 0.12 * refractParams.x * ior * depthScale;
}

float OceanCells(float2 p, float t)
{
    float2 i = floor(p), f = frac(p);
    float d1 = 8.0, d2 = 8.0;
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 r = float2(OceanHash(i + g), OceanHash(i + g + 17.3));
        float2 q = g + 0.5 + 0.4 * sin(t + 6.2831853 * r) - f;
        float d = dot(q, q);
        if (d < d1) { d2 = d1; d1 = d; }
        else if (d < d2) d2 = d;
    }
    return saturate(1.0 - (sqrt(d2) - sqrt(d1)));
}

float OceanCaustic(float2 p, float t)
{
    p += (float2(OceanNoise(p * 0.7 + t * 0.2).x, OceanNoise(p * 0.7 + 5.2 - t * 0.2).x) - 0.5) * 0.9;
    return pow(OceanCells(p, t), 6.0) * 0.6 + pow(OceanCells(p * 1.37 + 4.7, -t * 1.2), 6.0) * 0.4;
}

void OceanRefractUV_float(float3 PositionWS, float4 ScreenPositionRaw, float SceneEyeDepth, float3 ViewDirWS, float Time,
    float4 Wave0, float4 Wave1, float4 Wave2, float4 Wave3, float4 WaveGlobal,
    float4 DetailParams, float4 RefractParams, float4 CausticParams, out float4 UV)
{
    float surfaceEye = max(ScreenPositionRaw.w, 0.01);
    float2 uv = ScreenPositionRaw.xy / surfaceEye;
    float3 v = normalize(ViewDirWS);
    float3 offset, normal;
    EvaluateWaves(PositionWS.xz, Time, Wave0, Wave1, Wave2, Wave3, WaveGlobal, offset, normal);
    float depth = OceanPath(SceneEyeDepth, surfaceEye, v) * abs(v.y);
    float2 shift = OceanShift(PositionWS.xz, Time, normal, depth, DetailParams, RefractParams);

    // メートル単位のずれを画面UVに変換する
    float2 a = ddx(PositionWS.xz), b = ddy(PositionWS.xz);
    float det = a.x * b.y - a.y * b.x;
    float2 duv = 0;
    if (abs(det) > 1e-12)
    {
        float px = (shift.x * b.y - shift.y * b.x) / det;
        float py = (a.x * shift.y - a.y * shift.x) / det;
        duv = px * ddx(uv) + py * ddy(uv);
    }
    UV = float4(clamp(uv + clamp(duv, -0.08, 0.08), 0.001, 0.999), 0, 1);
}

void OceanSurface_float(float3 PositionWS, float4 ScreenPositionRaw, float SceneEyeDepth, float3 ViewDirWS, float Time,
    float4 Wave0, float4 Wave1, float4 Wave2, float4 Wave3, float4 WaveGlobal,
    float4 DeepColor, float4 ShallowColor, float4 DepthParams, float4 DetailParams, float4 FoamParams,
    float4 TuneParams, float4 SpecularColor, float4 FoamColor, float4 CausticParams,
    float3 RefractedColor, float RefractedEyeDepth, float3 StraightColor, float4 RefractParams, float4 AbsorbParams,
    out float3 BaseColor, out float3 NormalWS, out float Smoothness, out float Alpha, out float Thickness, out float3 SpecularOut, out float3 EmissionOut)
{
    // 変位後の位置から変位前の位置を近似して法線を計算する
    float3 offset, waveNormal;
    EvaluateWaves(PositionWS.xz, Time, Wave0, Wave1, Wave2, Wave3, WaveGlobal, offset, waveNormal);
    EvaluateWaves(PositionWS.xz - offset.xz, Time, Wave0, Wave1, Wave2, Wave3, WaveGlobal, offset, waveNormal);

    // 向きと流れが違うノイズを重ね、場所ごとに強さを変える
    float2 flow = Time * DetailParams.z;
    float2 p = PositionWS.xz * DetailParams.y;
    // 細波も波と同じ向きへ流す
    float windRad = radians(Wave0.x + 15.0 + WaveGlobal.w);
    float2 wind = float2(cos(windRad), sin(windRad));
    float2 grad = 0;
    float scale = 0.25, weight = 0.8;
    for (int o = 0; o < 4; o++)
    {
        float s, c;
        sincos(1.0 + o * 2.4, s, c);
        float2 q = float2(c * p.x - s * p.y, s * p.x + c * p.y) * scale - normalize(wind + float2(c, s) * 0.45) * flow * (0.6 + 0.3 * o);
        float2 g = OceanNoise(q).yz;
        grad += float2(c * g.x + s * g.y, -s * g.x + c * g.y) * weight;   // 勾配を元の向きへ戻す
        scale *= 2.13;
        weight *= 0.7;
    }
    grad *= 1.6 * (0.35 + 1.3 * OceanNoise(PositionWS.xz * 0.12 - Time * 0.08).x);

    float surfaceEye = max(ScreenPositionRaw.w, 0.01);
    float fade = saturate(1.0 - surfaceEye / max(DetailParams.w, 1.0));
    grad *= DetailParams.x * lerp(0.2, 1.0, fade);
    float3 nrm = normalize(waveNormal + float3(-grad.x, 0, -grad.y));
    float flatK = lerp(1.0, 0.22, saturate((surfaceEye - 30.0) / 170.0));
    NormalWS = normalize(float3(nrm.x * flatK, nrm.y, nrm.z * flatK));

    float3 v = normalize(ViewDirWS);
    // 太陽の反射の道から外れた場所は法線を寝かせて、きらめきを抑える
    if (dot(_OceanSunDir.xyz, _OceanSunDir.xyz) > 0.5)
    {
        float3 halfDir = normalize(v + _OceanSunDir.xyz);
        float area = pow(saturate(halfDir.y), lerp(150.0, 4.0, saturate(_OceanSunDir.w)));
        float keep = lerp(0.35, 1.0, area);
        NormalWS = normalize(float3(NormalWS.x * keep, NormalWS.y, NormalWS.z * keep));
    }
    float straightDepth = OceanPath(SceneEyeDepth, surfaceEye, v) * abs(v.y);

    // ずれた先が水面より手前の物体なら、ずらさない
    float valid = step(surfaceEye, RefractedEyeDepth);
    float3 bedColor = lerp(StraightColor, RefractedColor, valid);
    float path = OceanPath(lerp(SceneEyeDepth, RefractedEyeDepth, valid), surfaceEye, v);
    float3 bed = PositionWS - v * path;
    float depth = max(PositionWS.y - bed.y, 0.0);

    // コースティクス: 水底の明暗
    float2 shift = OceanShift(PositionWS.xz, Time, waveNormal, straightDepth, DetailParams, RefractParams);
    float2 cp = (bed.xz + shift) * CausticParams.y * 2.0;
    float c = OceanCaustic(cp, Time * CausticParams.z);
    float aa = saturate(1.5 - length(fwidth(cp)) * 2.0);
    float cMask = smoothstep(0.0, 0.1, depth) * saturate(1.0 - depth / max(CausticParams.w, 0.01)) * aa;
    bedColor *= max(1.0 + CausticParams.x * 2.0 * (c - 0.2) * cMask, 0.1);

    // 岸や物体との境界: 0 で背景そのまま、1 で通常の水
    float edge = smoothstep(0.0, max(DepthParams.z, 0.001), straightDepth);

    // 吸収(視線の水中距離 + 水深)
    // 水面に近いものは、屈折した光の短い経路(水深 / cos)で吸収を計算する
    float clearDepth = max(FoamColor.a, 0.01);
    float nearSurface = 1.0 - smoothstep(clearDepth * 0.3, clearDepth * 1.5, depth);
    float cosRefracted = sqrt(1.0 - (1.0 - saturate(v.y * v.y)) / (1.333 * 1.333));
    float opticalPath = lerp(path + depth * 0.5, depth / cosRefracted, nearSurface);
    float3 transmit = exp(-max(AbsorbParams.rgb, 0.01) * (3.912 / max(AbsorbParams.w, 0.001)) * opticalPath);
    // 浅い角度ほど水底が見えにくくなる
    float angle = lerp(1.0, smoothstep(-0.05, 0.75, v.y), saturate(DepthParams.y));
    transmit *= lerp(1.0, angle, edge * (1.0 - nearSurface));

    float ndv = saturate(dot(NormalWS, v));
    float fresnel = saturate(pow(1.0 - ndv, max(TuneParams.x, 0.1)) * TuneParams.y) * edge;
    // 深さ、または奥行きが大きいほど deepColor にする(距離は各色のアルファで受け取る)
    float farK = smoothstep(DeepColor.a, max(ShallowColor.a, DeepColor.a + 0.01), surfaceEye);
    float deepK = max(saturate(depth / max(DepthParams.x, 0.01)), farK);
    float3 water = lerp(ShallowColor.rgb, DeepColor.rgb, deepK);
    transmit *= lerp(1.0, 1.0 - 0.85 * farK, edge * (1.0 - nearSurface));
    fresnel *= 1.0 - 0.8 * nearSurface;
    water = lerp(water, DeepColor.rgb, saturate(fresnel * TuneParams.z * 0.5));

    float noise = OceanNoise(PositionWS.xz * FoamParams.z + Time * 0.35).x;
    float band = 1.0 - smoothstep(0.0, max(FoamParams.x, 0.001), straightDepth);
    float foam = saturate(band * smoothstep(0.25, 0.75, noise + band * 0.35) * FoamParams.y);
    foam *= saturate(FoamParams.w);   // 不透明度は泡そのものに掛ける(0で完全に消える)

    // 背景はここで合成するので Alpha は岸のきわ以外 1 にする
    BaseColor = lerp(water * (1.0 - transmit) * lerp(0.4, 1.0, deepK), FoamColor.rgb, foam) * edge;
    EmissionOut = lerp(StraightColor, bedColor * transmit * (1.0 - fresnel) * (1.0 - foam), edge);
    float farRough = 0.1 * saturate((surfaceEye - 30.0) / 170.0);
    Smoothness = lerp(DepthParams.w - farRough, 0.3, foam);
    // Alpha は 1 のままにする(下げると境界に黒い線が出る)。なじませは EmissionOut 側で行う
    Alpha = 1.0;
    NormalWS = normalize(lerp(float3(0, 1, 0), NormalWS, edge));
    SpecularOut = SpecularColor.rgb * 0.02 * TuneParams.w * edge;   // 水の反射率は約0.02
    Thickness = saturate(RefractParams.w) * edge;   // Ambient Occlusion へ接続して空の反射量にする

    // 確認表示: 1=水深 2=透過率 3=屈折後の背景 4=ゆがみ量 5=コースティクス
    int mode = (int)round(_OceanDebugView);
    if (mode > 0)
    {
        float3 d = 0;
        if (mode == 1) d = saturate(depth / 5.0).xxx;
        else if (mode == 2) d = transmit;
        else if (mode == 4) d = float3(abs(shift) * 5.0, 0);
        else if (mode == 5) d = c.xxx;
        float exposure = 1.0;
    #ifndef SHADERGRAPH_PREVIEW
        exposure = max(GetCurrentExposureMultiplier(), 1e-6);
    #endif
        BaseColor = 0;
        EmissionOut = mode == 3 ? bedColor : d / exposure;
        Smoothness = 0;
        Alpha = 1;
    }
}
#endif
