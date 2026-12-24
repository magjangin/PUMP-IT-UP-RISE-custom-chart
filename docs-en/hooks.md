[한국어](../docs/hooks.md) · [English](../docs-en/hooks.md) · [日本語](../docs-ja/hooks.md) · [简体中文](../docs-zh-CN/hooks.md)

> This is a translation of the Korean document.

# Hooking Candidates — PUMP IT UP RISE (Steam buildid 26399668, GameAssembly.dll 2025-11-05)

> RVAs are based on this build and all change when the game updates (Harmony patches hook by name and are unaffected; only native hooks using raw RVAs are affected).
> **Confirmed** = body read via REA pseudocode (`logs\*.rea.c`). **Signature only** = only DummyDll declaration seen, body uninspected.

## 1. Play Judgment & Scoring (`PIUMobileStepDLL.PUMPPlayer : Step`)

| Method | RVA | Status | Role |
|---|---|---|---|
| `bool JudgeNote(int bank, int index, ref Note note, int grade)` (override, slot 4) | 0x799AD0 | Confirmed | Entry for judging 1 note. Skips judgment if `_mod(+0x198)+0x46` is false. Sets judge mark (`+0x14 \|= 2`) on the note, then calls `JudgeUnit` |
| `bool JudgeUnit(int bank, int grade, bool bVisible, bool bNoMiss, int noteCount, int longNoteCount, int altSkinCount, bool playSound)` | 0x79A210 | Signature only | Shared handling for `JudgeNote`/`JudgeLine` |
| `void JudgeStep_PostProcess(int bank, JUDGE judgement, int noteCount, bool bJudgeLong, float factor)` | 0x79A7B0 | Confirmed | **Aggregates every single judgment.** Increments `_stat[bank,judgement]++`, adjusts combo (idx `0x12`) / miss-combo (`0x14`), accumulates score (idx `0xD`), updates `_scoreJudge(+0x164)`, and sets `_playBase+0xE0=true` when all notes are judged. **Top-priority Postfix point for observing judgment events** |
| `int GetScore(int judgment, int combo, int noteNum, int isLongNote)` | 0x79B1F0 | Confirmed | Per-judgment score. Score table `int[6] = {1000, 1000, 500, 100, -200, -500}` (verified in `global-metadata.dat` at offset `0x97E3F0`; index 5 is unused because `4 < judgment` returns 0; judgment accuracy `float[5] = {1, 0.7, 0.3, 0.1, 0}` @`0x97E570`), Perfect/Great + `combo>50` → +1000, 3 simultaneous notes ×1.5, 4+ notes ×2, hold Miss −300 |
| `bool JudgeLine(int Bank, Note[] pLine, int Grade, Position processingPos)` (override, slot 7) | 0x799C80 | Signature only | Judges one row (simultaneous notes) |
| `void SetJudgeTiming(float delay = 2.5f)` | 0x7992B0 | Signature only | Sets judgment timing window |
| `void CalcScore_PostPlaying(int enchantLv)` | 0x79C170 | Signature only | Post-play score calculation |
| `bool CalcNewBestScore()` / `ACCalcNewBestScore()` | 0x79BD00 / 0x79B770 | Signature only | New best record check |
| `void SetDefaultHighSpeed(float speed)` / `SpeedProc()` | 0x797960 / 0x798B10 | Signature only | Speed multiplier |

`JUDGE` enum: `0 Perfect`, `1 Great`, `2 Good`, `3 Bad`, `4 Miss` (`src_dummy\PIUMobileStepDLL\JUDGE.cs`).
Fields: `_stat int[,] @0xD8`, `_scoreJudge float @0x164`, `_playBase PlayBase @0x180`, `_mod GameModifier @0x198`.

## 2. Stage Flow (`MainStage`, `PlayBase`, `StateManager`)

| Method | RVA | Status | Role |
|---|---|---|---|
| `MainStage.Start()` | 0x67F5C0 | Signature only | In-game scene start |
| `MainStage.Update()` | 0x67FEE0 | Signature only | Per frame |
| `MainStage.CheckGameOver()` | 0x680D60 | Signature only | Game-over check |
| `MainStage.SaveResult()` | 0x680FB0 | Confirmed | Sets `this+0x50=true`; if current State is not `State_101_DivisionChallenge`, starts `CoMakeResult` coroutine → **Song end / result screen entry point** |
| `PlayBase.StartSong()` | 0x6915A0 | Signature only | Starts song playback |
| `PlayBase.NoteEff(int idx, int grade)` | 0x692FD0 | Signature only | Displays judgment effect |
| `StateManager.SetState(State newState)` | 0x7D8DA0 | Signature only | Screen (`State_XXX`) transition — for tracking scene flow |

