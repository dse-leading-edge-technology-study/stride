# Quest Walk · Meta Quest OpenXR

足踏みで湖上の 10 m の桟橋を進むサンプルです。白い目盛りは 1 m 間隔、緑のゲートは 5 m、オレンジのゲートと市松模様が 10 m です。ゴールの奥に接続状態と移動速度を表示します。

PC とウェブカメラ、Meta Quest、左右の Touch コントローラーを使います。初回は **Quest Link / Air Link** が手軽です。Quest 本体で APK を動かす開発用の手順も下にあります。どちらも映像の処理は PC が担当します。

## Unity 6.7 で開く

1. 空の 3D プロジェクトを用意します。Unity Package Manager から **OpenXR Plugin**（`com.unity.xr.openxr`）と Stride VR Locomotion 1.2.0 をインストールします。Input System の有効化を求められたら有効にし、必要に応じて再起動します。XR Interaction Toolkit や Meta XR SDK の追加は不要です。
2. **Edit → Project Settings → XR Plug-in Management** で使用するプラットフォームを選び、**Initialize XR on Startup** と **OpenXR** を有効にします。同じターゲットで他の XR ローダーを有効にしないでください。
3. **OpenXR → Interaction Profiles** に **Oculus Touch Controller Profile** を追加します。Quest Touch Plus / Pro のプロファイルを使う場合も A・B・X の割り当てを用意しています。Android ビルドでは **Meta Quest Support** も有効にします。[Unity 公式の設定手順](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.19/manual/features/metaquest.html)
4. **XR Plug-in Management → Project Validation** で該当ターゲットのエラーを解消します。
5. **Window → Package Management → Package Manager → Stride VR Locomotion → Samples → Meta Quest OpenXR → Import** を実行します。`Assets/Samples/Stride VR Locomotion/1.2.0/Meta Quest OpenXR/QuestWalk.unity` を開きます。XR Origin とカメラは設定済みです。追加のリグや移動プロバイダーは不要です。

## PC のカメラを準備する

このサンプルと同じ版の Stride リポジトリのルートで Node.js 22 または 24 を使用します。

```sh
npm ci
npm start
```

PC の Chrome / Edge で [Stride モニター](http://127.0.0.1:3000/) を開き「カメラ」を選びます。頭から靴まで入る位置で、追跡している人物と静止時の 0 m/s を確認します。ブラウザは表示したままにします。別のタブに切り替えたり最小化したりすると送信が止まります。

### Quest Link / Air Link で試す場合

- Windows PC の Meta Quest Link アプリで Meta Quest Link をアクティブな OpenXR ランタイムにし、ヘッドセットから Link に接続します。
- Unity は Windows ターゲットのまま Play し、Game ビューにフォーカスを戻します。WebSocket は同じ PC の `ws://127.0.0.1:3000/ws` を使います。ADB は不要です。

### Quest 本体で APK を動かす場合

- Unity Hub で Android Build Support、SDK・NDK、OpenJDK を入れます。**File → Build Profiles** で Android に切り替え、Scene List の先頭を `QuestWalk` にします。
- **Player → Android** で **IL2CPP**、**ARM64**、**Internet Access = Require** を選びます。OpenXR 側も Android タブで設定します。開発者モードの Quest と PC を USB データケーブルで接続し、ヘッドセット内でデバッグ接続を許可します。
- Android SDK の `platform-tools` にある `adb` で次を実行します。`device` と表示される Quest を 1 台だけ接続するか、複数ある場合は `adb -s <serial>` で指定します。

```sh
adb devices
adb reverse tcp:3000 tcp:3000
adb reverse --list
```

**Build And Run** で起動します。USB 接続中は Quest のローカルポート 3000 が PC の同じポートに転送されます。ケーブルを挿し直した場合は再設定してください。終了後は `adb reverse --remove tcp:3000` でこの転送を解除できます。

この構成は PC と USB 接続を使う開発用です。サーバーはループバック専用のままです。PC 側もこのサンプルと同じ版に更新してください。ポートを変えるときは `PORT`、`Stride Receiver → Port`、転送の両方のポートを一致させます。

`Sync Android Clock` がオンの場合、Android は `/ws?clock=1` で `clock` を送り、中継サーバーの単調時刻を受け取ります。各フレームの `monoMs` も同じ時計の値です。PC の日時を変更しても入力の古さには影響しません。60 秒ごと、または時刻の異常を検出したときに移動を一時停止し、再接続して同期を取り直します。接続直後のキャッシュでは移動せず、次の新しい歩行データを待ちます。

## 操作

| 操作 | 動作 |
|---|---|
| 右 A | 歩行を許可。次の新しいカメラ入力から移動します |
| 右 B | その場で停止。A を押すまで停止を維持します |
| 停止中に左 X | 目線の高さを保ってスタートに戻ります。再開には A を押します |

実空間では移動せず、周囲とケーブルの安全を確保し、境界表示を有効にして試してください。初期状態は停止です。正面を向き A を押し、ボードに `Ready` が出たら軽く足踏みします。視線の水平成分に沿って最大 1.5 m/s で進みます。足をそろえると停止します。ゴールで B を押してから離し、X で最初に戻れます。アプリの一時停止やフォーカス喪失の後は A で再開してください。

- `OpenXR inactive` が出たら、対象プラットフォームのローダーと自動起動、PC ではアクティブなランタイムを確認します。A が効かない場合は Touch プロファイルと Input System の設定を確認します。
- `Check HMD tracking` が出たら、ヘッドセットの装着と位置・回転の追跡を確認します。足踏みをしていないときにも追跡が失われると `Ready` に代わって表示されます。
- `Disconnected` はサーバー、ポート、Android の Internet Access、USB 転送を確認します。`Offline` は PC 側のカメラ送信を確認します。`PlaybackBlocked` はカメラ専用設定による停止です。
- `Stale` は古い入力のための安全停止です。送信間隔、PC の負荷、USB 接続を確認します。既定のタイムアウトは 200 ms です。無通信時や HMD の追跡が切れたときに水平移動が止まることも確認してください。
- Unity Test Framework を入れたプロジェクトでは **Window → General → Test Runner → EditMode** から `QuestWalkSceneTests` を実行します。シーンの参照と、頭がリグの中心からずれた状態での X による復帰を検査します。ボードの状態表示は `QuestWalkSignTests` で確認できます。
