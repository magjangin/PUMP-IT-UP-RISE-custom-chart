[한국어](../docs/hooks.md) · [English](../docs-en/hooks.md) · [日本語](../docs-ja/hooks.md) · [简体中文](../docs-zh-CN/hooks.md)

> このドキュメントは韓国語版の翻訳です。

# フック候補 — PUMP IT UP RISE (Steam buildid 26399668, GameAssembly.dll 2025-11-05)

> RVA はこのビルド基準である。ゲームがアップデートされるとすべて変わる（Harmony パッチは名前で掛けるため影響なし、RVA を直接使うネイティブフックのみ影響）。
> **確認** = REA 擬似コードで本文を読んだもの (`logs\*.rea.c`)。**シグネチャのみ** = DummyDll 宣言のみ確認、本文未確認。

## 1. プレイ判定・スコア (`PIUMobileStepDLL.PUMPPlayer : Step`)

| メソッド | RVA | 状態 | 役割 |
|---|---|---|---|
| `bool JudgeNote(int bank, int index, ref Note note, int grade)` (override, slot 4) | 0x799AD0 | 確認 | ノーツ 1 個の判定入口。`_mod(+0x198)+0x46` が false なら判定しない。ノーツに判定マーク (`+0x14 \|= 2`) を付けた後 `JudgeUnit` 呼び出し |
| `bool JudgeUnit(int bank, int grade, bool bVisible, bool bNoMiss, int noteCount, int longNoteCount, int altSkinCount, bool playSound)` | 0x79A210 | シグネチャのみ | `JudgeNote`/`JudgeLine` 共通処理 |
| `void JudgeStep_PostProcess(int bank, JUDGE judgement, int noteCount, bool bJudgeLong, float factor)` | 0x79A7B0 | 確認 | **判定 1 回ごとに集計。** `_stat[bank,judgement]++`、コンボ (idx `0x12`)/ミスコンボ (`0x14`) 増減、スコア累積 (idx `0xD`)、`_scoreJudge(+0x164)` 更新、全ノーツ判定時に `_playBase+0xE0=true`。**判定イベント観測用 最優先 Postfix 地点** |
| `int GetScore(int judgment, int combo, int noteNum, int isLongNote)` | 0x79B1F0 | 確認 | 判定別スコア。スコア表 `int[6] = {1000, 1000, 500, 100, -200, -500}` (`global-metadata.dat` オフセット `0x97E3F0` で確認、インデックス 5 は `4 < judgment` なら 0 返却のため未使用; 判定精度 `float[5] = {1, 0.7, 0.3, 0.1, 0}` @`0x97E570`)、Perfect/Great + `combo>50` → +1000、同時 3 ノーツ ×1.5、4 ノーツ以上 ×2、ロングノーツ Miss −300 |
| `bool JudgeLine(int Bank, Note[] pLine, int Grade, Position processingPos)` (override, slot 7) | 0x799C80 | シグネチャのみ | 1 行（同時ノーツ）判定 |
| `void SetJudgeTiming(float delay = 2.5f)` | 0x7992B0 | シグネチャのみ | 判定タイミング窓の設定 |
| `void CalcScore_PostPlaying(int enchantLv)` | 0x79C170 | シグネチャのみ | プレイ終了後のスコア計算 |
| `bool CalcNewBestScore()` / `ACCalcNewBestScore()` | 0x79BD00 / 0x79B770 | シグネチャのみ | 自己ベスト更新判定 |
| `void SetDefaultHighSpeed(float speed)` / `SpeedProc()` | 0x797960 / 0x798B10 | シグネチャのみ | 倍速 |

`JUDGE` 列挙型: `0 Perfect`, `1 Great`, `2 Good`, `3 Bad`, `4 Miss` (`src_dummy\PIUMobileStepDLL\JUDGE.cs`)。
フィールド: `_stat int[,] @0xD8`, `_scoreJudge float @0x164`, `_playBase PlayBase @0x180`, `_mod GameModifier @0x198`。

## 2. ステージフロー (`MainStage`, `PlayBase`, `StateManager`)

