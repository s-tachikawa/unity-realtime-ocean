# Unity リアルタイムの海

HDRP水システムとカスタムシェーダーの海を、同じシーン・同じカメラで切り替えて比べるプロジェクト。

- Unity Editor: 6000.1.11f1（HDRPテンプレート `com.unity.template.3d-high-end`）。バージョンを勝手に上げない
- 切り替え: `OceanRoot` の `OceanModeSwitcher`（InspectorのMode、Play中キー1/2）。片方だけ有効
- セットアップ: メニュー `Tools > Ocean > Setup Comparison Scene`（冪等寄り。Shader Graph未作成時はカスタム側がオレンジ仮表示）
- 素材原本は `D:\NemuWorkspace\inbox\`、取り込みコピーは `Assets/Ocean/LocalAssets/`（Git管理外）。一覧は `ASSETS.md`
- `Library/` 等の生成物はGit管理しない。ビルド成果物とログは `D:\NemuWorkspace\outbox\unity_realtime_ocean\`
- 目標の見た目: 深い青、鋭い波頭、波頭の緑の透け、白波はオブジェクト境界だけ、波は低め、スペキュラで光る。確認は動画で
- Shadertoy「Seascape」は見た目の参考のみ（CC BY-NC-SAのためコードは移植しない）
- 自宅PC共通ルール: `D:\NemuWorkspace\ai-rules\`（README → 00-common → unity → git-and-files）
