[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。（`CHANGELOG.md` 与 `docs/handover/` 为韩文编写。）

# PUMP IT UP RISE Custom Chart Mod (`PIURiseCustom`)

面向 **PUMP IT UP RISE**（Steam / Unity 2022.3 IL2CPP）的、基于 MelonLoader 的 **自制谱面 · 媒体注入 · 离线模式** 一体化项目。

- **当前版本：** `v0.8.12`
- **作者：** 화영왕 (`magjangin`)
- **目标游戏：** PUMP IT UP RISE（Steam AppID `2756930`，已在 Build `27638235`（1.7.0）和 `26399668`（1.6.0）上实机验证）
- **加载器：** MelonLoader `0.7.5` 或 `0.7.3`（`net6.0` / IL2CPP）

---

## 主要功能

### 1. 自制曲目 & 自动添加 `CUSTOM` 频道
- 在选曲界面自动添加 **`CUSTOM` 频道标签页**，并将游戏目录中 `hwa/` 目录下的自制曲目作为独立曲目注入（曲目 ID 从 `990001` 起，按文件夹固定保存在 `SaveCustomKey/song_ids.txt` 中）。
- 支持全流程：用 `TAB` 键切换 **5K / 6K**、加载幕布上的封面与难度显示，一直到进入结算界面（`DANCE GRADE`）。
- 在 `hwa/` 文件夹中添加或删除的曲目会在 **重启游戏后** 生效。（旧文档中提到的 `F9`/`F10` 快捷键从未实现，已删除。）

### 2. 自带谱面解析器（`.ucs` / `.bms` / `.bme` / `.bml`）
- 绕过游戏内置 `StepLoader.LoadUserStep` 的多区块（变速）缺陷，直接构建 `PIUMobileStepDLL.Step_t` 结构。
- 支持 `.ucs`（5/10 轨道）和 5 键 `.bms`/`.bme`/`.bml`（通道 `16 11 12 13 14` → ↙ ↖ ◎ ↗ ↘）、长条（通过以 `holdstart`/`홀드시작` 等开头的 `#WAV` 键音名配对起点和终点）、变速（无变速的曲目保持单一区块）以及 `STOP(09)` 延迟区块。不支持标准 BMS 长条（LNTYPE 1 的 `5x` 通道、`#LNOBJ`）。没有终点的长条起点会作为单键放置，并给出警告。
- 对于 BMS，解析器会自动选取能够精确表示音符位置的最小分割，因此三连音（12 分、24 分等）转换时也不会错位。
- 对于含有 `#RANDOM`/`#IF`、`#SWITCH` 分支的 BMS，只读取第 1 个分支（`#SETRANDOM n`、`#SETSWITCH n` 时为第 n 个），因此每次都是同一份谱面。
- `info.txt`、谱面和 `config.txt` 会自动识别 UTF-8 / EUC-KR（CP949）/ Shift-JIS 编码后读取。

### 3. 自定义 BGM · BGA · 封面 · 加载缩略图
- **BGM：** `.ogg`、`.mp3`、`.wav`、`.flac`（通过 FMOD `MusicPlayer.Load` 直接加载，另支持试听 BGM）
- **BGA：** `.mp4`、`.webm`（在选曲试听和游戏内 BGA 中播放）
- **封面 & 缩略图：** 自动识别 `cover.png`、`jacket.png`、`Thumbnail.png` 等，并支持 16:9 图片作为加载缩略图

### 4. 离线服务器桩（`OfflineMode`）
- 为防止自制游玩污染在线排行榜/记录，默认阻断与游戏服务器的通信，并返回本地桩响应。
- 将多人游戏 WebSocket 连接目标改为本地（`127.0.0.1:1`）（`NetworkManager.InitMultiCon`），因此离线模式下不会有任何对外通信。多人菜单可以打开，但连接会立即失败。
- 即使在在线模式（`OfflineMode=0`）下，自制曲目以及 `AutoPlay`、`AllPerfect` 游玩的结果也不会发送到服务器（`[OnlineGuard]`）。
- 修改 `OfflineMode`、`CustomEnabled`、`UnlockAllDlc`、`SkipIntro` 后需要重启游戏才能生效（其他设置从下一首曲目开始热重载）。
- 对于响应格式未知的服务器命令，以空对象 `{}` 响应，并在日志中警告一次（`[OfflineStub] 응답 형식 미확인 명령`）。
- 离线模式下，Steam 初始化（`SteamManager.InitManager`）和 DLC 所有权检查（`CheckAllDLCStatus`/`IsDLCInstalled`）也在本地处理（v0.3.9，出于保存目的，以应对服务器或 Steam 停止服务）。仅当 `UnlockAllDlc=1` 时才将 DLC 视为已拥有，默认值（0）为无 DLC（v0.3.13，修改后 **需要重启游戏**）。当 `OfflineMode=0` 时，Steam 和 DLC 检查保持游戏原样。离线模式下即使不打开 Steam 客户端，游戏也能运行（已实机确认）。

### 5. 游玩选项 & 游戏内叠加层（`SaveCustomKey/config.txt`）
支持与 Sixtar Gate: STARTRAIL / DEFLATE 通用规格兼容的设置文件，**修改并保存后，进入下一首曲目时会自动热重载**。
- **游玩：** `AutoPlay`、`AllPerfect`、`BlockSave`、`MaxScore`、`CustomChartOffsetMs`
- **判定条：** 横向/纵向方向、形状（方形/胶囊形/三角形）、位置（`Left`/`Center`/`Right`）。刚产生的判定会短暂变亮。
- **实时按键显示：** 基于 `GameInputManager` 的 5K/6K 实时按键输入显示，可自定义颜色。按下立即点亮，松开后余光短暂消失。
- **视觉修改器：** 音符摇摆（`NoteSway`）、速度混乱（`NoteSpeedChaos`）、自定义音符皮肤（`CustomNotes`，游戏目录 `CustomNotes/` 中的 `0~4.png`、`DL/UL/C/UR/DR.png` 等——放入或移除 PNG 后从下一首曲目开始重新读取）、上隐/下隐（`Sudden`/`Hidden`）、渐入/渐出（`FadeIn`/`FadeOut`）
  - 全部关闭时完全不挂载逐音符 Hook，因此没有帧开销（曲目开始时根据设置自动挂载或卸载，v0.3.3）。
- **自制马拉松：** `CustomMarathon`、`CustomMarathonAutoNext`

---

## 安装与使用方法

1. 在游戏目录中安装 **MelonLoader 0.7.5**，并运行一次游戏以生成 `MelonLoader/Il2CppAssemblies/`。
2. 将构建好的 `PIURiseCustom.dll` 复制到 `<游戏目录>\Mods\`。
3. 在 `<游戏目录>\hwa\` 下放置自制曲目文件夹。

### `hwa/` 文件夹结构示例

同时支持一级曲目文件夹和二级专辑文件夹结构。

```text
<PUMP IT UP RISE 安装目录>/
├─ Mods/
│  └─ PIURiseCustom.dll
├─ SaveCustomKey/
│  └─ config.txt          # 首次运行时自动生成
└─ hwa/
   ├─ <曲目文件夹>/
   │  ├─ info.txt         # （可选）标题、艺术家、BPM、等级信息
   │  ├─ chart.bms        # 或 .ucs / .bme / .bml
   │  ├─ music.ogg        # 或 .mp3 / .wav / .flac
   │  ├─ music_preview.ogg # （可选）试听 BGM
   │  ├─ video.mp4        # （可选）BGA (.mp4 / .webm)
   │  └─ cover.png        # （可选）封面 (cover/jacket/Thumbnail 等)
   └─ <专辑文件夹>/
      ├─ cover.png        # （可选）即使有专辑封面或说明 txt 也会识别为专辑 (v0.3.14)
      └─ <曲目文件夹>/
         └─ ...
```

如果在专辑文件夹本身放置谱面、音频（.ogg/.mp3/.flac）或视频，它会被读取为曲目文件夹而不是专辑。

**官方曲目覆盖槽位（进阶）：** `hwa/` **正下方** 的 `override/` 文件夹不会出现在选曲列表中，而是在游玩官方曲目时代替该曲目的谱面、音频、BGA 和封面。像 `hwa/<官方曲目 ID>/` 这样与官方曲目 ID 同名的文件夹，只覆盖那一首官方曲目。专辑内（如 `hwa/<专辑>/override/`）的同名文件夹不是槽位，只会注册为普通自制曲目（v0.3.50）。

### `info.txt` 编写示例（可选）

如果谱面中有头信息（`#TITLE`、`#ARTIST`、`#BPM`、`#PLAYLEVEL`）会自动读取；如果存在 `info.txt`，则以其为最高优先级进行覆盖。自动识别 UTF-8 / EUC-KR（CP949）/ Shift-JIS。

```text
title: 曲目标题
artist: 艺术家名
bpm: 180
level: 10, 15, 20
double: 18, 22
```

### `SaveCustomKey/config.txt` 主要设置

保存后，从下一首曲目（进入 `MainStage`）开始自动热重载。删除某一行即恢复默认值。

| 项目 | 默认值 | 说明 |
|---|---|---|
| `OfflineMode` | `1` | 阻断游戏服务器通信并使用本地桩（**需要重启**） |
| `CustomEnabled` | `1` | 启用自制曲目和媒体注入（**需要重启**） |
| `CustomChartOffsetMs` | `0` | 自制谱面通用同步偏移（ms） |
| `UnlockAllDlc` | `0` | 在离线模式下将官方 DLC 视为已拥有（**需要重启**，`0`=无 DLC） |
| `SkipIntro` | `0` | 自动跳过启动时的警告、标志和开场动画（约 40 秒）（**需要重启**） |
| `SmokeTest` | `0` | 开发用无人值守检查，通常由 `tools\smoke.ps1` 开启并还原（**需要重启**） |
| `AutoPlay` / `AllPerfect` | `0` | 自动演奏 / 全 Perfect 判定（启用时暂停在线结果提交） |
| `BlockSave` | `1` | 阻止保存本地通关记录（选项和按键设置正常保存） |
| `MaxScore` | `1000000` | 结算界面分数显示的基准值 |
| `EnableJudgmentBar` / `EnableKeyViewer` | `1` | 实时判定条 / 5K·6K 按键显示叠加层 |
| `NoteSway` / `NoteSpeedChaos` / `Sudden` / `Hidden` / `FadeIn` / `FadeOut` / `CustomNotes` | `0` | 音符视觉修改器（全部关闭时解除逐音符 Hook 本身） |
| `CustomMarathon` / `CustomMarathonAutoNext` | `0` | 自制曲目连续马拉松模式，以及自动切换前的等待时间（秒） |

---

## 从源码构建

需要 .NET 6.0 及以上 SDK，以及已用 MelonLoader 运行过一次的游戏目录（已生成 `Il2CppAssemblies`）。

```powershell
# 普通构建（不复制到游戏目录）
dotnet build "mod/PIURiseCustom/PIURiseCustom.csproj" -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\PUMP IT UP RISE"

# 构建后自动部署到 Mods/ 文件夹
dotnet build "mod/PIURiseCustom/PIURiseCustom.csproj" -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\PUMP IT UP RISE" -p:Deploy=true
```

如果没有 `Il2CppAssemblies`，构建会立即停止并给出原因说明。请先用 MelonLoader 运行一次游戏，然后重新构建。

---

## 应对游戏更新

- 模组在启动时会将 Steam 构建号、游戏版本和游戏文件指纹（`GameAssembly.dll`、`global-metadata.dat` 的大小）写入 `MelonLoader/Latest.log`，如果与已验证的构建（`27638235` / `1.7.0`、`26399668` / `1.6.0`）不同则发出警告。即使像不受 Steam 管理的副本那样无法读取构建号，也可以通过文件指纹判断是否有更新（v0.3.11）。
- Harmony 补丁 **按功能分别应用**。即使更新改变了部分方法，也只有该功能被关闭，其余功能照常运行；日志中的 `[Patch] … 실패`（“失败”）行会列出被关闭的补丁名称。
- 只要缺少任何一个离线阻断补丁，就会出现 `[Patch] 오프라인 스텁 패치 … 적용 실패`（“离线桩补丁 … 应用失败”）**错误**。看到这一行时，在修复之前请不要使用在线账号游玩。
- 如果更新删除了补丁代码所使用的游戏内部字段，模组会在启动时预先检测，只关闭该补丁，并通过 `[Patch] 적용 실패 … JIT 실패`（“应用失败 … JIT 失败”）行提示（v0.3.6）。
- 如果更新后启动明显变慢，请运行 `tools\rewrite-slow-files.ps1`。它只重写被 Steam 分散存储的大文件，使机械硬盘的读取恢复正常（内容不变，请先关闭游戏）。
- 检查流程和各补丁影响表：[docs-zh-CN/hooks.md](docs-zh-CN/hooks.md) §4·§5

---

## 故障排除

在 `<游戏目录>/MelonLoader/Latest.log` 中查找 `[PIURiseCustom]` 行，并对照下表。

| 日志·症状 | 含义 | 处理方法 |
|---|---|---|
| `[Build] … 검증되지 않은 빌드입니다`（“未经验证的构建”） | 游戏已更新 | 检查下面几行。如无问题可继续使用 |
| `[Patch] … 적용 실패` / `JIT 실패`（“应用失败” / “JIT 失败”） | 仅该功能被关闭（其余正常运行） | 在 [docs-zh-CN/hooks.md](docs-zh-CN/hooks.md) §4 表中确认受影响的功能 |
| `[Patch] 오프라인 스텁 패치 … 적용 실패`（错误） | 部分通信可能发往真实服务器 | 修复前不要使用在线账号游玩 |
| `[OnlineGuard]` / `[SaveGuard] … 적용 실패`（错误） | 在 `OfflineMode=0` 或 `BlockSave=0` 状态下，自制/自动/全 Perfect 的保护补丁缺失 | 修复前请注意在线游玩和记录保存 |
| `[Config] 이 모드가 쓰지 않는 키 … 무시합니다`（“本模组不使用的键 … 已忽略”） | `config.txt` 中有拼写错误，或是其他游戏专用的键 | 若是拼写错误则修正。若是 Sixtar Gate 通用设置可忽略 |
| `[Config] 해석할 수 없는 값 N개는 직전 값을 유지합니다: …`（“N 个无法解析的值保持之前的值”） | 值格式错误（`AutoPlay=O`、`Sudden=30%`、逗号小数点等） | 开关用 `1`/`0`，数字用 `.` 作小数点，颜色改为 `#RRGGBB[AA]` 或 `R,G,B[,A]` |
| `[UCS Parser] … 숫자로 읽을 수 없는 타이밍 헤더 N개`（“N 个无法作为数字读取的时间头”） | `:BPM=`、`:Delay=`、`:Beat=`、`:Split=` 的值中混有字母或逗号小数点 | 改为使用 `.` 小数点的数字（例：`:BPM=150.5`）。修复前会沿用前一区块的值，导致同步错位 |
| `[BMS Parser] … 지원하지 않는 채널을 무시했습니다: …`（“已忽略不支持的通道”） | BMS 中有未定义的 `STOP`(09) 标记、2P(2x)、标准长条(5x/6x) 或 5 键以外的轨道通道 | 检查 5 键通道（16、11~14）、使用 `#WAVxx` 键音名的长条以及 `#STOPxx` 定义后重新保存 |
| `[Config] OfflineMode=…` / `CustomEnabled=…` / `UnlockAllDlc=… 변경은 게임을 다시 시작해야`（“修改需要重启游戏”） | 运行中修改的仅启动时生效的值，从下次启动起生效 | 重启游戏 |
| `[hwa] 곡 폴더 건너뜀`（“已跳过曲目文件夹”） | 无法读取该文件夹（权限、锁定等） | 检查文件夹和文件 |
| `[BMS Parser] … 단타로 배치`（“作为单键放置”） | 缺少长按终点键音的长条起点 | 检查谱面中长按起点/终点键音的配对 |
| 看不到 CUSTOM 标签页 | `hwa/` 中没有识别到曲目，或设置了 `CustomEnabled=0` | 确认曲目文件夹中是否至少有谱面、音频或图片之一，以及 `config.txt` 中是否为 `CustomEnabled=1`（修改后需重启） |

- 在 `config.txt` 中删除某一行后，该项从下一首曲目起恢复默认值（v0.3.6）。
- 在值后面加上 `// 备注`，或在空格后加上 `# 备注`，会作为行内注释被忽略（v0.3.27）。颜色值首字符 `#` 仍会照常读取。
- 如果旧版本生成的 `config.txt` 中缺少新版本的设置项，启动时会以默认值追加到文件末尾（v0.3.14，日志 `[Config] … 새 설정 항목 N개 … 추가`（“已添加 N 个新设置项”））。现有行不会被改动。
- 自制曲目编号（990001…）记录在 `SaveCustomKey/song_ids.txt` 中，因此添加或删除文件夹不会使其他曲目的编号发生偏移。删除此文件后，下次启动时会按扫描顺序重新编号。

---

## 仓库结构

```text
.
├─ mod/
│  ├─ PIURiseCustom/         # 自制谱面 · 离线一体化主力模组
│  └─ PIURiseSkeleton/       # 用于只读观察判定的最小骨架模组（请勿与 PIURiseCustom 一起安装）
├─ docs/
│  ├─ hooks.md               # Hook 目标、完整补丁列表、更新检查流程
│  ├─ offline_feasibility.md # 离线桩设计分析
│  └─ handover/              # 环境、流水线、设计意图、失败案例、验证历史的详细文档
├─ tests/
│  └─ PIURiseCustom.Tests/   # 纯逻辑 xUnit 测试（文本解码、UCS/BMS 解析器、PNG 解码器，无需游戏即可运行）
├─ tools/
│  └─ release.ps1            # 构建、SHA256、发布说明、发布 GitHub 单 DLL 版本的脚本
├─ CHANGELOG.md              # 各版本变更内容
├─ AGENTS.md                 # 代理/开发交接中心文档
├─ CLAUDE.md                 # 链接 @AGENTS.md 的文件
└─ PROGRESS.md               # 开发进度记录
```

---

## 注意事项

- 本项目以 **个人研究及离线游玩自制内容为目的** 而制作。
- 为防止污染在线排行榜/记录，默认设置中启用了 `OfflineMode=1` 和 `BlockSave=1`。
- 本仓库不包含游戏原始资源、二进制文件、IL2CPP 转储及反编译代码。
