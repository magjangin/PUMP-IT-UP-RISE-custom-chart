# PUMP IT UP RISE — 검증 상태 및 버전별 감사 요약

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 작성 2026-11-22, 최신화 2027-01-01 (`v0.8.14`, 단위 테스트 219건). 버전별 상세 변경은 [CHANGELOG.md](../../CHANGELOG.md), 단계별 진행 기록은 [PROGRESS.md](../../PROGRESS.md), 훅 전체 목록·업데이트 점검 절차는 [docs/hooks.md](../hooks.md) 참고.  
> **확인** = 디스크·로그·의사코드로 직접 본 것, **추정** = 해석.

---

## 버전별 감사 요약 (`v0.3.4` ~ `v0.8.15`)

- **v0.8.15 (2027-01-01)**: `info.txt` 이름표를 형제 모드와 같은 목록으로 맞춤(`InfoField` 표), 색 이름 표(`NamedColors`, 정적 초기화에서 게임 `Color` 생성자를 부르지 않게 숫자로만 둔다), `JacketCache`·`BuildFingerprint` 분리. GitHub Actions `unit-tests.yml` 추가(순수 로직 시험만, 게임 DLL 불필요). `dotnet test` 219/219. 게시 전 `tools\smoke.ps1` Steam판·1.6.0 사본 모두 첫 회 PASS(343노트 두 번, 가장 긴 프레임 419ms·103ms는 곡 시작 직후).
- **v0.8.14 (2027-01-01)**: 훅의 조용한 `catch`를 `HookFault.Report`로 바꿈(훅마다 1·100·10,000번째만 경고, `HookFaultTests`가 빈 `catch` 재발을 막음). `BmsBody`·`BuildSegments`·`RecordJudgment`·`PickTemplateSong` 분리. 이전 판과 무작위 채보 6,000개 결과 같음, `dotnet test` 219/219. 게시 전 `tools\smoke.ps1` Steam판·1.6.0 사본 모두 첫 회 PASS(가장 긴 프레임 220ms·25ms), `훅 처리 실패` 기록 0건.
- **v0.8.13 (2026-12-31)**: 0.8.11이 플레이 중 BGA에 `isLooping = false`를 강제하던 것을 되돌림(미리보기만 반복을 켜고, 플레이 중에는 게임 프리팹 값을 둔다). `ParseBms`·`GetOrStartParse`·`BmsControlFlow` 분리. 이전 확인판(v0.8.10)과 채보 1,539개 결과 같음, `dotnet test` 214/214.

- **v0.8.12 (2026-12-31, 10회차 3차 풀코스)**: `SaveCustomConfig`/`InGameOverlayUI`/`CustomPackManager.Metadata`/`SongTableInjectorPatches.JacketCache` 긴 메서드 분리, `IsUtf8Bom`·`TryParseHexByte`·`ConfigureVideoUrl`/`AttachVideoHandlers` 공통 헬퍼 통합, `Sprite.Create` null 누수 방지·`DoReplay()` 결과창 생존 가드·`pd.Song` null 가드, `CoShowNoMiss` 진단 로그·`ReadState` 안전 변환·`ReflectionTypeLoadException` 원인 추출·`LateUpdate` 무인자 오버로드 우선 해석, 헤더 스캔 `ReadOnlySpan<char>` 무할당 비교·`TryParseNamedColor` `OrdinalIgnoreCase` 전환, 단독 CR 줄바꿈 보존·예열 예산/JPEG 세그먼트 오버플로 방지. `dotnet test` 214/214(+13), Release `-warnaserror` 경고 0 / 오류 0. **실기 미실시**.

- **v0.8.11 (2026-12-31, 10회차 2차 풀코스)**: `GameplayOptionPatches`/`SafePatcher`/`CustomPackManager`/`SongTableInjectorPatches.UIPatches`/`CustomMediaPatches`/`CustomChannelPatches`/`NoteVisualPatches` 긴 메서드·중복 정리, `VideoPlayer` 델리게이트 등록 순서 누수 수정, 소비 프리페치 `Task` 정리, AutoPlay 효과음 시계 역행 가드, `Mod` 크래시 로거 정리, `SmokeTest` null 가드, `CoShowNoMiss` `<>1__state`/`<>2__current` 폴백, `SafePatcher.BuildFingerprintMatched`, 확장자·헤더 스캔·`Color` 무할당 최적화, BOM 판별 공용화(`IsMultiByteBom` 등), macOS `._*` 폴더 제외, `AlbumName` NFD 복원, `config.txt` append flush. `dotnet test` 201/201(+20), Release `-warnaserror` 경고 0 / 오류 0. **실기 미실시**.

- **v0.8.10 (2026-12-31, 10회차 1차 풀코스)**: 파서·차트·설정·에셋·미디어·오버레이·패치 긴 메서드 분리, `Util.IsSpriteAlive`/`DestroySafe` 공용화, 예외 격리 및 실패 로그 보강, `SafePatcher` 정규식 `Compiled | CultureInvariant`, `WriteAllTextAtomic` 공용화 및 UTF-32 BE 보호. `dotnet test` 181/181, Release `-warnaserror` 경고 0 / 오류 0. **실기 미실시**.

- **v0.8.9 (2026-12-30)**: 리팩토링만. 288줄짜리 PNG 읽기 함수를 단계별로 나눔(무작위·망가뜨린 그림 3,000개에서 결과가 같음). MelonLoader 0.7.5에서 게시 전 Steam판·1.6.0 사본 `tools\smoke.ps1` PASS.
- **v0.8.8 (2026-12-29)**: 리팩토링만. 465줄짜리 채보 변환 함수를 헤더 읽기·글자판·변속 블록으로 나눔. 플레이 동작은 그대로다(무작위 3,000개·망가뜨린 1,500개·실제 29개에서 결과가 같음). 게시 전 Steam판·1.6.0 사본에서 `tools\smoke.ps1` PASS.
- **v0.8.7 (2026-12-28)**: `#RANDOM`/`#IF`·`#SWITCH`의 모든 분기를 겹쳐 읽던 것을 1번 분기만 읽게 함. `BmsControlFlow.cs`(분기 풀기)는 리듬게임 모드 여덟 곳이 namespace만 다른 같은 파일이다. 한 곳만 고치지 말고, 고치면 GRC2의 `AuditRound26Tests`·`AuditRound35Tests`로 먼저 확인할 것. 곡을 고를 때 쓰지 않는 플레이 종류·레벨을 게임에서 읽던 호출 제거. 게시 전 Steam판·1.6.0 사본에서 `tools\smoke.ps1` PASS(노트 343개, 훅 66개, 결과창·다시 하기·선곡 복귀). 분기가 있는 채보는 단위 시험으로만 확인.
- **v0.8.6 (2026-12-28)**: STARGAZER 차트의 롱노트 이름(`hold 시작`·`hold 끝`)을 읽음. 무작위 차트 3,900개 변형 대조에서 노트 시각 일치(BPM 60 미만에서 짧은 변박 마디를 1/128박보다 잘게 쪼갠 경우만 최대 5ms, 게임 블록 형식의 한계). 게시 전 `tools\smoke.ps1`: Steam판 PASS, 1.6.0 사본은 첫 회에 **FAIL**(1회차 자동 연주에서 `P16/G1/B1`)이었다가 이어서 세 번 PASS(`P21`·`P8~9`, BAD·MISS 0). 시험 곡 `summertime`은 v0.8.5와 v0.8.6이 만든 채보가 한 줄도 다르지 않아 이번 수정 탓은 아니다. 첫 회의 원인은 못 찾았다. 또 나오면 점검용 입력 잠금(`SmokeTest.LockInput`, `*.current` 장치만 끔)과 끊김부터 볼 것. 게시 뒤 `hold 시작`·`hold 끝`으로만 적은 시험 곡(롱노트 20 + 단타 40)을 두 설치본에서 연주해 노트 60개, 화면에서 긴 노트로 확인(BAD·MISS 0). 선곡 목록은 번호순이라 새로 넣은 시험 곡은 `tools\smoke.ps1`이 고르지 않는다. `SaveCustomKey\song_ids.txt`에서 시험 곡을 잠깐 990001로 두고, 끝나면 되돌릴 것.
- **v0.8.5 (2026-12-27)**: 맥에서 옮긴 곡 폴더(`._*` 부속 파일, 풀어 쓴 한글)와 전각 설정값을 읽음. 게임 안의 .NET은 Invariant라 `string.Normalize`가 원문을 그대로 돌려준다 — `TextNormalizer`를 쓰고, 시험도 같은 모드로 돈다. 게시 전 `tools\smoke.ps1` PASS(Steam판).
- **v0.8.4 (2026-12-27)**: `v0.8.3`이 게임 안에서 설정을 전혀 못 읽던 것을 고침(정적 필드 초기화 순서). 단위 시험·빌드·분석기는 모두 통과했고 `tools\smoke.ps1`만 잡았다. **설정 코드를 고쳤으면 게시 전에 반드시 `tools\smoke.ps1`을 돌릴 것.**
- **v0.8.3 (2026-12-27)**: 같은 `info.txt`·`config.txt`·BMS를 커스텀 모드 일곱 곳의 해석기에 읽혀 대조. Shift-JIS를 CP949로 잘못 읽던 것, 난이도 `9+` 버림, 켜기/끄기 낱말 차이를 고침. 깨뜨린 채보 2,300회에서 예외 0.
- **v0.8.2 (2026-12-26, 10회차 심층 풀코스)**: UTF-32 LE/BE BOM 우선 판별 및 `ReadFirstLinesSmart` 4바이트 경계 정렬(`Util.Text.cs`), BMS 채널 `03` 엄격한 2자리 16진수 파싱으로 공백 혼입 오인 차단(`ChartModel.BmsHelpers.cs`), `SaveCustomConfig.ParseColor` `#RRGGBB[AA]` `IsAllHex` 선검사, `SafePatcher` `buildid` 정규식 타임아웃(1초) 명시, 전 문서 `v0.8.2` 동기화. `dotnet test` 104/104(신규 4건), 1.6.0·1.7.0 양쪽 인터롭 Release `-warnaserror` 경고 0 / 오류 0. Do-Not-Touch(`HudMotion.cs`, `Util.ToFileUri`, 판정·싱크·오프라인 보존) 무변경. **실기 미실시**.

  - **실기 (2026-12-26)**: 게시한 v0.8.2 DLL로 `tools/smoke.ps1`이 Steam판과 `H:\pump it up hwa`(1.6.0) 양쪽에서 `PASS`(노트 343개, 두 번 연속 재생).