| メソッド | RVA | 状態 | 役割 |
|---|---|---|---|
| `MainStage.Start()` | 0x67F5C0 | シグネチャのみ | インゲームシーン開始 |
| `MainStage.Update()` | 0x67FEE0 | シグネチャのみ | 毎フレーム |
| `MainStage.CheckGameOver()` | 0x680D60 | シグネチャのみ | ゲームオーバー判定 |
| `MainStage.SaveResult()` | 0x680FB0 | 確認 | `this+0x50=true`、現在 State が `State_101_DivisionChallenge` でなければ `CoMakeResult` コルーチン開始 → **曲終了/リザルト突入地点** |
| `PlayBase.StartSong()` | 0x6915A0 | シグネチャのみ | 曲再生開始 |
| `PlayBase.NoteEff(int idx, int grade)` | 0x692FD0 | シグネチャのみ | 判定エフェクト表示 |
| `StateManager.SetState(State newState)` | 0x7D8DA0 | シグネチャのみ | 画面 (`State_XXX`) 遷移 — シーン流れ追跡用 |

## 3. タイトル・プラットフォーム

| メソッド | RVA | 状態 | 役割 |
|---|---|---|---|
| `TitleMain.OnShow(params object[] values)` (override) | 0x641810 | シグネチャのみ | タイトル画面進入 |
| `SteamManager.Awake()` / `InitManager(Action)` (async) | 0x7DA400 / 0x7DA690 | シグネチャのみ | Steam 初期化 |
| `SteamManager.CheckTicket(Action)` (async Task) | 0x7DA8B0 | シグネチャのみ | 認証チケット確認（オンラインログイン推定） |
| `SteamManager.CheckAllDLCStatus()` | 0x7DB090 | シグネチャのみ | DLC 所有確認 |
| `SteamManager.IsDLCInstalled(uint appID)` | 0x7DBA90 | シグネチャのみ | DLC インストール確認 |

## 4. PIURiseCustom v0.3.50 実装済みパッチ一覧（属性ベース 66 個 + 動的 2 個）

v0.3.2 は 63 個（2026-11-23 実機起動 63/63）、v0.3.3 は 61 個、v0.3.4 も 61 個、v0.3.5 はログ専用の `PlayBase.GetScoreAndAccuracy` フック（値型戻り値 → ボクシングクラッシュ危険、呼び出し 0 回）を外して 60 個、v0.3.9 は Steam 初期化・DLC 所有処理フック 5 個を加えて 65 個（v0.3.19 まで同じ）、v0.3.20 は `PlayerData.TrimMainLog` ガード 1 個を加えて **66 個** である。v0.3.3 からノーツビジュアル `LateUpdate` フック 2 個は `SafePatcher` 集計から外れ、ビジュアル機能が 1 つでもオンのときのみ `MainStage.Start` で装着される（`NoteVisualPatches.LateUpdateHooks.Sync`）。

RVA ではなく**名前**で掛かる。ゲームアップデート後に `[Patch] … 실패` ログに出たクラス名をこの表から探して影響機能を判断する。
「関門」は Prefix が原本の実行可否を左右する地点 — ここで失敗・例外が出ると該当画面自体が壊れる可能性がある。

