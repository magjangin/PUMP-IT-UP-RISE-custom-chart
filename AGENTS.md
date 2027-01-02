# PUMP IT UP RISE — AI 에이전트 인수인계 허브

Unity `2022.3.62f2` **IL2CPP**(v31) + MelonLoader `0.7.5`(0.7.3도 확인됨) 기반 커스텀 차트·오프라인 모드(`PIURiseCustom` v0.8.18).  
- **검증 빌드**: Steam `1.7.0` (AppID `2756930`, buildid `27638235`, `GameAssembly.dll` `77,087,232B`, `global-metadata.dat` `17,899,300B`, 2026-12-24) + 호환 사본 `1.6.0` (buildid `26399668`, `GameAssembly.dll` `76,827,648B`, `global-metadata.dat` `17,858,588B`).  
- **작업·배포 사본**: `H:\pump it up hwa` (Steam 본체 `robocopy` 독립 사본, 1.6.0 고정 / `hwa/`, `SaveCustomKey/config.txt`).

---

> **게시 대기 (2027-01-02):** `v0.8.18`은 코드만 `main`에 있다. 빌드와 오프라인 시험은 통과했지만 게임 점검을 못 해서 태그·릴리스·설치본 교체를 하지 않았다. 지금 게시본은 `v0.8.17`이다. 게임 점검을 통과한 DLL을 다시 빌드하지 말고 그대로 게시한 뒤 이 줄을 지울 것.

## 핵심 불변 규칙 (Always-On Invariants)

1. **로컬 Steam 우회 & `UnlockAllDlc=0`**: DRM-free 바이너리이며 Goldberg 교체 시 `SteamClient.Init` 충돌로 종료된다. 원본 `steam_api64.dll` + C# 훅(`OfflineStubPatches`)만 쓰고 `UnlockAllDlc` 기본값은 `0`을 유지한다.
2. **값 형식 훅 금지 & 예외 격리**: `struct`·`Nullable<T>`·`ValueTuple` 인자/반환 메서드는 박싱 크래시가 나므로 상위 메서드를 후킹한다. 관문 Prefix와 `return false` 내부 콜백은 `try/catch`로 격리하고, 통신 관문(`Send`/`SendAuth`)은 예외 시 오프라인 차단·온라인 진행으로 결과를 명시한다(v0.3.43 — 트램펄린 기본 처리에 맡기지 않음).
3. **템플릿 우회 & `SafePatcher` 그룹화**: `LoadAsset<T>` 제네릭 패치 대신 `MainStation.GAMESTART` 템플릿 곡 우회를 유지한다. 새 `[HarmonyPatch]` 클래스는 기능별 정적 클래스 내부에 중첩해 오프라인/`[OnlineGuard]` 실패가 `Error`로 집계되게 한다.
4. **세이브/온라인 보호 & BMS 롱노트**: 커스텀 곡·`AutoPlay`·`AllPerfect`는 `OfflineMode=0`에서도 서버 14종(`[OnlineGuard]`)과 로컬 `SaveUserPlayResult`/`mainLog` 저장을 차단한다. BMS 롱노트는 `#WAVxx` 키음 이름 매칭만 쓴다(`5x`/`#LNOBJ` 금지).
5. **지문·설정·릴리스 규칙**: 새 빌드 검증 시 `SafePatcher.LogGameBuildInfo` 상수 4개와 `Mod`의 열거형 기대값(`ExpectedJudgeNames`·`VerifiedJudgeNameCount`·`ExpectedNetCommandNames`)을 갱신하고, `SaveCustomConfig` 기본값 변경 시 속성·`DefaultTemplate`을 함께 수정한다. GitHub 릴리스 에셋은 zip 없이 `.dll` 자체를 개별 첨부하며, 버전 원본은 `Mod.cs` 하나다(csproj가 DLL 파일 버전으로 읽어 쓰고 `release.ps1`이 대조). **버전 번호는 패치(마지막 숫자)가 50 이상이 되면 중간(마이너) 숫자를 올린다(예: `0.4.49` 다음 또는 50 도달 시 `0.5.0`).**

---

## 주요 빌드·실행·릴리스 명령

