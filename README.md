# Unity Realtime Ocean

Unity HDRPの水システムとカスタムシェーダーの海を、同じシーンで切り替えて比較するための検証プロジェクトです。

## 動作環境

- Unity 6000.1.11f1
- HDRP 17.1.0
- Windows

## 開くシーン

`Assets/Ocean/Scenes/OceanCompare.unity`

シーン内の `OceanRoot` に付いている `OceanTuner` コンポーネントのInspectorスライダーで、波の高さ・向き、透明度、屈折、コースティクスなどを調整できます。Playモードで調整した値は、OceanTunerのメニューから `Assets/Ocean/TunerValues.json` に保存・復元できます。

## 素材について（重要）

ビーチ・岩・空の素材本体は、容量とライセンス確認の都合でGit管理していません。cloneしただけでは、ビーチや岩が表示されなかったり、マテリアルが正しく表示されなかったりします。海のシェーダーとシーン構成は確認できます。

シーンを再現するには、次の素材を配置してください。詳細は `ASSETS.md` を参照してください。

| 配置先 | 内容 | 用途 |
|---|---|---|
| `Assets/Ocean/LocalAssets/beach_rock/` | `Beach-Rock.fbx` と `textures/` 一式 | 岩 |
| `Assets/Ocean/LocalAssets/ocean_water/` | `oceanwater.FBX` と `MAPS/` 一式 | 浜辺・海底 |
| `Assets/Ocean/LocalAssets/hdri/` | `Sky 7.hdr`、`Sky 15.hdr` | 空・環境光・反射 |

素材を配置したら、Unityでプロジェクトを開き直すか、Assetsを再インポートしてください。`.meta` ファイルは素材とセットで配置してください（GUIDが変わるとシーンの参照が切れます）。

## 構成

- `Assets/Ocean/Shaders/` — カスタム海シェーダー（Shader Graph＋HLSL）
- `Assets/Ocean/Scripts/` — OceanTuner、モード切替、海メッシュ生成
- `Assets/Ocean/Editor/` — シーン構築・検証用のEditorスクリプト
- `Assets/Ocean/Materials/` — 海・砂・小石・岩のマテリアル
- `Assets/Ocean/Meshes/` — 浜辺の輪郭に合わせて切り取った海メッシュなど

## 注意

- `Assets/Ocean/LocalAssets/` は `.gitignore` で除外されています。素材を差し替える場合は `ASSETS.md` も更新してください。
- Ocean Grid Meshコンポーネントは有効化しないでください。切り取った海メッシュが四角いグリッドで上書きされます。
