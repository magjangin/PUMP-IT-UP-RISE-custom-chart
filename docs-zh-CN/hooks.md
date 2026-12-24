[한국어](../docs/hooks.md) · [English](../docs-en/hooks.md) · [日本語](../docs-ja/hooks.md) · [简体中文](../docs-zh-CN/hooks.md)

> 本文档为韩语原版的翻译。

# 挂钩候选 — PUMP IT UP RISE (Steam buildid 26399668, GameAssembly.dll 2025-11-05)

> RVA 基于此构建，游戏更新后将全部改变（Harmony 补丁按名称挂钩不受影响，仅直接使用 RVA 的原生钩子受影响）。
> **已确认** = 已通过 REA 伪代码阅读函数体（`logs\*.rea.c`）。**仅签名** = 仅看过 DummyDll 声明，未确认函数体。

## 1. 游玩判定·计分 (`PIUMobileStepDLL.PUMPPlayer : Step`)

| 方法 | RVA | 状态 | 职责 |
|---|---|---|---|
| `bool JudgeNote(int bank, int index, ref Note note, int grade)` (override, slot 4) | 0x799AD0 | 已确认 | 单个音符判定入口。若 `_mod(+0x198)+0x46` 为 false 则不判定。给音符打上判定标记（`+0x14 \|= 2`）后调用 `JudgeUnit` |
| `bool JudgeUnit(int bank, int grade, bool bVisible, bool bNoMiss, int noteCount, int longNoteCount, int altSkinCount, bool playSound)` | 0x79A210 | 仅签名 | `JudgeNote`/`JudgeLine` 公共处理 |
| `void JudgeStep_PostProcess(int bank, JUDGE judgement, int noteCount, bool bJudgeLong, float factor)` | 0x79A7B0 | 已确认 | **每次判定进行汇总。** `_stat[bank,judgement]++`、增减连击 (idx `0x12`)/失误连击 (`0x14`)、累加分数 (idx `0xD`)、更新 `_scoreJudge(+0x164)`、全部音符判定完毕时置 `_playBase+0xE0=true`。**观察判定事件的首选 Postfix 位置** |
| `int GetScore(int judgment, int combo, int noteNum, int isLongNote)` | 0x79B1F0 | 已确认 | 各判定分值。分值表 `int[6] = {1000, 1000, 500, 100, -200, -500}`（已在 `global-metadata.dat` 偏移 `0x97E3F0` 确认，索引 5 因 `4 < judgment` 返回 0 而未使用；判定准确度 `float[5] = {1, 0.7, 0.3, 0.1, 0}` @`0x97E570`），Perfect/Great + `combo>50` → +1000，同押 3 键 ×1.5，4 键及以上 ×2，长条 Miss −300 |
| `bool JudgeLine(int Bank, Note[] pLine, int Grade, Position processingPos)` (override, slot 7) | 0x799C80 | 仅签名 | 单行（同押音符）判定 |
| `void SetJudgeTiming(float delay = 2.5f)` | 0x7992B0 | 仅签名 | 设置判定时间窗口 |
| `void CalcScore_PostPlaying(int enchantLv)` | 0x79C170 | 仅签名 | 游玩结束后分数计算 |
| `bool CalcNewBestScore()` / `ACCalcNewBestScore()` | 0x79BD00 / 0x79B770 | 仅签名 | 是否刷新最高记录判定 |
| `void SetDefaultHighSpeed(float speed)` / `SpeedProc()` | 0x797960 / 0x798B10 | 仅签名 | 倍速 |

`JUDGE` 枚举：`0 Perfect`、`1 Great`、`2 Good`、`3 Bad`、`4 Miss`（`src_dummy\PIUMobileStepDLL\JUDGE.cs`）。
字段：`_stat int[,] @0xD8`、`_scoreJudge float @0x164`、`_playBase PlayBase @0x180`、`_mod GameModifier @0x198`。

## 2. 舞台流程 (`MainStage`, `PlayBase`, `StateManager`)

