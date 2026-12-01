# PUMP IT UP RISE — 인수인계 허브 (AGENTS.md)

> 작성 2026-11-22, 최신화 2026-11-30 (현재 버전 v0.3.20).  
> 버전별 상세 변경은 [CHANGELOG.md](CHANGELOG.md), 진행 기록은 [PROGRESS.md](PROGRESS.md), 훅 전체 표는 [docs/hooks.md](docs/hooks.md), 상세 설계·Dead Ends·검증 기록은 `docs/handover/`를 참고하세요.

---

## 1. 게임 버전 및 고정 여부
- Steam appid 2756930, **buildid 26399668**, 게임 버전 1.6.0 (MelonLoader 로그), GameAssembly.dll 수정일 2025-11-05 (확인)
- **Steam 설치본은 고정 안 됨**: appmanifest_2756930.acf `AutoUpdateBehavior 0`(자동 업데이트). DepotDownloader 다운그레이드·.acf 패치 차단은 하지 않았다
- **작업·플레이용 독립 사본 `H:\pump it up hwa` (2026-11-24~)**: Steam 설치본(`H:\steam\steamapps\common\PUMP IT UP RISE`, 1.6.0 / 26399668)을 robocopy로 통째로 복사한 것(18,450개, 39.43GB). Steam이 관리하지 않으므로 **업데이트되지 않아 사실상 1.6.0으로 고정**된다.
- **스팀리스(Steamless) 검증 및 순수 C# 모드 레벨 Steam/DLC 완전 우회 (2026-11-24, 옵션 A 적용)**:
  - **Steamless (SteamStub DRM 검증)**: `PUMP IT UP RISE.exe`의 PE 섹션 분석 결과(`.text`, `.rdata`, `.data`, `.pdata`, `_RDATA`, `.rsrc`, `.reloc`), SteamStub 패킹 섹션(`.bind`, `.steam`)이 전혀 없는 순수 Unity x64 바이너리임(Steamless 언패킹 불필요, 이미 DRM-free).
  - **Goldberg 시도 및 전환 사유**: Goldberg Emulator(`steam_api64.dll`) 교체 시 게임 내 `Facepunch.Steamworks.SteamClient.Init`에서 초기화 불일치로 부팅 직후 `Application.Quit`이 트리거됨. 이에 따라 불안정한 외부 DLL 교체 대신 원본 `steam_api64.dll`을 복원하고, **모드 내부에서 Steam 종속성을 100% 가로채는 로컬 Steam Hooking(옵션 A)**으로 전환함.
  - **모드 레벨 Steam 우회 & DLC 해금 (`OfflineStubPatches`)**:
    - `SteamManager.InitManager` Prefix: 오프라인 모드일 때 `__instance.IsUseSteam = false`로 강제 설정하여, 내부의 `SteamAPI_RestartAppIfNecessary(Application.Quit)` 및 `SteamClient.Init`을 원천적으로 건너뛰고 바로 `PlayerData.StartLoad` 및 `CheckTicket`으로 직행. Steam 클라이언트 실행 여부와 무관하게 독립 구동. **Steam 클라이언트를 끈 상태의 부팅은 사용자가 v0.3.9에서 실기 확인(2026-11-24)** — 이 기능을 넣은 이유가 그것이다. 로그상 순서는 `IsUseSteam = false 설정` → `CheckTicket` → `CheckAllDLCStatus`(2026-11-24 19:31, 2026-11-25 10:47). §5의 14:18 종료 사례는 v0.3.9 이전 동작
    - `SteamManager.CheckUseSteam` / `GetIsUseSteam` Prefix: 오프라인 상태일 때 `false` 반환.
    - **v0.3.13부터 DLC 해금은 `config.txt` `UnlockAllDlc`(기본 0=끔, 부팅 전용)로 켜고 끈다** — 사용자는 DLC에 관심이 없고 켜고 끌 수 있으면 된다고 함(2026-11-25). 0이면 아래 두 훅이 빈 소유 목록·`false`를 돌려 DLC 없음으로 처리한다(Steam 미초기화라 원본 조회는 어느 쪽이든 하지 않음). 기본값을 1로 바꾸지 말 것
    - `SteamManager.CheckAllDLCStatus` Prefix: Steamworks API 호출 없이 (`UnlockAllDlc=1`일 때) 11개 공식 DLC AppID(5344930 EZ2ON, 3932570 REMIX, 4445930 VOL.2, 4528900 PHOENIX 2023, 4744660 PHOENIX 2024, 4446060/5344920 RHYTHM PASS S1/S2, OST 4종)를 `dlcOwnedList`에 직접 등록.
    - `SteamManager.IsDLCInstalled` Prefix: 오프라인 모드에서 `UnlockAllDlc` 값을 반환(v0.3.9~v0.3.12는 항상 `true`).
  - `H:\pump it up hwa` 사본 및 `H:\steam\steamapps\common\PUMP IT UP RISE` 양쪽 모두 원본 DLL 복원 및 모드 배포 완료. 사본에는 appmanifest가 없어 `[Build] Steam buildid=(알 수 없음)`으로 나오는 것이 정상. 바탕화면 `게임들\PUMP IT UP RISE.exe - 바로 가기.lnk`가 사본 exe를 가리킨다.