## 3. Title & Platform

| Method | RVA | Status | Role |
|---|---|---|---|
| `TitleMain.OnShow(params object[] values)` (override) | 0x641810 | Signature only | Enters title screen |
| `SteamManager.Awake()` / `InitManager(Action)` (async) | 0x7DA400 / 0x7DA690 | Signature only | Steam initialization |
| `SteamManager.CheckTicket(Action)` (async Task) | 0x7DA8B0 | Signature only | Auth ticket check (inferred online login) |
| `SteamManager.CheckAllDLCStatus()` | 0x7DB090 | Signature only | DLC ownership check |
| `SteamManager.IsDLCInstalled(uint appID)` | 0x7DBA90 | Signature only | DLC installation check |

## 4. PIURiseCustom v0.3.50 Actual Patch List (66 Attribute-Based + 2 Dynamic)

v0.3.2 had 63 (2026-11-23 live boot 63/63); v0.3.3 had 61; v0.3.4 had 61; v0.3.5 removed the log-only `PlayBase.GetScoreAndAccuracy` hook (returns value type → boxing crash risk, 0 invocations) to 60; v0.3.9 added 5 Steam init / DLC ownership hooks to 65 (same through v0.3.19); v0.3.20 added 1 `PlayerData.TrimMainLog` guard to reach **66**. Starting in v0.3.3, the 2 note-visual `LateUpdate` hooks are excluded from `SafePatcher`'s count and attach in `MainStage.Start` only when at least one visual feature is enabled (`NoteVisualPatches.LateUpdateHooks.Sync`).

Attached by **name** rather than RVA. After a game update, look up any class name appearing in `[Patch] … 실패` logs in this table to assess the affected feature.
"Gate" denotes a Prefix deciding whether the original runs—failure or exceptions here can break that entire screen.

