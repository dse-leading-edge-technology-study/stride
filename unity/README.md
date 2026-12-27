# Stride VR Locomotion

ウェブカメラの前で足踏みすると、Unity の XR Origin が歩行速度に合わせて進みます。標準では頭を向けた方向に進み、視線の上下は移動方向に含めません。移動は `CharacterController.Move` を通して行います。カメラのローカル座標と回転は HMD のトラッキングに任せます。

- **対象**　Unity 2022.3 LTS 以降の PC VR。Unity と [Stride 1.1](https://github.com/dse-leading-edge-technology-study/stride) を同じ PC で実行します。XR プロジェクトでは OpenXR などによる HMD の位置・姿勢追跡が動作していることが前提です。
- **通信**　`ws://127.0.0.1:3000/ws` を購読します。入力は選択中の人物の数値データです。カメラ映像の処理はブラウザが担当します。外部の WebSocket アセットは不要です。
- **範囲**　Quest Link / Air Link のように Unity アプリを PC で動かす構成を想定しています。ヘッドセット単体で動くアプリや WebGL は対象外です。XR Interaction Toolkit の特定バージョンには依存しません。

## 1. パッケージを追加する

Unity の **Window → Package Manager**（Unity 6 では **Window → Package Management → Package Manager**）から、次のいずれかで追加します。

| 手元にあるもの | 操作 |
|---|---|
| Git | **＋ → Add / Install package from git URL** で下の URL を貼り付けます |
| `com.dse.stride-1.0.0.tgz` | **＋ → Add / Install package from tarball** で圧縮したまま選びます |
| リポジトリのクローン | **＋ → Add / Install package from disk** で `unity/package.json` を選びます |

```text
https://github.com/dse-leading-edge-technology-study/stride.git?path=/unity
```

Unity Registry の `com.unity.nuget.newtonsoft-json` が依存関係として入ります。別の `Newtonsoft.Json.dll` が Assets にあるプロジェクトでは二重参照に注意してください。

## 2. 送信を始める

リポジトリのルートで Node.js 22 または 24 を使います。`npm ci` は初回と依存関係を変更したときに実行します。

```sh
git clone https://github.com/dse-leading-edge-technology-study/stride.git
cd stride
npm ci
npm start
```

初回はモデルが自動取得されます。PC 版 Chrome または Edge で [Stride モニター](http://127.0.0.1:3000/) を開きます。カメラの前で HMD を装着した状態でも、頭から靴まで入るようにします。緑の枠で示される対象、両膝・足首の追跡、静止時に 0.00 m/s になることを確認します。複数人いる場所では Web UI の人物 ID を手動で固定してください。

**ブラウザを表示したまま Unity にフォーカスを戻してください。** Web UI はタブが非表示になると入力を止めます。ミラー画面とブラウザを並べるか、別モニターを使います。Unity がフォーカスを失うと購読を一度切ります。

## 3. 先にデスクトップで確認する

1. Unity の **Tools → Stride → Create Desktop Test Scene** を選びます。編集中のシーンには必要に応じて保存確認が出ます。新規シーンではデモ・動画入力が有効になり、HMD の追跡チェックがオフになります。
2. Web UI で「デモ動画」の「開始」を押すか「動画ファイル」を選び、Unity で Play を開始します。Game ビューにフォーカスを戻します。
3. Play 時に全長 40 m の計測コースを生成します。白い印は 1 m 間隔、ゲートは 5 m 間隔です。左上の速度と水平移動距離を確認します。静止区間では距離が増えず、最後の壁では移動が制限されます。
4. **Stop movement** を押すと歩行中も移動しません。**Enable movement** で再開できます。Play を終了するとコースをリセットできます。

テストシーンは PC の画面用です。XR ローダーが自動起動する場合は、別の空の 3D プロジェクトでも試せます。

### 実写から記録した足の動きで試す

テストシーンでは、カメラも元動画も使わずに実写由来の動きを再現できます。記録済みの腰・膝・足首の位置を 10 Hz で歩行判定に通し、実際の WebSocket サーバーから `source = file` として送ります。映像の推論処理は含みません。

1. 送信元を空けるために Stride モニターのタブを閉じます。サーバーは起動したままにします。再生だけ試す場合は `npm ci` の後に `node server.js` で起動でき、モデルの取得も不要です。
2. **Create Desktop Test Scene** で作ったシーンで Play を開始します。`Allow Playback` がオンであることを確認します。
3. リポジトリ直下の別の端末で次のコマンドを実行し、すぐ Unity の Game ビューにフォーカスを戻します。最初の約 10 秒は静止区間です。再生は 1 回で終了します。

```sh
npm run replay:unity -- in-place
```

`in-place` はその場での足踏み、`forward` は前後への移動、`frog` は膝を外に開く足踏みの記録です。入力は速度のみなので、どの記録でも仮想空間内の進行方向は `Heading` が決めます。

## 4. 実際の XR シーンで使う

1. XR Origin があるシーンを開き、Hierarchy で **XR Origin のルート**を選びます。足元が原点で、親を含む Scale は (1, 1, 1) を想定します。
2. **Tools → Stride → Set Up Selected XR Origin** を実行します。ルートに `Stride Receiver`、`Stride Locomotion`、`Character Controller` が揃います。既存のコントローラー設定は保持します。`Head` に HMD の子カメラが入っていることを確認します。
3. 既存の Continuous Move Provider や独自の前進処理は無効にし、水平移動を二重に適用しないようにします。ターン操作は併用できます。別の処理がカプセルのサイズを管理している場合は `Fit Capsule To Head` をオフにします。`Min Move Distance` は 0 を推奨します。
4. **Require Tracked Headset をオン、Allow Playback をオフ**にします。必要なら空の XR シーンでルートを選択し **Tools → Stride → Add Test Track at Selected Rig** でコースを追加します。既存の壁・床との重なりを避けます。テストコースはリグの外に置きます。
5. Web UI の「カメラ」を選び、装着した HMD の追跡が有効な状態で Play に入ります。最初は `Speed Multiplier` を 0.5 程度に設定し、その場で交互に足を上げます。停止、方向転換、ブラウザの停止、カメラの視野から外れた場合を確認します。

実空間で歩かず、安全な範囲を確保して足踏みしてください。VR の境界表示は有効のまま使います。違和感や酔いを感じたら中止してください。壁の衝突判定は仮想空間の移動に対するものです。実際に体を動かしたときの頭部のめり込みは別途扱ってください。

## パラメータと停止条件

### Stride Receiver

| 項目 | 既定値 | 動作 |
|---|---|---|
| Port | 3000 | サーバーの `PORT` と一致させます。接続先はループバック固定です |
| Timeout Milliseconds | 200 | 50〜500 ms。中継時刻と受信後の単調時計で判定します。無通信時は期限を過ぎた最初の読み取りでゼロになります |
| Allow Playback | オフ | オンにすると camera に加えて demo / file を受け付けます |
| Allow Provisional | オン | 一歩目の暫定速度を使います。片足を上げるだけで動きたくない場合はオフにします |
| Allow Held | オン | 同じ人物・入力・速度で続いた短い遮蔽を許可します。通常の歩行データから最大 300 ms。新たな歩行開始には使いません |
| Required Person | 0 | 0 ならモニター側で選んだ人物に従います。正数は指定 ID だけ通します。ID は再検出や再読込で変わる一時番号です |

- 受信スレッドは最新の 1 件だけを保持します。接続直後に届くキャッシュの歩行値は使いません。切断するとゼロに戻し、約 750 ms おきに再接続を試みます。
- `idle`、`lost`、`paused`、`offline`、不正値、古い連番、通信断では次の読み取りで水平速度がゼロになります。速度の減衰処理や映像の再生待ちはありません。足を止めてから Web UI が `idle` と判定するまでの時間は別にかかります。
- `held` は送信側で最長 260 ms の足首の一時遮蔽を表します。プラグイン側でも時間、直前の測定、人物、連番、速度を確認します。保持中でも停止通知は優先されます。

### Stride Locomotion

| 項目 | 既定値 | 動作 |
|---|---|---|
| Head | 子カメラ | HMD の追跡対象。カメラが複数ある場合は明示指定します |
| Heading | Head | Head は視線、Origin はルート、Custom は Custom Forward に指定した手や腰などの Transform の正面を水平面に投影します |
| Require Tracked Headset | オン | `XRNode.Head` の `isTracked` が取れない、または false の場合は停止します |
| Check User Presence | オン | 装着センサーが未装着を通知した場合は停止します。センサー非対応機器では追跡の有効性で判定します |
| Movement Enabled | オン | 手動で移動を許可・停止します |
| Speed Multiplier | 1 | 受信速度に 0〜5 倍を適用します。実際の一歩の長さは Web UI 側で調整します |
| Speed Limit | 2 m/s | 倍率を掛けた後の上限です。0.1〜8 m/s に設定できます |
| Fit Capsule To Head | オン | 頭のローカル位置から衝突カプセルの中心と高さを更新します |
| Apply Gravity | オフ | 床がある場合の重力を有効にします。歩行が止まっても落下と接地処理は続きます |

移動量は `min(受信速度 × 倍率, 上限) × 経過秒数` です。1 Unity 単位を 1 m として `LateUpdate` で適用します。1 フレームの積分は最大 50 ms、100 ms を超えるフレーム停止やゲームの一時停止では移動を破棄します。ほぼ真上・真下を向いた場合も水平の向きが不安定になるため停止します。

### 独自の移動システムと組み合わせる

受信だけなら `StrideReceiver` を付けます。毎フレーム `Current` を一度読み、`Speed` を既存の移動処理に渡します。安全判定前の `Frame.Speed` は診断用です。`StrideLocomotion` を同時に付けると二重移動になる場合があります。

```csharp
using Dse.Stride;
using UnityEngine;

public sealed class StrideSpeedInput : MonoBehaviour
{
    public StrideReceiver Receiver;
    public float MetresPerSecond => Receiver ? Receiver.Current.Speed : 0f;
}
```

`Receiver.Current.Status` で停止の理由を取得できます。`StrideLocomotion` には `RequestedSpeed`、衝突後の `ActualSpeed`、`DistanceMetres`、`StopReason` があります。緊急停止を手元のボタンや UnityEvent から呼ぶ場合は `StopImmediately()`、再開は `ResumeMovement()` を割り当てます。停止解除には新しいデータが必要です。受信だけの場合は HMD 追跡・移動制限・衝突・一時停止の判定を既存の移動システムで行います。

## 動かない場合

| 表示・状況 | 確認するところ |
|---|---|
| Disconnected / Offline | サーバー、ポート、Web UI の送信状態を確認します。配信元タブは 1 枚です |
| Suspended / Waiting | Unity の Game ビューにフォーカスを戻し、カメラの次のフレームを待ちます |
| PlaybackBlocked / PersonMismatch | 入力の種類と人物 ID を確認します |
| Stale | カメラの FPS、PC の負荷、PC 時計の変動を確認します。タイムアウトを長くすると無通信時の停止が遅れます |
| Check HMD tracking / presence | HMD の装着、OpenXR の初期化と `isTracked` を確認します |
| 速度指令が出ているが進まない | コライダー、Min Move Distance、重複する移動処理、進行方向、Game ビューのフォーカスを確認します |

[検証結果とテスト手順](https://github.com/dse-leading-edge-technology-study/stride/blob/main/docs/unity-validation.md)