- 모드가 부팅 때 `[Build] Steam buildid=…, 게임 버전=…, 파일 지문 일치/불일치`를 로그에 남기고, 검증 빌드(26399668 / 1.6.0)와 다르면 경고한다 (`SafePatcher.LogGameBuildInfo`, 상수 `VerifiedSteamBuildId`/`VerifiedGameVersion`/`VerifiedGameAssemblySize`/`VerifiedMetadataSize`). 새 빌드에서 실기 검증을 마치면 이 상수 4개와 이 절을 함께 갱신할 것
- **파일 지문 (v0.3.11, 확인)**: `GameAssembly.dll` 76,827,648바이트, `PUMP IT UP RISE_Data\il2cpp_data\Metadata\global-metadata.dat` 17,858,588바이트(둘 다 수정일 2025-11-05). 독립 사본은 appmanifest가 없어 buildid를 못 읽고 `Application.version`은 소규모 패치에도 그대로일 수 있어, 크기 비교를 3번째 근거로 넣었다. 크기만 보므로 같은 크기의 다른 빌드는 못 잡는다(**추정**: 실제로 그럴 가능성은 낮음)
- 업데이트 시 RVA(docs/hooks.md)는 전부 무효. Harmony 패치는 이름 기반이라 메서드 이름이 유지되면 동작, MelonLoader가 interop 자동 재생성

---

## 2. 런타임 백엔드 및 디컴파일 경로
- Unity 2022.3.62f2, **IL2CPP**, global-metadata.dat **v31**(암호화 없음, 매직 AF1BB1FA)
- 로더: MelonLoader 0.7.3 (version.dll 프록시, net6 런타임, 실제 호스트는 .NET 10 hostfxr)
- 덤프: `il2cpp_dump\` (Il2CppDumper, DummyDll/dump.cs/script.json/il2cpp.h). Assembly-CSharp만 분리: `il2cpp_dump\assembly-csharp.dump.cs`
- 시그니처: `src_dummy\` (ilspycmd, 본문 없음, RVA 주석)
- interop(모드 참조용): `<게임>\MelonLoader\Il2CppAssemblies\` (게임 첫 실행 때 MelonLoader가 생성)
- 의사코드: `slices\*.dll`(pe_slice) → REA(Ghidra) → `logs\*.rea.c`
- 위 분석 산출물 폴더는 전부 `.gitignore` 대상(개인 PC 전용)

---

## 4. 핵심 훅 시그니처와 주입 파이프라인
- 주입: version.dll(MelonLoader) → Mods\PIURiseCustom.dll → `OnInitializeMelon`에서 `SafePatcher.ApplyAll(HarmonyInstance)` (v0.3.20 기준 **66개 패치 클래스**, v0.3.9~v0.3.19는 65개, v0.3.5~v0.3.8은 60개, v0.3.3~v0.3.4는 61개 + 노트 비주얼 `LateUpdate` 훅 2개는 기능이 켜졌을 때만 `MainStage.Start`에서 동적 부착. v0.3.2 63/63 실기 부팅 확인 2026-11-23 17:13)
- interop 네임스페이스: 전역 타입 `Il2Cpp.MainStage`, 네임스페이스 타입 `Il2CppPIUMobileStepDLL.PUMPPlayer` (확인)
- 커스텀 곡 파이프라인 요약 (전체 표는 docs/hooks.md §4):
  1. `Mk2SongLoader.CacheSongTable/CacheArcadeSongTable` Prefix → `PIUDataBase.songTable`에 `Song` 주입
  2. `Mk2SongLoader.CacheAllChannels/IsEmpty/GetChannelSongList`, `NewChannelListUI.InitializeListForBoxes` → `CUSTOM` 채널(enum 99)
  3. `MainStation.GAMESTART` Prefix에서 템플릿 공식 곡으로 바꿔 통과 → Postfix에서 `PlayerData.Song/SelectedLevel/Curtain` 복원
  4. `PlayBase.LoadStep` Prefix(템플릿 경유) → `Step.Load(byte[])` Postfix에서 `nNote/nBlock/pBlock`만 자체 파서 결과로 교체 후 `InitData()`
  5. `AudioManager.LoadMusicSound` → `LoadMusic(byte[])`, `BGAPlayer.Load` → `VideoPlayer.url = file://…`
