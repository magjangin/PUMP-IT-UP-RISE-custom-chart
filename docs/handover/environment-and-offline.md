# PUMP IT UP RISE — 게임 환경, 오프라인·Steam/DLC 우회 및 디컴파일 경로

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 게임 버전·고정·Steamless/오프라인 우회·빌드 지문, 런타임·디컴파일 경로, `OfflineStubPatches` 15훅 및 응답 캡처의 상세 내역을 담고 있습니다.

---

## 1. 게임 버전 및 고정 여부
- Steam AppID `2756930`. Steam 설치본은 **buildid `27638235` / `1.7.0`**(2026-12-24 업데이트, 그전은 `27467199` / `1.7.0`), 독립 사본은 **`26399668` / `1.6.0`** (둘 다 2026-12-24 무인 점검으로 **확인**)
- **Steam 설치본은 고정 안 됨**: `H:\steam\steamapps\common\PUMP IT UP RISE`의 `appmanifest_2756930.acf`는 `AutoUpdateBehavior 0`(자동 업데이트). DepotDownloader 다운그레이드·`.acf` 패치 차단은 하지 않았다.
- **작업·플레이용 독립 사본 `H:\pump it up hwa` (2026-11-24~)**: 당시 Steam 설치본(`1.6.0` / `26399668`)을 `robocopy`로 통째로 복사한 사본(18,450개, 39.43GB). Steam이 관리하지 않으므로 **업데이트되지 않아 사실상 1.6.0으로 고정**된다.
  - 독립 사본에는 `appmanifest`가 없어 부팅 로그에 `[Build] Steam buildid=(알 수 없음)`으로 찍히는 것이 정상이다.
  - 바탕화면 `게임들\PUMP IT UP RISE.exe - 바로 가기.lnk`가 사본 exe를 가리킨다.
- **켜는 데 오래 걸리는 이유 (2026-12-24, 캐시를 비우고 잰 값)**: 첫 장면이 뜰 때까지 데이터 2.76GB를 읽는데 그동안 CPU는 3초도 안 쓴다(전부 디스크 대기, 모드 몫은 약 1초). Steam 업데이트가 `sharedassets0.assets.resS`(1.9GB) 같은 큰 파일을 흩어 써서 하드디스크에서 초당 30~47MB로만 읽혔다(다른 파일과 1.6.0 사본은 150MB대).
  - `tools\rewrite-slow-files.ps1`로 한 덩어리로 다시 쓰니 첫 장면까지 **72초 → 29초**. 업데이트가 오면 다시 느려질 수 있으니 그때 또 돌린다. 업데이트 직후 첫 실행은 interop 재생성 약 43초가 더 붙는다.
  - 그 뒤의 경고문·로고·오프닝 약 40초는 키나 클릭으로 한 장씩 넘길 수 있고, `SkipIntro=1`이면 자동으로 넘긴다.
- **스팀리스(Steamless) 검증 및 순수 C# 모드 레벨 Steam/DLC 완전 우회 (2026-11-24, 옵션 A 적용)**:
  - **Steamless (SteamStub DRM 검증)**: `PUMP IT UP RISE.exe` PE 섹션 분석 결과(`.text`, `.rdata`, `.data`, `.pdata`, `_RDATA`, `.rsrc`, `.reloc`), SteamStub 패킹 섹션(`.bind`, `.steam`)이 전혀 없는 순수 Unity x64 바이너리임(Steamless 언패킹 불필요, 이미 DRM-free).
  - **Goldberg 시도 및 전환 사유**: Goldberg Emulator(`steam_api64.dll`) 교체 시 게임 내 `Facepunch.Steamworks.SteamClient.Init`에서 초기화 불일치로 부팅 직후 `Application.Quit`이 트리거됨. 이에 불안정한 외부 DLL 교체 대신 원본 `steam_api64.dll`을 복원하고, **모드 내부에서 Steam 종속성을 100% 가로채는 로컬 Steam Hooking(옵션 A)**으로 전환함.
  - `H:\pump it up hwa` 사본 및 `H:\steam\steamapps\common\PUMP IT UP RISE` 양쪽 모두 원본 DLL 복원 및 모드 배포 완료.
- **빌드 지문 검증 (`SafePatcher.LogGameBuildInfo`)**:
  - 부팅 시 `[Build] Steam buildid=…, 게임 버전=…, 파일 지문 일치/불일치`를 로그에 남기고, 검증 빌드(`27638235` / `1.7.0` 또는 `26399668` / `1.6.0`)와 다르면 경고한다(상수 4개: `VerifiedSteamBuildId`, `VerifiedGameVersion`, `VerifiedGameAssemblySize`, `VerifiedMetadataSize`). 새 빌드에서 실기 검증을 마치면 이 상수 4개와 이 절을 함께 갱신할 것.
  - **파일 지문 (v0.3.11, 확인)**: `GameAssembly.dll` `76,827,648`바이트, `PUMP IT UP RISE_Data\il2cpp_data\Metadata\global-metadata.dat` `17,858,588`바이트(둘 다 수정일 `2025-11-05`). 독립 사본은 `appmanifest`가 없어 buildid를 못 읽고 `Application.version`은 소규모 패치에도 그대로일 수 있어, 크기 비교를 3번째 근거로 넣었다. 크기만 보므로 같은 크기의 다른 빌드는 못 잡는다(**추정**: 실제로 그럴 가능성은 낮음).
  - 업데이트 시 RVA([docs/hooks.md](../hooks.md))는 전부 무효화된다. Harmony 패치는 이름 기반이라 메서드 이름이 유지되면 동작하며, MelonLoader가 interop 어셈블리를 자동 재생성한다.