| 方法 | RVA | 状态 | 职责 |
|---|---|---|---|
| `MainStage.Start()` | 0x67F5C0 | 仅签名 | 局内场景开始 |
| `MainStage.Update()` | 0x67FEE0 | 仅签名 | 每帧更新 |
| `MainStage.CheckGameOver()` | 0x680D60 | 仅签名 | 判定 Game Over |
| `MainStage.SaveResult()` | 0x680FB0 | 已确认 | 置 `this+0x50=true`，若当前 State 不为 `State_101_DivisionChallenge` 则启动 `CoMakeResult` 协程 → **曲终/进入结算界面入口** |
| `PlayBase.StartSong()` | 0x6915A0 | 仅签名 | 开始播放曲目 |
| `PlayBase.NoteEff(int idx, int grade)` | 0x692FD0 | 仅签名 | 显示判定特效 |
| `StateManager.SetState(State newState)` | 0x7D8DA0 | 仅签名 | 界面 (`State_XXX`) 切换 — 用于追踪场景流转 |

## 3. 标题·平台

| 方法 | RVA | 状态 | 职责 |
|---|---|---|---|
| `TitleMain.OnShow(params object[] values)` (override) | 0x641810 | 仅签名 | 进入标题界面 |
| `SteamManager.Awake()` / `InitManager(Action)` (async) | 0x7DA400 / 0x7DA690 | 仅签名 | Steam 初始化 |
| `SteamManager.CheckTicket(Action)` (async Task) | 0x7DA8B0 | 仅签名 | 校验认证票据（推测为在线登录） |
| `SteamManager.CheckAllDLCStatus()` | 0x7DB090 | 仅签名 | DLC 拥有状态检查 |
| `SteamManager.IsDLCInstalled(uint appID)` | 0x7DBA90 | 仅签名 | DLC 安装检查 |

## 4. PIURiseCustom v0.3.50 实际补丁列表（基于特性 66 个 + 动态 2 个）

v0.3.2 为 63 个（2026-11-23 实机启动 63/63），v0.3.3 为 61 个，v0.3.4 亦为 61 个，v0.3.5 移除仅打日志的 `PlayBase.GetScoreAndAccuracy` 钩子（返回值类型 → 装箱崩溃风险，调用 0 次）降至 60 个，v0.3.9 新增 5 个 Steam 初始化·DLC 拥有处理钩子增至 65 个（至 v0.3.19 相同），v0.3.20 新增 1 个 `PlayerData.TrimMainLog` 防护达到 **66 个**。自 v0.3.3 起，2 个音符视觉 `LateUpdate` 钩子不再计入 `SafePatcher` 统计，仅当至少启用一项视觉功能时才会在 `MainStage.Start` 中挂载（`NoteVisualPatches.LateUpdateHooks.Sync`）。

按**名称**而非 RVA 挂钩。游戏更新后，从下表查找 `[Patch] … 실패` 日志中出现的类名即可判断受影响的功能。
“关口”指 Prefix 直接决定原方法是否执行的位置——此处失败或抛异常可能导致对应界面本身崩溃。