- 스켈레톤 훅:
  - `Il2Cpp.MainStage.Start()` RVA 0x67F5C0 — 스테이지 시작, 카운터 초기화
  - `Il2CppPIUMobileStepDLL.PUMPPlayer.JudgeStep_PostProcess(int bank, JUDGE judgement, int noteCount, bool bJudgeLong, float factor)` RVA 0x79A7B0 — 판정 집계
  - `Il2Cpp.MainStage.SaveResult()` RVA 0x680FB0 — 곡 종료·결과 진입, 판정 카운트 로그
- 필드: PUMPPlayer `_stat int[,] @0xD8`, `_scoreJudge float @0x164`, `_playBase @0x180`, `_mod GameModifier @0x198`

---

## 6. 빌드 명령 및 Mods/ 배포 경로
- **통합 커스텀·오프라인 모드 (`PIURiseCustom`, 주력)**:
```powershell
dotnet build "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\mod\PIURiseCustom\PIURiseCustom.csproj" -c Release -p:Deploy=true
```
  - 산출물: `mod\PIURiseCustom\bin\Release\PIURiseCustom.dll` → 배포: `H:\pump it up hwa\Mods\` (독립 사본, §1)
  - interop가 없으면(게임 업데이트 직후 등) 빌드가 `CheckGameReferences` 타깃에서 원인 메시지와 함께 즉시 실패한다 → 게임을 1회 실행해 재생성 후 재빌드
  - 커스텀 곡 폴더: `H:\pump it up hwa\hwa\` (DEFLATE/STARGAZER 표준 `hwa/<곡>/` 또는 `hwa/<앨범>/<곡>/` 규격, `info.txt`, `*.ucs`/`*.bms`, `music.ogg`/`*.mp3`, `video.mp4`/`*.webm`, `Thumbnail.png`/`cover.png`). 폴더 변경은 게임 재시작 시 반영
  - 설정 파일: `H:\pump it up hwa\SaveCustomKey\config.txt` (Sixtar Gate `SaveCustomKey/config.txt` 전 항목 호환, `MainStage.Start` 시 자동 핫리로드: `AutoPlay`, `AllPerfect`, `BlockSave`, `MaxScore`, 판정바, 키뷰어, 노트 흔들림, 속도 카오스, `CustomNotes/`, 서든/히든, 페이드 인/아웃, 커스텀 마라톤, `LaneCoverDebug`)
  - 선곡 화면 `CUSTOM` 채널 탭 자동 추가
- **읽기 전용 스켈레톤 (`PIURiseSkeleton`)**:
```powershell
dotnet build "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\mod\PIURiseSkeleton\PIURiseSkeleton.csproj" -c Release
```
  - PIURiseCustom과 같은 훅을 중복으로 걸므로 Mods\에 함께 두지 않는다
- **릴리즈 (v0.3.5부터, `tools/release.ps1`, 게임 설치 PC에서 실행)**: `Mod.cs`의 `Version`과 `CHANGELOG.md` 최상단 `## [버전]`을 같이 올려 main에 머지한 뒤 `.\tools\release.ps1`(버전 일치 확인 → Release 빌드 `-warnaserror` → `dist\PIURiseCustom.dll` + SHA256 + 노트 초안) → `.\tools\release.ps1 -Publish`(main·깨끗한 트리·origin/main 일치 확인 → 태그 푸시 → `gh release create`). 같은 태그가 있으면 중단. 릴리즈 에셋은 zip이 아니라 `PIURiseCustom.dll` 파일 자체다(2026-12-01부터, v0.3.3~ 이전 릴리즈는 DLL·CHANGELOG.md·README.md zip이었음). `-Publish`는 `local` 원격이 있으면 main·태그도 함께 푸시한다. 빌드에 interop DLL이 필요해 클라우드·CI에서는 못 한다
- 실행: 독립 사본은 `H:\pump it up hwa\PUMP IT UP RISE.exe` 직접 실행(`steam_appid.txt` 덕분에 Steam 설치본으로 되돌아가지 않음. `OfflineMode=1`이면 Steam 클라이언트 없이도 부팅(v0.3.9~, 사용자 확인), `OfflineMode=0`이면 Steam을 켜 둘 것). Steam 설치본은 `steam://rungameid/2756930` (steam_appid.txt 없이 exe 직접 실행 시 `SteamAPI_RestartAppIfNecessary`로 종료됨), 로그: `<게임>\MelonLoader\Latest.log`
- 부팅 정상 판정 로그: `[Build] …`, `[Patch] Harmony 패치 66/66개 적용 완료`(v0.3.20~, v0.3.9~v0.3.19는 65, v0.3.5~v0.3.8은 60, v0.3.3~v0.3.4는 61), `[Patch] 사전 JIT 점검 통과 — 메서드 N개`(v0.3.6~), `[Build] … 파일 지문 일치`(v0.3.11~), `PIURiseCustom v0.3.20 loaded`, `[hwa] 파일 캐시 예열 완료`(v0.3.11~, 부팅 직후 첫 프레임들), `[CustomJacket] 자켓 N개 백그라운드 디코딩 시작`(v0.3.12~), `[OfflineStub] SteamManager.CheckTicket 가로챔`. 예전 config.txt면 첫 부팅에 `[Config] config.txt에 없던 새 설정 항목 N개를 파일 끝에 기본값으로 추가: …`(v0.3.14~, 다음 부팅부터는 안 뜸). 비주얼 기능을 켠 상태로 곡에 들어가면 `[NoteVisual] … LateUpdate 훅을 붙였습니다`
- 로딩 성능 로그(v0.3.10~): 선곡 `[CustomBGM] … (prefix=PREVIEWAUDIO) — …, FMOD 열기(스트림) ~1ms`, 본게임 `[ChartPerf] … Il2Cpp 구성 Nms`·`[CustomBGM] … (prefix=AUDIO) — … FMOD 열기(전체 디코딩) ~305ms`·`[CustomBGA] VideoPlayer 준비 완료 (Nms)`

