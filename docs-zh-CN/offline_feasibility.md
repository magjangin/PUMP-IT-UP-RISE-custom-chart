[한국어](../docs/offline_feasibility.md) · [English](../docs-en/offline_feasibility.md) · [日本語](../docs-ja/offline_feasibility.md) · [简体中文](../docs-zh-CN/offline_feasibility.md)

> 本文档为韩语原版的翻译。

# 离线版本可行性评估（仅静态分析，2026-11-22）

> [!NOTE]
> **现行实现状态（v0.3.50 / 2026-12-06）：** 本文为 2026-11-22 初期静态分析记录，§5 中关于 Steam·DLC 的表述基于撰写当时情况。此后 `OfflineStubPatches.cs` 不仅实现了服务器桩（10 项），还实现了 Steam 初始化·DLC 本地处理（`SteamManager.InitManager`/`CheckUseSteam`/`GetIsUseSteam`/`CheckAllDLCStatus`/`IsDLCInstalled`，v0.3.9·v0.3.13 `UnlockAllDlc`）、多人联机本地拦截（`InitMultiCon`，v0.3.2）以及 `OfflineMode=0` 在线保护（`[OnlineGuard]` 14 项，v0.3.5·v0.3.20·v0.3.24）。最新实现细节请参阅 [handover/environment-and-offline.md](../docs/handover/environment-and-offline.md) 与 [docs-zh-CN/hooks.md](hooks.md) §4。

> 未连接游戏服务器，未能直接观测服务器响应。**已确认** = 通过伪代码或文件看到的内容，**推测** = 推断。

## 结论
**可行。但现实范围止步于“曲目游玩 + 本地记录”级别。** 服务器认证关口可通过 MelonLoader 模组绕过（推测，当时尚未实测）。而由服务器掌握原始数据的内容（背包·装备·赛季通行证·Highlight 购买等）在离线状态下会消失，或需掌握响应格式后在本地模拟。

## 依据

### 1. 启动时服务器认证是必经关口（已确认）
`SteamManager.InitManager` (RVA `0x7E1830`) 按以下顺序执行：
1. `SteamAPI_RestartAppIfNecessary(2756930)` 后调用 `SteamClient.Init`
2. 通过 `PlayerData.StartLoad()` 加载存档
3. **`await CheckTicket()`**：服务器指令 `checkTicketAndAuth`
4. `CheckAllDLCStatus()`

CheckTicket 响应处理 (RVA `0x7E0030`)：
- 无响应：弹出 `"Unknown error occurred."` 弹窗
- JWT 异常：`MaintenanceManager.AuthError()`
- 正常：保存 JWT 并启动 JWT 刷新·心跳协程，随后通过 `callback()` 继续启动流程

→ 没有服务器时就会停在此处（弹窗是否阻断流程为推测）。

### 2. 服务器地址（已确认，`stringliteral.json`）
- REST：`https://riselive.piugame.com:3000/`
- 多人联机 WebSocket：`ws://riselive.piugame.com:3011`（仍残留开发用 `ws://risedev.piugame.com:4000`）

### 3. 依赖服务器的功能（已确认，`NetCommand` 42 种）

| 分类 | 指令 | 离线影响（推测） |
|---|---|---|
| 认证·保活 | `checkTicketAndAuth`, `heartbeat`, `getGameStartTime`, `getMaintenanceSchedule` | **启动关口。** 需以伪造成功替代 |
| 玩家数据 | `getPlayerInfos`/`setPlayerInfo`, `getPlayerInven`/`addPlayerInven`, `getPlayerEquips`/`setPlayerEquip` | 头像·皮肤·装备等持有道具。若服务器为权威源则需本地模拟 |
| 记录·排行 | `setRankResult`, `getRank`, `getMyLeaderBoard`, `playLog` | 离线时丢弃（no-op） |
| 赛季·货币 | Season Pass 4 种, `getHighlightCurrency`, `buyHighlight`, `Highlight Own/Clear` | 基于服务器货币，不模拟则无法使用 |
| 段位·对战 | Division 3 种, `BattlePoint`/`Leaders`/`MyBattleScore`, `setBossClear`, `getSkillUpBossSongs` | 在线竞技模式，无法使用 |
| 任务·活动 | DailyQuest 3 种, WorldMax 4 种, `trialDlcPlay`, `trialWorldMaxPlay`, `tryampassConnect` | 无法使用 |
| 多人联机 | WebSocket (`MultiplayController`) | 无法使用。自 v0.3.2 起在 `NetworkManager.InitMultiCon` Prefix 中将连接目标改为 `127.0.0.1:1` 以阻止外连（`MultiplayController.ConnectAsync` 是实际打开套接字之处，但因 `CancellationToken` struct 参数直接挂钩会崩溃，故改为拦截无参上层方法）。代码中确认的外部地址仅有 `riselive` REST·WS（全量搜索 stringliteral） |

### 4. 存档位于本地（Steam Cloud）（已确认）
- `H:\steam\userdata\<id>\2756930\remote\`：`.data .archive .actions .favorite .option .prefs .sTable .ulData _play.log`
- 由 `PlayerData.LoadEncrypt`/`SaveEncrypt` 保存的加密文件（推测）。曲目通关记录·游玩日志·收藏夹大概率无需服务器即可保留
- 本地选项文件：`%USERPROFILE%\AppData\LocalLow\ANDAMIRO\PUMP IT UP RISE\Config\<SteamID>.option`

### 5. Steam·DLC
- Steam 所有权与 DLC 通过 Steam 客户端检查（`IsDLCInstalled`）。只要开着 Steam，即便在离线模式下也能正常工作，无需改动
- **DLC 验证·Steam DRM 绕过不在本次评估范围内。** 目前为在售游戏，即便出于保存目的也不实施绕过；离线化仅限于“替代游戏服务器”

## 实现路径（后续实施时）
1. **在单个 MelonLoader 模组中实现服务器桩。**
   - 用 Prefix 拦截 `SteamManager.CheckTicket`，填入伪造 JWT 后调用 callback
   - 使 `NetworkManager.StartJwtCoroutine`/`SendHeartBeatRoutine` 失效
   - 用 Prefix 拦截 `NetworkManager.Send(NetCommand, string, Action<string>)`，按指令返回本地响应（JSON）；需要保存的指令用本地文件处理
2. **所需信息：各指令的响应 JSON 格式。**
   - 方法 A：在正常在线状态下给 `Send` 的 callback 挂 Postfix 并将响应记录到日志（仅在本人账号·本人电脑上读取）
   - 方法 B：从转储中读取反序列化响应的类型（`JWT`、`PlayerInfo`、`PlayerEquipInfo` 等）进行逆向推导
3. **确定模拟范围。** 最小方案为仅对认证·心跳·维护日程返回伪造成功，其余返回空响应，借此先确认选曲与游玩是否可行

## 风险·未确认项
- `MaintenanceManager.AuthError()` 之后的行为（返回标题界面还是退出）— 未确认
- 曲目解锁是否依赖服务器背包（`getPlayerInven`）— 未确认；若依赖则必须抓取响应
- 在伪造响应状态下游戏尝试向服务器发送记录时，失败处理路径是否会阻断流程 — 未确认
- 在线状态下开启桩模式存在向服务器发送错误数据的风险 → 桩模式仅采用彻底拦截一切服务器发送的方式实现
