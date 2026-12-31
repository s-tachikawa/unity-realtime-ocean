# 素材一覧

素材本体はGit管理せず、自宅PCのHDDに置く。
クローン後にビルドする場合は、下記の素材を配置してから実行すること。

## 配置ルール

- 原本: `D:\NemuWorkspace\inbox\` 配下（移動・削除しない）
- Unity取り込み用コピー: `Assets/Ocean/LocalAssets/`（.gitignoreで除外。UnityがインポートできるようAssets配下に置く）
- 共有素材を差し替える場合は、他プロジェクトへの影響を確認する。影響が読めない場合は上書きせず、版を分けて置く

## プロジェクト専用素材

| 相対パス | 用途 | 入手元・ライセンス | サイズ | ビルド必須 | 取得日 | 備考 |
|---|---|---|---:|---|---|---|
| `Assets/Ocean/LocalAssets/hdri/` | 空・環境光・反射 | たろさん提供（`inbox\20_sky_hdri`、Sky 1〜20 .hdr） | 約36MB | はい | 2026-12-29 | 採用する1枚は未定 |
| `Assets/Ocean/LocalAssets/beach_rock/` | 岩 | たろさん提供（`inbox\beach_rock`、Beach-Rock.fbx＋textures） | FBX約14MB＋テクスチャ | はい | 2026-12-29 | FBXはcm単位・Camera/Sun含む。8Kテクスチャあり |
| `Assets/Ocean/LocalAssets/ocean_water/` | 浜辺・海底 | たろさん提供（`inbox\ocean water`、oceanwater.FBX＋MAPS） | FBX約3MB＋テクスチャ | はい | 2026-12-29 | 約1.6×2.2mの小規模シーン。砂・小石テクスチャ中心に使う想定 |

## 記入ルール

- 素材を追加・削除・差し替えたら、同じコミットでこのファイルも更新する
- 入手元とライセンスを必ず書く（ライセンス詳細はたろさん確認後に追記）
- Unityの `Assets\` 内素材は `.meta` とセットで扱う（LocalAssets配下はGit管理外）