---

## 6-1. 오프라인 버전 구현 (`OfflineStubPatches.cs`)
- 정적 분석은 [docs/offline_feasibility.md](docs/offline_feasibility.md).
- 구현 훅(서버 10개 + v0.3.9 Steam·DLC 5개 = 15개, Steam·DLC는 §1): `SteamManager.CheckTicket`, `NetworkManager.StartJwtCoroutine`, `SendHeartBeatRoutine`, `SendAuth`, `NetworkManager.Send`(private), `MaintenanceManager.TitleCheck`/`MaintenanceCheck`/`AlramNetworkError`, `PIUUtil.CommonUtil.SetPlayLogAtServer`, `NetworkManager.InitMultiCon`(private, v0.3.2, 멀티 접속 대상을 로컬로 교체)
- 11/22~23 실기 로그 전체에서 서버 접속·타임아웃·예외는 0건. 단, 스텁 응답은 "게임이 받아들이는 최소값"이며 서버 원본 응답은 캡처한 적이 없다(인벤·장비·시즌패스 화면은 빈 데이터)
- 응답 캡처(`OfflineMode=0` + MelonPreferences `CaptureOnlineResponses=true`): `<게임>\MelonLoader\net_capture.jsonl`. v0.3.1부터 표준 JSON 이스케이프(이전 버전 캡처는 역슬래시가 이스케이프되지 않아 JSON 파서가 실패할 수 있음)

---

## GitHub 릴리스 배포 규칙

- **GitHub 릴리스에 배포할 때는 빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
- 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다. (2026-12-01 사용자 지시)

---

## 주제별 상세 문서 (`docs/handover/`)

| 문서 | 언제 읽는가 |
|---|---|
| [rationale.md](docs/handover/rationale.md) | 커스텀 차트·마라톤·미디어·세이브 차단·성능 최적화 설계 배경을 볼 때 |
| [dead-ends.md](docs/handover/dead-ends.md) | Il2CppInterop, 프리뷰, 스팀/오프라인, BMS 파서 등에서 막혔을 때 |
| [verification-history.md](docs/handover/verification-history.md) | v0.3.4~v0.3.20 상세 변경 요약 및 실기 검증 기록을 확인할 때 |