| 機能 | 対象メソッド | 種類 | 失敗時の影響 |
|---|---|---|---|
| 曲注入 | `Mk2SongLoader.CacheSongTable` / `CacheArcadeSongTable` | Prefix (関門, try で隔離)・Postfix | カスタム曲が一覧に出ない。公式曲は正常 |
| CUSTOM チャンネル | `Mk2SongLoader.CacheAllChannels`・`IsEmpty`・`GetChannelSongList`, `NewChannelListUI.InitializeListForBoxes`・`StartSelectedChannelAni`, `NewChannelListBox.UpdateChannelSprite` | Prefix/Postfix | CUSTOM タブなし、またはラベル崩れ。`ALL TUNES` からのカスタム曲選択は可能 |
| ロック解除 | `MainStation.CheckSongLock` | Prefix | カスタム曲がロック表示 |
| 曲開始 | `MainStation.GAMESTART` | Prefix+Postfix | **カスタム曲開始不可**（Addressables 検査失敗） |
| 譜面 | `PlayBase.LoadStep` (関門, try), `Step.Load(byte[])` | Prefix / Postfix | テンプレート公式曲の譜面がそのまま出る |
| BGM | `AudioManager.LoadMusicSound` | Prefix | テンプレート曲の音楽が流れる |
| BGA | `BGAPlayer.NeedCommonBgaChecker`・`Load`, `GlobalFunc.DoesAssetExists`, `EyeCatchUI.PreparePreviewVideo` | Prefix | 共通/テンプレート BGA、プレビュー動画なし |
| ジャケット・カーテン | `SongDataCell.Init`, `MSListBox.UpdateDisplayContent`・`UpdateLevels`, `EyeCatchUI.UpdateSong`, `IngameSongInfoUI.OnShow`·`SetNumberImages`·`SetLevelType`·`SetInfoData`, `BGAPlayerLoader.SetInfoData`, `ResultDefaultGameInfo.SetData`, `SongListContent.GetEyecatchSprite`·`GetArcadeEyecatchSprite` | Prefix/Postfix | デフォルト画像・テンプレート難易度表示 |
| マルチ部屋作成画面 | `MultiStageCreateRoomPopup.SetSongInit` | Prefix (`ref songId`→公式テンプレート曲、`__state` で元 ID 記憶)+Postfix (タイトル・ジャケット復元) | 部屋作成画面のタイトル・ジャケットがテンプレート曲に見える（オフライン `DLCEntrys` 補強は別途: `OfflineStubPatches.EnsureOfflineDlcEntries`） |
| オフライン (Steam・DLC, v0.3.9) | `SteamManager.InitManager` (Prefix: `IsUseSteam=false` → `SteamAPI_RestartAppIfNecessary`・`SteamClient.Init` スキップ)、`CheckUseSteam`・`GetIsUseSteam` (false 返却)、`CheckAllDLCStatus` (`UnlockAllDlc=1` なら `dlcOwnedList` に公式 DLC 11 個、0[デフォルト] なら空リスト)、`IsDLCInstalled` (`UnlockAllDlc` 値返却、v0.3.13~) | Prefix (関門) | `InitManager` 失敗時は Steam 初期化が原本通りに戻り、Steam クライアントがないと終了する可能性あり（v0.3.9 以前の挙動）。DLC フック失敗時は原本が Steam 未初期化状態で Steamworks を照会する（動作未確認）。すべて `OfflineMode=1` のときのみ動作 |
| オフライン | `SteamManager.CheckTicket`, `NetworkManager.StartJwtCoroutine`·`SendHeartBeatRoutine`·`SendAuth`·`Send`, `MaintenanceManager.TitleCheck`·`MaintenanceCheck`·`AlramNetworkError`, `CommonUtil.SetPlayLogAtServer`, `NetworkManager.InitMultiCon` (v0.3.2、マルチ接続先を `127.0.0.1:1` へ変更 — `ConnectAsync` 直接フックはクラッシュ、`Task.Delay(-1)` 保留は UI フリーズ) | Prefix (関門) | **起動不可またはサーバー接続試行** — アップデート後にこのうち 1 つでも失敗したら `OfflineMode=0` にせず先に直すこと |
| プレイオプション | `PUMPPlayer.JudgeNote`·`JudgeLine`·`DrawStep`·`JudgeStep_PostProcess`, `PlayBase.StartSong`, `PlayerData.SaveUserPlayResult`·`TrimMainLog` (v0.3.20: `BlockSave=0` でもカスタム曲・AutoPlay・AllPerfect 保存遮断および `mainLog` カスタム曲汚染除去)、`NumberRoller.RollCombo(StatType, int, float)` (MaxScore 適用箇所)、`ArcadeResultUI.ApplyScoreCoroutine` (値変更なしの `[미처리 경로]` ログ専用) | Prefix/Postfix | AutoPlay/AllPerfect/BlockSave/SaveGuard/MaxScore/判定バーの該当機能のみオフ（v0.3.1 までの `CalcNewBestScore`・`ACCalcNewBestScore`・`ScoreRoller.InitData`、v0.3.4 までの `PlayBase.GetScoreAndAccuracy` [値型戻り値] フックは除去済み） |
| クリア演出猶予 | `PlayBase.<CoShowNoMiss>d__N.MoveNext` (`TargetMethod` で名前検索) | Prefix | PERFECT GAME 演出が曲の途中で出る |
| 一時停止 | `MainStage.PauseAllow` (getter), `InGameUI.callMenu` | Postfix / Prefix+Postfix | 部分譜面後に ESC 不可 |
| ノーツビジュアル | `SpliteScript.Init` (属性), `SpliteScript.LateUpdate`·`LongSpliteScript.LateUpdate` (動的, `AccessTools.DeclaredMethod`) | Postfix | Sway/Chaos/Sudden/Hidden/Fade/CustomNotes オフ。動的フック失敗は `[Patch]` ではなく `[NoteVisual] … 실패` 警告で出る |
| マラソン | `ResultUI.DoEscape`·`OnShow`·`OnHide` | Prefix/Postfix | マラソンオフ |
| ステージ寿命 | `MainStage.Start`·`SaveResult`·`OnDisable`·`OnDestroy`, `PUMPPlayer.JudgeStep_PostProcess` (判定集計) | Prefix/Postfix | config ホットリロード・オーバーレイ整理が効かない |
| オンライン結果保留 | `NetworkManager.Send` (`IsResultSubmission` 14 種、v0.3.20 拡大), `CommonUtil.SetPlayLogAtServer` (上記オフライン行と同じフック、`OfflineMode=0` のとき) | Prefix | カスタム曲・AutoPlay・AllPerfect 結果・プレイログ・アカウント変更要求がサーバーへ送信されるおそれあり — `OfflineMode=0` でも失敗時は `Error` ログ (`[OnlineGuard]`)、失敗時はオンラインプレイ禁止 |

