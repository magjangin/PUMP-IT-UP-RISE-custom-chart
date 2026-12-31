[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# PUMP IT UP RISE Custom Chart Mod (`PIURiseCustom`)

**PUMP IT UP RISE** (Steam / Unity 2022.3 IL2CPP)용 MelonLoader 기반 **커스텀 차트 · 미디어 주입 · 오프라인 모드** 통합 프로젝트입니다.

- **현재 버전:** `v0.8.12`
- **제작자:** 화영왕 (`magjangin`)
- **대상 게임:** PUMP IT UP RISE (Steam AppID `2756930`, Build `27638235`(1.7.0)·`26399668`(1.6.0) 기준 실기 검증)
- **로더:** MelonLoader `0.7.5` 또는 `0.7.3` (`net6.0` / IL2CPP)

---

## 주요 기능

### 1. 커스텀 곡 & `CUSTOM` 채널 자동 추가
- 선곡 화면에 **`CUSTOM` 채널 탭**을 자동으로 추가하고, 게임 폴더 내 `hwa/` 디렉터리의 커스텀 곡을 독립 곡(곡 ID `990001`~, `SaveCustomKey/song_ids.txt`에 폴더별로 고정 저장)으로 주입합니다.
- `TAB` 키로 **5K / 6K** 전환, 로딩 커튼 자켓·난이도 표시, 결과 화면(`DANCE GRADE`) 진입까지 전 구간을 지원합니다.
- `hwa/` 폴더에 곡을 추가·삭제한 내용은 **게임을 다시 시작하면** 반영됩니다. (이전 문서의 `F9`/`F10` 단축키는 구현된 적이 없어 삭제했습니다.)

### 2. 자체 차트 파서 (`.ucs` / `.bms` / `.bme` / `.bml`)
- 게임 내장 `StepLoader.LoadUserStep`의 멀티블록(변속) 버그를 우회하여 `PIUMobileStepDLL.Step_t` 구조를 직접 구성합니다.
- `.ucs`(5/10레인) 및 5키 `.bms`/`.bme`/`.bml`(채널 `16 11 12 13 14` → ↙ ↖ ◎ ↗ ↘), 롱노트(`#WAV` 키음 이름 `holdstart`/`홀드시작` 등으로 시작·끝 페어링), 변속(비변속 곡은 단일 블록 유지) 및 `STOP(09)` 딜레이 블록을 지원합니다. 표준 BMS 롱노트(LNTYPE 1의 `5x` 채널, `#LNOBJ`)는 지원하지 않습니다. 끝이 없는 롱노트 시작은 단타로 배치하고 경고합니다.
- BMS는 노트 위치를 정확히 표현하는 최소 분할을 자동으로 골라 셋잇단(12·24분 등)도 어긋나지 않게 변환합니다.
- `#RANDOM`/`#IF`·`#SWITCH` 분기가 있는 BMS는 1번 분기(`#SETRANDOM n`·`#SETSWITCH n`이면 n번)만 읽습니다. 매번 같은 차트가 나옵니다.
- `info.txt`·차트·`config.txt`는 UTF-8 / EUC-KR(CP949) / Shift-JIS를 자동 판별해 읽습니다.

### 3. 커스텀 BGM · BGA · 자켓 · 로딩 썸네일
- **BGM:** `.ogg`, `.mp3`, `.wav`, `.flac` (FMOD `MusicPlayer.Load` 직접 로드, 프리뷰 BGM 별도 지원)
- **BGA:** `.mp4`, `.webm` (선곡 프리뷰 및 인게임 BGA 재생)
- **자켓 & 썸네일:** `cover.png`, `jacket.png`, `Thumbnail.png` 등 자동 인식 + 16:9 이미지 로딩 썸네일 지원

### 4. 오프라인 서버 스텁 (`OfflineMode`)
- 커스텀 플레이 중 온라인 랭킹/기록 오염을 방지하기 위해 기본값으로 게임 서버 통신을 차단하고 로컬 스텁 응답을 반환합니다.
- 멀티플레이 WebSocket 접속 대상을 로컬(`127.0.0.1:1`)로 바꿔(`NetworkManager.InitMultiCon`), 오프라인 모드에서는 외부로 나가는 통신이 없습니다. 멀티 메뉴는 열리지만 접속은 즉시 실패합니다.
- 온라인 모드(`OfflineMode=0`)에서도 커스텀 곡·`AutoPlay`·`AllPerfect` 플레이의 결과 전송은 서버로 보내지 않습니다(`[OnlineGuard]`).
- `OfflineMode`·`CustomEnabled`·`UnlockAllDlc`·`SkipIntro` 변경은 게임을 다시 시작해야 적용됩니다(다른 설정은 다음 곡부터 핫리로드).
- 응답 형식을 모르는 서버 명령은 빈 객체 `{}`로 응답하고 로그에 한 번 경고합니다(`[OfflineStub] 응답 형식 미확인 명령`).
- 오프라인 모드에서는 Steam 초기화(`SteamManager.InitManager`)와 DLC 소유 확인(`CheckAllDLCStatus`/`IsDLCInstalled`)도 로컬에서 처리합니다(v0.3.9, 서버·Steam 종료 대비 보존 목적). DLC는 `UnlockAllDlc=1`일 때만 소유로 처리하고 기본값(0)은 DLC 없음입니다(v0.3.13, 변경 시 **게임 재시작 필요**). `OfflineMode=0`이면 Steam·DLC 확인은 게임 원본 그대로입니다. 오프라인 모드에서는 Steam 클라이언트를 켜지 않아도 게임이 실행됩니다(실기 확인).

### 5. 플레이 옵션 & 인게임 오버레이 (`SaveCustomKey/config.txt`)
Sixtar Gate: STARTRAIL / DEFLATE 통합 규격과 호환되는 설정 파일을 지원하며, **수정 후 저장하면 다음 곡 진입 시 자동 핫리로드**됩니다.
- **플레이:** `AutoPlay`, `AllPerfect`, `BlockSave`, `MaxScore`, `CustomChartOffsetMs`
- **판정바:** 가로/세로 방향, 모양(사각/알약/삼각), 위치(`Left`/`Center`/`Right`). 방금 난 판정은 잠깐 밝게 보입니다.
- **실시간 키뷰어:** `GameInputManager` 기반 5K/6K 실시간 키 입력 표시 및 색상 커스터마이징. 누르면 바로 켜지고 떼면 남은 빛이 짧게 빠집니다.
- **비주얼 모디파이어:** 노트 흔들림(`NoteSway`), 속도 카오스(`NoteSpeedChaos`), 커스텀 노트 스킨(`CustomNotes`, 게임 폴더 `CustomNotes/`의 `0~4.png`·`DL/UL/C/UR/DR.png` 등 — PNG를 넣거나 빼면 다음 곡부터 다시 읽음), 서든/히든(`Sudden`/`Hidden`), 페이드 인/아웃(`FadeIn`/`FadeOut`)
  - 모두 꺼져 있으면 매 노트 훅을 아예 걸지 않아 프레임 부담이 없습니다(곡 시작 때 설정을 보고 자동으로 붙이거나 뗌, v0.3.3).
- **커스텀 마라톤:** `CustomMarathon`, `CustomMarathonAutoNext`

---

## 설치 및 사용 방법

1. 게임 폴더에 **MelonLoader 0.7.5**를 설치하고 게임을 1회 실행해 `MelonLoader/Il2CppAssemblies/`를 생성합니다.
2. 빌드한 `PIURiseCustom.dll`을 `<게임 폴더>\Mods\`에 복사합니다.
3. `<게임 폴더>\hwa\` 아래에 커스텀 곡 폴더를 배치합니다.

### `hwa/` 폴더 구조 예시

1단계 곡 폴더와 2단계 앨범 폴더 구성을 모두 지원합니다.

```text
<PUMP IT UP RISE 설치 폴더>/
├─ Mods/
│  └─ PIURiseCustom.dll
├─ SaveCustomKey/
│  └─ config.txt          # 최초 실행 시 자동 생성
└─ hwa/
   ├─ <곡 폴더>/
   │  ├─ info.txt         # (선택) 제목, 아티스트, BPM, 레벨 정보
   │  ├─ chart.bms        # 또는 .ucs / .bme / .bml
   │  ├─ music.ogg        # 또는 .mp3 / .wav / .flac
   │  ├─ music_preview.ogg # (선택) 미리듣기 BGM
   │  ├─ video.mp4        # (선택) BGA (.mp4 / .webm)
   │  └─ cover.png        # (선택) 자켓 (cover/jacket/Thumbnail 등)
   └─ <앨범 폴더>/
      ├─ cover.png        # (선택) 앨범 표지·설명 txt가 있어도 앨범으로 인식 (v0.3.14)
      └─ <곡 폴더>/
         └─ ...
```

앨범 폴더 자체에 차트·음원(.ogg/.mp3/.flac)·영상을 두면 앨범이 아니라 곡 폴더로 읽힙니다.

**공식 곡 덮어쓰기 슬롯 (고급):** `hwa/` **바로 아래**의 `override/` 폴더는 선곡 목록에 올라가지 않고, 공식 곡을 플레이할 때 그 곡의 차트·음원·BGA·자켓 대신 쓰입니다. `hwa/<공식 곡 ID>/`처럼 공식 곡 ID와 같은 이름의 폴더는 그 공식 곡 하나만 덮어씁니다. 앨범 안(`hwa/<앨범>/override/` 등)의 같은 이름 폴더는 슬롯이 아니라 일반 커스텀 곡으로만 등록됩니다(v0.3.50).

### `info.txt` 작성 예시 (선택)

차트 헤더(`#TITLE`, `#ARTIST`, `#BPM`, `#PLAYLEVEL`)가 있으면 자동으로 읽으며, `info.txt`가 있으면 최우선으로 덮어씁니다. UTF-8 / EUC-KR(CP949) / Shift-JIS를 자동 판별합니다.

```text
title: 곡 제목
artist: 아티스트명
bpm: 180
level: 10, 15, 20
double: 18, 22
```

### `SaveCustomKey/config.txt` 주요 설정

저장하면 다음 곡(`MainStage` 진입)부터 자동 핫리로드됩니다. 줄을 지우면 기본값으로 돌아갑니다.

| 항목 | 기본값 | 설명 |
|---|---|---|
| `OfflineMode` | `1` | 게임 서버 통신 차단 및 로컬 스텁 사용 (**재시작 필요**) |
| `CustomEnabled` | `1` | 커스텀 곡·미디어 주입 활성화 (**재시작 필요**) |
| `CustomChartOffsetMs` | `0` | 커스텀 차트 공통 싱크 오프셋(ms) |
| `UnlockAllDlc` | `0` | 오프라인 모드에서 공식 DLC를 소유한 것으로 처리 (**재시작 필요**, `0`=DLC 없음) |
| `SkipIntro` | `0` | 켤 때 나오는 경고문·로고·오프닝 영상(약 40초)을 자동으로 넘김 (**재시작 필요**) |
| `SmokeTest` | `0` | 개발용 무인 점검. 보통은 `tools\smoke.ps1`이 켰다가 되돌립니다 (**재시작 필요**) |
| `AutoPlay` / `AllPerfect` | `0` | 오토플레이 / 올퍼펙트 판정 (활성 시 온라인 결과 전송 보류) |
| `BlockSave` | `1` | 로컬 클리어 기록 저장 차단 (옵션·키설정은 정상 저장) |
| `MaxScore` | `1000000` | 결과 화면 점수 표시 기준치 |
| `EnableJudgmentBar` / `EnableKeyViewer` | `1` | 실시간 판정바 / 5K·6K 키뷰어 오버레이 |
| `NoteSway` / `NoteSpeedChaos` / `Sudden` / `Hidden` / `FadeIn` / `FadeOut` / `CustomNotes` | `0` | 노트 비주얼 모디파이어 (모두 꺼지면 매 노트 훅 자체를 해제) |
| `CustomMarathon` / `CustomMarathonAutoNext` | `0` | 커스텀 곡 연속 마라톤 모드 및 자동 넘김 대기(초) |

---

## 소스 빌드 방법

.NET 6.0 이상 SDK와 MelonLoader가 1회 실행된 게임 폴더(`Il2CppAssemblies` 생성 완료 상태)가 필요합니다.

```powershell
# 일반 빌드 (게임 폴더에 복사하지 않음)
dotnet build "mod/PIURiseCustom/PIURiseCustom.csproj" -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\PUMP IT UP RISE"

# 빌드 후 Mods/ 폴더로 자동 배포
dotnet build "mod/PIURiseCustom/PIURiseCustom.csproj" -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\PUMP IT UP RISE" -p:Deploy=true
```

`Il2CppAssemblies`가 없으면 빌드가 원인 메시지와 함께 바로 멈춥니다. 게임을 MelonLoader로 한 번 실행한 뒤 다시 빌드하세요.

---

## 게임 업데이트 대응

- 모드는 부팅할 때 `MelonLoader/Latest.log`에 Steam 빌드 번호·게임 버전·게임 파일 지문(`GameAssembly.dll`·`global-metadata.dat` 크기)을 남기고, 검증된 빌드(`27638235` / `1.7.0`, `26399668` / `1.6.0`)와 다르면 경고합니다. Steam이 관리하지 않는 복사본처럼 빌드 번호를 못 읽는 경우에도 파일 지문으로 업데이트 여부를 알 수 있습니다(v0.3.11).
- Harmony 패치는 **기능별로 따로 적용**됩니다. 업데이트로 일부 메서드가 바뀌어도 그 기능만 꺼지고 나머지는 동작하며, 로그의 `[Patch] … 실패` 줄에 꺼진 패치 이름이 나옵니다.
- 오프라인 차단 패치가 하나라도 빠지면 `[Patch] 오프라인 스텁 패치 … 적용 실패` **오류**가 뜹니다. 이 줄이 보이면 고칠 때까지 온라인 계정으로 플레이하지 마세요.
- 업데이트로 패치 코드가 쓰는 게임 내부 필드가 사라졌다면, 부팅 때 미리 걸러 그 패치만 끄고 `[Patch] 적용 실패 … JIT 실패` 줄로 알려줍니다(v0.3.6).
- 업데이트 뒤 켜는 데 유난히 오래 걸리면 `tools\rewrite-slow-files.ps1`을 돌려 보세요. Steam이 흩어 저장한 큰 파일만 한 덩어리로 다시 써서 하드디스크 읽기를 빠르게 합니다(내용은 그대로, 게임을 끈 상태에서 실행).
- 점검 순서와 패치별 영향 표: [docs/hooks.md](docs/hooks.md) §4·§5

---

## 문제 해결

`<게임 폴더>/MelonLoader/Latest.log`에서 `[PIURiseCustom]` 줄을 찾아 아래 표와 맞춰 보세요.

| 로그·증상 | 뜻 | 할 일 |
|---|---|---|
| `[Build] … 검증되지 않은 빌드입니다` | 게임이 업데이트됨 | 아래 줄들을 확인. 문제없으면 그대로 사용 가능 |
| `[Patch] … 적용 실패` / `JIT 실패` | 그 기능만 꺼짐(나머지는 동작) | [docs/hooks.md](docs/hooks.md) §4 표에서 영향 기능 확인 |
| `[Patch] 오프라인 스텁 패치 … 적용 실패` (오류) | 일부 통신이 실제 서버로 나갈 수 있음 | 고치기 전에는 온라인 계정으로 플레이하지 말 것 |
| `[OnlineGuard]` / `[SaveGuard] … 적용 실패` (오류) | `OfflineMode=0` 또는 `BlockSave=0` 상태에서 커스텀/오토/올퍼펙트 보호 패치가 빠짐 | 고치기 전에는 온라인 플레이·기록 저장 주의 |
| `[Config] 이 모드가 쓰지 않는 키 … 무시합니다` | `config.txt`에 오타 또는 다른 게임 전용 키 | 오타면 고치기. Sixtar Gate 공용 설정이면 무시해도 됨 |
| `[Config] 해석할 수 없는 값 N개는 직전 값을 유지합니다: …` | 값 형식 오류(`AutoPlay=O`, `Sudden=30%`, 쉼표 소수점 등) | 켜기/끄기는 `1`/`0`, 숫자는 `.` 소수점, 색은 `#RRGGBB[AA]` 또는 `R,G,B[,A]`로 고치기 |
| `[UCS Parser] … 숫자로 읽을 수 없는 타이밍 헤더 N개` | `:BPM=`·`:Delay=`·`:Beat=`·`:Split=` 값에 글자·쉼표 소수점이 섞임 | `.` 소수점 숫자로 고치기(예: `:BPM=150.5`). 고치기 전엔 직전 블록 값으로 진행해 싱크가 어긋남 |
| `[BMS Parser] … 지원하지 않는 채널을 무시했습니다: …` | BMS에 미정의 `STOP`(09) 토큰·2P(2x)·표준 롱노트(5x/6x)·5키 밖 레인 채널이 있음 | 5키 채널(16·11~14)과 `#WAVxx` 키음 이름 롱노트, `#STOPxx` 정의를 확인해 다시 저장 |
| `[Config] OfflineMode=…` / `CustomEnabled=…` / `UnlockAllDlc=… 변경은 게임을 다시 시작해야` | 실행 중에 바꾼 부팅 전용 값은 다음 실행부터 적용 | 게임 재시작 |
| `[hwa] 곡 폴더 건너뜀` | 그 폴더를 읽지 못함(권한·잠금 등) | 폴더·파일 확인 |
| `[BMS Parser] … 단타로 배치` | 홀드 끝 키음이 없는 롱노트 시작 | 차트의 홀드 시작/끝 키음 짝 확인 |
| CUSTOM 탭이 안 보임 | `hwa/`에 인식된 곡이 없거나 `CustomEnabled=0`으로 설정됨 | 곡 폴더에 차트·음원·이미지 중 하나가 있는지, `config.txt`에서 `CustomEnabled=1`인지 확인(변경 시 재시작) |

- `config.txt`에서 줄을 지우면 그 항목은 다음 곡부터 기본값으로 돌아갑니다(v0.3.6).
- 값 뒤에 `// 메모` 또는 공백 뒤 `# 메모`를 붙이면 인라인 주석으로 무시합니다(v0.3.27). 색상값 첫 글자 `#`은 그대로 읽습니다.
- 예전 버전이 만든 `config.txt`에 새 버전의 설정 항목이 없으면 부팅 때 파일 끝에 기본값으로 덧붙입니다(v0.3.14, 로그 `[Config] … 새 설정 항목 N개 … 추가`). 기존 줄은 건드리지 않습니다.
- 커스텀 곡 번호(990001…)는 `SaveCustomKey/song_ids.txt`에 기억돼, 폴더를 추가·삭제해도 다른 곡 번호가 밀리지 않습니다. 이 파일을 지우면 다음 실행 때 스캔 순서대로 다시 매깁니다.

---

## 저장소 구조

```text
.
├─ mod/
│  ├─ PIURiseCustom/         # 통합 커스텀 차트 · 오프라인 주력 모드
│  └─ PIURiseSkeleton/       # 읽기 전용 판정 관찰용 최소 스켈레톤 모드 (PIURiseCustom과 함께 설치하지 말 것)
├─ docs/
│  ├─ hooks.md               # 후킹 타깃, 전체 패치 목록, 업데이트 점검 절차
│  ├─ offline_feasibility.md # 오프라인 스텁 설계 분석
│  └─ handover/              # 환경·파이프라인·설계 의도·실패 사례·검증 이력 상세 문서
├─ tests/
│  └─ PIURiseCustom.Tests/   # 순수 로직 xUnit 테스트 (텍스트 디코딩·UCS/BMS 파서·PNG 디코더, 게임 없이 실행)
├─ tools/
│  └─ release.ps1            # 빌드·SHA256·릴리즈 노트·GitHub 단일 DLL 릴리즈 게시 스크립트
├─ CHANGELOG.md              # 버전별 변경 사항
├─ AGENTS.md                 # 에이전트/개발 인수인계 허브 문서
├─ CLAUDE.md                 # @AGENTS.md 연결 파일
└─ PROGRESS.md               # 개발 진행 기록
```

---

## 주의사항

- 본 프로젝트는 **개인 연구 및 오프라인 커스텀 콘텐츠 플레이 목적**으로 제작되었습니다.
- 온라인 랭킹/기록 오염 방지를 위해 기본 설정에서 `OfflineMode=1`, `BlockSave=1`이 활성화되어 있습니다.
- 게임 원본 에셋, 바이너리, IL2CPP 덤프 및 디컴파일 코드는 본 저장소에 포함되지 않습니다.