| Feature | Target Method(s) | Kind | Impact on Failure |
|---|---|---|---|
| Song Injection | `Mk2SongLoader.CacheSongTable` / `CacheArcadeSongTable` | Prefix (gate, try-isolated) / Postfix | Custom songs missing from list; official songs unaffected |
| CUSTOM Channel | `Mk2SongLoader.CacheAllChannels`, `IsEmpty`, `GetChannelSongList`, `NewChannelListUI.InitializeListForBoxes`, `StartSelectedChannelAni`, `NewChannelListBox.UpdateChannelSprite` | Prefix / Postfix | Missing `CUSTOM` tab or broken label; custom songs still selectable in `ALL TUNES` |
| Unlock | `MainStation.CheckSongLock` | Prefix | Custom songs shown as locked |
| Song Start | `MainStation.GAMESTART` | Prefix + Postfix | **Cannot start custom songs** (Addressables check fails) |
| Chart | `PlayBase.LoadStep` (gate, try), `Step.Load(byte[])` | Prefix / Postfix | Template official song chart loads instead |
| BGM | `AudioManager.LoadMusicSound` | Prefix | Template song audio plays instead |
| BGA | `BGAPlayer.NeedCommonBgaChecker`, `Load`, `GlobalFunc.DoesAssetExists`, `EyeCatchUI.PreparePreviewVideo` | Prefix | Common/template BGA plays; no preview video |
| Jackets & Curtains | `SongDataCell.Init`, `MSListBox.UpdateDisplayContent`, `UpdateLevels`, `EyeCatchUI.UpdateSong`, `IngameSongInfoUI.OnShow`, `SetNumberImages`, `SetLevelType`, `SetInfoData`, `BGAPlayerLoader.SetInfoData`, `ResultDefaultGameInfo.SetData`, `SongListContent.GetEyecatchSprite`, `GetArcadeEyecatchSprite` | Prefix / Postfix | Default artwork and template difficulty shown |
| Multiplayer Room Create | `MultiStageCreateRoomPopup.SetSongInit` | Prefix (`ref songId` → official template song, saves original ID in `__state`) + Postfix (restores title & jacket) | Room create title/jacket shows template song (offline `DLCEntrys` fix is separate: `OfflineStubPatches.EnsureOfflineDlcEntries`) |
| Offline (Steam & DLC, v0.3.9) | `SteamManager.InitManager` (Prefix: `IsUseSteam=false` → skips `SteamAPI_RestartAppIfNecessary` & `SteamClient.Init`), `CheckUseSteam` / `GetIsUseSteam` (returns false), `CheckAllDLCStatus` (if `UnlockAllDlc=1`, populates `dlcOwnedList` with 11 official DLCs; if 0 [default], empty list), `IsDLCInstalled` (returns `UnlockAllDlc`, v0.3.13+) | Prefix (gate) | If `InitManager` fails, Steam init falls back to original and may exit without Steam client (pre-v0.3.9 behavior); if DLC hooks fail, original queries Steamworks with Steam uninitialized (untested). All active only when `OfflineMode=1` |
| Offline | `SteamManager.CheckTicket`, `NetworkManager.StartJwtCoroutine`, `SendHeartBeatRoutine`, `SendAuth`, `Send`, `MaintenanceManager.TitleCheck`, `MaintenanceCheck`, `AlramNetworkError`, `CommonUtil.SetPlayLogAtServer`, `NetworkManager.InitMultiCon` (v0.3.2, swaps MP target to `127.0.0.1:1` — direct `ConnectAsync` hook crashes, `Task.Delay(-1)` stalls UI) | Prefix (gate) | **Cannot boot or attempts server connection** — if any fails after an update, fix it before setting `OfflineMode=0` |
| Play Options | `PUMPPlayer.JudgeNote`, `JudgeLine`, `DrawStep`, `JudgeStep_PostProcess`, `PlayBase.StartSong`, `PlayerData.SaveUserPlayResult`, `TrimMainLog` (v0.3.20: blocks custom/AutoPlay/AllPerfect saves even if `BlockSave=0` and prevents `mainLog` custom-song pollution), `NumberRoller.RollCombo(StatType, int, float)` (where `MaxScore` applies), `ArcadeResultUI.ApplyScoreCoroutine` (non-mutating `[미처리 경로]` log only) | Prefix / Postfix | Only AutoPlay / AllPerfect / BlockSave / SaveGuard / MaxScore / Judgment Bar disable (v0.3.1 `CalcNewBestScore` / `ACCalcNewBestScore` / `ScoreRoller.InitData` and v0.3.4 `PlayBase.GetScoreAndAccuracy` [value-type return] hooks were removed) |
| Clear Effect Delay | `PlayBase.<CoShowNoMiss>d__N.MoveNext` (name lookup via `TargetMethod`) | Prefix | PERFECT GAME banner triggers mid-song |
| Pause | `MainStage.PauseAllow` (getter), `InGameUI.callMenu` | Postfix / Prefix + Postfix | Cannot press ESC after partial chart |
| Note Visuals | `SpliteScript.Init` (attribute), `SpliteScript.LateUpdate` / `LongSpliteScript.LateUpdate` (dynamic, `AccessTools.DeclaredMethod`) | Postfix | Sway/Chaos/Sudden/Hidden/Fade/CustomNotes disabled. Dynamic hook failure logs `[NoteVisual] … 실패` warning instead of `[Patch]` |
| Marathon | `ResultUI.DoEscape`, `OnShow`, `OnHide` | Prefix / Postfix | Marathon disabled |
| Stage Lifecycle | `MainStage.Start`, `SaveResult`, `OnDisable`, `OnDestroy`, `PUMPPlayer.JudgeStep_PostProcess` (judgment count) | Prefix / Postfix | Config hot-reload and overlay cleanup fail |
| Online Result Guard | `NetworkManager.Send` (`IsResultSubmission` 14 types, expanded v0.3.20), `CommonUtil.SetPlayLogAtServer` (same hook as offline row above when `OfflineMode=0`) | Prefix | Custom/AutoPlay/AllPerfect results, play logs, or account mutations could be sent to server — logs `Error` (`[OnlineGuard]`) on failure even with `OfflineMode=0`; do not play online if failed |

## 5. Post-Update Verification Procedure

