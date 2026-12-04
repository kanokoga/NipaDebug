# NipaDebug - デバッグラベルシステム

Unity の 3D 空間にテキストラベルを表示します。

## セットアップ

`Prefab/LabelLineCanvas.prefab` をシーンに配置し、使用するカメラに `MainCamera` タグを設定します。接続線は `ArrowManager` が描画し、シーンに存在しない場合は自動で作成されます。

## ラベルを描画する

表示したいフレームごとに `LabelManager.Instance.DrawLabel` を呼び出します。
呼び出しをやめると、接続線は消え、ラベルはプールに戻ります。

```csharp
using NipaDebugs;
using UnityEngine;

// Update 内で呼び出す
LabelManager.Instance.DrawLabel(transform.position, "Player");

var style = LabelDrawStyle.Default;
style.offset = new Vector3(20f, 40f, 0f);
style.fontSize = 20;
style.lineWidth = 0f; // 接続ラインを表示しない
LabelManager.Instance.DrawLabel(transform.position, "HP: 100", style);
```

`LabelDrawStyle` でオフセット、文字サイズ、文字色、背景色、接続ラインの太さを設定できます。
オフセットだけを指定する場合は `Vector2` を取るオーバーロードも使えます。
`SetActive(false)` で表示を無効にでき、`ClearAllLabels()` で現在のラベルを即座にプールに戻せます。

## 矢印を描画する

矢印と中点のラベルを一緒に表示するには、表示したいフレームごとに `LabelManager.Instance.DrawArrowLabel` を呼び出します。オフセットの単位は画面上のピクセルで、省略するとワールド座標の中点にラベルを置きます。

```csharp
LabelManager.Instance.DrawArrowLabel(start.position, end.position, "Midpoint");
LabelManager.Instance.DrawArrowLabel(start.position, end.position, "Offset", new Vector2(0f, 24f));
```

サンプルは `Sample/ArrowLabelSample.unity` で確認できます。

### 矢印単体を描画する

ワールド座標を結ぶ矢印を表示するには、シーンに `ArrowManager` を配置し、表示したいフレームごとに `DrawArrow` を呼び出します。

```csharp
ArrowManager.Instance.DrawArrow(transform.position, target.position, Color.green, 2f);
```