- **v0.8.1 (2026-12-26, 10회차 직교 관점 심층 풀코스)**: 저BPM 극단 `#STOP` `+Infinity` 오버플로우 클램프(`ClampStopMs` 공용화, 단일/구간별 경로), `PngDecoder` 중복 `PLTE` 거부, `SafePatcher` `buildid` 정규식 `CultureInvariant`, 다국어 README(`en`/`ja`/`zh-CN`)·`AGENTS.md`·`verification-history.md` 버전 동기화. `dotnet test` 100/100, Release `-warnaserror` 경고 0 / 오류 0. Do-Not-Touch(`HudMotion.cs`, `Util.ToFileUri`, 판정·싱크·오프라인 보존) 무변경. **실기 미실시**.
  - **실기·대조 (2026-12-26)**: 게시한 DLL로 `tools/smoke.ps1`이 Steam판과 `H:\pump it up hwa`(1.6.0) 양쪽에서 `PASS`. 무작위 채보 7,700개를 따로 만든 기준 계산과 비교: 5·7·9연음을 여러 레인에 섞은 극단 채보에서만 최대 3.4ms(박자 분할 Split의 한계), 나머지는 같음. 공식 5키 채보 2,137개 왕복에서 다른 노트 5개(`1834` S22·S25, 홀드 끝과 다음 노트가 같은 칸이라 뷰어가 1/768칸 옮긴 것). **미확인**: 직접 친 판정.
- **v0.8.0 (2026-12-26)**: 게시한 DLL을 Steam판과 `H:\pump it up hwa` 두 곳에 넣었다. Steam판(`27638235`)에서 `tools/smoke.ps1` `PASS`(노트 343개, 두 번 연속 재생, 놓침 0). **미확인**: 1.6.0 사본에서의 점검, 직접 친 판정.
- **v0.7.0 (2026-12-25)**: 정확한 판정이 이어질 때 기준선 뒤에 깔리는 빛(`SteadyGlow`, 다섯 모드 공용). `dotnet test` 96/96.
  - **실기**: `tools/smoke.ps1`이 Steam판과 `H:\pump it up hwa`(1.6.0) 양쪽에서 PASS(훅 66개). 콤보 19에서 기준선 위아래 약 10px이 85/199/179 → 100/216/209로 밝아짐, 콤보 7·곡 시작은 변화 없음. 처음 Steam판 점검은 `-p:Deploy=true`가 `H:\pump it up hwa`에만 넣는 탓에 v0.6.0을 시험하고 있었음 → 두 설치본을 모두 볼 때는 Steam판에 DLL을 따로 복사하고 `cmp`로 확인할 것.
- **v0.6.0 (2026-12-25)**: BPM 999 초과 구간의 시각 수정(`BlockTempo`·`TempoDivisor`: BPM을 정수로 나누고 분할을 같은 배수로), 판정바의 최근 판정 평균 표시(`OffsetTrend`). `dotnet test` 95/95.
  - 찾은 방법: 정답을 아는 무작위 BMS 430곡을 v0.5.0과 v0.5.1에 넣어 비교하니 BPM 999 초과 차트만 v0.5.1에서 더 어긋났다(최대 1,470ms → 1,960ms). v0.5.1이 "허위 `DelayMs`"로 보고 없앤 지연이 사실은 깎인 BPM을 메우던 값이었다. 고친 뒤 최대 0.23ms.
  - **실기 확인 (무인 점검, 2026-12-25)**: Steam판 `27638235`와 1.6.0 사본 `26399668` 모두 `PASS`. **미확인**: BPM 999 초과 실제 채보, 직접 친 판정.
- **v0.5.1 (2026-12-24, 10회차 풀코스 감사, 게시하지 않음)**:
  - **BMS 파서 정밀 감사(`ChartModel.Bms.cs`·`ChartModel.BmsSegments.cs`)**: `#BPMxx`/`#STOPxx` 유한 양수 검증 후 3자리 토큰 길이 전환 및 `#STOP` 지시어 필터 추가, 변속곡 `exactRowMs`·구간별 분할 `bpm`을 `[0.1, 999.0]` 클램프로 통일, 동일 행 다중 극단 `#STOP` `Infinity` 오버플로우 방어(`999999.0ms` 상한 클램프).
  - **경로/URI·리소스·업데이트 내성·핫패스·오프라인 가드 전수 확인**: `Util.ToFileUri`, `VideoHandlers`/`LoadOrGetJacket`/`EnsureSprites`, `SafePatcher`/열거형 검증/`TryGetSongSafe`(Il2Cpp `Dictionary.TryGetValue` 미사용), `HudMotion`/`NoteVisualPatches`/`InGameOverlayUI` 핫패스, `OfflineStubPatches` fail-closed 및 `UnlockAllDlc=0` 양호. Do-Not-Touch 구역 무변경.
  - **검증**: `dotnet test` 91/91 통과(회귀 3건 + URI 1건 추가), Release `-warnaserror` 빌드 경고 0 / 오류 0(`Deploy=false`). **실기 미확인**.
- **v0.5.0 (2026-12-24)**: 판정바 틱과 키뷰어의 짧은 반응 추가(`HudMotion.cs`, 다섯 모드가 같은 파일). 판정·입력 처리와 틱 위치는 그대로. 색은 밝기 단계가 바뀔 때만 다시 칠해 IL2CPP 호출이 한 번 뗄 때 최대 6번 늘어난다. `dotnet test` 87/87. 무작위 차트 400곡 대조(최대 5.72ms, 게임의 분할 상한 128 탓으로 문서에 있는 한계)와 깨진 차트 900곡 내구 시험에서 새 문제 없음. 인게임: `tools/smoke.ps1`이 Steam판과 사본(`H:\pump it up hwa`)에서 통과(커스텀 곡 두 번씩), 갈무리로 새 틱의 강조를 확인. 키뷰어 반응은 자동 연주로는 나오지 않아(실제 키 입력만 읽음) 미확인.
- **v0.4.11 (2026-12-24)**: 구간별 분할 고르기가 소수점 잡음에 끊겨 맞지 않는 분할을 고르던 문제 수정. 뷰어로 뽑은 5키 채보 1,952개(노트 1,072,247개)를 다시 읽어 최대 오차 1.22ms(v0.4.9는 3ms를 넘는 노트가 1,312개), 노트 빠짐 0. Steam판(빌드 `27638235`) 2,137개도 최대 1.61ms·빠짐 0(v0.4.9는 5개 채보에서 노트가 빠짐). `dotnet test` 80/80.
- **v0.4.10 (2026-12-24)**: 연음·변박이 섞여 한 분할로 못 적는 BMS는 구간마다 분할을 따로 고름(`ChartModel.BmsSegments.cs`), 격자에 안 맞는 정지 자리 수정. `dotnet test` 79/79.
  - 찾은 방법: 정확한 시각을 아는 무작위 BMS를 리듬게임 모드 7종의 해석기에 똑같이 넣어 대조. 변박이 있으면 최대 10.4ms, 정지까지 섞이면 1.3초 어긋났다.
  - **실기 확인 (무인 점검, 2026-12-24)**: 5·7·3·13연음, 변박, 변속, 정지가 섞인 시험 곡(노트 206개)을 1.6.0 사본 `26399668`에서 41초까지 자동 연주. 판정 수가 계산값과 같음(41.3초 182개, 다시 하기 7.1초 26개, 모두 PERFECT·MISS 0). 재는 시점만 40초로 늦춘 임시 빌드를 썼고 배포본은 원래 값(12초). 실제 곡은 1.6.0 사본(69초)과 Steam판 `27638235`(65초) 모두 `PASS`. **미확인**: 직접 친 판정, 블록이 나뉘는 자리의 스크롤 모양.
