# Unityリアルタイムの海 v1（HDRP水／カスタムシェーダー切り替え）

対象: Unity 6000.1.11f1 / HDRP 17.1。**Unity Editorでのコンパイル・実行は未確認です。**

## 自動と手作業の区分
- 自動（Tools > Ocean > Setup Comparison Scene）: シーン、カメラ、太陽、空・露出、岩、海底、HDRP水、分割メッシュ、切り替え、HDRP AssetのWater有効化、マテリアル
- 手作業: プロジェクト作成、Shader Graph 1個の作成、Frame Settingsの確認

## セットアップ
1. [ ] Unity Hubで 6000.1.11f1 の「High Definition 3D」テンプレートから新規プロジェクトを作る
2. [ ] 作業ブランチ `ai/claude-code/unity-ocean-switchable-v1` を作る
3. [ ] `Assets/Ocean/` をコピーし、コンパイルエラーが無いことを確認する
4. [ ] 下の手順で Shader Graph を作る
5. [ ] Tools > Ocean > Setup Comparison Scene を実行する
6. [ ] Project Settings > Graphics > HDRP の Frame Settings（Camera）で Water / Transparent / Refraction がオンか確認する
7. [ ] 使用中の全Quality LevelのHDRP Assetで Rendering > Water がオンか確認する

グラフより先に5を実行すると、カスタム側はオレンジの仮表示になります。グラフ作成後に5を再実行してください。

## Shader Graph の作り方
`Assets/Ocean/Shaders` で Create > Shader Graph > HDRP > **Lit Shader Graph**、名前は `OceanCustom`。

### Graph Settings
| 項目 | 値 |
|---|---|
| Precision | Single |
| Surface Type | Transparent |
| Blending Mode | Alpha |
| Preserve Specular Lighting | オン |
| Depth Write | オフ |
| Refraction Model | None |
| Receive SSR Transparent | オフ |
| Fragment Normal Space | World |

### Blackboard（Reference名を正確に）
- Vector4: `_Wave0` `_Wave1` `_Wave2` `_Wave3` `_WaveGlobal` `_DepthParams` `_DetailParams` `_FoamParams`
- Color: `_DeepColor` `_ShallowColor`

### Custom Function ノード（2個）
Type は File、Source は `GerstnerWaves.hlsl`。入出力は**この順番と型**で追加します。

**Name: `OceanVertex`**

| 入力 | 型 | つなぐもの |
|---|---|---|
| PositionOS | Vector3 | Position（Object） |
| PositionWS | Vector3 | Position（Absolute World） |
| Time | Float | Time ノードの Time |
| Wave0〜Wave3 | Vector4 | `_Wave0`〜`_Wave3` |
| WaveGlobal | Vector4 | `_WaveGlobal` |

出力: `OutPositionOS`(Vector3) → Vertex Position、`OutNormalOS`(Vector3) → Vertex Normal

**Name: `OceanSurface`**

| 入力 | 型 | つなぐもの |
|---|---|---|
| PositionWS | Vector3 | Position（Absolute World） |
| ScreenPositionRaw | Vector4 | Screen Position（Mode: **Raw**） |
| SceneEyeDepth | Float | Scene Depth（Sampling: **Eye**） |
| ViewDirWS | Vector3 | View Direction（World） |
| Time | Float | Time ノードの Time |
| Wave0〜Wave3 | Vector4 | `_Wave0`〜`_Wave3` |
| WaveGlobal | Vector4 | `_WaveGlobal` |
| DeepColor | Vector4 | `_DeepColor` |
| ShallowColor | Vector4 | `_ShallowColor` |
| DepthParams | Vector4 | `_DepthParams` |
| DetailParams | Vector4 | `_DetailParams` |
| FoamParams | Vector4 | `_FoamParams` |

出力: `BaseColor`(Vector3) → Base Color、`NormalWS`(Vector3) → Normal (World)、`Smoothness`(Float) → Smoothness、`Alpha`(Float) → Alpha

保存（Save Asset）してから、セットアップを実行します。

## 切り替え
- Inspector: `OceanRoot` の Mode
- Play中: キー `1` = HDRP水、`2` = カスタム（Game ビューをクリックしてから）

## 初期値（カスタム、`Materials/OceanCustom.mat`）
| プロパティ | 初期値 | 意味（x, y, z, w） |
|---|---|---|
| _Wave0 | 250, 14, 0.16, 1 | 方向[度], 波長[m], 振幅[m], 速度倍率 |
| _Wave1 | 285, 9, 0.11, 1 | 同上 |
| _Wave2 | 225, 5.5, 0.08, 1 | 同上 |
| _Wave3 | 305, 3.2, 0.05, 1 | 同上（振幅合計 0.40m） |
| _WaveGlobal | 1, 0.6, 1, 0 | 振幅倍率, とがり, 速度倍率, - |
| _DeepColor / _ShallowColor | #063a5e / #2e9db8 | |
| _DepthParams | 3, 0.25, 0.97, 0.93 | 深色になる水深, 浅瀬α, 深場α, Smoothness |
| _DetailParams | 0.12, 1.6, 0.45, 120 | 細波の強さ, 密度, 速さ, 減衰距離 |
| _FoamParams | 0.25, 0.6, 3, 0 | 泡の水深, 強さ, ノイズ密度, - |

海の広さ: `Custom_Water` の OceanGridMesh（size 200、segments 400）と、`HDRP_Water` の Scale X/Z（200）を**両方**変えます。

## 初期値（HDRP水、`HDRP_Water`）
Ocean, Sea or Lake / Quad / Repetition 200 / Distant wind 12 km/h / Band0・1 倍率 0.5 / Chaos 0.8 / Ripples wind 6 / Foam オン・量 0.1 / Caustics オン

## その他の初期値
カメラ (0, 3.5, -13)・俯角14°・FOV 55、太陽 100000 lux・高さ35°、固定露出 EV 14、水位 Y=0

## 制約
- `OceanRoot` と `Custom_Water` は回転0・スケール1のままにする
- 再実行しても既存オブジェクト・マテリアルの値は上書きしません。初期値に戻すには対象を手動で削除して再実行します

## Git
`.meta` はUnityが生成したものをアセットと一緒にコミットします。`.gitignore` に `Library/ Temp/ Obj/ Logs/ UserSettings/ Build/ Builds/` を入れます。

## 未確認事項
- コンパイル、シーン生成、Shader Graphでの動作、ピンク表示の有無
- 見た目全般（色、きらめき、泡の幅、露出、海底の透け方、HDRP水の波の高さ）
- HDRP水とカスタム側の波の高さがそろっているか
- 両モードのGPU負荷
