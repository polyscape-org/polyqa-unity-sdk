# PolyQA SDK for Unity

[PolyQA](https://polyqa.polyscape.io) の Driver から、Unity アプリの UI・内部状態を観測・操作するための SDK です。
**PolyQA のご契約者だけが利用できます**（[LICENSE.md](LICENSE.md)）。

## 導入

`Packages/manifest.json` に追加します。`#` の後ろは PolyQA の Driver と同じ版のタグにしてください
（版が違うと「プロトコルの版が一致しません」で接続できません）。

```json
"com.polyscape.polyqa": "https://github.com/polyscape-org/polyqa-unity-sdk.git#v1.26.1113.0"
```

- SDK は Development Build かどうかに関係なくビルドに含まれます。**配信するビルドでは定義シンボル `POLYQA_DISABLE` を定義してください**（SDK 本体が含まれず、下記の API の呼び出しも消えます）。
- シーンへの配置・コードの追加は不要です。SDK は PolyQA の Driver がアプリを起動したとき（接続情報を起動時に渡したとき）だけ待ち受け、手動で起動したアプリでは何もしません。
- Android の Internet Access（`Player Settings > Internet Access: Require`）は導入時に自動で設定されます。SDK は端末内の 127.0.0.1 でだけ待ち受け、PC の Driver とは USB 経由で通信します。
- 同梱 DLL（MemoryPack.Core / System.Collections.Immutable / System.Runtime.CompilerServices.Unsafe）を NuGetForUnity などで既に入れている場合は、重複する方を削除してください。

## 任意の API

`#if` で囲まずに呼べます（`POLYQA_DISABLE` のときは呼び出しごと消えます）。

```csharp
using PolyQA.Unity;

PolyQAStatus.SetBusy("download", true);  // 処理中（Driver はこの間を操作可能とみなさない）
PolyQAStatus.Report("boss start");       // 記録に印を残す
```

画面に出ないゲームの値は、通常は PolyQA の Web の「Unity設定」で読み方を設定します（アプリの変更は不要）。
型・メンバーで特定しにくい値だけ、アプリ側から公開できます（`POLYQA_DISABLE` のときは何もしません）。

```csharp
using PolyQA.Unity;

[PolyQAValue("hp")] int currentHealth;
PolyQAValues.Watch("stage", () => StageService.Current.Id);
```

## ライセンス

[LICENSE.md](LICENSE.md)。同梱する第三者ソフトウェアは [Third Party Notices.md](Third%20Party%20Notices.md) を参照してください。

このリポジトリは PolyQA のリリースに合わせて自動で更新されます。Issue・Pull Request は受け付けていません。