---

## 2. 런타임 백엔드 및 디컴파일 경로
- **엔진/백엔드**: Unity `2022.3.62f2`, **IL2CPP**, `global-metadata.dat` **v31** (암호화 없음, 매직 `AF1BB1FA`)
- **모드 로더**: MelonLoader `0.7.5`(2026-12-30 실측, 0.7.3도 확인됨) (`version.dll` 프록시, `net6` 런타임, 실제 호스트는 `.NET 10 hostfxr`). 런타임은 `MelonLoader/net6/MelonLoader.runtimeconfig.json`의 `System.Globalization.Invariant=true`로 `Microsoft.NETCore.App 6.0.36`에서 돈다(문화권 비교 = 서수, 대소문자 변환 ASCII만 — 2026-12-10 확인, `rationale.md` v0.3.41)
- **덤프**: `il2cpp_dump\` (`Il2CppDumper`: `DummyDll/`, `dump.cs`, `script.json`, `il2cpp.h`). `Assembly-CSharp`만 분리: `il2cpp_dump\assembly-csharp.dump.cs`
- **시그니처**: `src_dummy\` (`ilspycmd`, 본문 없음, RVA 주석)
- **interop (모드 참조용)**: `<게임>\MelonLoader\Il2CppAssemblies\` (게임 첫 실행 시 MelonLoader가 생성)
- **의사코드**: `slices\*.dll` (`pe_slice`) → REA(Ghidra) → `logs\*.rea.c`
- 위 분석 산출물 폴더(`il2cpp_dump\`, `src_dummy\`, `slices\`, `logs\`)는 전부 `.gitignore` 대상(개인 PC 전용).

---

## 3. 오프라인 및 Steam/DLC 우회 구현 (`OfflineStubPatches.cs`)
- 정적 분석 배경: [docs/offline_feasibility.md](../offline_feasibility.md)
- **구현 훅 총 15개** (서버 10개 + v0.3.9 Steam·DLC 5개):
  - **Steam·DLC 우회 5개**:
    1. `SteamManager.InitManager` Prefix: 오프라인 모드일 때 `__instance.IsUseSteam = false`로 강제 설정하여 내부의 `SteamAPI_RestartAppIfNecessary`(`Application.Quit`) 및 `SteamClient.Init`을 원천적으로 건너뛰고 바로 `PlayerData.StartLoad` 및 `CheckTicket`으로 직행. Steam 클라이언트 실행 여부와 무관하게 독립 구동. **Steam 클라이언트를 끈 상태의 부팅은 사용자가 v0.3.9에서 실기 확인(2026-11-24)** — 이 기능을 넣은 이유다. 로그 순서: `IsUseSteam = false 설정` → `CheckTicket` → `CheckAllDLCStatus` (`2026-11-24 19:31`, `2026-11-25 10:47`). [dead-ends.md](dead-ends.md)의 14:18 종료 사례는 v0.3.9 이전 동작.
    2. `SteamManager.CheckUseSteam` Prefix: 오프라인 상태일 때 `false` 반환.
    3. `SteamManager.GetIsUseSteam` Prefix: 오프라인 상태일 때 `false` 반환.
    4. `SteamManager.CheckAllDLCStatus` Prefix: **v0.3.13부터 `config.txt` `UnlockAllDlc`(기본 `0`=끔, 부팅 전용)**로 제어(사용자는 DLC에 관심이 없고 켜고 끌 수 있으면 된다고 함, 2026-11-25 — 기본값을 `1`로 바꾸지 말 것). `0`이면 빈 소유 목록·`false`를 돌려 DLC 없음으로 처리(Steam 미초기화라 원본 조회는 어느 쪽이든 미실행). `UnlockAllDlc=1`이면 Steamworks API 호출 없이 11개 공식 DLC AppID를 `dlcOwnedList`에 직접 등록:
       - `5344930` (EZ2ON), `3932570` (REMIX), `4445930` (VOL.2), `4528900` (PHOENIX 2023), `4744660` (PHOENIX 2024), `4446060` / `5344920` (RHYTHM PASS S1 / S2), OST 4종
    5. `SteamManager.IsDLCInstalled` Prefix: 오프라인 모드에서 `UnlockAllDlc` 값을 반환(v0.3.9~v0.3.12는 항상 `true`).
  - **서버·네트워크 스텁 10개**:
    - `SteamManager.CheckTicket`
    - `NetworkManager.StartJwtCoroutine`
    - `NetworkManager.SendHeartBeatRoutine`
    - `NetworkManager.SendAuth`
    - `NetworkManager.Send` (`private`)
    - `MaintenanceManager.TitleCheck` / `MaintenanceCheck` / `AlramNetworkError`
    - `PIUUtil.CommonUtil.SetPlayLogAtServer`
    - `NetworkManager.InitMultiCon` (`private`, v0.3.2, 멀티 접속 대상을 로컬 `ws://127.0.0.1:1`로 교체)
- **실기 동작 특성 및 응답 캡처**:
  - 11/22~23 실기 로그 전체에서 서버 접속·타임아웃·예외는 0건. 단, 스텁 응답은 "게임이 받아들이는 최소값"이며 서버 원본 응답은 캡처한 적이 없다(인벤·장비·시즌패스 화면은 빈 데이터).
  - **응답 캡처** (`OfflineMode=0` + MelonPreferences `CaptureOnlineResponses=true`): `<게임>\MelonLoader\net_capture.jsonl`에 기록. v0.3.1부터 표준 JSON 이스케이프 적용(이전 버전 캡처는 역슬래시가 이스케이프되지 않아 JSON 파서가 실패할 수 있음).
