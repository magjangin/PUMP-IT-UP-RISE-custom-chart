[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README. (`CHANGELOG.md` and `docs/handover/` are written in Korean.)

# PUMP IT UP RISE Custom Chart Mod (`PIURiseCustom`)

An all-in-one MelonLoader-based project for **PUMP IT UP RISE** (Steam / Unity 2022.3 IL2CPP) that combines **custom charts, media injection, and an offline mode**.

- **Current version:** `v0.8.16`
- **Author:** 화영왕 (`magjangin`)
- **Target game:** PUMP IT UP RISE (Steam AppID `2756930`, verified in real play on Builds `27638235` (1.7.0) and `26399668` (1.6.0))
- **Loader:** MelonLoader `0.7.5` or `0.7.3` (`net6.0` / IL2CPP)

---

## Features

### 1. Custom songs & automatic `CUSTOM` channel
- Automatically adds a **`CUSTOM` channel tab** to the song select screen and injects the custom songs in the `hwa/` directory inside the game folder as independent songs (song IDs `990001` and up, stored per folder and kept fixed in `SaveCustomKey/song_ids.txt`).
- Supports the whole flow: switching between **5K / 6K** with the `TAB` key, jacket and difficulty display on the loading curtain, all the way to the result screen (`DANCE GRADE`).
- Songs added to or removed from the `hwa/` folder are picked up **after restarting the game**. (The `F9`/`F10` shortcuts mentioned in earlier documentation were never implemented, so they have been removed.)

### 2. Built-in chart parser (`.ucs` / `.bms` / `.bme` / `.bml`)
- Works around the multi-block (BPM change) bug in the game's built-in `StepLoader.LoadUserStep` by building the `PIUMobileStepDLL.Step_t` structure directly.
- Supports `.ucs` (5/10 lanes) and 5-key `.bms`/`.bme`/`.bml` (channels `16 11 12 13 14` → ↙ ↖ ◎ ↗ ↘), long notes (start and end are paired by `#WAV` keysound names that begin with `holdstart`/`홀드시작` and the like), BPM changes (songs without BPM changes stay as a single block), and `STOP(09)` delay blocks. Standard BMS long notes (`5x` channels with LNTYPE 1, `#LNOBJ`) are not supported. A long note start with no end is placed as a short note, with a warning.
- For BMS, the parser automatically picks the smallest division that represents note positions exactly, so triplets (12th, 24th notes, etc.) are converted without drifting.
- For BMS charts with `#RANDOM`/`#IF` or `#SWITCH` branches, only branch 1 is read (branch n for `#SETRANDOM n`/`#SETSWITCH n`), so the chart is the same every time.
- `info.txt`, charts, and `config.txt` are read with automatic detection of UTF-8 / EUC-KR (CP949) / Shift-JIS.

### 3. Custom BGM · BGA · jacket · loading thumbnail
- **BGM:** `.ogg`, `.mp3`, `.wav`, `.flac` (loaded directly with FMOD `MusicPlayer.Load`; a separate preview BGM is also supported)
- **BGA:** `.mp4`, `.webm` (played in the song select preview and as the in-game BGA)
- **Jacket & thumbnail:** automatic detection of `cover.png`, `jacket.png`, `Thumbnail.png`, and so on, plus support for 16:9 images as the loading thumbnail

### 4. Offline server stub (`OfflineMode`)
- To keep custom play from polluting online leaderboards and records, communication with the game server is blocked by default and local stub responses are returned instead.
- The multiplayer WebSocket target is redirected to localhost (`127.0.0.1:1`) (`NetworkManager.InitMultiCon`), so nothing goes out to external servers in offline mode. The multiplayer menu still opens, but connecting fails immediately.
- Even in online mode (`OfflineMode=0`), results from plays of custom songs and from `AutoPlay`/`AllPerfect` plays are never sent to the server (`[OnlineGuard]`).
- Changes to `OfflineMode`, `CustomEnabled`, `UnlockAllDlc`, and `SkipIntro` take effect only after restarting the game (other settings are hot-reloaded from the next song).
- Server commands whose response format is unknown get an empty object `{}` as the response, with a one-time warning in the log (`[OfflineStub] 응답 형식 미확인 명령`).
- In offline mode, Steam initialization (`SteamManager.InitManager`) and DLC ownership checks (`CheckAllDLCStatus`/`IsDLCInstalled`) are also handled locally (v0.3.9, for preservation in case the servers or Steam shut down). DLC is treated as owned only when `UnlockAllDlc=1`; the default (0) means no DLC (v0.3.13, changing it **requires a game restart**). With `OfflineMode=0`, Steam and DLC checks behave exactly as in the original game. In offline mode the game runs without the Steam client being open (verified in real play).

### 5. Play options & in-game overlays (`SaveCustomKey/config.txt`)
Supports a settings file compatible with the shared Sixtar Gate: STARTRAIL / DEFLATE format. **Once you edit and save it, it is hot-reloaded automatically when you enter the next song.**
- **Play:** `AutoPlay`, `AllPerfect`, `BlockSave`, `MaxScore`, `CustomChartOffsetMs`
- **Judgment bar:** horizontal/vertical orientation, shape (square/pill/triangle), position (`Left`/`Center`/`Right`). The newest judgment is briefly brighter.
- **Real-time key viewer:** real-time 5K/6K key input display based on `GameInputManager`, with customizable colors. Keys light up at once and fade briefly on release.
- **Visual modifiers:** note sway (`NoteSway`), speed chaos (`NoteSpeedChaos`), custom note skins (`CustomNotes`, such as `0~4.png` and `DL/UL/C/UR/DR.png` in the game folder's `CustomNotes/`; adding or removing PNGs is picked up again from the next song), sudden/hidden (`Sudden`/`Hidden`), fade-in/fade-out (`FadeIn`/`FadeOut`)
  - When all of them are off, the per-note hook is not attached at all, so there is no frame cost (it checks the settings at song start and attaches or detaches the hook automatically, v0.3.3).
- **Custom marathon:** `CustomMarathon`, `CustomMarathonAutoNext`

---

## Installation and usage

1. Install **MelonLoader 0.7.5** into the game folder and run the game once to generate `MelonLoader/Il2CppAssemblies/`.
2. Copy the built `PIURiseCustom.dll` into `<game folder>\Mods\`.
3. Place your custom song folders under `<game folder>\hwa\`.

### Example `hwa/` folder structure

Both a one-level layout (song folders) and a two-level layout (album folders) are supported.

```text
<PUMP IT UP RISE installation folder>/
├─ Mods/
│  └─ PIURiseCustom.dll
├─ SaveCustomKey/
│  └─ config.txt          # Created automatically on first run
└─ hwa/
   ├─ <song folder>/
   │  ├─ info.txt         # (Optional) Title, artist, BPM, level info
   │  ├─ chart.bms        # Or .ucs / .bme / .bml
   │  ├─ music.ogg        # Or .mp3 / .wav / .flac
   │  ├─ music_preview.ogg # (Optional) Preview BGM
   │  ├─ video.mp4        # (Optional) BGA (.mp4 / .webm)
   │  └─ cover.png        # (Optional) Jacket (cover/jacket/Thumbnail, etc.)
   └─ <album folder>/
      ├─ cover.png        # (Optional) Recognized as an album even with an album cover or description txt (v0.3.14)
      └─ <song folder>/
         └─ ...
```

If you put a chart, audio (.ogg/.mp3/.flac), or video directly in an album folder, it is read as a song folder instead of an album.

**Official song override slots (advanced):** The `override/` folder **directly under** `hwa/` is not added to the song list; instead, when you play an official song, its chart, audio, BGA, and jacket are used in place of that song's own. A folder named after an official song ID, such as `hwa/<official song ID>/`, overrides only that one official song. A folder with the same name inside an album (`hwa/<album>/override/`, etc.) is not a slot and is registered only as a regular custom song (v0.3.50).

### Example `info.txt` (optional)

If the chart has headers (`#TITLE`, `#ARTIST`, `#BPM`, `#PLAYLEVEL`), they are read automatically, and if `info.txt` exists, it takes top priority and overrides them. UTF-8 / EUC-KR (CP949) / Shift-JIS is detected automatically.

```text
title: Song Title
artist: Artist Name
bpm: 180
level: 10, 15, 20
double: 18, 22
```

### Main settings in `SaveCustomKey/config.txt`

Once saved, changes are hot-reloaded automatically from the next song (entering `MainStage`). Deleting a line restores the default value.

| Key | Default | Description |
|---|---|---|
| `OfflineMode` | `1` | Blocks game server communication and uses the local stub (**restart required**) |
| `CustomEnabled` | `1` | Enables custom song and media injection (**restart required**) |
| `CustomChartOffsetMs` | `0` | Common sync offset for custom charts (ms) |
| `UnlockAllDlc` | `0` | Treats official DLC as owned in offline mode (**restart required**, `0` = no DLC) |
| `SkipIntro` | `0` | Automatically skips the warning, logos, and opening movie at launch (about 40 seconds) (**restart required**) |
| `SmokeTest` | `0` | Unattended check for development. `tools\smoke.ps1` normally turns it on and restores it (**restart required**) |
| `AutoPlay` / `AllPerfect` | `0` | Autoplay / All Perfect judgment (online result submission is withheld while enabled) |
| `BlockSave` | `1` | Blocks saving local clear records (options and key bindings are saved normally) |
| `MaxScore` | `1000000` | Reference value for the score shown on the result screen |
| `EnableJudgmentBar` / `EnableKeyViewer` | `1` | Real-time judgment bar / 5K·6K key viewer overlay |
| `NoteSway` / `NoteSpeedChaos` / `Sudden` / `Hidden` / `FadeIn` / `FadeOut` / `CustomNotes` | `0` | Note visual modifiers (when all are off, the per-note hook itself is removed) |
| `CustomMarathon` / `CustomMarathonAutoNext` | `0` | Continuous marathon mode for custom songs, and the wait time (seconds) before auto-advancing |

---

## Building from source

You need the .NET 6.0 SDK or later and a game folder in which MelonLoader has been run once (so `Il2CppAssemblies` has been generated).

```powershell
# Regular build (does not copy to the game folder)
dotnet build "mod/PIURiseCustom/PIURiseCustom.csproj" -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\PUMP IT UP RISE"

# Automatically deploy to the Mods/ folder after building
dotnet build "mod/PIURiseCustom/PIURiseCustom.csproj" -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\PUMP IT UP RISE" -p:Deploy=true
```

If `Il2CppAssemblies` is missing, the build stops right away with a message explaining the cause. Run the game once with MelonLoader and then build again.

---

## Handling game updates

- At boot, the mod writes the Steam build number, the game version, and a game file fingerprint (the sizes of `GameAssembly.dll` and `global-metadata.dat`) to `MelonLoader/Latest.log`, and warns if they match none of the verified builds (`27638235` / `1.7.0`, `26399668` / `1.6.0`). Even when the build number cannot be read, such as with a copy not managed by Steam, the file fingerprint still tells you whether the game has been updated (v0.3.11).
- Harmony patches are **applied separately per feature**. If an update changes some methods, only that feature is disabled and the rest keep working; the `[Patch] … 실패` ("failed") lines in the log name the disabled patches.
- If even one of the offline blocking patches is missing, an **error** `[Patch] 오프라인 스텁 패치 … 적용 실패` ("offline stub patch … failed to apply") appears. If you see this line, do not play with your online account until it is fixed.
- If an update removes a game-internal field that patch code uses, the mod filters it out ahead of time at boot, disables only that patch, and reports it with a `[Patch] 적용 실패 … JIT 실패` ("failed to apply … JIT failed") line (v0.3.6).
- If launching becomes unusually slow after an update, run `tools\rewrite-slow-files.ps1`. It rewrites only the large files that Steam scattered across the disk, so a hard drive reads them quickly again (contents unchanged; run it with the game closed).
- Checking procedure and per-patch impact table: [docs-en/hooks.md](docs-en/hooks.md) §4·§5

---

## Troubleshooting

Find the `[PIURiseCustom]` lines in `<game folder>/MelonLoader/Latest.log` and match them against the table below.

| Log / symptom | Meaning | What to do |
|---|---|---|
| `[Build] … 검증되지 않은 빌드입니다` ("unverified build") | The game has been updated | Check the lines below. If there are no problems, you can keep using it as is |
| `[Patch] … 적용 실패` / `JIT 실패` ("failed to apply" / "JIT failed") | Only that feature is disabled (the rest keep working) | Check the affected feature in the §4 table of [docs-en/hooks.md](docs-en/hooks.md) |
| `[Patch] 오프라인 스텁 패치 … 적용 실패` (error) | Some communication may go out to the real servers | Do not play with your online account until it is fixed |
| `[OnlineGuard]` / `[SaveGuard] … 적용 실패` (error) | With `OfflineMode=0` or `BlockSave=0`, the protection patches for custom/auto/All Perfect play are missing | Until it is fixed, be careful with online play and record saving |
| `[Config] 이 모드가 쓰지 않는 키 … 무시합니다` ("key not used by this mod … ignored") | A typo in `config.txt`, or a key specific to another game | Fix it if it is a typo. If it is a shared Sixtar Gate setting, you can ignore it |
| `[Config] 해석할 수 없는 값 N개는 직전 값을 유지합니다: …` ("N unparseable values keep their previous values") | Malformed values (`AutoPlay=O`, `Sudden=30%`, comma decimal separators, etc.) | Use `1`/`0` for on/off, `.` as the decimal separator for numbers, and `#RRGGBB[AA]` or `R,G,B[,A]` for colors |
| `[UCS Parser] … 숫자로 읽을 수 없는 타이밍 헤더 N개` ("N timing headers that cannot be read as numbers") | `:BPM=`, `:Delay=`, `:Beat=`, or `:Split=` values contain letters or comma decimal separators | Change them to numbers with a `.` decimal separator (e.g. `:BPM=150.5`). Until fixed, the previous block's value is used, so the sync drifts |
| `[BMS Parser] … 지원하지 않는 채널을 무시했습니다: …` ("ignored unsupported channels") | The BMS contains undefined `STOP` (09) tokens, 2P (2x), standard long notes (5x/6x), or lane channels outside the 5 keys | Check the 5-key channels (16, 11–14), long notes using `#WAVxx` keysound names, and `#STOPxx` definitions, then save again |
| `[Config] OfflineMode=…` / `CustomEnabled=…` / `UnlockAllDlc=… 변경은 게임을 다시 시작해야` ("changes require restarting the game") | Boot-only values changed while running take effect from the next launch | Restart the game |
| `[hwa] 곡 폴더 건너뜀` ("song folder skipped") | That folder could not be read (permissions, file lock, etc.) | Check the folder and files |
| `[BMS Parser] … 단타로 배치` ("placed as a short note") | A long note start with no hold-end keysound | Check the hold start/end keysound pairs in the chart |
| CUSTOM tab does not appear | No songs were recognized in `hwa/`, or `CustomEnabled=0` is set | Check that the song folder has at least one of a chart, audio, or image, and that `CustomEnabled=1` in `config.txt` (restart after changing it) |

- If you delete a line from `config.txt`, that item returns to its default value from the next song (v0.3.6).
- Adding `// note` after a value, or `# note` after a space, makes it an inline comment that is ignored (v0.3.27). A `#` as the first character of a color value is still read as is.
- If a `config.txt` created by an older version lacks setting items added in a newer version, they are appended to the end of the file with default values at boot (v0.3.14, log `[Config] … 새 설정 항목 N개 … 추가` ("N new setting items added")). Existing lines are left untouched.
- Custom song numbers (990001…) are remembered in `SaveCustomKey/song_ids.txt`, so adding or removing folders does not shift other songs' numbers. If you delete this file, numbers are reassigned in scan order on the next launch.

---

## Repository layout

```text
.
├─ mod/
│  ├─ PIURiseCustom/         # All-in-one custom chart & offline main mod
│  └─ PIURiseSkeleton/       # Minimal read-only skeleton mod for observing judgment (do not install together with PIURiseCustom)
├─ docs/
│  ├─ hooks.md               # Hooking targets, full patch list, update checking procedure
│  ├─ offline_feasibility.md # Design analysis of the offline stub
│  └─ handover/              # Detailed docs on environment, pipeline, design intent, failure cases, and verification history
├─ tests/
│  └─ PIURiseCustom.Tests/   # Pure-logic xUnit tests (text decoding, UCS/BMS parsers, PNG decoder; run without the game)
├─ tools/
│  └─ release.ps1            # Script for build, SHA256, release notes, and publishing a single-DLL GitHub release
├─ CHANGELOG.md              # Changes by version
├─ AGENTS.md                 # Hub document for agent/development handover
├─ CLAUDE.md                 # File that links to @AGENTS.md
└─ PROGRESS.md               # Development progress log
```

---

## Notes

- This project was made for **personal research and for playing custom content offline**.
- To prevent polluting online leaderboards and records, `OfflineMode=1` and `BlockSave=1` are enabled in the default settings.
- Original game assets, binaries, IL2CPP dumps, and decompiled code are not included in this repository.
