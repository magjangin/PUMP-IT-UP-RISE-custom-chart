# PUMP IT UP RISE — 주입 파이프라인, 빌드·실행·릴리스 및 로그 기준

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 핵심 훅 시그니처와 5단계 주입 파이프라인, 빌드·배포·실행·부팅/성능 로그 기준, GitHub 릴리스 규칙의 상세 내역을 담고 있습니다.

---

## 1. 핵심 훅 시그니처와 주입 파이프라인
- **주입 흐름**: `version.dll` (MelonLoader) → `Mods\PIURiseCustom.dll` → `OnInitializeMelon`에서 `SafePatcher.ApplyAll(HarmonyInstance)`
  - 패치 클래스 수 이력: v0.3.20 기준 **66개 패치 클래스** (v0.3.9~v0.3.19는 65개, v0.3.5~v0.3.8은 60개, v0.3.3~v0.3.4는 61개) + 노트 비주얼 `LateUpdate` 훅 2개는 기능이 켜졌을 때만 `MainStage.Start`에서 동적 부착. (v0.3.2 63/63 실기 부팅 확인 `2026-11-23 17:13`)
- **interop 네임스페이스 규칙**: 전역 타입 `Il2Cpp.MainStage`, 네임스페이스 타입 `Il2CppPIUMobileStepDLL.PUMPPlayer` (**확인**).
- **커스텀 곡 주입 파이프라인 요약** (전체 표는 [docs/hooks.md](../hooks.md) §4):
  1. `Mk2SongLoader.CacheSongTable` / `CacheArcadeSongTable` Prefix → `PIUDataBase.songTable`에 `Song` 주입
  2. `Mk2SongLoader.CacheAllChannels` / `IsEmpty` / `GetChannelSongList`, `NewChannelListUI.InitializeListForBoxes` → `CUSTOM` 채널(enum `99`, 게임이 99를 정의하면 부팅 때 미정의 값을 위로 찾아 쓰고 `[CustomChannel] … 채널 값` 경고, v0.3.32)
  3. `MainStation.GAMESTART` Prefix에서 템플릿 공식 곡으로 바꿔 통과 → Postfix에서 `PlayerData.Song` / `SelectedLevel` / `Curtain` 복원
  4. `PlayBase.LoadStep` Prefix(템플릿 경유) → `Step.Load(byte[])` Postfix에서 `nNote` / `nBlock` / `pBlock`만 자체 파서 결과로 교체 후 `InitData()`
  5. `AudioManager.LoadMusicSound` → `LoadMusic(byte[])`, `BGAPlayer.Load` → `VideoPlayer.url = file://…`
- **스켈레톤 훅 및 `PUMPPlayer` 핵심 필드**:
  - `Il2Cpp.MainStage.Start()` RVA `0x67F5C0` — 스테이지 시작, 카운터 초기화
  - `Il2CppPIUMobileStepDLL.PUMPPlayer.JudgeStep_PostProcess(int bank, JUDGE judgement, int noteCount, bool bJudgeLong, float factor)` RVA `0x79A7B0` — 판정 집계
  - `Il2Cpp.MainStage.SaveResult()` RVA `0x680FB0` — 곡 종료·결과 진입, 판정 카운트 로그
  - 필드 오프셋: `PUMPPlayer._stat` `int[,]` `@0xD8`, `_scoreJudge` `float` `@0x164`, `_playBase` `@0x180`, `_mod` `GameModifier` `@0x198`

---

