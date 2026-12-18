[한국어](../docs/offline_feasibility.md) · [English](../docs-en/offline_feasibility.md) · [日本語](../docs-ja/offline_feasibility.md) · [简体中文](../docs-zh-CN/offline_feasibility.md)

> This is a translation of the Korean document.

# Offline Version Feasibility Review (Static Analysis Only, 2026-11-22)

> [!NOTE]
> **Current Implementation Status (v0.3.50 / 2026-12-06):** This document is the initial 2026-11-22 static analysis note, and the Steam/DLC remarks in §5 reflect the time of writing. Subsequently, `OfflineStubPatches.cs` implemented not only server stubs (10 hooks) but also local Steam init / DLC handling (`SteamManager.InitManager`/`CheckUseSteam`/`GetIsUseSteam`/`CheckAllDLCStatus`/`IsDLCInstalled`, v0.3.9 & v0.3.13 `UnlockAllDlc`), local multiplayer blocking (`InitMultiCon`, v0.3.2), and `OfflineMode=0` online protection (`[OnlineGuard]` 14 commands, v0.3.5, v0.3.20, v0.3.24). See [handover/environment-and-offline.md](../docs/handover/environment-and-offline.md) and [docs-en/hooks.md](hooks.md) §4 for current details.

> The game server was not contacted, so server responses were not directly observed. **Confirmed** = seen in pseudocode or files, **Inferred** = interpretation.

## Conclusion
**Feasible—though realistically scoped to "song play + local records."** The server authentication gate can be bypassed with a MelonLoader mod (inferred, untested at the time). By contrast, server-authoritative data (inventory, equipment, season pass, highlight purchases, etc.) either disappears offline or requires capturing response formats to emulate locally.

## Evidence

### 1. Server Authentication Gates Startup (Confirmed)
`SteamManager.InitManager` (RVA `0x7E1830`) proceeds in the following order:
1. `SteamAPI_RestartAppIfNecessary(2756930)` followed by `SteamClient.Init`
2. Load saves via `PlayerData.StartLoad()`
3. **`await CheckTicket()`**: server command `checkTicketAndAuth`
4. `CheckAllDLCStatus()`

`CheckTicket` response handling (RVA `0x7E0030`):
- No response: `"Unknown error occurred."` popup
- Invalid JWT: `MaintenanceManager.AuthError()`
- Valid: stores JWT, starts JWT refresh & heartbeat coroutines, then continues boot via `callback()`

→ Without a server, startup stalls here (whether the popup blocks progression is inferred).

### 2. Server Endpoints (Confirmed, `stringliteral.json`)
- REST: `https://riselive.piugame.com:3000/`
- Multiplayer WebSocket: `ws://riselive.piugame.com:3011` (dev endpoint `ws://risedev.piugame.com:4000` also remains)

### 3. Server-Dependent Features (Confirmed, 42 `NetCommand` Values)

| Category | Commands | Offline Impact (Inferred) |
|---|---|---|
| Auth & Keepalive | `checkTicketAndAuth`, `heartbeat`, `getGameStartTime`, `getMaintenanceSchedule` | **Boot gate.** Must replace with fake success |
| Player Data | `getPlayerInfos`/`setPlayerInfo`, `getPlayerInven`/`addPlayerInven`, `getPlayerEquips`/`setPlayerEquip` | Owned avatars, skins, gear, etc. If server-authoritative, needs local emulation |
| Records & Rankings | `setRankResult`, `getRank`, `getMyLeaderBoard`, `playLog` | Discarded offline (`no-op`) |
| Season & Currency | 4 Season Pass commands, `getHighlightCurrency`, `buyHighlight`, `Highlight Own/Clear` | Server-currency based; unusable without emulation |
| Division & Battle | 3 Division commands, `BattlePoint`/`Leaders`/`MyBattleScore`, `setBossClear`, `getSkillUpBossSongs` | Online competitive modes; unusable |
| Quests & Events | 3 DailyQuest, 4 WorldMax, `trialDlcPlay`, `trialWorldMaxPlay`, `tryampassConnect` | Unusable |
| Multiplayer | WebSocket (`MultiplayController`) | Unusable. Since v0.3.2, `NetworkManager.InitMultiCon` Prefix swaps target host to `127.0.0.1:1` to block outbound traffic (`MultiplayController.ConnectAsync` opens the socket, but hooking it directly crashes due to the `CancellationToken` struct argument, so the parameterless caller is intercepted). Code audit shows `riselive` REST/WS are the only external URLs (full `stringliteral` scan) |

### 4. Saves Are Stored Locally (Steam Cloud) (Confirmed)
- `H:\steam\userdata\<id>\2756930\remote\`: `.data .archive .actions .favorite .option .prefs .sTable .ulData _play.log`
- Encrypted via `PlayerData.LoadEncrypt`/`SaveEncrypt` (inferred). Song clears, play logs, and favorites likely persist without a server
- Local options file: `%USERPROFILE%\AppData\LocalLow\ANDAMIRO\PUMP IT UP RISE\Config\<SteamID>.option`

### 5. Steam & DLC
- Steam ownership and DLC are checked via the Steam client (`IsDLCInstalled`). Works normally in Steam Offline Mode when Steam is running, so no modification needed
- **DLC checks and Steam DRM bypass are out of scope for this review.** Since the game is actively sold, they will not be bypassed even for preservation; offline mode is limited strictly to "game server replacement"

## Implementation Path (For Next Step)
1. **Implement server stubs inside a single MelonLoader mod.**
   - Block `SteamManager.CheckTicket` with a Prefix, inject a dummy JWT, and invoke `callback`
   - Neutralize `NetworkManager.StartJwtCoroutine` / `SendHeartBeatRoutine`
   - Intercept `NetworkManager.Send(NetCommand, string, Action<string>)` via Prefix and return per-command local JSON responses; persist commands requiring storage to local files
2. **Required info: per-command response JSON schemas.**
   - Option A: While normally online, attach a Postfix to `Send`'s callback to log responses (read-only on your own account & PC)
   - Option B: Reverse-engineer the deserialization target types (`JWT`, `PlayerInfo`, `PlayerEquipInfo`, etc.) from the dump
3. **Decide emulation scope.** Minimal baseline: return fake success for auth, heartbeat, and maintenance schedule, and empty responses for the rest—enough to verify song selection and playability first

## Risks & Unverified Items
- Behavior after `MaintenanceManager.AuthError()` (returns to title or exits) — unverified
- Whether song unlocks depend on server inventory (`getPlayerInven`) — unverified; if so, response capture is mandatory
- Whether attempts by the game to submit play records under fake responses trigger error paths that block progression — unverified
- Enabling stub mode while online risks sending bogus data to live servers → design stub mode to block all outbound server transmissions