## 5. ゲームアップデート後の点検手順

1. `appmanifest_2756930.acf` の `buildid` 確認 → `27638235`（2026-12-24 確認）でなければアップデートされた状態。この文書の RVA は 1.6.0（`26399668`）基準で Steam 版とは異なる。名前ベースのフックは `tools\smoke.ps1` で確認する
2. ゲームを MelonLoader で 1 回実行 → `MelonLoader\Il2CppAssemblies\` 再生成（Mod は一旦そのままでよい: 失敗パッチだけオフになり起動は継続する）
3. `Latest.log` で確認:
   - `[Build] …` 警告行（検証ビルドと異なる）。v0.3.11 から `파일 지문 불일치(GameAssembly N, metadata M)` も併せて出力される — Steam appmanifest がないコピーでもアップデートを検知する根拠
   - `[Patch] Harmony 패치 N/66개 적용, 실패 M개 [그룹 K개, …]` — 失敗クラス名と機能グループ（外側クラス名）別の件数
   - `[Patch] 적용 실패 … JIT 실패 — MissingFieldException` のような行 (v0.3.6) — 対象メソッドはそのままだがパッチ本体が使う interop フィールド・メソッドが消えた状態。そのパッチは掛からず原本がそのまま動く。メッセージの `타입.메서드` を見て変わったメンバーを新ダンプから探すこと
   - `[Patch] 사전 JIT 점검에서 도우미 N곳…` 警告 (v0.3.6) — パッチが呼ぶヘルパー（パーサー・オーバーレイ等）が interop と合っていない
   - `[Patch] 오프라인 스텁 패치 N개 적용 실패`、`[OnlineGuard] 온라인 결과 보호 패치 N개 적용 실패`、または `[SaveGuard] 로컬 세이브 보호 패치 N개 적용 실패` **エラー** (v0.3.4 / v0.3.20 / v0.3.21) — この行があれば 6 番を先に解決すること
   - `[OverlayUI]`/`[Marathon] 매 프레임 갱신 중 예외` 警告 (v0.3.4) — オーバーレイ・マラソンが使うフィールドや入力 API が変わった状態
   - `[Patch] 적용 실패 … 대상 메서드 0개` 警告 (v0.3.26) — `TargetMethod` がアップデート後に 1 つもメソッドを見つけられなかった（コルーチン・ネスト型名変更等）。以前は成功扱いになっていたケース
   - `[CustomChannel] 게임이 채널 값 99을(를) 정의하고 있어 …` 警告 (v0.3.32) — ゲームに新チャンネルが増えた。CUSTOM タブは別値へ自動移動するため動作は維持されるが、チャンネル一覧を確認すること
   - `[OnlineGuard] 목록에 없는 쓰기 명령 …` 警告 (v0.3.34) — 新しい `NetCommand` が増えた。結果送信なら `OfflineStubPatches.IsResultSubmission`・`BuildStubResponse` 一覧へ、そうでなければ例外一覧へ入れること
   - `[Build] JUDGE 열거형 순서가 검증 빌드와 다릅니다 …` 警告 (v0.3.39) — 判定値がずれた。`Mod.ExpectedJudgeNames`、`Mod.JudgeCounts` インデックス、`GameplayOptionPatches` の `(JUDGE)0` 注入、オーバーレイ判定表示を新しい値に合わせること
   - `[Build] NetCommand 열거형 순서가 검증 빌드와 다릅니다 …` 警告 (v0.3.42) — サーバーコマンド値がずれた。`OfflineStubPatches.BuildStubResponse`・`IsResultSubmission` の `case` が数値としてコンパイルされているため、別コマンドにスタブ応答・保留が掛かる。`Mod.ExpectedNetCommandNames` を新ダンプ順に変えて両リストを再照合すること（直す前にオンライン接続禁止）。照合した順序は同じで名前数だけが 1.6.0（`JUDGE` 17 個、`NetCommand` 42 個）と異なる場合は `… 열거형 이름 수가 검증 빌드와 다릅니다(17 → N …)` 情報行のみ出力される（v0.3.49 基準。v0.3.42〜v0.3.48 の `JUDGE … 값 12개가 끝에 추가됐습니다` 情報行は誤検知だった）
   - ビジュアル機能をオンにした曲で `[NoteVisual] … 찾지 못해` / `… 실패` 警告（動的フック）
4. 失敗クラスを §4 表から探し、対象メソッドを新ダンプ（`il2cpp_dump`、ModdingSupportTool `search_reference`）で再特定する。名前が変わっただけならパッチ属性だけ直せばよい
5. `dotnet build … -c Release` — interop シグネチャが変わったメソッドはコンパイルエラーとして現れる（interop 未生成なら `CheckGameReferences` が原因メッセージを出す）
6. オフラインフック 15 種（§4「オフライン」2 行: Steam・DLC 5 種 + サーバー 10 種、マルチ WebSocket 遮断含む）がすべて適用されるまでは `OfflineMode=1` 維持 + オンライン接続禁止
7. カスタム曲 1 曲（選曲 → プレイ → リザルト）実機確認後、`SafePatcher.VerifiedSteamBuildId`/`VerifiedGameVersion`/`VerifiedGameAssemblySize`/`VerifiedMetadataSize`、`Mod.ExpectedJudgeNames`/`VerifiedJudgeNameCount`/`ExpectedNetCommandNames`（新ダンプの `JUDGE`・`NetCommand` 順・名前数）、[AGENTS.md](../AGENTS.md)、[environment-and-offline.md](../docs/handover/environment-and-offline.md)、[verification-history.md](../docs/handover/verification-history.md)、本文書タイトルのビルド番号を更新
8. RVA が必要な解析（§1〜3 表）は新しい `GameAssembly.dll` 基準で取り直す必要がある

## 注意（推定含む）

- `NetworkManager`、`MultiStage`、`GameBeginPacket/GameEndPacket`、`PlayerNetInfo` 等が存在するため**オンライン記録・マルチ機能がある。** スコア/判定を変えるパッチはオンライン記録汚染・アカウント制裁のリスクがあるため、スケルトンは**読み取り専用 Postfix（ログ）** のみ入れた。
- v0.3.8 までは DLC 確認（`IsDLCInstalled`）に触れていなかった。v0.3.9 から `OfflineMode=1` のときのみ Steam 初期化・DLC 所有確認をローカル処理する（サーバー・Steam 終了に備えた保存目的、§4 表）。`OfflineMode=0` なら原本そのまま。