## 2. 빌드 명령 및 `Mods/` 배포 경로
- **통합 커스텀·오프라인 모드 (`PIURiseCustom`, 주력)**:
  ```powershell
  dotnet build "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\mod\PIURiseCustom\PIURiseCustom.csproj" -c Release -p:Deploy=true
  ```
  - 산출물: `mod\PIURiseCustom\bin\Release\PIURiseCustom.dll` → 배포: `H:\pump it up hwa\Mods\` (독립 사본)
  - interop가 없으면(게임 업데이트 직후 등) 빌드가 `CheckGameReferences` 타깃에서 원인 메시지와 함께 즉시 실패한다 → 게임을 1회 실행해 `Il2CppAssemblies`를 재생성한 뒤 재빌드할 것.
- **커스텀 곡 폴더 (`H:\pump it up hwa\hwa\`)**:
  - DEFLATE / STARGAZER 표준 `hwa/<곡>/` 또는 `hwa/<앨범>/<곡>/` 규격
  - 덮어쓰기 슬롯: `hwa/override/`(목록 미등록, 모든 공식 곡 대체)와 `hwa/<공식SongID>/`(그 곡만 대체)는 `hwa/` 바로 아래만 인정. `CustomPackManager._byFolderKey`의 이름 키는 최상위 폴더만, 앨범 곡은 `앨범/폴더` 키만 등록한다(v0.3.47 — 이전엔 `hwa/<앨범>/override/`가 공식 곡 전체를 덮어썼다)
  - 구성 파일: `info.txt`, `*.ucs`/`*.bms`, `music.ogg`/`*.mp3`, `video.mp4`/`*.webm`, `Thumbnail.png`/`cover.png`
  - 폴더 변경은 게임 재시작 시 반영, 선곡 화면 `CUSTOM` 채널 탭 자동 추가.
- **설정 파일 (`H:\pump it up hwa\SaveCustomKey\config.txt`)**:
  - Sixtar Gate `SaveCustomKey/config.txt` 전 항목 호환, `MainStage.Start` 시 자동 핫리로드:
    - `AutoPlay`, `AllPerfect`, `BlockSave`, `MaxScore`, `CustomChartOffsetMs`, 판정바, 키뷰어, 노트 흔들림, 속도 카오스, `CustomNotes/`, 서든/히든, 페이드 인/아웃, 커스텀 마라톤, `LaneCoverDebug`
    - (부팅 전용 항목: `OfflineMode`, `CustomEnabled`, `UnlockAllDlc`, `SkipIntro`, `SmokeTest` 5종만 — 핫리로드 시 변경하면 경고 로그만 남김)
- **읽기 전용 스켈레톤 (`PIURiseSkeleton`)**:
  ```powershell
  dotnet build "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\mod\PIURiseSkeleton\PIURiseSkeleton.csproj" -c Release
  ```
  - `PIURiseCustom`과 같은 훅을 중복으로 걸므로 `Mods\`에 함께 두지 않는다.

---

## 3. 릴리스 절차 및 GitHub 배포 규칙
- **GitHub 릴리스 배포 규칙 (2026-12-01 사용자 지시)**:
  - **빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
  - 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다.
  - **버저닝 규칙 (2026-12-16 사용자 지시)**: 마지막 숫자(패치)가 50 이상이 되면 중간 숫자(마이너)를 올리고 패치를 `0`으로 초기화한다(예: `0.3.x` → `0.4.0`, `0.4.49` 이후 `0.5.0`).
  - (참고: 2026-12-01부터 적용; v0.3.3~ 이전 릴리즈는 DLL·`CHANGELOG.md`·`README.md` zip이었음)
- **릴리스 스크립트 (`tools/release.ps1`, 게임 설치 PC에서 실행, v0.3.5~)**:
  1. `Mod.cs`의 `Version`과 `CHANGELOG.md` 최상단 `## [버전]`을 같이 올려 `main`에 머지.
  2. `.\tools\release.ps1` 실행 (버전 일치 확인 → 단위 테스트 `tests\PIURiseCustom.Tests`(2026-12-17~, 실패 시 중단) → 양 프로젝트 Release 빌드 `-warnaserror` 및 DLL 파일 버전 대조 → `dist\PIURiseCustom.dll` + SHA256 + 노트 초안 생성).
  3. `.\tools\release.ps1 -Publish` 실행 (`main`·깨끗한 트리·`origin/main` 일치 및 `gh` CLI 설치·인증 사전 확인 → 태그 푸시 → `gh release create`).
  - 같은 태그가 이미 있으면 중단한다.
  - `local` 원격이 있으면 `-Publish`가 `main`·태그도 함께 푸시한다.
  - 빌드에 게임 interop DLL이 필요하므로 클라우드·CI 환경에서는 빌드할 수 없다.

---

## 4. 게임 실행 방법 및 정상 부팅·성능 로그 기준
- **실행**:
  - **독립 사본**: `H:\pump it up hwa\PUMP IT UP RISE.exe` 직접 실행 (`steam_appid.txt` 덕분에 Steam 설치본으로 되돌아가지 않음. `OfflineMode=1`이면 Steam 클라이언트 없이도 부팅(v0.3.9~, 사용자 확인), `OfflineMode=0`이면 Steam을 켜 둘 것).
  - **Steam 설치본**: `steam://rungameid/2756930` (`steam_appid.txt` 없이 exe 직접 실행 시 `SteamAPI_RestartAppIfNecessary`로 종료됨).
  - **로그 경로**: `<게임>\MelonLoader\Latest.log`