| 功能 | 目标方法 | 类型 | 失败时影响 |
|---|---|---|---|
| 曲目注入 | `Mk2SongLoader.CacheSongTable` / `CacheArcadeSongTable` | Prefix (关口, try 隔离)・Postfix | 自制曲目不出现在列表中，官方曲目正常 |
| CUSTOM 频道 | `Mk2SongLoader.CacheAllChannels`·`IsEmpty`·`GetChannelSongList`、`NewChannelListUI.InitializeListForBoxes`·`StartSelectedChannelAni`、`NewChannelListBox.UpdateChannelSprite` | Prefix/Postfix | 缺失 CUSTOM 标签页或标签损坏；仍可在 `ALL TUNES` 中选择自制曲目 |
| 解锁 | `MainStation.CheckSongLock` | Prefix | 自制曲目显示为未解锁 |
| 开始曲目 | `MainStation.GAMESTART` | Prefix+Postfix | **无法开始自制曲目**（Addressables 检查失败） |
| 谱面 | `PlayBase.LoadStep` (关口, try)、`Step.Load(byte[])` | Prefix / Postfix | 直接加载模板官方曲谱面 |
| BGM | `AudioManager.LoadMusicSound` | Prefix | 直接播放模板曲目音乐 |
| BGA | `BGAPlayer.NeedCommonBgaChecker`·`Load`、`GlobalFunc.DoesAssetExists`、`EyeCatchUI.PreparePreviewVideo` | Prefix | 显示通用/模板 BGA，无预览视频 |
| 封面·加载幕 | `SongDataCell.Init`、`MSListBox.UpdateDisplayContent`·`UpdateLevels`、`EyeCatchUI.UpdateSong`、`IngameSongInfoUI.OnShow`·`SetNumberImages`·`SetLevelType`·`SetInfoData`、`BGAPlayerLoader.SetInfoData`、`ResultDefaultGameInfo.SetData`、`SongListContent.GetEyecatchSprite`·`GetArcadeEyecatchSprite` | Prefix/Postfix | 显示默认图片与模板难度 |
| 多人建房窗口 | `MultiStageCreateRoomPopup.SetSongInit` | Prefix (`ref songId`→官方模板曲，`__state` 记住原 ID)+Postfix (恢复标题·封面) | 建房窗口标题·封面显示为模板曲（离线 `DLCEntrys` 补全另见 `OfflineStubPatches.EnsureOfflineDlcEntries`） |
| 离线 (Steam·DLC, v0.3.9) | `SteamManager.InitManager` (Prefix：`IsUseSteam=false` → 跳过 `SteamAPI_RestartAppIfNecessary`·`SteamClient.Init`)、`CheckUseSteam`·`GetIsUseSteam` (返回 false)、`CheckAllDLCStatus` (`UnlockAllDlc=1` 时向 `dlcOwnedList` 写入 11 个官方 DLC，0[默认] 时为空列表)、`IsDLCInstalled` (返回 `UnlockAllDlc` 值，v0.3.13~) | Prefix (关口) | `InitManager` 失败时 Steam 初始化回退为原版，无 Steam 客户端可能退出（v0.3.9 之前行为）；DLC 钩子失败时原版会在未初始化 Steam 的情况下查询 Steamworks（行为未确认）。全部仅在 `OfflineMode=1` 时生效 |
| 离线 | `SteamManager.CheckTicket`、`NetworkManager.StartJwtCoroutine`·`SendHeartBeatRoutine`·`SendAuth`·`Send`、`MaintenanceManager.TitleCheck`·`MaintenanceCheck`·`AlramNetworkError`、`CommonUtil.SetPlayLogAtServer`、`NetworkManager.InitMultiCon` (v0.3.2，将联机目标改为 `127.0.0.1:1` — 直接挂钩 `ConnectAsync` 会崩溃，挂起 `Task.Delay(-1)` 会卡死 UI) | Prefix (关口) | **无法启动或尝试连接服务器** — 更新后若其中任一项失败，切勿设为 `OfflineMode=0`，须先修复 |
| 游玩选项 | `PUMPPlayer.JudgeNote`·`JudgeLine`·`DrawStep`·`JudgeStep_PostProcess`、`PlayBase.StartSong`、`PlayerData.SaveUserPlayResult`·`TrimMainLog` (v0.3.20：即使 `BlockSave=0` 也拦截自制曲·AutoPlay·AllPerfect 保存并清除 `mainLog` 自制曲污染)、`NumberRoller.RollCombo(StatType, int, float)` (MaxScore 生效点)、`ArcadeResultUI.ApplyScoreCoroutine` (不改值仅用于 `[미처리 경로]` 日志) | Prefix/Postfix | 仅关闭对应的 AutoPlay/AllPerfect/BlockSave/SaveGuard/MaxScore/判定条功能（v0.3.1 之前的 `CalcNewBestScore`·`ACCalcNewBestScore`·`ScoreRoller.InitData` 与 v0.3.4 之前的 `PlayBase.GetScoreAndAccuracy`[返回值类型] 钩子已移除） |
| 通关演出延迟 | `PlayBase.<CoShowNoMiss>d__N.MoveNext` (通过 `TargetMethod` 按名查找) | Prefix | 曲目中途就弹出 PERFECT GAME 演出 |
| 暂停 | `MainStage.PauseAllow` (getter)、`InGameUI.callMenu` | Postfix / Prefix+Postfix | 半途谱面后无法按 ESC |
| 音符视觉 | `SpliteScript.Init` (特性)、`SpliteScript.LateUpdate`·`LongSpliteScript.LateUpdate` (动态，`AccessTools.DeclaredMethod`) | Postfix | Sway/Chaos/Sudden/Hidden/Fade/CustomNotes 关闭。动态钩子失败时不报 `[Patch]`，而是报 `[NoteVisual] … 실패` 警告 |
| 马拉松 | `ResultUI.DoEscape`·`OnShow`·`OnHide` | Prefix/Postfix | 马拉松模式关闭 |
| 舞台生命周期 | `MainStage.Start`·`SaveResult`·`OnDisable`·`OnDestroy`、`PUMPPlayer.JudgeStep_PostProcess` (判定汇总) | Prefix/Postfix | config 热重载与悬浮层清理失效 |
| 在线成绩拦截 | `NetworkManager.Send` (`IsResultSubmission` 14 种，v0.3.20 扩展)、`CommonUtil.SetPlayLogAtServer` (与上方离线行同一钩子，在 `OfflineMode=0` 时) | Prefix | 自制曲·AutoPlay·AllPerfect 成绩·游玩日志·账号变更请求可能被发往服务器 — 即使 `OfflineMode=0`，失败也会输出 `Error` 日志 (`[OnlineGuard]`)，失败时严禁在线游玩 |