1. Check `buildid` in `appmanifest_2756930.acf` → if not `27638235` (verified 2026-12-24), the game updated. The RVAs in this document are for 1.6.0 (`26399668`) and differ from the Steam build; verify the name-based hooks with `tools\smoke.ps1`
2. Launch once with MelonLoader → regenerates `MelonLoader\Il2CppAssemblies\` (you can leave the mod in place: failed patches simply disable and boot continues)
3. Inspect `Latest.log`:
   - `[Build] …` warning line (differs from verified build). Since v0.3.11, also prints `파일 지문 불일치(GameAssembly N, metadata M)` — catches updates even in standalone copies without Steam appmanifest
   - `[Patch] Harmony 패치 N/66개 적용, 실패 M개 [그룹 K개, …]` — failed class names and per-feature-group (outer class) counts
   - Lines like `[Patch] 적용 실패 … JIT 실패 — MissingFieldException` (v0.3.6) — target method still exists, but an interop field/method used inside the patch body disappeared. That patch does not attach and the original runs as-is. Check `타입.메서드` in the message and locate the renamed member in the new dump
   - `[Patch] 사전 JIT 점검에서 도우미 N곳…` warning (v0.3.6) — helpers called by patches (parsers, overlays, etc.) do not match interop
   - `[Patch] 오프라인 스텁 패치 N개 적용 실패`, `[OnlineGuard] 온라인 결과 보호 패치 N개 적용 실패`, or `[SaveGuard] 로컬 세이브 보호 패치 N개 적용 실패` **Error** (v0.3.4 / v0.3.20 / v0.3.21) — if present, resolve Step 6 first
   - `[OverlayUI]`/`[Marathon] 매 프레임 갱신 중 예외` warning (v0.3.4) — fields or input APIs used by overlay/marathon changed
   - `[Patch] 적용 실패 … 대상 메서드 0개` warning (v0.3.26) — `TargetMethod` found zero methods after update (renamed coroutine/nested type, etc.; previously counted as success)
   - `[CustomChannel] 게임이 채널 값 99을(를) 정의하고 있어 …` warning (v0.3.32) — the game added a new channel. The `CUSTOM` tab automatically shifts to another unused value so it keeps working, but check the channel list
   - `[OnlineGuard] 목록에 없는 쓰기 명령 …` warning (v0.3.34) — a new `NetCommand` appeared. Add to `OfflineStubPatches.IsResultSubmission` / `BuildStubResponse` if it submits results, or to the allowlist otherwise
   - `[Build] JUDGE 열거형 순서가 검증 빌드와 다릅니다 …` warning (v0.3.39) — judgment values shifted. Update `Mod.ExpectedJudgeNames`, `Mod.JudgeCounts` indices, `(JUDGE)0` injection in `GameplayOptionPatches`, and overlay judgment display to match the new values
   - `[Build] NetCommand 열거형 순서가 검증 빌드와 다릅니다 …` warning (v0.3.42) — server command values shifted. Because `case` labels in `OfflineStubPatches.BuildStubResponse` / `IsResultSubmission` compile to integers, stub responses/guards hit the wrong commands. Update `Mod.ExpectedNetCommandNames` to the new dump order and re-verify both lists (do not go online before fixing). If the compared order matches and only the total count differs from 1.6.0 (`JUDGE` 17, `NetCommand` 42), only an info line `… 열거형 이름 수가 검증 빌드와 다릅니다(17 → N …)` appears (as of v0.3.49; the `JUDGE … 값 12개가 끝에 추가됐습니다` info line in v0.3.42–v0.3.48 was a false positive)
   - `[NoteVisual] … 찾지 못해` / `… 실패` warning on songs with visual features enabled (dynamic hook)
4. Find failed classes in the §4 table and look up the target methods in the new dump (`il2cpp_dump`, ModdingSupportTool `search_reference`). If only names changed, update the patch attributes
5. `dotnet build … -c Release` — methods whose interop signature changed surface as compile errors (`CheckGameReferences` prints the cause if interop wasn't generated)
6. Keep `OfflineMode=1` and stay offline until all 15 offline hooks (§4's two "Offline" rows: 5 Steam/DLC + 10 server, including MP WebSocket block) apply cleanly
7. After live-verifying 1 custom song (select → play → result), update `SafePatcher.VerifiedSteamBuildId`/`VerifiedGameVersion`/`VerifiedGameAssemblySize`/`VerifiedMetadataSize`, `Mod.ExpectedJudgeNames`/`VerifiedJudgeNameCount`/`ExpectedNetCommandNames` (order & counts from the new dump), [AGENTS.md](../AGENTS.md), [environment-and-offline.md](../docs/handover/environment-and-offline.md), [verification-history.md](../docs/handover/verification-history.md), and the build number in this document's title
8. Analyses requiring raw RVAs (tables in §1–3) must be re-extracted against the new `GameAssembly.dll`

## Notes (Including Inferred Details)

- Classes such as `NetworkManager`, `MultiStage`, `GameBeginPacket/GameEndPacket`, and `PlayerNetInfo` show **online score recording and multiplayer exist.** Because patches altering score/judgment risk polluting online leaderboards or triggering account penalties, the skeleton uses **read-only Postfix (logging)** hooks only.
- Up through v0.3.8, DLC checks (`IsDLCInstalled`) were left untouched. Starting with v0.3.9, Steam init and DLC ownership checks are handled locally only when `OfflineMode=1` (for preservation in case servers/Steam shut down, §4 table). When `OfflineMode=0`, original behavior is untouched.