- **v0.4.9 (2026-12-24)**: 새 Steam 빌드 `27638235` 확인, 무인 실기 점검(`tools\smoke.ps1`), `SkipIntro`, `tools\rewrite-slow-files.ps1`.
  - **실기 확인 (무인 점검, 2026-12-24)**: Steam판 `27638235` 2회 `PASS`(106초·65초), 1.6.0 사본 `26399668` `PASS`(99초). 노트 343개 채보 주입, 음악 12.4→13.4초 진행, BGA 재생, 자동 연주 P20~21/BAD·MISS 0, 결과창 → 「다시 하기」 → 결과창 → 선곡 복귀, 훅 66/66, 로그에 예외·오류 없음. 이것으로 v0.4.5~v0.4.8의 "실기 미확인" 가운데 부팅·선곡·커스텀 곡 재생·결과창·재플레이가 확인됐다.
  - **아직 실기 미확인**: 직접 친 판정, 변속 곡의 `DelayMs` 스크롤(v0.4.6), 이름에 `%41`이 든 폴더의 BGA(v0.4.8, 단위 테스트만), 서든·히든·페이드 롱노트(v0.4.4), 더블·코업·마라톤·멀티.
- **v0.4.8 (2026-12-24)**: BGA 주소를 만들 때 폴더 이름 속 `%41` 같은 조각이 풀리던 문제 수정(`Util.ToFileUri`). `dotnet test` 63/63.
- **v0.4.7 (2026-12-23)**: BMS `#BPMMAX`/`#BPMMIN` 등을 변속 정의로 오인하던 문제 수정. `dotnet test` 59/59.
- **v0.4.6 (2026-12-23)**: BMS 변속이 행 격자 밖에 있을 때 뒤 노트가 통째로 밀리던 문제 수정(`ChartModel.Bms.cs`, 실제 변속 시각을 따로 계산해 블록 `DelayMs`로 보정).
  - 찾은 방법: `pump-it-up-rise-bms-viewer`로 공식 채보 3,217개를 BMS로 뽑고 모드의 `ChartModel.ParseBms`로 다시 읽어 원본 시각과 비교. 변속 기믹 곡에서만 어긋났다.
  - 검증: `dotnet test` 58/58, 실제 채보 30건·생성 채보 60건은 수정 전과 결과 동일. **실기 미확인**: 변속 곡에서 `DelayMs`가 들어간 블록의 스크롤이 눈에 띄게 끊기지 않는지(값은 대부분 몇 ms).
- **v0.4.5 (2026-12-21, 풀코스 1~5회차 정식 릴리즈)**:
  - **1회차**: `PrefetchHoverImage` `_hoverPrefetchPath` 잠금 경합 수정·`TakePending` null 가드, `LoadOrGetJacket`·`GetCustomChannelSprite`·`LoadSpriteFromPng` `Sprite` 생성 후 예외 시 누수 방어, `SongIdRegistry.SaveIfChanged` `path` 지역 변수 통일, JPEG `SOFn` 4바이트 EOF 검사 보강 및 주석 정리.
  - **2회차**: `OfflineStubPatches` `getGameStartTime` `CultureInfo.InvariantCulture` 명시(1.7.0 스텁·`UnlockAllDlc=0`·fail-closed·`[OnlineGuard]` 보존).
  - **3회차**: `InGameOverlayUI` `KeyTables` 캐시 유효성 판정을 `_cachedKeyTablesValid` 플래그로 전환(`keyTbl5k == null` 시 매 프레임 재조회 방지).
  - **4회차**: `NoteCoverMathTests`(서든+히든 동시 적용), `ChartModelTests`(`#WAV` 재정의 마지막 우선) 단위 테스트 2건 추가(55/55).
  - **5회차**: `AGENTS.md`·`verification-history.md`·`pipeline-and-release.md`·`CHANGELOG.md` `v0.4.5` 동기화, 1.6.0/1.7.0 양쪽 빌드 및 정식 릴리즈 발행.
  - 검증: `dotnet test` 55/55 통과, `PIURiseCustom`(1.6.0·1.7.0 인터롭 양쪽)·`PIURiseSkeleton` Release `-warnaserror` 경고 0 / 오류 0. **실기 미실시**.

- **v0.4.4 (2026-12-19)**: 서든·페이드 인에서 누르는 롱노트가 안 보이던 문제 수정(머리·꼬리를 나눠 투명도 계산). 단위 테스트 53/53, 1.6.0·1.7.0 인터롭 빌드 경고 0. **미실기**: `Sudden=30`/`Hidden=30`/`FadeIn=1`/`FadeOut=1`을 각각 켜고 긴 롱노트를 누르는 동안 몸통이 보이는지, 놓쳤다 다시 누를 때 깜빡이지 않는지 볼 것.