## 5. 游戏更新后的检查流程

1. 检查 `appmanifest_2756930.acf` 的 `buildid` → 若非 `27638235`（2026-12-24 已验证）则表示已更新。本文档的 RVA 以 1.6.0（`26399668`）为准，与 Steam 版不同；按名称挂接的钩子用 `tools\smoke.ps1` 验证
2. 用 MelonLoader 启动一次游戏 → 重新生成 `MelonLoader\Il2CppAssemblies\`（模组暂留原位即可：失败补丁会自动关闭并继续启动）
3. 在 `Latest.log` 中检查：
   - `[Build] …` 警告行（与已验证构建不同）。自 v0.3.11 起同时输出 `파일 지문 불일치(GameAssembly N, metadata M)` — 即使在没有 Steam appmanifest 的副本中也能识别更新
   - `[Patch] Harmony 패치 N/66개 적용, 실패 M개 [그룹 K개, …]` — 失败类名与按功能组（外层类名）统计的数量
   - 类似 `[Patch] 적용 실패 … JIT 실패 — MissingFieldException` 的行 (v0.3.6) — 目标方法仍在，但补丁体用到的 interop 字段·方法消失了。该补丁不会挂载，原方法照常运行。查看消息中的 `타입.메서드`，在新转储中查找变更成员
   - `[Patch] 사전 JIT 점검에서 도우미 N곳…` 警告 (v0.3.6) — 补丁调用的辅助类（解析器·悬浮层等）与 interop 不匹配
   - `[Patch] 오프라인 스텁 패치 N개 적용 실패`、`[OnlineGuard] 온라인 결과 보호 패치 N개 적용 실패` 或 `[SaveGuard] 로컬 세이브 보호 패치 N개 적용 실패` **错误** (v0.3.4 / v0.3.20 / v0.3.21) — 若出现此行请先解决第 6 步
   - `[OverlayUI]`/`[Marathon] 매 프레임 갱신 중 예외` 警告 (v0.3.4) — 悬浮层·马拉松使用的字段或输入 API 发生了变化
   - `[Patch] 적용 실패 … 대상 메서드 0개` 警告 (v0.3.26) — `TargetMethod` 在更新后未找到任何方法（协程·嵌套类型改名等）。旧版本中此类情况曾被计为成功
   - `[CustomChannel] 게임이 채널 값 99을(를) 정의하고 있어 …` 警告 (v0.3.32) — 游戏中新增了频道。CUSTOM 标签页会自动迁移至其他未使用值以维持运行，但仍需确认频道列表
   - `[OnlineGuard] 목록에 없는 쓰기 명령 …` 警告 (v0.3.34) — 出现了新的 `NetCommand`。若是成绩提交类则加入 `OfflineStubPatches.IsResultSubmission`·`BuildStubResponse` 列表，否则加入例外列表
   - `[Build] JUDGE 열거형 순서가 검증 빌드와 다릅니다 …` 警告 (v0.3.39) — 判定值发生顺移。须使 `Mod.ExpectedJudgeNames`、`Mod.JudgeCounts` 索引、`GameplayOptionPatches` 中的 `(JUDGE)0` 注入以及悬浮层判定显示与新值对齐
   - `[Build] NetCommand 열거형 순서가 검증 빌드와 다릅니다 …` 警告 (v0.3.42) — 服务器指令值发生顺移。由于 `OfflineStubPatches.BuildStubResponse`·`IsResultSubmission` 的 `case` 会被编译为整数，桩响应与拦截会命中错误指令。须将 `Mod.ExpectedNetCommandNames` 更新为新转储顺序并重新核对两张列表（修复前禁止联网）。若核对顺序一致仅名称数量与 1.6.0（`JUDGE` 17 个、`NetCommand` 42 个）不同，则仅输出 `… 열거형 이름 수가 검증 빌드와 다릅니다(17 → N …)` 信息行（以 v0.3.49 为准；v0.3.42~v0.3.48 的 `JUDGE … 값 12개가 끝에 추가됐습니다` 信息行属误报）
   - 在开启视觉功能的曲目中出现 `[NoteVisual] … 찾지 못해` / `… 실패` 警告（动态钩子）
4. 在 §4 表中查找失败类，并在新转储（`il2cpp_dump`、ModdingSupportTool `search_reference`）中重新定位目标方法。若仅名称变更，只需修改补丁特性即可
5. `dotnet build … -c Release` — interop 签名发生变化的方法会在编译错误中暴露（若未生成 interop，`CheckGameReferences` 会给出原因提示）
6. 在全部 15 个离线钩子（§4“离线”两行：Steam·DLC 5 种 + 服务器 10 种，含多人 WebSocket 拦截）生效之前，保持 `OfflineMode=1` 且禁止联网
7. 实机验证 1 首自制曲（选曲 → 游玩 → 结算）后，更新 `SafePatcher.VerifiedSteamBuildId`/`VerifiedGameVersion`/`VerifiedGameAssemblySize`/`VerifiedMetadataSize`、`Mod.ExpectedJudgeNames`/`VerifiedJudgeNameCount`/`ExpectedNetCommandNames`（新转储的 `JUDGE`·`NetCommand` 顺序与数量）、[AGENTS.md](../AGENTS.md)、[environment-and-offline.md](../docs/handover/environment-and-offline.md)、[verification-history.md](../docs/handover/verification-history.md) 以及本文档标题中的构建号
8. 需要 RVA 的分析（§1~3 表）须基于新的 `GameAssembly.dll` 重新提取

## 注意（含推测）

- 因存在 `NetworkManager`、`MultiStage`、`GameBeginPacket/GameEndPacket`、`PlayerNetInfo` 等类，**游戏具备在线记录与多人联机功能。** 修改分数/判定的补丁有污染在线记录及封号风险，因此骨架模组中仅放入了**只读 Postfix（日志）**。
- 截至 v0.3.8 未触及 DLC 检查（`IsDLCInstalled`）。自 v0.3.9 起仅在 `OfflineMode=1` 时本地处理 Steam 初始化与 DLC 拥有检查（用于防范服务器·Steam 停服的保存目的，见 §4 表）。`OfflineMode=0` 时保持原版逻辑不变。