- **부팅 정상 판정 로그**:
  - `[Build] …` 및 `[Build] … 파일 지문 일치` (v0.3.11~)
  - `[Patch] Harmony 패치 66/66개 적용 완료` (v0.3.20~; v0.3.9~v0.3.19는 65, v0.3.5~v0.3.8은 60, v0.3.3~v0.3.4는 61)
  - `[Patch] 사전 JIT 점검 통과 — 메서드 N개` (v0.3.6~)
  - `PIURiseCustom v<버전> loaded`
  - `[hwa] 파일 캐시 예열 완료` (v0.3.11~, 부팅 직후 첫 프레임들)
  - `[CustomJacket] 자켓 N개 백그라운드 디코딩 시작` (v0.3.12~)
  - `[OfflineStub] SteamManager.CheckTicket 가로챔`
  - 예전 `config.txt`면 첫 부팅에 `[Config] config.txt에 없던 새 설정 항목 N개를 파일 끝에 기본값으로 추가: …` (v0.3.14~, 다음 부팅부터는 안 뜸)
  - 비주얼 기능을 켠 상태로 곡에 들어가면 `[NoteVisual] … LateUpdate 훅을 붙였습니다`
- **무인 실기 점검 (`tools\smoke.ps1`, v0.4.9~)**: `config.txt`의 `SmokeTest`를 잠시 `1`로 바꿔 게임을 띄우고 `[SmokeTest] PASS`/`FAIL`을 기다린 뒤 설정을 되돌리고 게임을 닫는다. 종료 코드 0 PASS / 1 FAIL / 2 시간 초과 / 3 게임이 꺼짐 / 4 시작 실패.
  - 지나는 길: 타이틀 → 모드 선택(워밍업) → 선곡 CUSTOM 탭 → 첫 커스텀 곡(12초) → 결과창 → 「다시 하기」(6초) → 결과창 → 선곡 복귀. 곡을 끝까지 듣지 않고 `MainStage.CheckGameOver`가 곡 끝에서 하는 일을 그대로 불러 결과창으로 간다.
  - 합격 조건: 채보 주입·노트 수·커스텀 음원·음악 진행·BGA 주소와 재생·판정 발생·BAD/MISS 0(`SmokeVerdict.cs`), 그리고 훅 전부 적용. 점검이 못 보는 것: 직접 친 판정, 더블·코업, 마라톤, 멀티.
  - 결과 줄 끝의 `가장 긴 프레임`과 `첫 BAD/MISS 때 프레임`은 합격 여부에 쓰지 않는 기록이다. 놓친 순간의 프레임이 길면(판정 창 125ms 안팎) 채보가 아니라 끊김 탓이니 조용한 상태에서 다시 돌린다. 짧은데도 놓쳤으면 채보 시각이나 자동 연주 훅을 본다.
  - 2026-12-31 기록: Steam판 첫 점검이 자동 연주 BAD 1개로 FAIL했다(그때 PC에서 다른 작업이 함께 돌았다). 기록을 넣고 조용한 상태로 다시 돌리니 Steam판 두 번, 1.6.0 사본 한 번 모두 PASS이고 가장 긴 프레임은 15~77ms였다. 원인을 확정하지는 못했다. 또 FAIL이 나오면 `첫 BAD/MISS 때 프레임`이 100ms를 넘는지부터 볼 것.
  - 창을 맨 뒤로 보내고 게임 안에서 키보드·마우스·패드 입력을 잠그므로 점검 중에도 PC를 쓸 수 있다(앞에 두고 보려면 `-Front`). 소리는 게임 안에서 끄므로 볼륨 믹서 값은 그대로다.
- 창 없이 부팅만 확인하려면 `-batchmode -nographics --melonloader.hideconsole`로 띄운다(2026-12-22 확인: `[Patch] 66/66`·오프라인 스텁까지 진행됨). 소리는 나므로 볼륨 믹서에서 그 프로세스를 음소거할 것.
- **로딩 성능 로그 (v0.3.10~)**:
  - 선곡 미리듣기: `[CustomBGM] … (prefix=PREVIEWAUDIO) — …, FMOD 열기(스트림) ~1ms`
  - 본게임: `[ChartPerf] … Il2Cpp 구성 Nms`, `[CustomBGM] … (prefix=AUDIO) — … FMOD 열기(전체 디코딩) ~305ms`, `[CustomBGA] VideoPlayer 준비 완료 (Nms)`