```powershell
# 주력 모드 빌드 + H:\pump it up hwa\Mods\ 배포 (interop 없으면 게임 1회 실행 후 재빌드)
dotnet build "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\mod\PIURiseCustom\PIURiseCustom.csproj" -c Release -p:Deploy=true

# 읽기 전용 스켈레톤 빌드 (Mods\에 PIURiseCustom과 동시 배치 금지)
dotnet build "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\mod\PIURiseSkeleton\PIURiseSkeleton.csproj" -c Release

# 순수 로직 단위 테스트 (게임 interop 불필요 — 텍스트 디코딩·UCS/BMS 파서·PNG 디코더, release.ps1이 빌드 전에 자동 실행)
dotnet test "H:\source\repos\PUMP IT UP RISE-unity-il2cpp\tests\PIURiseCustom.Tests"

# 무인 실기 점검: 게임을 띄워 커스텀 곡을 두 번 플레이해 보고 PASS/FAIL (약 1.5~2분, 소리 없음, 창은 뒤에서 돌고 입력도 잠금, 앞에서 보려면 -Front, 설정은 되돌림)
.\tools\smoke.ps1                                  # Steam판
.\tools\smoke.ps1 -GameDir "H:\pump it up hwa"     # 1.6.0 사본

# Steam 업데이트 뒤 켜는 게 느려졌을 때: 흩어져 저장된 큰 파일만 한 덩어리로 다시 쓰기 (-CheckOnly = 재기만)
.\tools\rewrite-slow-files.ps1

# 릴리스 패키징·게시 (Mod.cs Version · CHANGELOG.md 동기화 후 main에서 실행; CI 불가)
.\tools\release.ps1
.\tools\release.ps1 -Publish
```

- **게임이 업데이트됐을 때 순서**: 게임을 한 번 켜서 interop 재생성 → `-p:GamePath="H:\steam\steamapps\common\PUMP IT UP RISE"`로 빌드 → `.\tools\smoke.ps1` → `PASS`면 `SafePatcher` 상수와 문서의 빌드 번호 갱신. 빌드 통과만으로 끝내지 말 것(게임 안에서만 드러나는 고장이 반복됐다).
- **실행·로그**: 사본 `H:\pump it up hwa\PUMP IT UP RISE.exe` 직접 실행(`OfflineMode=1`이면 Steam 불필요; Steam 본체는 `steam://rungameid/2756930`). `MelonLoader\Latest.log` 정상 기준: `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`, `사전 JIT 점검 통과`, `PIURiseCustom v<버전> loaded`, `CheckTicket 가로챔`.

---

## 주제별 상세 문서 라우팅

| 작업 영역 | 문서 | 포함 내용 |
|---|---|---|
| 환경·오프라인·지문 | [docs/handover/environment-and-offline.md](docs/handover/environment-and-offline.md) | 1.6.0 사본·지문, Steamless/Goldberg, IL2CPP·덤프, `OfflineStubPatches` 15훅·`net_capture.jsonl` |
| 파이프라인·빌드·릴리스 | [docs/handover/pipeline-and-release.md](docs/handover/pipeline-and-release.md) | 5단계 주입, 스켈레톤 RVA·필드, `hwa/`·`config.txt`, `release.ps1`·부팅/성능 로그 |
| 전체 훅·업데이트 점검 | [docs/hooks.md](docs/hooks.md) | 전체 훅 RVA/시그니처 표 및 업데이트 시 재검증 절차 |
| 오프라인 타당성 분석 | [docs/offline_feasibility.md](docs/offline_feasibility.md) | `riselive` REST/WS 엔드포인트 및 오프라인 가능성 정적 분석 |
| 설계 의도·우회 사유 | [docs/handover/rationale.md](docs/handover/rationale.md) | `SafePatcher`, 사전 JIT, 마라톤·세이브, `MaxScore`, FMOD/PNG/BMS 최적화 |
| 실패 사례 (Dead Ends) | [docs/handover/dead-ends.md](docs/handover/dead-ends.md) | PowerShell/REA 함정, 제네릭·`CancellationToken` 크래시, `DLCEntrys`·`MaxScore` 오진 |
| 실기 검증·감사 이력 | [docs/handover/verification-history.md](docs/handover/verification-history.md) | v0.3.4~v0.7.0 감사 요약, 실기 확인/미확인, 알려진 한계·잠재 위험 |
| 단위 테스트 | [tests/PIURiseCustom.Tests](tests/PIURiseCustom.Tests) | `Util.Text.cs`·`ChartModel*.cs`·`PngDecoder.cs`·`NoteCoverMath.cs`·`SmokeVerdict.cs`를 링크해 xUnit으로 검사(222건 통과). 링크 파일에 Il2Cpp/Unity/MelonLoader 참조 추가 금지 |
| 변경·진행 이력 | [CHANGELOG.md](CHANGELOG.md) / [PROGRESS.md](PROGRESS.md) | 버전별 변경 내역 및 세션별 진행 기록 |
