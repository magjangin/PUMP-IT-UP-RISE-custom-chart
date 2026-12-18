[한국어](../docs/offline_feasibility.md) · [English](../docs-en/offline_feasibility.md) · [日本語](../docs-ja/offline_feasibility.md) · [简体中文](../docs-zh-CN/offline_feasibility.md)

> このドキュメントは韓国語版の翻訳です。

# オフライン版実現可能性の検討（静的解析のみ、2026-11-22）

> [!NOTE]
> **現行実装状態（v0.3.50 / 2026-12-06）:** 本文書は 2026-11-22 初期静的解析の記録であり、§5 の Steam・DLC に関する記述は執筆当時の基準です。その後、`OfflineStubPatches.cs` にサーバースタブ（10 種）だけでなく Steam 初期化・DLC ローカル処理（`SteamManager.InitManager`/`CheckUseSteam`/`GetIsUseSteam`/`CheckAllDLCStatus`/`IsDLCInstalled`、v0.3.9・v0.3.13 `UnlockAllDlc`）、マルチプレイローカル遮断（`InitMultiCon`、v0.3.2）、`OfflineMode=0` オンライン保護（`[OnlineGuard]` 14 種、v0.3.5・v0.3.20・v0.3.24）が実装されました。最新の実装詳細は [handover/environment-and-offline.md](../docs/handover/environment-and-offline.md) および [docs-ja/hooks.md](hooks.md) §4 を参照してください。

> ゲームサーバーには接続していない。サーバー応答は直接観測していない。**確認** = 擬似コードやファイルで確認したもの、**推定** = 解釈。

## 結論
**可能。ただし「楽曲プレイ + ローカル記録」レベルまでが現実的である。** サーバー認証関門は MelonLoader Mod で突破できる（推定・当時未実測）。一方でサーバーが原本を持つデータ（インベントリ・装備・シーズンパス・ハイライト購入等）はオフラインでは消えるか、応答形式を把握してローカルで模倣する必要がある。

## 根拠

### 1. 起動時にサーバー認証が関門となる（確認）
`SteamManager.InitManager` (RVA `0x7E1830`) は以下の順で進行する。
1. `SteamAPI_RestartAppIfNecessary(2756930)` ののち `SteamClient.Init`
2. `PlayerData.StartLoad()` でセーブをロード
3. **`await CheckTicket()`**: サーバーコマンド `checkTicketAndAuth`
4. `CheckAllDLCStatus()`

CheckTicket 応答処理 (RVA `0x7E0030`):
- 応答なし: `"Unknown error occurred."` ポップアップ
- JWT 異常: `MaintenanceManager.AuthError()`
- 正常: JWT を保存して JWT 更新・ハートビートコルーチンを開始したのち `callback()` で起動を継続

→ サーバーがないとこの地点で停止する（ポップアップが進行を止めるかは推定）。

### 2. サーバーアドレス（確認、`stringliteral.json`）
- REST: `https://riselive.piugame.com:3000/`
- マルチ WebSocket: `ws://riselive.piugame.com:3011`（開発用 `ws://risedev.piugame.com:4000` も残存）

### 3. サーバーに依存する機能（確認、`NetCommand` 42 種）

| 分類 | コマンド | オフライン影響（推定） |
|---|---|---|
| 認証・維持 | `checkTicketAndAuth`, `heartbeat`, `getGameStartTime`, `getMaintenanceSchedule` | **起動関門。** 擬似成功で代替が必要 |
| プレイヤーデータ | `getPlayerInfos`/`setPlayerInfo`, `getPlayerInven`/`addPlayerInven`, `getPlayerEquips`/`setPlayerEquip` | アバター・スキン・装備等の所有アイテム。サーバー原本ならローカル模倣が必要 |
| 記録・ランキング | `setRankResult`, `getRank`, `getMyLeaderBoard`, `playLog` | オフラインでは破棄（no-op） |
| シーズン・通貨 | Season Pass 4 種, `getHighlightCurrency`, `buyHighlight`, `Highlight Own/Clear` | サーバー通貨ベースのため模倣しなければ使用不可 |
| ディビジョン・バトル | Division 3 種, `BattlePoint`/`Leaders`/`MyBattleScore`, `setBossClear`, `getSkillUpBossSongs` | オンライン対戦モード。使用不可 |
| クエスト・イベント | DailyQuest 3 種, WorldMax 4 種, `trialDlcPlay`, `trialWorldMaxPlay`, `tryampassConnect` | 使用不可 |
| マルチプレイ | WebSocket (`MultiplayController`) | 使用不可。v0.3.2 から `NetworkManager.InitMultiCon` Prefix で接続先を `127.0.0.1:1` へ変更し外部接続を遮断（`MultiplayController.ConnectAsync` がソケットを開く箇所だが `CancellationToken` struct 引数のため直接フックするとクラッシュするため、引数なしの上位メソッドを横取り）。コードで確認した外部アドレスは `riselive` REST・WS のみ（stringliteral 全数検索） |

### 4. セーブはローカル（Steam Cloud）にある（確認）
- `H:\steam\userdata\<id>\2756930\remote\`: `.data .archive .actions .favorite .option .prefs .sTable .ulData _play.log`
- `PlayerData.LoadEncrypt`/`SaveEncrypt` で保存される暗号化ファイルである（推定）。曲クリア記録・プレイログ・お気に入りはサーバーなしでも維持される可能性が高い
- ローカルオプションファイル: `%USERPROFILE%\AppData\LocalLow\ANDAMIRO\PUMP IT UP RISE\Config\<SteamID>.option`

### 5. Steam・DLC
- Steam 所有権と DLC は Steam クライアントで確認する（`IsDLCInstalled`）。Steam が起動していればオフラインモードでも正常動作するため手を加える必要はない
- **DLC 確認・Steam DRM 回避は本検討の範囲外とする。** 現在販売中のゲームであるため保存目的でも行わない。オフライン化は「ゲームサーバー代替」のみに限定する

## 実装経路（次回実施時）
1. **MelonLoader Mod 1 つでサーバースタブを実装。**
   - `SteamManager.CheckTicket` を Prefix で止め、ダミー JWT を入れてから callback を呼ぶ
   - `NetworkManager.StartJwtCoroutine`/`SendHeartBeatRoutine` を無力化
   - `NetworkManager.Send(NetCommand, string, Action<string>)` を Prefix で横取りし、コマンドごとのローカル応答（JSON）を返す。保存が必要なコマンドはローカルファイルで処理
2. **必要な情報: コマンド別応答 JSON 形式。**
   - 方法 A: 正常なオンライン状態で `Send` の callback に Postfix を掛けて応答をログ取得する（本人アカウント・本人 PC での読み取りのみ）
   - 方法 B: 応答を逆シリアル化する型（`JWT`、`PlayerInfo`、`PlayerEquipInfo` 等）をダンプから読んで逆設計する
3. **模倣範囲の決定。** 最小案は認証・ハートビート・メンテナンス予定のみ擬似成功とし、残りは空応答とする。これにより選曲・プレイ可否から先に確認できる

## リスク・未確認事項
- `MaintenanceManager.AuthError()` 後の挙動（タイトル復帰か終了か）— 未確認
- 曲アンロックがサーバーインベントリ（`getPlayerInven`）に依存するか — 未確認。依存する場合は応答キャプチャが必須
- 擬似応答状態でゲームが記録をサーバーへ送ろうとした際、失敗処理経路が進行を止める可能性 — 未確認
- オンライン状態でスタブモードを有効にすると誤ったデータがサーバーへ飛ぶ危険がある → スタブモードはサーバー送信をすべて遮断する方式のみで実装する