- **v0.4.1 (2026-12-17, 풀코스 1~5회차 정식 릴리즈)**:
  - **1회차**: `Util.Text.cs` 분리, 순수 로직 xUnit 테스트 `tests/PIURiseCustom.Tests`(42개) 도입, `release.ps1` 테스트 관문 추가.
  - **2회차**: `SaveCustomConfig` 부팅 전용 설정 잠금을 `_bootDone`(`finally`)으로 전환, `SongTableInjectorPatches.IsForeignSongAt` 공식 곡 ID 충돌 보호, `xUnit2029` 경고 제거.
  - **3회차**: `OfflineStubPatches.WriteVerbPrefixes` 7종 확장·캡처 디렉터리 캐싱, `SafePatcher` `GameplayOptionPatches` 도우미 JIT 실패 `[SaveGuard]` Error 승격, `InGameUI_callMenu` `_showNoteEnd` `Finalizer` 복구, 마라톤 `EInputType`/더블 전용 팩 레벨 선택·배너 즉시 정리, `CUSTOM` 탭 그림자 알파 가드.
  - **4회차**: `TextureFromDecoded` `tex.Apply` 예외 시 텍스처 누수 차단, `PrefetchAudio` 미관찰 예외 차단, JPEG 마커 스캔 상한(`4096` 스텝/`256 KB`), `PngDecoder` Average 필터 경계 분기 루프 분리, 단위 테스트 3건 추가(45개).
  - **5회차**: `CustomChartParsers` 백그라운드 프리페치 `OnlyOnFaulted` 예외 관찰 처리, 전 문서 `v0.4.1` 동기화 및 릴리즈 발행.
  - 검증: Release `-warnaserror` 빌드 경고 0/오류 0(`PIURiseCustom` + `H:\pump it up hwa\Mods\` 배포, `PIURiseSkeleton`), `dotnet test` 45/45 통과. 실기 미실시(게임 미실행).

- **v0.4.0 (2026-12-16)**: 패치 번호 50 이상 시 마이너 승격 규칙(`0.3.x` → `0.4.0`) 정립·문서화 및 30회 연속 감사(`v0.3.85`~`v0.3.114`) 누적 마일스톤 정식 릴리즈.

- **v0.3.105 ~ v0.3.114 (2026-12-16, 85차~94차 21~30차 최종 정밀 감사)**:
  - UCS 오프셋 클램프·빈 줄 무할당·BMS 헬퍼 인라인(`v0.3.105`), 팩 스캐너 가드·`BuildStep` 멀티블록 문자열 재사용(`v0.3.106`), `SafePatcher` enum 리플렉션 생략·`Mod.OnApplicationQuit` 리소스 정리(`v0.3.107`), 오프라인 쓰기 명령 캐시 상한·멀티 차단 로그 통일(`v0.3.108`), 자켓 캐시 빠른 경로·`GAMESTART` 레벨 일관성(`v0.3.109`), 프리페치 `File.Exists` 선검사·`JudgeNote` 관리 조건 선행(`v0.3.110`), 비주얼 지역 변수 캐시·`Clamp01`/`IsBtnDown` 인라인(`v0.3.111`), 색상 `ReadOnlySpan` 무할당 파싱·`ResolvedCustomRoot` 캐싱·`IsPng(ReadOnlySpan<byte>)`(`v0.3.112`), `PIURiseSkeleton` 종료 요약(`v0.1.2`)·`release.ps1` 스켈레톤 DLL 버전 대조(`v0.3.113`), 전 문서 최종 동기화 및 `Mods/` 배포(`v0.3.114`).

- **v0.3.95 ~ v0.3.104 (2026-12-16, 75차~84차 11~20차 심층 감사)**:
  - BMS 분할 witness 최적화·`stackalloc` 타이밍 버퍼·경계 가드(`v0.3.95`), `BuildStep` 빈 행 고속 경로·`SongIdRegistry` 경로 가드(`v0.3.96`), 파일 캐시 예열 `ArrayPool`·세대 취소·헤더 Span 최적화(`v0.3.97`), `SafePatcher` 공유 ACF 읽기·`Channel.ALLTUNES` 검증(`v0.3.98`), 비동기 네트워크 캡처·중복 추적 상한(`v0.3.99`), 자켓 RGBA 버퍼 경계 검증·IL2CPP 리스트 용량 지정(`v0.3.100`), `Step`/BGA URL 가드·코루틴 탐색 격리(`v0.3.101`), 노트 흔들림 0진폭 생략·`Random.Shared`·오버레이 `NaN` 방어(`v0.3.102`), 설정 템플릿 1회 캐싱·PNG 인라인·순차 읽기(`v0.3.103`), 설계 근거(`rationale.md`) 및 문서 동기화(`v0.3.104`).

- **v0.3.85 ~ v0.3.94 (2026-12-16, 65차~74차 10회 연속 전수 감사)**:
  - **v0.3.94 (74차)**: `AGENTS.md`·`README.md`·`pipeline-and-release.md`·`verification-history.md`·`PROGRESS.md` 전체 문서화 강화 및 최종 버전 동기화.
  - **v0.3.93 (73차)**: `PIURiseSkeleton` `[assembly: HarmonyDontPatchAll]` 패치 클래스별 격리 적용(`v0.1.1`)·csproj DLL 파일 버전 연동, `tools/release.ps1` `-Publish` `gh` CLI 설치·인증 사전 점검 추가.
  - **v0.3.92 (72차)**: `PngDecoder` 단일 `IDAT` Zero-Copy 디코딩·`IHDR` 이전 청크 거부, `Util.ReadFirstLinesSmart` `ArrayPool<byte>` 전환 및 미사용 `StrictUtf8` 청소, `SaveCustomConfig` `GameRootDirectory` null 가드, `CustomMarathonPatches` 실패 시 `_resultShownTime` 초기화.
  - **v0.3.91 (71차)**: `NoteVisualPatches` `CustomNotesDir` null 가드·빈 파일/텍스처 해제·`SetSpriteAlphaIfChanged` `IsFinite` 방어, `InGameOverlayUI` 판정바 틱 `LastAlpha` 임계값 최적화·텍스처 예외 해제·`BuildCanvasIfNeeded` 실패 시 반쪽 캔버스 정리.
  - **v0.3.90 (70차)**: `CustomMediaPatches` `ClearStage` `_pendingCustomPack` 정리·0바이트/부재 음원 가드·BGA `File.Exists` 선검사, `GameplayOptionPatches` `JudgeLine` `IsFinite(deltaMs)` 선검사 및 부호 없는 범위 검사.
  - **v0.3.89 (69차)**: `SongTableInjectorPatches` 자켓 프리페치 실패 시 96MB RGBA 예산 즉시 반환·빈 이미지/0 크기 가드·`titleTmp.gameObject` 가드, `CustomChannelPatches` 그림자 4면 경계 검사·텍스처 예외 해제 확장.
  - **v0.3.88 (68차)**: `OfflineStubPatches` `InitMultiCon` 기존 `_mc` 로컬 호스트 강제 덮어쓰기, 누락된 `NetCommand` 4종(`trialDlcPlay`·`trialWorldMaxPlay`·`buyHighlight`·`tryampassConnect`) 모델링, `AppendCapture` `GameRootDirectory` 가드·`StringBuilder` 용량 사전 확보.
  - **v0.3.87 (67차)**: `SafePatcher.PrecompileHelperType` `TypeLoadException` 격리·`DescribeRoot` 근본 원인 메시지 포함·경로 null 가드, `Mod.cs` 부호 없는 판정 범위 검사 및 `Log?.` 통일.
  - **v0.3.86 (66차)**: `CustomChartParsers` LRU 캐시 갱신·백그라운드 실패 슬롯 즉시 제거, `CustomPackManager` `Interlocked.Exchange` 원자적 예열 로그 소비·`TryReadImageDimensions` `stackalloc byte[24]`·단일 음원 `FileInfo` 생략, `SongIdRegistry` 빈 키 가드.
  - **v0.3.85 (65차)**: 비변속 단일 블록 유지·유연한 변속 필터링·`STOP(09)` 딜레이 블록·대형 파일 분할 정식 릴리즈 반영, `ChartModel.Bms` `ArrayPool<char>` 그리드 전환(LOH 할당 제거)·`STOP` 투포인터 `O(S + B)` 최적화·`blockDelay` 상한 클램프·`IgnoredStop` 경고 문구 교정.
- **v0.3.50 (2026-12-10)**: 30차 감사(문서) — 21~29차 변경을 인수인계 문서에 반영 — AGENTS 불변 규칙(통신 관문 fail-closed, 열거형 기대값 갱신, 버전 원본 `Mod.cs`), `hooks.md` §5 업데이트 절차 7단계에 열거형 기대값, `environment-and-offline.md`에 런타임 Invariant 모드, 플레이가 필요한 미실기 항목과 다음 할 일(4l) 정리. 원격 추적 브랜치 정리.
- **v0.3.49 (2026-12-10)**: 29차 감사(실기 검증) — v0.3.48 실기 부팅(66/66·사전 JIT 450개·`NetCommand` 순서 점검 통과·CheckTicket)에서 v0.3.42의 `JUDGE … 값 12개가 끝에 추가됐습니다` 정보 줄이 오탐(1.6.0 `JUDGE` 이름 17개 중 0~4만 대조)임을 발견해, 전체 이름 수(`JUDGE` 17, `NetCommand` 42)와 비교하도록 수정하고 v0.3.49 재부팅으로 줄이 사라짐을 확인.
- **v0.3.48 (2026-12-10)**: 28차 감사(도구) — DLL 파일 버전을 `Mod.cs` Version에서 자동으로 넣고(예전 1.0.0.0), `release.ps1`이 산출 DLL 파일 버전 대조·`PIURiseSkeleton` `-warnaserror` 빌드·CHANGELOG 본문 비어 있음 검사를 게시 전에 강제.
- **v0.3.47 (2026-12-10)**: 27차 감사(팩 스캐너) — 앨범 안 곡 폴더도 이름만으로 폴더 키에 등록돼 `hwa/<앨범>/override/`가 모든 공식 곡의 차트·음원을, `hwa/<앨범>/<공식SongID>/`가 그 공식 곡을 덮어쓰던 버그 수정(이름 키는 `hwa/` 바로 아래만, 앨범 곡은 `앨범/폴더` 키만). README·`pipeline-and-release.md`에 덮어쓰기 슬롯 규칙 첫 문서화.
- **v0.3.46 (2026-12-10)**: 26차 감사(부팅 스캔 병목) — 팩 스캐너의 확장자 판정(곡/앨범 폴더 판별·음원 2순위·자켓 폴백·썸네일 후보)을 파일마다 `GetExtension`+`ToLowerInvariant` 문자열·LINQ 대신 할당 없는 span 비교로(오프라인 대조 7개 폴더 결과 차이 0, 키음 3,000개 폴더 판별 0.74ms/328KB → 0.32ms/0KB).
- **v0.3.45 (2026-12-10)**: 25차 감사(팩 스캐너) — `TryReadImageDimensions`가 JPEG SOF0~2만 봐서 무손실·계층·산술 부호화 JPEG(C3·C5~C7·C9~CB·CD~CF)의 크기를 못 읽고 로딩 썸네일 후보·자켓 크기 판정에서 빠지던 것을 모든 SOFn으로 확장(오프라인 대조 JPEG 60개: 기존 25/60 → 60/60, 기존 일치분 결과 동일).
- **v0.3.44 (2026-12-10)**: 24차 감사(설정) — `JudgmentBarSide` 오타는 따로 경고하고 Center로 되돌리던 것을 다른 항목처럼 직전 값 유지 + `해석할 수 없는 값` 한 줄로 통일(한글 왼쪽/오른쪽/가운데 허용), `R,G,B,A` 색의 알파만 잘못된 값도 조용히 넘기지 않고 보고.
- **v0.3.43 (2026-12-10)**: 23차 감사(오프라인 가드) — `NetworkManager.Send`/`SendAuth` Prefix 전체를 `try/catch`로 감싸 예상 못 한 예외 때 오프라인은 차단·`{}` 콜백(fail-closed), 온라인은 원본 진행으로 결과를 명시(트램펄린 기본 처리에 맡기지 않음), 첫 1회 `Error` 로그.
- **v0.3.42 (2026-12-10)**: 22차 감사(업데이트 내성) — 부팅 때 interop `NetCommand` 0~41 이름을 1.6.0 덤프와 대조해 순서가 밀리면 경고(스텁 응답·`[OnlineGuard]` 보류가 다른 명령에 걸리는 것 방지), 끝에 값만 추가되면 정보 줄. `JUDGE` 점검과 공용 `VerifyEnumLayout`으로 합침.
- **v0.3.41 (2026-12-10)**: 21차 감사(업데이트 내성) — 문자열 리터럴 `StartsWith/EndsWith`(설정·info.txt·곡 ID 표·자켓 폴백)를 `char`/`Ordinal` 비교로 통일. MelonLoader 런타임이 Invariant 모드(net6 6.0.36)임을 확인하고, ICU로 바뀌면 `config.txt` 새 키 덧붙이기에 빈 줄이 더 생기던 잠재 문제를 제거.
- **v0.3.40 (2026-12-09)**: 20차 감사(문서) — `rationale.md` 예외 없는 인코딩 판별·열거형 이름 대조 근거 추가. v0.3.39 실기 부팅으로 66/66·사전 JIT 441개·JUDGE 점검 통과·CheckTicket 확인.
- **v0.3.39 (2026-12-09)**: 19차 감사(업데이트 내성) — 부팅 때 interop `JUDGE` 0~4 이름을 1.6.0 기준과 대조해 순서가 밀리면 경고(판정 집계·AutoPlay 보호), `hooks.md` §5 신호 추가.
- **v0.3.38 (2026-12-09)**: 18차 감사(인코딩) — 코드 페이지 디코더를 U+FFFD 치환 판정으로 바꿔 Shift-JIS 파일의 CP949 시도 예외 제거(오프라인 대조 531,076건 불일치 0, 4,548ms→123ms).
- **v0.3.37 (2026-12-09)**: 17차 감사(인코딩) — `Util.DecodeSmart`·`config.txt` UTF-8 판별을 예외 대신 `Utf8.ToUtf16` 상태 코드로(오프라인 대조 불일치 0, 비UTF-8 판별 298ms→3.7ms).
- **v0.3.36 (2026-12-09)**: 16차 감사(차트·마라톤) — UCS 숫자 아닌 타이밍 헤더 경고, `BuildStep` Split/BPM/Delay 방어 검사, 마라톤 배너 생성 실패 시 정리·1회 경고·배너만 비활성.
- **v0.3.35 (2026-12-06)**: 15차 감사(도구·문서) — `hooks.md` 업데이트 점검 신호 3종 추가, `release.ps1` 게시 후 DLL 에셋 검증·지난 노트 자동 정리, 스켈레톤 동시 로드 경고, `dead-ends.md` 보류 최적화 기록. 실기 부팅으로 66/66·사전 JIT 439개·v0.3.35 loaded·CheckTicket 확인.
- **v0.3.34 (2026-12-06)**: 14차 감사(오프라인 가드·오버레이) — `OfflineStubPatches` 미등록 쓰기 동사 `NetCommand`도 `[OnlineGuard]` 보류·1회 경고(`setPlayerEquip` 제외, 1.6.0 enum 43종 대조 추가 보류 0개), `InGameOverlayUI` `JudgeTiming` 포인터 기반 판정 창 캐시.
- **v0.3.33 (2026-12-06)**: 13차 감사(플레이 옵션·노트 비주얼) — `JudgeLine` Prefix 관리 조건 선행(판정바 꺼짐 시 IL2CPP 호출 0), `SpliteScript.Init` Postfix `CustomNotes=0` 조기 반환, `CustomNotes/` 폴더 수정 시각 변경 시 노트 스킨 재로딩(이전 스프라이트·텍스처 `Destroy`) 및 공유 읽기.
- **v0.3.32 (2026-12-06)**: 12차 감사(채널·마라톤) — `CustomChannelPatches` CUSTOM 채널 enum 값 99 충돌 시 미정의 값 자동 선택·경고(업데이트 내성), 스프라이트 대입 도우미 `SetSpriteIfChanged(resetColor)` 통합, 마라톤 재점검(결함 없음).
- **v0.3.31 (2026-12-06)**: 11차 감사(미디어) — `CustomMediaPatches` 음원 미리 읽기·폴백 `ReadAllBytesShared` 및 길이 불일치 시 재읽기, `PngDecoder` IDAT `MemoryStream` 파일 크기 선할당, BGA `file://` URL 특수문자(`#`/`%`/공백/한글) 이스케이프 확인.
- **v0.3.30 (2026-12-06)**: 10차 감사(곡 표·자켓) — `SongTableInjectorPatches` 로딩 커튼 제목 글꼴 크기·마퀴 기록 키를 포인터 → `GetInstanceID()`(주소 재사용 버그 방지, 256개 상한), 자켓 PNG 백그라운드/폴백 읽기 `ReadAllBytesShared` 전환.
- **v0.3.29 (2026-12-06)**: 9차 감사(팩 스캐너) — `CustomPackManager` 폴더별 파일 이름 색인 `BuildStemIndex`로 우선 이름 62조합 전체 순회·문자열 할당 제거(선택 결과 동일), 16:9 로딩 썸네일 헤더 탐색 앞 32장 상한.
- **v0.3.28 (2026-12-06)**: 8차 감사(차트 파서) — `ChartModel` BMS 미지원 채널(STOP 09·2P 2x·LN 5x/6x·5키 밖 레인) 파일당 1줄 경고, 행 상한 밖 생략 노트 수 경고, UCS 레인 수와 다른 행 너비 경고(변환 결과 불변), `README.md` 문제 해결 표 갱신.
- **v0.3.27 (2026-12-06)**: 7차 감사(설정 파일) — `SaveCustomConfig` 해석 불가 값 키별 경고(파싱 도우미 38곳 키 전달), 공백 뒤 `#` 인라인 주석, `NoteSwayDampingTime` `[0.001, 60]` 클램프, `README.md` 문제 해결 표 갱신.
- **v0.3.26 (2026-12-06)**: 6차 감사(코어 인프라) — `SafePatcher` 대상 0개 패치를 실패로 집계·사전 JIT 순회 `WalkJittable` 단일화, `Mod` 매 프레임 예외 경고 씬별 재허용, `ModConfig` `CustomRootFolder` 공백·따옴표 제거 및 `GetFullPath` 정규화.
- **v0.3.25 (2026-12-02)**: 5차 전수 최종 교차 감사 — 속성 기반 `[HarmonyPatch]` 66개 + 동적 2개 및 `docs/hooks.md` 1:1 정합, 값 형식 훅 0건·`.Pointer == IntPtr.Zero` 0건·`UnlockAllDlc=0`·지문 상수 4개 확인, 문서 내 구형 `AGENTS.md §` 참조를 상대 마크다운 링크로 전면 교체, `verification-history.md` 가독성 정돈, `README.md` 문제 해결 표·구조 트리 최신화, `dist/` 구형 release-notes 정리.
- **v0.3.24 (2026-12-02)**: 4차 전수 감사 — `NoteVisualPatches` `note.Split`/`GetInstanceID` 1회 캐시 및 `msCurTime` 프레임 캐시·텍스처 `Destroy`, `InGameOverlayUI` 진단선 상태/좌표 캐시 및 `DestroyCanvas` 정리·`_loggedError` 리셋·소멸 틱 `Active = false`·스프라이트 텍스처 누수 방어, `CustomMarathonPatches` 소멸 `_activeResultUI` 비움·`OnShow`/`OnHide` `try/catch`·완주 배너 즉시 정리, `GameplayOptionPatches` `MaxScore` `int.MaxValue` 클램프·`mainLog` 항목 널 안전·`_lastNoteSfxTime` 리셋·`CoShowNoMiss` `Expression` 컴파일 및 상태 멤버 부재 시 `null` 반환, `OfflineStubPatches` `claimDailyQuestReward` no-op·`InitMultiCon` 널 가드·`AppendCapture` 디렉터리/UTF-8 보장·`[OnlineGuard]` 사유별 1회 로깅.
- **v0.3.23 (2026-12-02)**: 3차 전수 감사 — `PngDecoder` 24비트 RGB 고속 경로·Paeth 분기 최적화·`using idat`·중복 `IHDR`/`PLTE`/64MB `IDAT` 검증(185/185 픽셀 + 5폴백 일치), `CustomMediaPatches` 공식 곡/BGM전용 곡 전환 시 `_previewHandlers.Detach()` 및 `Stop()`·`BGAPlayer_Load` 콜백 `__instance != null`·`Prepare` 실패 시 `Detach()`·`Step_LoadBytes` 실패 시 슬롯 초기화·`EyeCatchUI_UpdateSong` 선행 필터, `SongTableInjectorPatches` `IngameSongInfoUI_OnShow` 원본 `fontSizeMax` 캐시 및 마퀴 스캔 1회화·`_decodeLock` 일관성·템플릿 미확보 경고·공식 곡 선행 필터, `CustomChannelPatches` `Sprite.Create` 예외 시 `Texture2D` `Destroy`·`__instance == null` 가드·동일 스프라이트 재대입 생략.
- **v0.3.22 (2026-12-02)**: 2차 전수 감사 — `ChartModel` `BmsNote.Kind`·`ReadOnlySpan<char>` 비교로 노트당 문자열 할당 0·`#WAVxx` 재정의 마지막 우선·`ChooseBeatSplit` 전체 배열 할당 제거·`CreateEmpty` `IsFinite`/레인 방어(오프라인 회귀 58건 100% 일치), `CustomChartParsers` FIFO 1건 축출·동기 예외 시 즉시 캐시 제거·`nBeatSplit`/`nBeatPerMeasure` `[1, 255]` 클램프, `CustomPackManager` `TryReadImageDimensions` `ReadExact`·IHDR·JPEG 무길이 마커 및 `segLen` 검증·UCS 첫 `:BPM=` 채택·`InvariantCulture` 통일·`WarmFiles` 64KB 버퍼·`SongIdRegistry` 공유 읽기 및 `.tmp` 정리.
- **v0.3.21 (2026-12-02)**: 1차 전수 감사 — `Mod`/`NoteVisualPatches` 스테이지 종료 정리 `ClearAllStageSubsystems`/`ClearStage` 통합, `SafePatcher` `[SaveGuard]` 실패 `Error` 승격·도우미 사전 JIT 다중 수집·LINQ 제거, `Util` `FileShare.ReadWrite|Delete` 공유 읽기 및 UTF-16/UTF-8 절단 경계 보정, `SaveCustomConfig` `_lastLength` 변경 감지·`JudgmentBarSide` 정규화·R,G,B,A `IsFinite` 검증·극단값 클램프, `tools/release.ps1` `git fetch` `Stop` 모드 stderr 중단 수정, `dist` 구형 zip 정리, `pipeline-and-release.md` `CustomChartOffsetMs` 핫리로드 표기 정정.
- **v0.3.20 (2026-11-30)**: Il2CppInterop 소멸 객체 검사 `== null`/`!= null` 정정, `CustomMediaPatches` 프리뷰 핸들러 Detach·`errorReceived`·`onPrepared` 가드·`SetSpriteIfChanged`·`IsFinite`, `ChartModel` `#WAV*` 지시어 필터·채널 필터 후 `maxMeasure`·`MaxChartRows` 초과 드롭·`holdEnd`+`holdStart` `'W'` 꼬리 보존·`ParseUcs` 200k 상한·`IsFinite`·`NumberStyles.None`, `CustomPackManager` 200줄 상한 폴백, `CustomChartParsers` `TaskCompletionSource`/`Task.Run`, `SongTableInjectorPatches` `PrefetchImage` 재검사·텍스처 `Destroy`·마퀴 블록 분리·잠금 해제+Single 템플릿 우선, `CustomMarathonPatches` `_playedIds` 정리·0.1초 배너 캐시, `GameplayOptionPatches` `BlockSave=0` 커스텀/AutoPlay/AllPerfect 저장 차단 및 `TrimMainLog` `mainLog` 보호(패치 65→66), `OfflineStubPatches` `[OnlineGuard]` 14종 확대, `SafePatcher` `OfflineMode=0` `[OnlineGuard]` 오류 로그·`metaSize == -1` 지문 불일치 판정, `NoteVisualPatches`/`InGameOverlayUI`/`PngDecoder` 핫패스 최적화, 불필요 코드·`.gitignore` 정리.
- **v0.3.19 (2026-11-28)**: `SongTableInjectorPatches` 자켓 프리페치 lock 도입으로 스레드 경합 차단·`SetSpriteIfChanged` `IntPtr.Zero` 소멸 객체 방어, `ChartModel` BMS 마디 0..999 및 채널 02 배율 클램프, `CustomMarathonPatches` `PickNextRandomSong` 풀 할당 최적화·전환 실패 시 배너 정리, `InGameOverlayUI` 틱 이미지 포인터 검사.
- **v0.3.18 (2026-11-27)**: `Util` CP949/CP932 `Lazy` 싱글톤 캐싱으로 디코딩 GC 할당 제거, `NoteVisualPatches` 스테이지 종료 시 `TrimExcess` 대형 딕셔너리 메모리 반환, `CustomMediaPatches` BGA URL 캐시 128개 상한 제한, `CustomChartParsers` `msPerLine` 분모 0 방어, `ChartModel` BMS `totalRows` 최소 1행 보장.
- **v0.3.17 (2026-11-27)**: 마라톤 배너 폰트 캐시로 `FindObjectOfType` 씬 전수 검색 제거, 전체 UI `SetSpriteIfChanged` 스프라이트 재대입 방지 확대, `CustomChartParsers` 결함 Task 즉시 제거, `InGameOverlayUI` 관리 null 비교 선행, `ChartModel` 0 분모 방어 및 최대 행 상한 클램프.
- **v0.3.16 (2026-11-26)**: `MSListBox` 자켓 동일 스프라이트 재대입 방지 스크롤 병목 해결, BMS `BmsNote.Order` 기반 안정 정렬 Stable Sort 보장, `CustomMediaPatches.ClearStage`로 `VideoPlayer` 핸들러 씬 전환 시 분리(Detach), `OfflineStubPatches` 오프라인 상태 질의 `IsOffline` 통일.
- **v0.3.15 (2026-11-26)**: 마라톤 키 InputSystem 우선·구식 Input 폴백, BMS 뒤쪽 헤더 목록 제목, 노트 비주얼 Unity 비교 축소, 시험 곡 폴더 실기로 앨범 판정 실증.
- **v0.3.14 (2026-11-25)**: 전수 감사 — 앨범 폴더 판정(표지 이미지만 있어도 앨범 곡 누락) 수정, 오디오 콜백 예외 시 공식 음원 덮임 수정, CP949 등록 스레드 경쟁 수정, `CheckTicket` 콜백 격리, 예전 `config.txt`에 새 항목 기본값 자동 덧붙이기, 키뷰어·리스트 박스 Unity null 비교 축소.
- **v0.3.13 (2026-11-25)**: DLC 해금 토글 `UnlockAllDlc`(기본 끔), BMS 헤더 2단계 읽기.
- **v0.3.12 (2026-11-25)**: 자켓·로딩 썸네일 PNG 백그라운드 디코딩(관리 `PngDecoder` → `LoadRawTextureData`), Steam 없는 부팅 확인 표기 정정.
- **v0.3.11 (2026-11-25)**: 전수 감사 — 게임 파일 지문 검사, 템플릿 곡 `songTable` 우선, UI Postfix·오프라인 콜백 예외 격리, 미디어 없는 폴더 곡 ID 미부여, 마라톤 재시도 루프 수정, 부팅 파일 캐시 예열, 매 프레임 Unity null 비교 축소, `hooks`/`README`/`AGENTS` 문서 정합.
- **v0.3.10 (2026-11-24)**: 로딩 성능 — 선곡 미리듣기 FMOD 스트림, 차트 파싱 관리/Il2Cpp 2단계 분리·백그라운드 미리 읽기·캐시, 오디오 Il2Cpp 배열 캐시, 구간별 소요 시간 로그.
- **v0.3.9 (2026-11-24)**: 로컬 Steam API 후킹 & 11개 공식 DLC 전면 해금 — Goldberg 대신 원본 DLL 복원 후 C# 모드 레벨에서 `IsUseSteam=false` 주입으로 `SteamAPI_RestartAppIfNecessary`/`SteamClient.Init` 원천 우회 및 Steam 클라이언트 미실행 독립 구동, `CheckAllDLCStatus`/`IsDLCInstalled` 후킹으로 11종 DLC 자동 소유 처리.
- **v0.3.8 (2026-11-24)**: 전수 감사 — 관문 Prefix·UI Postfix 예외 격리 확대, 온라인 `SetPlayLogAtServer` AutoPlay/AllPerfect 보호, 노트 비주얼 판정선 투영·알파 캐시, 오버레이 틱 색·키 테이블 캐시, BMS 헤더 부분 읽기, 미사용 Unity 모듈 참조 제거.
- **v0.3.6 (2026-11-24)**: 부팅 사전 JIT 점검, 커스텀 곡 ID 고정 표, config 줄 삭제 시 기본값 복귀.
- **v0.3.5 (2026-11-23)**: 클라우드 감사 PR #9 통합 — BMS 롱노트·토큰 버그, 온라인 결과 보류, config 부팅 전용 항목, 값 형식 반환 훅 제거.
- **v0.3.4 (2026-11-23)**: 마라톤 ESC 고착·프리뷰 핸들러 누적 수정, 오프라인 패치 실패 오류 승격, 매 프레임 경로 예외 격리.

---

## 실기 검증 상태

- **확인 (2026-11-22 실기, v0.3.0)**: 오프라인 부팅 → 타이틀 → 선곡 `CUSTOM` 탭 표시 → `hwa/` 하위폴더 자켓(`MSListBox`/`EyeCatchUI`/`IngameSongInfoUI`/`ResultDefaultGameInfo`) → 프리뷰 BGA(`video.mp4`, 음소거) & 프리뷰 BGM(`music.ogg`) → `TAB` 5K/6K 전환 → `Enter` 로딩 커튼(자켓·난이도 복원) → 인게임 BGA(`file://`, 음소거) & BGM(FMOD `MusicPlayer.Load`) 재생 → `.bms` 커스텀 차트 노트 판정·부분 채보 ESC 일시정지·실시간 키뷰어(`GameInputManager`)·판정바(중앙선 1개) → 완주 후 결과 화면(`DANCE GRADE`) 진입까지 전 구간 정상 동작 확인
- **확인 (2026-11-23 실기, v0.3.1)**: 부팅 → `[Build] 26399668 / 1.6.0` 일치 → `[Patch] 61/61` → hwa 스캔 1곡 → 오프라인 CheckTicket·Send 스텁으로 타이틀 진입까지. 경고 0 / 오류 0 빌드
- **확인 (오프라인 재현)**: 새 BMS 분할 선택을 실곡 `hwa2.bms`(오브젝트 358개)에 재현 → Split=4, 위치 오차 0
- **미확인 (v0.3.1 변경분)**: 선곡~플레이~결과 구간 재실기 — 특히 BMS Split=4 차트 실제 판정·스크롤, 오디오 바이트 캐시(프리뷰→본게임), 키뷰어 상태 변화 시에만 색 갱신. 다음 세션에서 커스텀 곡 1판으로 확인할 것
- **미확인 (이전부터)**: `.ucs` 멀티블록(변속) 실제 차트 실기 검증
- **확인 (2026-11-23 실기, v0.3.2)**: 부팅 `Patches=62~79 (실패 0)`(빌드별), 오프라인 타이틀 → 선곡 → `.bms` 1판(Split=4, 1216행) → 결과 화면까지 정상, `MaxScore=2000000` 결과 화면 SCORE 2000000 표시. 빌드 경고 0 / 오류 0
- **Perfect 수 744(v0.3.0, Split=16) → 417(v0.3.2, Split=4)는 노트 누락이 아니다 (2026-11-23 오프라인 검증)**: `hwa2.bms` 오브젝트 358개 = 탭 328 + 홀드 15쌍(시작/끝 30). 전부 Split=4 격자에 정확히 맞고(격자 밖 0) 같은 (레인,행) 중복도 0이라 탭 328 + 홀드 헤드 15 = 343개는 두 버전 모두 보존된다. 차이는 **홀드 몸통 판정**에서 온다(417−343=74 vs 744−343=401). 홀드는 총 39.25박이고 행 수가 Split에 비례해(157행 vs 628행) 홀드 틱 판정도 Split에 따라 달라지지만, 틱 수가 행 수에 정확히 비례하지는 않는다(74/157 vs 401/628)→ 게임의 홀드 틱 공식은 **미확인**. 홀드가 있는 차트는 Split 선택(`ChooseBeatSplit`)에 따라 최대 콤보·판정 총수가 달라진다는 점만 알고 있을 것
- **확인 (2026-11-23 17:10 실기, v0.3.2 멀티 메뉴)**: F2 멀티 메뉴 → F3 방 생성 창 → ESC(`DoCancel`)로 닫힘, 다시 F3 → ENTER(`DoConfirm` → `NetworkManager.CreateRoom(990001, 5)`) 크래시 없음 → 이후 ESC 정상. 접속은 `127.0.0.1:1`로 즉시 실패해 외부 통신 없음. 방은 실제로 만들어지지 않는다(서버 없음). 곡 제목·자켓이 창에 커스텀으로 뜨는지는 스크린샷으로 확인하지 못했다
- **확인 (2026-11-23 17:13 실기, v0.3.2 최종 63개 빌드)**: 부팅 `Patches=63 (실패 0)`, `PlayerData.DLCEntrys` 보강 로그, 멀티 메뉴 진입(`InitMultiCon` 로컬 대체) 후 **방 입장·빠른입장도 크래시 없이 의도대로 막힘**(사용자 확인; 방은 만들어지거나 입장되지 않는다), 새 크래시 이벤트 없음
- **미확인 (v0.3.2 변경분)**: ① `[OfflineStub] 응답 형식 미확인 명령` 경고가 실제로 어떤 명령에서 뜨는지(실기 로그에는 한 번도 없음), ② 노트 풀링 방어(Sway/Chaos 켠 상태), ③ 인게임 HUD 점수 표시 여부, ④ 방 생성 창에 커스텀 곡 제목·자켓이 제대로 뜨는지(스크린샷 미확인), ⑤ 방 목록 새로고침 등 멀티 메뉴의 나머지 조작
- **미확인 (v0.3.4 변경분, 빌드 경고 0/오류 0만 확인)**: ① 판정바 틱 페이드·알약/다이아몬드 모양(`JudgmentBarShape=1/2`)이 v0.3.3과 같게 보이는지, ② 선곡 화면에서 커스텀 곡 프리뷰 영상을 여러 번 오간 뒤에도 영상이 정상 재생되는지(`remove_prepareCompleted` 동작), ③ 마라톤 곡 도중 이탈 → 공식 곡 결과창 ESC 정상
- **미확인 (v0.3.3 변경분)**: 노트 비주얼 기능을 켠 곡/끈 곡을 번갈아 들어갈 때 훅 부착·해제가 실기에서 정상인지(`[NoteVisual]` 로그), 켠 상태의 흔들림·서든/히든 동작이 v0.3.2와 같은지. 빌드 경고 0/오류 0은 릴리즈 빌드로 확인
- **확인 (2026-11-24 실기 부팅, v0.3.6)**: `[Build] 26399668 / 1.6.0` 일치 → `[Patch] 60/60` → `사전 JIT 점검 통과 — 메서드 352개 (패치 적용 포함 1479ms)` → `song_ids.txt` 생성(`990001=summertime (Arrange ver.)`, 기존 번호 유지) → 오프라인 `CheckTicket` 스텁·`DLCEntrys` 보강. 모드 경고 0. 선곡~플레이~결과는 미실기
- **미실기 (v0.3.5, 클라우드 감사 PR #9 통합분 — 게임 PC에서 빌드 경고 0/오류 0 확인)**: 부팅 `[Patch] 60/60` → 커스텀 곡 1판(선곡→플레이→결과)을 확인할 것. 특히 볼 것: ① `CustomMediaPatches.VideoHandlers`의 `remove_prepareCompleted`/`remove_errorReceived`가 실제로 떼어지는지(컴파일은 통과) ② `hwa2.bms` 키음 이름 롱노트 15쌍이 그대로 나오는지(v0.3.7에서 표준 롱노트 분기 제거 후) ③ 3자리 `#WAV` 차트의 BPM ④ 마라톤 중 일시정지→나가기 후 공식 곡 결과창 Esc ⑤ `OfflineMode=0`에서 `[OnlineGuard]` 로그
- **확인 (2026-11-24 19:31~19:35 실기, v0.3.10 로딩 성능)**: 부팅 `65/65` → 선곡 미리듣기 `FMOD 열기(스트림) 1.8ms → 이후 1.0·0.8ms`(같은 파일 전체 디코딩은 본게임에서 304~307ms로 측정됨) → 차트 `캐시 사용(관리 파싱 7.3ms는 미리 끝남), Il2Cpp 구성 3.8 / 1.6 / 1.2 / 1.1ms (행 1216, 노트 객체 6080)` → BGA 준비 310~323ms(비동기) → 2판 플레이·결과까지 정상, 미리듣기 소리·반복 정상(사용자 확인 "잘된다"). 미리듣기 영상 두 번째부터 준비 82~84ms. `[PreviewBGA] 이미 준비된 프리뷰 영상 재사용`은 이번 실기에서 한 번도 뜨지 않음(게임이 곡을 떠날 때 VideoPlayer를 Stop하는 것으로 **추정**) → 실효 없는 경로일 수 있음
- **확인 (2026-11-25 10:47 실기 부팅, v0.3.11)**: 빌드 경고 0/오류 0(Release `-warnaserror`, 스켈레톤 포함) → 독립 사본 부팅 `[Build] … 1.6.0, 파일 지문 일치` → `[Patch] 65/65` → `사전 JIT 점검 통과 — 메서드 387개 (1265ms)` → `v0.3.11 loaded`. 사용자 요청으로 여기서 종료(타이틀 이후·선곡·플레이는 미실기)
- **미실기 (v0.3.11 변경분)**: ① `[hwa] 파일 캐시 예열 완료` 로그와 첫 커서 진입 시 `[CustomBGM] … 디스크에서 바로 읽음 Nms`가 72ms보다 줄었는지 ② 로딩 커튼·로딩 화면(`BGAPlayerLoader`)·선곡 셀(`SongDataCell`) 자켓이 v0.3.10과 같게 나오는지 ③ 템플릿 곡 로그 `[SongInjector] … (템플릿=…)`가 v0.3.10과 같은 곡인지 ④ 오버레이(판정바·키뷰어)·마라톤 배너 정상 표시
- **확인 (2026-11-25 11:15 실기 부팅, v0.3.14)**: 빌드 경고 0/오류 0(Release `-warnaserror`, 스켈레톤 포함) → 독립 사본 부팅 `[Build] … 1.6.0, 파일 지문 일치` → `[Config] config.txt에 없던 새 설정 항목 1개를 파일 끝에 기본값으로 추가: UnlockAllDlc`(사용자 config.txt 끝에 주석+`UnlockAllDlc=0` 추가 확인) → `[hwa] 스캔 완료 … 1개` → `[Patch] 65/65` → `사전 JIT 점검 통과 — 메서드 407개 (1693ms)` → `v0.3.14 loaded` → `CheckTicket` → `DLCEntrys` 보강 → `CheckAllDLCStatus … DLC 없음으로 처리 (UnlockAllDlc=0)`(v0.3.13 미실기 ①도 이것으로 확인) → `파일 캐시 예열 완료 — 4개 11486 KB, 144ms`. 모드 경고·오류 0. 부팅 확인 후 게임을 종료했고 타이틀 이후·선곡·플레이는 미실기
- **확인 (2026-11-26 16:17 실기 부팅, v0.3.15 — 시험 곡 폴더)**: MelonPreferences `CustomRootFolder`를 임시 폴더로 바꾸고 `song_ids.txt`·`MelonPreferences.cfg`를 백업한 뒤 부팅, 확인 후 둘 다 복구(사용자 곡 번호 990001 그대로). 임시 폴더 `MyAlbum/cover.png` + `MyAlbum/SongA`·`SongB` → `[hwa] 990002 [MyAlbum] 'Header At End Test' by TailArtist (BPM 150)`·`990003 [MyAlbum] 'Album Song B'`, `목록 주입 곡 2개` — **v0.3.14 앨범 판정 실증**(스캔 단계, 선곡 화면 표시는 미확인), SongA는 35KB 데이터 뒤에 헤더를 둔 BMS로 **v0.3.15 뒤쪽 헤더 읽기 실증**. `[Patch] 65/65` → `사전 JIT 점검 통과 — 메서드 411개 (1419ms)`(`Unity.InputSystem` 참조 포함) → `v0.3.15 loaded` → `CheckTicket`·`DLCEntrys`·`CheckAllDLCStatus (UnlockAllDlc=0)` 정상. 마라톤 키·노트 비주얼·선곡 이후는 미실기
- **미실기 (v0.3.15 변경분)**: ① 마라톤 결과창 Enter/Esc(InputSystem 경로, `[Marathon] … 전환` 경고가 없어야 함) ② 서든/히든/페이드·`CustomNotes=1` 노트 표시가 v0.3.14와 같은지
- **미실기 (v0.3.14 변경분)**: ① ~~앨범 폴더 하위 곡 인식~~(v0.3.15 시험 폴더 부팅으로 스캔 단계 확인) ② 선곡 리스트 자켓·키뷰어 색 변화가 v0.3.13과 같은지(Unity 비교 → 관리 비교 전환)
- **미실기 (v0.3.13 변경분, 빌드 경고 0/오류 0 + BMS 오프라인 회귀 비교만 확인)**: ① 부팅 `[OfflineStub] SteamManager.CheckAllDLCStatus 가로챔: DLC 없음으로 처리 (UnlockAllDlc=0)` ② `UnlockAllDlc=0`에서 DLC 곡이 잠긴 채로 선곡·공식 곡 플레이가 정상인지 ③ `UnlockAllDlc=1`로 바꿔 재시작하면 예전(v0.3.12)처럼 DLC 곡이 열리는지
- **미실기 (v0.3.12 변경분, 빌드 경고 0/오류 0만 확인)**: ① 부팅 `[CustomJacket] 자켓 N개 백그라운드 디코딩 시작` → 선곡 리스트에서 `자켓 로드 성공 … 미리 디코딩됨, 업로드 Nms` ② 곡 시작 때 로딩 썸네일 `… 미리 디코딩됨` ③ 자켓·로딩 커튼 색·방향(위아래 뒤집힘 없음)이 v0.3.11과 같은지(가장 중요 — Unity 원시 텍스처 행 순서 가정)
- **확인 (2026-12-06 10:04~10:05 실기 부팅, v0.3.35)**: 독립 사본 `OfflineMode=1` 부팅 → `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`(v0.3.26 "대상 0개 = 실패" 규칙에서도 오탐 0), `사전 JIT 점검 통과 — 메서드 439개`, `PIURiseCustom v0.3.35 loaded | … Patches=66 (실패 0)`, `[Config]` 해석 불가 경고 없음, `[hwa] 파일 캐시 예열 완료`, `SteamManager.CheckTicket 가로챔`까지 확인. 선곡·플레이는 이번 부팅에서 하지 않음
- **확인 (2026-12-09 09:33~09:34 실기 부팅, v0.3.39)**: 같은 사본 `OfflineMode=1` → `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`, `사전 JIT 점검 통과 — 메서드 441개`, `PIURiseCustom v0.3.39 loaded | … Patches=66 (실패 0)`, `SteamManager.CheckTicket 가로챔`. v0.3.39 `JUDGE` 열거형 점검은 경고 없이 통과(1.6.0 interop 이름 일치 확인). `[Il2CppInterop] Class::Init signatures have been exhausted` 경고는 2026-11-22 첫 실행(모드 0개, `logs/melonloader_run1_generate.log`)부터 매번 나오던 Il2CppInterop 내부 메시지로 새 증상 아님. 선곡·플레이는 하지 않음
- **확인 (2026-12-10 11:02~11:04 실기 부팅 2회, v0.3.48 → v0.3.49)**: 같은 사본 `OfflineMode=1` → `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`, `사전 JIT 점검 통과 — 메서드 450개`, `PIURiseCustom v0.3.49 loaded | … Patches=66 (실패 0)`, `SteamManager.CheckTicket 가로챔`, `[hwa] 파일 캐시 예열 완료`, `[Config]` 해석 불가 경고 없음. v0.3.42 `NetCommand` 순서 점검은 경고 없이 통과(1.6.0 interop 42개 이름 일치). v0.3.48 부팅에서 `JUDGE … 값 12개가 끝에 추가됐습니다` 오탐 정보 줄을 발견해 v0.3.49에서 고쳤고 재부팅에서 사라짐 확인. v0.3.48 DLL 파일 버전 `0.3.48.0` / v0.3.49 `0.3.49.0`. 선곡·플레이는 하지 않음
- **미실기 (v0.3.41~v0.3.50 중 플레이가 필요한 것)**: `JudgmentBarSide` 오타 시 직전 값 유지(v0.3.44), 앨범 안 `override`·공식 곡 ID 폴더가 덮어쓰기 슬롯으로 잡히지 않음(v0.3.47), 무손실·산술 부호화 JPEG 로딩 썸네일 선택(v0.3.45, 오프라인 헤더 대조만 함), 통신 관문 예외 fail-closed(v0.3.43, 정상 경로만 부팅 확인 — 예외 경로는 재현 수단 없음)
- **미실기 (v0.3.20~v0.3.50 변경분)**: Release `-warnaserror` 빌드(양 프로젝트)와 오프라인 BMS 회귀 58건(`v0.3.22`), 오프라인 PNG 픽셀 185건+폴백 5건(`v0.3.23`)은 검증 완료. 실기에서는 `BlockSave=0` 세이브 차단/가드, `IngameSongInfoUI` 제목 크기 보존, `CoShowNoMiss` Expression 유예, `CustomMediaPatches` 프리뷰 전환, `InGameOverlayUI` 진단선을 확인할 것, 그리고 v0.3.26~v0.3.35분: `[Config] 해석할 수 없는 값` 경고(일부러 `AutoPlay=O` 입력), BMS STOP/2P 채널 경고, `CustomNotes/` PNG 추가 후 다음 곡 재로딩, 로딩 커튼 제목 마퀴 비활성(여러 곡 연속), CUSTOM 탭·자켓·결과창, `OfflineMode=0` 커스텀 곡 `[OnlineGuard]` 보류
- **알려진 한계 (v0.3.4~v0.3.5 감사)**: ① ~~커스텀 곡 자켓 PNG를 메인 스레드에서 동기 디코딩~~ → v0.3.12에서 PNG는 백그라운드 디코딩(JPEG·인터레이스 PNG·예산 초과분은 여전히 메인 스레드 `LoadImage`) ② 프리뷰에 별도 파일이 없으면 본곡 전체를 쓴다 — v0.3.10부터 스트림으로 열어 디코딩 비용은 사라졌지만, 선곡 화면에서 **처음** 커서를 올렸을 때는 미리듣기 로드(`PreparePreviewVideoAndAudio`)가 미리 읽기 시작 지점(`EyeCatchUI.UpdateSong` Postfix)보다 먼저 와서 파일을 메인 스레드에서 읽는다(실기 6.6MB 72ms, 이후 캐시·최근 2곡·64MB 이하). v0.3.11에서 부팅 파일 캐시 예열로 디스크 대기를 없애려 했으나 메인 스레드 읽기·Il2Cpp 복사 자체는 남는다(효과 실기 미측정) ③ 곡 폴더의 차트는 첫 파일 하나만 쓰므로 난이도별 차트를 나눌 수 없고, 더블(10키) BMS는 지원하지 않으며 `GAMESTART`가 템플릿을 Single로 통과시킨다(더블 선택 시 동작 미확인) ④ `AllPerfect`·클리어 연출 유예·일시정지 허용은 공식 곡에도 적용된다
- **잠재 위험 (코드 감사, v0.3.2에서 방어 추가했으나 실측 전)**:
  - 노트 풀링: `Parent`/`Split` 검증으로 재사용을 감지해 기준 위치를 다시 잡는다. 단 게임이 재사용 시 `localPosition.x`를 초기화하지 않으면 재캡처 값에 이전 흔들림이 섞일 수 있다
  - `MaxScore`: 결과 화면 외의 점수 표시(인게임 HUD 등)가 있으면 여전히 1,000,000 기준으로 보일 수 있다. 로그의 `[미처리 경로]` 줄이나 화면을 보고 해당 경로에 훅을 추가할 것

※ 디컴파일 코드·덤프·추출 리소스는 개인 PC 전용이며 공유하지 않는다.
