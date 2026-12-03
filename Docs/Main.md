# NipaDebug - デバッグラベルシステム

Unity の 3D 空間にテキストラベルを表示します。

## セットアップ

`Prefab/LabelLineCanvas.prefab` をシーンに配置し、使用するカメラに `MainCamera` タグを設定します。

## ラベルを描画する

表示したいフレームごとに `LabelManager.Instance.DrawLabel` を呼び出します。
呼び出しをやめると、そのラベルと接続ラインはプールに戻ります。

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

## NLine ライン描画システム

Unity用の3D空間にラインを描画するデバッグシステムです。

## UILineConnection コンポーネント

2点間のラインを描画するUIコンポーネントです。

### 機能
- **ライン描画**: 2点間のラインをUIとして描画
- **厚さ設定**: ラインの太さを設定可能
- **色設定**: ラインの色を設定可能
- **自動サイズ調整**: 距離に応じた適切な描画

### パブリックフィールド
- `int lastUpdateFrame`: 最後に更新されたフレーム番号（-1: 静的ライン、>=0: 動的ライン）
- `Vector2 startTarget`: 開始点のスクリーン座標
- `Vector2 endTarget`: 終了点のスクリーン座標
- `float thickness`: ラインの太さ

### パブリックメソッド
- `UpdatePosition()`: ラインの位置を更新

## NLine マネージャー

デバッグラインを管理するシングルトンマネージャークラスです。

### アーキテクチャ
- **シングルトンパターン**: `NLine.Instance` でアクセス
- **オブジェクトプーリング**: パフォーマンス向上のためUILineConnectionインスタンスを再利用
- **キャンバス管理**: 自動的にスクリーンオーバーレイキャンバスを使用
- **IDベース管理**: 文字列IDでラインを管理

### データ構造
```csharp
Dictionary<string, UILineConnection> activeLines
```

- キー: ラインID（文字列）
- 値: UILineConnectionインスタンス

### パブリックメソッド

#### InitLineメソッド
```csharp
public void InitLine(string id, Vector3 startWorldPosition, Vector3 endWorldPosition,
    Vector2 offset = default, bool needUpdateEveryFrame = true, float thickness = 5f, Color color = default)
```
ラインを初期化・作成します。
- `id`: ラインの識別子
- `startWorldPosition`: 開始点のワールド座標
- `endWorldPosition`: 終了点のワールド座標
- `offset`: スクリーン座標オフセット（オプション）
- `needUpdateEveryFrame`: 毎フレーム更新が必要かどうか（オプション）
- `thickness`: ラインの太さ（オプション）
- `color`: ラインの色（オプション）

#### UpdateLineメソッド（オーバーロード）
```csharp
public void UpdateLine(string id, Vector3 startWorldPosition, Vector3 endWorldPosition)
public void UpdateLine(string id, Vector3 startWorldPosition)
public void UpdateLineEnd(string id, Vector3 endWorldPosition)
public void UpdateLineColor(string id, Color color)
public void UpdateLineThickness(string id, float thickness)
```
既存のラインを更新します。

#### 削除メソッド
```csharp
public void RemoveLine(string id)      // 指定IDのラインを削除
public void ClearAllLines()           // すべてのラインを削除
```

### 自動機能
- **位置更新**: 毎フレームで動的ラインの位置を更新
- **フレーム管理**: 更新されていないラインを自動的に非アクティブ化
- **プーリング**: 未使用ラインをオブジェクトプールに戻す
- **座標変換**: ワールド座標からスクリーン座標への自動変換

## 使用例

### 基本的な使用
```csharp
// 毎フレーム更新されるライン
NLine.Instance.InitLine("connection", startPos, endPos, Vector2.zero, true, 3f, Color.red);

// 静的ライン（位置固定）
NLine.Instance.InitLine("static_line", fixedStart, fixedEnd, Vector2.zero, false, 5f, Color.blue);
```

### 更新
```csharp
// 両端の位置を更新
NLine.Instance.UpdateLine("connection", newStartPos, newEndPos);

// 開始位置のみ更新
NLine.Instance.UpdateLine("connection", newStartPos);

// 終了位置のみ更新
NLine.Instance.UpdateLineEnd("connection", newEndPos);

// 色を更新
NLine.Instance.UpdateLineColor("connection", Color.green);

// 太さを更新
NLine.Instance.UpdateLineThickness("connection", 8f);
```

### 削除
```csharp
// 特定ライン削除
NLine.Instance.RemoveLine("connection");

// 全ライン削除
NLine.Instance.ClearAllLines();
```

## ラインタイプ

### 動的タイプ（`needUpdateEveryFrame = true`）
- 毎フレーム位置とフレームカウントを更新
- LateUpdateで更新がなかった場合非アクティブ化
- 移動するオブジェクト間の接続などに適する

### 静的タイプ（`needUpdateEveryFrame = false`）
- 位置更新なし、フレームカウント更新なし
- LateUpdateでの非アクティブ化なし
- 固定されたガイドラインなどに適する 