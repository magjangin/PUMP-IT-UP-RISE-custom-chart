# Changelog

## [0.8.20] - 2027-01-02

플레이 동작은 그대로 유지하며, 10회차 풀코스(리팩토링·리소스 누수 방지·할당 최적화·방어 가드·단위 테스트 보강)를 반영했습니다.

### 수정·리소스 안전
- **고아 `Texture2D` 누수 방지 (`Util.cs`, `NoteVisualPatches.cs`, `CustomChannelPatches.cs`, `InGameOverlayUI.cs`):** 자체 생성한 스프라이트와 백킹 텍스처를 함께 해제하는 `Util.DestroySpriteAndTexture` 공용 헬퍼를 도입해 `CUSTOM` 채널 라벨·오버레이 마스크·커스텀 노트 스킨 재생성 경로에 통합 적용했습니다.
- **`SongIdRegistry` 경로 구분자 정규화 일관성 (`CustomPack.cs`):** `NormalizeKey` 헬퍼를 도입해 `RelativeKey`뿐 아니라 `Load`·`GetOrAssign`에서도 `\`→`/` 정규화를 수행해 구형/수동 편집 `song_ids.txt`와의 중복 ID 부여를 방지했습니다.
- **방어 가드·종료 정리 (`SaveCustomConfig.cs`, `Mod.cs`, `CustomPackManager.cs`, `SmokeTest.cs`):** `AppendMissingKeys` 빈 경로 가드, `Mod.OnApplicationQuit`의 `HookFault.Sink` 해제 및 `LegacyNetCommandNameCount` 상수화, `WarmFiles` 파일 증가 시 예열 예산 상한 탈출 가드, `SmokeTest.TrackFrame`의 음악 재생 시각 예외 격리(`SafeMusicTime`)를 추가했습니다.

### 리팩토링·성능
- **`Util.Text.cs`:** `NormalizeHeaderBlanks`를 `stackalloc`/`ArrayPool<char>` 기반 `ReplaceHeaderBlanks` 단일 할당 경로로 전환해 중간 `string[]`·`Split`·`Join` 할당을 제거했습니다.
- **`SaveCustomConfig.cs`:** `ApplyVisualSettings`를 `ApplySwayAndChaosSettings`·`ApplyCoverAndFadeSettings`로 분리했습니다.
- **`NoteVisualPatches.cs`:** `ResetStageCaches`, `HasDeadLaneSprite`, `LateUpdateHooks.UnpatchTargets`/`UnpatchOne` 헬퍼로 캐시 초기화·죽은 스프라이트 판별·`Unpatch` 중복을 정리했습니다.
- **`CustomChartParsers.cs`:** `RemoveFromCacheLocked` 헬퍼로 캐시 제거 3곳의 중복을 통합했습니다.
- **`CustomMarathonPatches.cs`:** `OnCustomSongStarted`·`ResultUI_OnShow`·`ResultUI_OnHide`의 세션 초기화 중복을 `ClearMarathonSession`으로 통합했습니다.

### 테스트
- `tests/PIURiseCustom.Tests` 단위 테스트 21건 추가(`252` → `273`건): `TextNormalizer`(null/결합 부호/가나 탁점·반탁점/전각 마이너스·쉼표 소수점), `NoteCoverMath`(비활성·길이 0·페이드 인/아웃 동시 held), `HookFault`(10,000번째 로그), `NormalizeHeaderBlanks`(300자 풀 버퍼·혼합 공백·null), `ChartModel`(UCS 타이밍 헤더·행 너비 경고, 3자리 `#WAV` 환경의 채널 `03` 2자리 해석, `#BPM 0` 폴백), `HudMotion`(시계 역행 안전성).

### 확인
- 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시).
- `dotnet build mod\PIURiseCustom\PIURiseCustom.csproj -c Release -p:Deploy=false -warnaserror` 경고 0 / 오류 0.
- `dotnet build mod\PIURiseSkeleton\PIURiseSkeleton.csproj -c Release -warnaserror` 경고 0 / 오류 0.
- `dotnet test tests\PIURiseCustom.Tests\PIURiseCustom.Tests.csproj -c Release` 273/273 통과.

## [0.8.19] - 2027-01-02

플레이 동작은 그대로 유지하며, 10회차 풀코스 감사·리팩토링·업데이트 내성·최적화·경계 테스트 보강을 반영했습니다.

### 수정
- **곡 목록 스캔의 BMS 전각/NBSP 공백 처리 통일 (`Util.Text.cs`, `ChartModel.BmsHeader.cs`, `CustomPackManager.Metadata.cs`):** v0.8.18에서 채보 파서만 고쳤던 탭·전각 공백(`　`)·줄바꿈 없는 공백(`U+00A0`) 정규화를 `Util.NormalizeHeaderBlanks`로 통합해 선곡 목록 헤더 스캔에서도 `#TITLE`·`#ARTIST`·`#BPM`·`#PLAYLEVEL`이 동일하게 읽히도록 수정했습니다.
- **오디오 캐시 메타데이터 오염 방지·프리페치 슬롯 보호 (`CustomMediaPatches.cs`):** 재읽기 도중 파일 크기가 바뀐 경우 이전 크기·시각 메타데이터로 캐시하지 않도록 막고, `PrefetchAudio`에서 `Task.Run` 성공 뒤에만 2칸 MRU 슬롯에 등록합니다.
- **방어 가드 보강 (`SaveCustomConfig.Colors.cs`, `CustomPackManager.Metadata.cs`, `SongTableInjectorPatches.JacketCache.cs`):** `TryParseHexColor` 빈 문자열 가드, `TryReadJpegFrameSize` precision 바이트 EOF 선검사, `info.txt` `//` 주석 줄 건너뛰기, `TryLoadPrefetchedTexture` 업로드 시간 음수 클램프를 추가했습니다.

### 리팩토링·성능
- **`SafePatcher.cs`:** `KnownVerifiedBuilds` 배열로 빌드 지문 비교·표시 중복을 통합하고, `TryReadSteamBuildId`에 `appmanifest_2756930.acf` 4MB 상한을 추가했으며, `DescribeRoot`가 `ReflectionTypeLoadException.LoaderExceptions` 안쪽 예외까지 다단 추적하도록 보강했습니다.
- **`CustomMediaPatches.Video.cs`:** `HasBgaFile` 공용 헬퍼로 3곳의 중복 BGA 파일 존재 판정을 통합했습니다.
- **`CustomPackManager.cs`·`CustomPack.cs`:** `GetFilesSorted`/`GetDirectoriesSorted`를 `GetEntriesSorted`로 통합하고, `SongIdRegistry.RelativeKey`가 구분자를 `\`→`/`로 명시 정규화하도록 개선했습니다.
- **`SaveCustomConfig.Colors.cs`·`PngDecoder.cs`:** `TryParseRgbColor`를 `stackalloc float[4]` 및 `TextNormalizer.ToHalfWidth`로 전환해 힙 할당을 없애고 전각 숫자를 허용했습니다. `PngDecoder`는 청크 4CC를 상수화하고 `UnfilterPaeth`의 `p-a`/`p-b` 계산을 대수적으로 단순화했습니다.

### 테스트
- `tests/PIURiseCustom.Tests` 단위 테스트 30건 추가(`222` → `252`건): `NormalizeHeaderBlanks`, `TryReadLevel`, `TryParseSwitch`, UTF-8 NFD 한글 합성, PNG 16-bit RGBA/1·4-bit 회색조/표준 `gAMA`/잘못된 `PLTE`/알 수 없는 필터/`IHDR` 이전 `IDAT`/첫 행 Paeth, BMS 전각/NBSP 헤더, `ParseUcs` 빈 파일, `CreateEmpty` 클램프, `SmokeVerdict` 미주입/노트 0건.
- `HookFaultTests.cs`의 빈 `catch` 검사 정규식에 2초 타임아웃을 명시했습니다.

### 확인
- 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시).
- `dotnet build mod\PIURiseCustom\PIURiseCustom.csproj -c Release -p:Deploy=false -warnaserror` 경고 0 / 오류 0.
- `dotnet build mod\PIURiseSkeleton\PIURiseSkeleton.csproj -c Release -warnaserror` 경고 0 / 오류 0.
- `dotnet test tests\PIURiseCustom.Tests\PIURiseCustom.Tests.csproj -c Release` 252/252 통과.

## [0.8.18] - 2027-01-02

### 수정
- BMS 머리줄의 이름과 값 사이가 전각 공백(　)이나 줄바꿈 없는 공백이면 그 줄을 못 읽던 것을 고쳤습니다.

### 확인
- 이 버전으로 Steam판(1.7.0)과 1.6.0 사본을 각각 켜서 확인했습니다. 커스텀 곡(노트 343개)을 두 번 이어서 자동으로 연주했고, 확인한 구간에서 늦은 판정과 놓친 노트가 없으며 영상·결과창·다시 하기·선곡 복귀가 정상입니다. 단위 시험 222개 통과. 손으로 직접 친 판정은 확인하지 않았습니다.

## [0.8.17] - 2027-01-02

플레이 동작은 그대로이며, 4회차 풀코스 감사(예외·누수·문서 정합성) 결과를 반영했습니다.

### 수정
- 자켓 이미지를 Unity 기본 방식으로 읽다 예외가 나면 생성한 `Texture2D`가 해제되지 않던 누수를 막았습니다(`SongTableInjectorPatches.JacketCache.LoadTextureWithUnity`).
- `Sprite.Create`가 null을 반환할 때 `hideFlags` 대입으로 예외가 나던 경로를 `CustomChannelPatches`·`NoteVisualPatches`에서도 미리 걸러 텍스처를 정리합니다.
- `CoShowNoMiss` 코루틴의 리플렉션 폴백 `WriteCurrent`에서도 프로퍼티 쓰기 가능 여부(`CanWrite`)를 확인하도록 보강했습니다.

### 테스트·문서
- `HookFaultTests`의 빈 `catch` 재발 방지 검사를 4개 → 8개 훅 파일(`SongTableInjectorPatches.cs`·`CustomChannelPatches.cs`·`CustomMediaPatches.Video.cs`·`OfflineStubPatches.Hooks.cs` 추가)로 넓혔습니다.
- `AGENTS.md`(단위 테스트 214 → 219건)·`verification-history.md` 헤더·`docs/hooks.md`(`InGameUI.callMenu` `Prefix+Finalizer`)·다국어 README를 `v0.8.17` 기준으로 맞췄습니다.

### 확인
- 단위 테스트 219/219 통과, `PIURiseCustom`·`PIURiseSkeleton` Release `-warnaserror` 경고 0 / 오류 0. 게임 실행·인게임 검증은 이번 작업에서 생략.

## [0.8.16] - 2027-01-02

### 수정
- 설정에서 색을 `255,64,0,0.9`처럼 적으면 거의 투명하게 나오던 것을 고쳤습니다. 네 번째 값(불투명도)은 0~1로 적어도 되고 0~255로 적어도 됩니다.

### 리팩토링
- 무인 점검(`SmokeTest`)을 단계별로, 오프라인 응답·채보 읽기·설정 읽기(`SaveCustomConfig`)를 역할별 파일과 작은 함수로 나눴습니다.

### 확인
- 시험 219개 통과.

## [0.8.15] - 2027-01-01

곡 정보 파일을 더 너그럽게 읽습니다. 플레이 동작은 그대로입니다.

### 개선
- 같은 곡 폴더를 다른 커스텀 차트 모드와 함께 쓸 수 있게, `info.txt`의 이름표를 일곱 모드가 같은 목록으로 읽습니다. `name`·`composer`·`작곡`·`곡 제목`과 중국어·일본어 이름표를 새로 받습니다.

### 리팩토링
- 곡 정보 이름표와 설정의 색 이름을 긴 조건문 대신 표에서 찾습니다. 이름을 더할 때 한 줄만 넣으면 됩니다.
- JPEG 크기 읽기, 자켓 읽기(`JacketCache`), 게임 지문 만들기(`SafePatcher.BuildFingerprint`)를 작은 함수로 나눴습니다.

### 확인
- 시험 219개 통과. 코드를 올릴 때마다 GitHub Actions가 같은 시험을 돌립니다.

## [0.8.14] - 2027-01-01

플레이 동작은 그대로이고, 문제가 생겼을 때 원인을 찾기 쉬워졌습니다.

### 개선
- 게임 함수에 붙인 훅 30여 곳이 오류를 조용히 삼키던 것을 로그에 남기게 했습니다(`HookFault`). 같은 훅에서 반복되면 1·100·10,000번째만 적어 로그가 넘치지 않습니다. 전에는 게임 업데이트로 훅이 망가져도 아무 흔적이 없었습니다.

### 리팩토링
- 채보 본문 읽기를 `BmsBody`로, 구간 나누기(`BuildSegments`)를 `CollectMarks`·`ConsumeMarksAt`으로, 판정 막대(`RecordJudgment`)를 `RefreshJudgeWindows`·`TickColor`·`ShowTick`으로, 기준 곡 고르기를 `ScoreTemplate`으로 나눴습니다.

### 확인
- 무작위 채보 6,000개를 이전 버전과 견줘 결과가 같습니다. 시험 219개 통과(빈 `catch`가 다시 생기면 잡는 시험 포함 4개 추가).

## [0.8.13] - 2026-12-31

### 수정
- 플레이 중 배경 영상의 반복 여부를 모드가 끄지 않고 게임 설정 그대로 둡니다(0.8.11에서 코드를 정리하며 `isLooping = false`를 강제하게 된 것을 되돌림). 곡 선택 미리보기 영상만 계속 반복합니다.

### 자동 점검
- 점검 결과에 가장 길게 끊긴 프레임과 첫 BAD/MISS가 난 프레임의 길이·음악 위치를 함께 남깁니다. 드물게 첫 회에만 자동 연주가 한 개를 놓치는 원인이 모드인지 PC가 멈춘 탓인지 가리기 위한 기록이고, 합격 기준은 그대로입니다.
- **게임에서 확인(2026-12-31):** Steam판 두 번, 1.6.0 사본 한 번 `tools\smoke.ps1` PASS(노트 343개, 훅 66개, 결과창·다시 하기·선곡 복귀, 가장 긴 프레임 15~77ms).

### 리팩토링
- 채보 변환 `ParseBms`에서 마디 시작 박 계산·노트 정렬·행 수 상한을 따로 나누고, 채보 캐시의 실패 정리를 한 함수로 합쳤습니다. 이전 버전과 1,539개를 견줘 결과가 같습니다.
- `BmsControlFlow.cs`의 100줄 넘는 분기 처리 함수를 `BranchState` 클래스로 나눴습니다. `#RANDOM`·`#IF`·`#SWITCH`를 읽는 결과는 그대로입니다(이전 버전과 제어 구문 6,000개, 실제·무작위 채보 1,500여 개를 견줘 차이 0). 여덟 모드가 namespace만 다른 같은 파일을 씁니다.

## [0.8.12] - 2026-12-31

플레이 동작은 그대로 유지하며, 3차 10회차 풀코스 감사·리팩토링·업데이트 내성·최적화·경계 테스트 확충을 반영한 변경입니다.

### 리팩토링
- **긴 메서드 분리:** `SaveCustomConfig.cs`(`LoadMergedConfigMap`·`ApplyCoreSettings`·`ApplyPlaySettings`·`ApplyJudgmentBarSettings`·`ApplyKeyViewerSettings`·`ApplyMarathonAndDiagnosticSettings`), `InGameOverlayUI.cs`(`CreateJudgmentBarRoot`·`CreateJudgmentBarBands`·`CreateJudgmentBarIndicators`), `CustomPackManager.Metadata.cs`(`CollectNonPreviewMainAudio`·`FindByPreferredSubstring`·`PickLargestMainAudio`·`ScanUcsHeaderLine`·`ScanBmsHeaderLine`), `SongTableInjectorPatches.JacketCache.cs`(`TryGetCachedJacket`·`TryLoadPrefetchedTexture`·`LoadTextureWithUnity`·`CreateCachedSprite`).
- **중복 헬퍼 통합:** `Util.Text.cs`(`IsUtf8Bom` 공용화 및 `SaveCustomConfig.cs` 재사용), `SaveCustomConfig.cs`(`TryParseHexByte`), `CustomMediaPatches.Video.cs`(`ConfigureVideoUrl`·`AttachVideoHandlers`).

### 감사·안정성
- **예외 격리·Unity 생존 가드:** `InGameOverlayUI.cs` `CreateSpriteFromPixels`에서 `Sprite.Create` null 반환 시 텍스처 누수 방지, `SongTableInjectorPatches.JacketCache.cs` `Util.DestroySafe` 통일, `SongTableInjectorPatches.UIPatches.cs` `pd.Song` null 가드, `CustomMarathonPatches.cs` `DoReplay()` 직전 `_activeResultUI == null` 생존 확인.
- **업데이트 내성:** `GameplayOptionPatches.cs` `CoShowNoMiss` `TargetMethod` 진단 로그 보강 및 `ReadState` 변환 안전화, `SafePatcher.cs` `DescribeRoot`의 `ReflectionTypeLoadException.LoaderExceptions` 첫 예외 추출, `NoteVisualPatches.cs` `LateUpdate` 인자 없는 오버로드 우선 해석.

### 성능·할당 최적화
- `CustomPackManager.Metadata.cs` `ScanHeaderLines`에서 탭이 없는 대다수 헤더 줄을 `ReadOnlySpan<char>`로 직접 비교해 문자열 할당을 제거하고, `SaveCustomConfig.cs` `TryParseNamedColor`의 `ToLowerInvariant()` 할당을 `OrdinalIgnoreCase` 비교로 대체했습니다.

### 파일 I/O·경계 안전성
- `SaveCustomConfig.cs` `FormatMissingSettingsBlock`에서 단독 `\r` 줄바꿈을 보존하도록 보강하고, `CustomPackManager.cs` `WarmFiles` 예산 비교 및 `CustomPackManager.Metadata.cs` `TryReadJpegDimensions` 세그먼트 경계 계산의 오버플로를 방지했습니다.

### 테스트
- `tests/PIURiseCustom.Tests` 단위 테스트 13건 추가(`201` → `214`건): `IsUtf8Bom` 엄격 분류, `ReadFirstLinesSmart` 단독 CR 경계 절단, `ReadAllBytesShared` 공유 잠금 읽기, `ToFileUri` Windows/UNC/Linux/`%41` 경로 처리.

### 검증
- `dotnet build mod\PIURiseCustom\PIURiseCustom.csproj -c Release -p:Deploy=false -warnaserror` 경고 0 / 오류 0.
- `dotnet build mod\PIURiseSkeleton\PIURiseSkeleton.csproj -c Release -warnaserror` 경고 0 / 오류 0.
- `dotnet test tests\PIURiseCustom.Tests -c Release` 214/214 통과.

## [0.8.11] - 2026-12-31

플레이 동작은 그대로 유지하며, 2차 10회차 풀코스 감사·리팩토링·업데이트 내성·최적화·단위 테스트 확충을 반영한 변경입니다.

### 리팩토링
- **긴 메서드 분리:** `GameplayOptionPatches.cs`(`EvaluateSaveBlockReason`·`TryGetRemainingBgmWindow`·`BindStateMembers`·`ReadState`·`WriteCurrent`), `SafePatcher.cs`(`PatchFailureStats`·`CollectPatchTypes`·`ApplySinglePatch`·`LogPatchSummary`·`PrecompileAllHelpers`·`LogHelperSummary`), `CustomPackManager.cs`(`TryAddPack`·`ScanTopLevelFolder`), `SongTableInjectorPatches.UIPatches.cs`(`ApplyLoadingCurtain`·`ConfigureTitleText`·`DisableTitleMarqueeBehaviours`), `CustomMediaPatches.cs`(`LoadAudioIntoPlayer`).
- **중복 헬퍼·매직 상수 정리:** `CustomChannelPatches.cs`(`RenderCustomWordPixels`·`ApplyChannelLabelSprite`, 그림자 알고리즘 무변경), `NoteVisualPatches.cs`(`DestroyCustomLaneSprites`, 레인 배열 길이 기준 통일, `Util.DestroySafe`).

### 감사·안정성
- **누수·예외·시계 가드:** `CustomMediaPatches.Video.cs`에서 `VideoPlayer` 이벤트 등록 직전에 `Player`/`Error`/`Prepared` 슬롯을 기록해 `add_prepareCompleted` 실패 시에도 델리게이트가 남지 않게 수정하고, `CustomMediaPatches.cs`에서 소비된 프리페치 `Task` 참조를 `finally`로 정리했습니다. `GameplayOptionPatches.cs` AutoPlay 효과음의 비유한·역행 시계 가드, `Mod.cs` 크래시 로거 등록 실패 시 콜백 정리, `SmokeTest.cs` 곡 종료 전환 null 가드, `InGameOverlayUI.cs` `Util.DestroySafe` 통일을 반영했습니다.
- **업데이트 내성·호환성 보고:** `GameplayOptionPatches.cs` `CoShowNoMiss` 상태 필드의 `<>1__state`/`<>2__current` 폴백 및 누락 경고를 추가하고, `SafePatcher.cs`에 `BuildFingerprintMatched` 및 0개 패치 오류 로그를, `Mod.cs` `VerifyEnumLayout`에 null 방어를 보강했습니다.

### 성능·할당 최적화
- `ChartModel.cs`와 `CustomPackManager.Metadata.cs`의 확장자 판별을 무할당 `ReadOnlySpan<char>` 비교로 전환하고, 대형 BMS 헤더 재스캔 시 데이터 줄(`#MMMCC:`)의 문자열 할당을 생략했습니다.
- `InGameOverlayUI.cs` 판정 틱·평균 표시의 `Color` 생성자 호출을 필드 초기화자로 줄이고 `JudgmentBarSide` 비교를 무할당 `OrdinalIgnoreCase`로 변경했으며, `CustomChartParsers.cs` `BuildStep`의 빈 리스트 임시 할당을 제거했습니다.

### 플랫폼·인코딩·경계 감사
- `Util.Text.cs`에 `IsUtf32LeBom`·`IsUtf32BeBom`·`IsUtf32Bom`·`IsUtf16Bom`·`IsMultiByteBom` 순수 헬퍼를 공용화하고 `SaveCustomConfig.AppendMissingKeys`에 재사용 및 `fs.Flush(flushToDisk: true)`를 추가했습니다.
- `CustomPackManager.cs` `GetDirectoriesSorted`에서 macOS 부속 폴더(`._*`)를 제외하고, `CustomPackManager.Metadata.cs` `BuildPack`에서 `AlbumName`의 NFD 한글 자모 분리를 복원했습니다.

### 테스트
- `tests/PIURiseCustom.Tests` 단위 테스트 20건 추가(`181` → `201`건): 멀티바이트 BOM 분류·상호 배타성, `IsMacSidecarFile` 빈/null/폴더 경로, `ReadFirstLinesSmart` UTF-16 LE/BE 2바이트 경계 정렬·비양수 한도, 중복 키 및 `#RRGGBBAA` 보존, 대문자 확장자(`.UCS`/`.BMS`/`.BME`/`.BML`).

### 검증
- `dotnet build mod\PIURiseCustom\PIURiseCustom.csproj -c Release -p:Deploy=false -warnaserror` 경고 0 / 오류 0.
- `dotnet build mod\PIURiseSkeleton\PIURiseSkeleton.csproj -c Release -warnaserror` 경고 0 / 오류 0.
- `dotnet test tests\PIURiseCustom.Tests -c Release` 201/201 통과.

## [0.8.10] - 2026-12-31

플레이 동작은 그대로 유지하며, 10회차 풀코스 감사·리팩토링·단위 테스트 확충을 반영한 버전입니다.

### 리팩토링
- **파서·차트·설정 긴 메서드 분리:** `SaveCustomConfig.cs`(`CollectMissingTemplateLines`·`FormatMissingSettingsBlock`·`ApplyConfigMap`·`ApplyVisualSettings`·`SyncModConfig`·`TryParseNamedColor`·`TryParseHexColor`·`TryParseRgbColor`), `CustomPackManager.Metadata.cs`(`TryReadPngDimensions`·`TryReadJpegDimensions`·`ApplyInfoEntry`), `CustomChartParsers.cs`(`BuildBlock`·`BuildRow`), `ChartModel.cs`(`ApplyUcsHeader`).
- **에셋·미디어·오버레이·패치 긴 메서드 분리:** `InGameOverlayUI.cs`(`BuildJudgmentBar`·`BuildKeyViewer`·`BuildLaneCoverDebug`), `InGameOverlayUI.Update.cs`(`UpdateJudgeTicks`·`UpdateKeyViewer`·`UpdateLaneCoverDebug`·`UpdateDebugLine`), `NoteVisualPatches.Visuals.cs`(`ResolveJudgeWorldY`·`ApplyNoteSway`·`ApplyNoteSpeedChaos`·`ApplyNoteCoverAndFade`), `SongTableInjectorPatches.cs`(`PickTemplateSong`·`BuildCustomSong`·`BuildLevelList`), `CustomMarathonPatches.cs`(`EnsureBannerCanvas`·`RefreshBannerText`), `CustomMediaPatches.Video.cs`(`ReusePreparedPreview`·`StartPreviewPrepare`).
- **중복 코드 제거:** `Util.cs`에 `IsSpriteAlive`·`DestroySafe`를 공용화하고 `InGameOverlayUI.cs`·`CustomChannelPatches.cs`·`NoteVisualPatches.cs`·`CustomMarathonPatches.cs`에서 재사용했습니다. `CustomPackManager.Metadata.cs`는 `PngDecoder.IsPng`를, `SongTableInjectorPatches.UIPatches.cs`는 `ApplyJacketForSong`을, `CustomMarathonPatches.cs`는 `ClearMarathonSession`을 공용화했습니다.

### 감사·안정성
- **예외 격리 및 로그 전달:** `GameplayOptionPatches.cs` AutoPlay 효과음의 `Time.unscaledTime` 조회를 `try` 안으로 이동하고, `NoteVisualPatches.cs` 커스텀 노트 스킨 로드 실패와 `CustomPackManager.Metadata.cs` 차트 헤더 읽기 실패에 경고 로그를 추가했으며, `Mod.cs`의 예열 로그 소비를 격리했습니다.
- **업데이트 내성·생존 가드:** `Mod.OnSceneWasLoaded`에서 `_smokeTickFailed`도 씬마다 초기화하고, `SongTableInjectorPatches.JacketCache.cs` 프리페치 `Task.Run`에 `OnlyOnFaulted` 예외 관찰 처리를 추가했습니다. `Il2CppSystem.Collections.Generic.Dictionary.TryGetValue` 미사용 및 `.Pointer ==/!= IntPtr.Zero` 미사용을 재확인했습니다.
- **정규식·문화권 안전성:** `SafePatcher.cs`의 `buildid` 정규식을 `Compiled | CultureInvariant` 정적 필드로 전환하고, `OfflineStubPatches.cs` 캡처 JSON 타임스탬프·`\uXXXX` 이스케이프와 `CustomPack.cs` 곡 ID `ToString`에 `CultureInfo.InvariantCulture`를 명시했습니다.
- **파일 I/O·원자적 쓰기:** `Util.Text.cs`에 `WriteAllTextAtomic`(고유 `.tmp` + `Flush(true)` + 덮어쓰기)을 추가해 `SaveCustomConfig.cs` 초기 생성과 `SongIdRegistry.SaveIfChanged`에 공용 적용했고, `SaveCustomConfig.AppendMissingKeys`가 UTF-32 BE(`00 00 FE FF`) 파일에 UTF-8 바이트를 덧붙이지 않도록 보호했습니다.

### 테스트
- `tests/PIURiseCustom.Tests` 단위 테스트 6건 추가(`175` → `181`건): UTF-32 BE 헤더 정렬, `WriteAllTextAtomic` 생성·덮어쓰기·임시 파일 정리, 빈 경로 예외, UCS 멀티블록 헤더 상속·경고, UCS Double 10레인, 미지원 확장자 예외.

### 검증
- `dotnet build mod\PIURiseCustom\PIURiseCustom.csproj -c Release -p:Deploy=false -warnaserror` 경고 0 / 오류 0.
- `dotnet build mod\PIURiseSkeleton\PIURiseSkeleton.csproj -c Release` 경고 0 / 오류 0.
- `dotnet test tests\PIURiseCustom.Tests -c Release` 181/181 통과.

## [0.8.9] - 2026-12-30

플레이 동작은 그대로이고, 코드 구조만 정리한 버전입니다.

### 리팩토링
- 288줄짜리 PNG 읽기 함수를 덩어리 읽기·압축 풀기·필터 풀기·색 변환으로 나눴습니다(`PngDecoder.cs`). 색 형식·비트 수·필터를 섞고 일부는 망가뜨린 그림 3,000개에서 고치기 전과 결과가 모두 같습니다.

### 검증
- **게임에서 확인(2026-12-30, MelonLoader 0.7.5):** Steam판과 1.6.0 사본에서 `tools\smoke.ps1` PASS(노트 343개, 훅 66개, 결과창·다시 하기·선곡 복귀).

## [0.8.8] - 2026-12-29

플레이 동작은 그대로이고, 코드 구조만 정리한 버전입니다.

### 리팩토링
- 465줄짜리 채보 변환 함수를 헤더 읽기(`ChartModel.BmsHeader.cs`)·글자판(`ChartModel.BmsGrid.cs`)·변속 블록(`ChartModel.BmsTempo.cs`)으로 나눴습니다. 무작위 채보 3,000개, 일부러 망가뜨린 채보 1,500개, 설치된 실제 채보 29개에서 고치기 전과 결과가 모두 같습니다.

### 검증
- **게임에서 확인(2026-12-29):** Steam판과 1.6.0 사본에서 `tools\smoke.ps1` PASS(노트 343개, 훅 66개, 결과창·다시 하기·선곡 복귀).

## [0.8.7] - 2026-12-28

### 수정
- **`#RANDOM`/`#IF`·`#SWITCH` 분기가 있는 채보에서 모든 분기의 노트가 한꺼번에 들어가 겹치던 문제 (`ChartModel.Bms.cs`):** 분기를 몰라 모든 마디 줄을 읽었습니다. 이제 1번 분기(`#SETRANDOM n`·`#SETSWITCH n`이면 n번)만 읽어 매번 같은 차트가 나옵니다. 분기를 푸는 `BmsControlFlow.cs`는 리듬게임 모드 여덟 곳이 같은 파일을 씁니다.

### 개선
- 곡을 고를 때마다 쓰지 않는 플레이 종류·레벨을 게임에서 읽어 오던 호출 네 곳을 없앴고, 곡 목록 그림을 바꾸는 같은 코드 두 벌을 하나로 합쳤습니다.

### 검증
- 단위 시험 175/175 통과(1건 추가). 무작위로 만든 분기 구조 20만 개를 따로 계산한 답과 맞춰 모두 같았고, 짝이 깨진 입력 30만 개에서 예외가 없었습니다. 설치된 곡에는 분기가 있는 채보가 없어 지금 곡은 달라지지 않습니다.

## [0.8.6] - 2026-12-28

### 수정
- **다른 게임 모드에서 가져온 차트의 롱노트가 단타 두 개로 나오던 문제 (`ChartModel.BmsHelpers.cs`):** 롱노트를 `#WAV` 이름으로 알아보는데 모드마다 받는 이름이 달랐습니다. STARGAZER 차트의 `hold 시작`·`hold 끝`을 이제 이 모드도 읽습니다. 쓰던 `홀드 시작`·`홀드 끝`은 그대로입니다.

### 검증
- 단위 시험 174/174 통과(1건 추가). 무작위 차트 3,900개를 격자 배율·빈 마디·BPM과 마디 길이를 함께 바꾼 변형과 비교했습니다.

## [0.8.5] - 2026-12-27

### 수정
- **맥에서 옮긴 곡 폴더에서 엉뚱한 파일을 고르던 문제 (`CustomPackManager.cs`):** macOS가 USB·네트워크 폴더에 남기는 부속 파일(`._chart.bms`)은 확장자가 진짜와 같고 이름순 맨 앞이라, 진짜 대신 골라져 노트 없는 곡이 됐습니다. 이제 `._`로 시작하는 파일은 무시합니다.
- **맥에서 압축한 곡의 한글이 깨지던 문제 (`TextNormalizer.cs`):** 맥은 한글을 자모로 풀어(`ㅂㅗㅁ`) 저장해, 폴더 이름으로 만든 제목이 깨져 보이고 `제목`·`홀드 시작` 같은 낱말을 알아보지 못했습니다. 읽을 때 한 글자로 합칩니다.
- **설정값의 전각 숫자와 쉼표 소수점 (`SaveCustomConfig.cs`):** 일본어·한글 입력 상태로 적은 `１`·`０．６`과 `0,6`이 다른 커스텀 모드처럼 숫자로 읽힙니다. 전에는 해석할 수 없는 값으로 무시했습니다.

### 검증
- 단위 시험 173/173 통과(23건 추가). 시험 프로젝트도 게임과 같은 Invariant 모드로 돌립니다.

## [0.8.4] - 2026-12-27

### 수정
- **`v0.8.3`이 게임 안에서 `config.txt`를 전혀 읽지 못하던 문제 (`SaveCustomConfig.cs`·`Util.Text.cs`):** 오토·판정바·오프라인 모드 등 모든 설정이 기본값으로만 동작했습니다. 구분자 목록을 그것을 쓰는 정적 필드보다 아래에 적어, 초기화할 때 아직 비어 있는 목록을 읽고 예외로 멈췄습니다. **`v0.8.3`을 쓰고 있다면 이 버전으로 바꿔 주세요.**
- 읽기 코드를 시험이 닿는 `Util.Text.cs`로 옮겼습니다. 전에는 게임에 의존하는 파일에 있어 단위 시험 144개가 모두 통과해도 드러나지 않았습니다.

### 검증
- 단위 시험 150/150 통과(6건 추가), 빌드 경고 0 / 오류 0. 게임에서 자동 점검(커스텀 곡 플레이) 통과.

## [0.8.3] - 2026-12-27

### 수정
- **일본어 채보·곡 정보가 한글로 깨지던 문제 (`Util.Text.cs`):** Shift-JIS 파일을 CP949로 먼저 읽어 보고 오류가 없으면 그대로 썼습니다. 제목 `あ`가 `궇`이 되는 식으로, 일본어 제목 17개 중 10개가 깨졌습니다. 이제 두 인코딩 중 자연스러운 쪽을 고릅니다.
- **`info.txt`의 난이도 `9+`·`Lv.9`·전각 숫자를 버리던 문제:** `3, 6, 9+, 12`가 난이도 세 개짜리 곡이 됐습니다. 전각 콜론(`：`)과 `곡제목`·`標題`·`タイトル`·`アーティスト` 키도 읽습니다.
- **설정 파일의 켜기/끄기 낱말과 구분자를 다른 커스텀 모드와 맞춤 (`SaveCustomConfig.cs`):** 모드마다 받는 낱말이 달라, 한 모드에서 되던 `사용`·`켬`·`启用` 같은 값이 다른 모드에서는 기본값으로 돌아갔습니다. 이제 일곱 모드가 같은 낱말 목록을 쓰고, 전각 `＝`·`：`도 읽습니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests -c Release` 144/144 통과(회귀 테스트 40건 추가), Release `-warnaserror` 경고 0 / 오류 0.

## [0.8.2] - 2026-12-26

### 수정
- **UTF-32 LE/BE BOM 디코딩 순서·절단 경계 수정 (`Util.Text.cs`):** `DecodeSmart`에서 UTF-32 LE BOM(`FF FE 00 00`)과 UTF-32 BE BOM(`00 00 FE FF`)을 UTF-16 BOM 검사보다 먼저 판별하도록 수정해, UTF-32 LE 파일이 UTF-16 LE로 오인돼 깨지던 문제를 해결했습니다. `ReadFirstLinesSmart`도 잘림 시 UTF-32 파일은 4바이트 배수 경계로 정렬합니다(`Utf32BeNoBom` 캐시).
- **BMS 채널 `03`(16진 BPM) 공백 혼입 토큰 차단 (`ChartModel.BmsHelpers.cs`):** `NumberStyles.HexNumber`가 선행/후행 공백을 허용해 `"F 00"` 같은 손상 토큰이 `15` BPM 변속으로 오인되던 문제를 엄격한 2자리 16진수 파서(`TryParseHexByteStrict`)로 수정했습니다.
- **설정 색상 `#RRGGBB[AA]` 공백 혼입 오인 차단 (`SaveCustomConfig.cs`):** `IsAllHex` 선검사로 `"#1 2345"` 같은 오타가 오류 경고 없이 파싱되지 않고 `Invalid` 경고와 직전 값 유지로 처리되게 했습니다.
- **Steam ACF `buildid` 정규식 타임아웃 명시 (`SafePatcher.cs`):** `Regex.Match`에 `TimeSpan.FromSeconds(1)` 타임아웃을 추가했습니다.

### 문서
- `AGENTS.md`·`README.md`·다국어 README(`en`/`ja`/`zh-CN`)·`docs/handover/verification-history.md`를 `v0.8.2`로 동기화했습니다.

### 검증
- 10회차 직교 관점 심층 풀코스 감사 완료(Do-Not-Touch: `HudMotion.cs`, `Util.ToFileUri`, 판정·싱크·`BlockTempo`/`TimingBpm`, 오프라인 보존/`UnlockAllDlc=0` 로직 무변경).
- `dotnet test tests\PIURiseCustom.Tests -c Release` 104/104 통과(신규 회귀 테스트 4건: UTF-32 LE/BE BOM, UTF-32 헤더 4바이트 정렬, BMS 채널 `03` 공백 혼입 거부), `PIURiseCustom`(1.6.0·1.7.0 인터롭 양쪽)·`PIURiseSkeleton` Release `-warnaserror` 경고 0 / 오류 0(`Deploy=false`). 실기 점검은 이번 회차에서 미실시.

## [0.8.1] - 2026-12-26

### 수정
- **BMS 저BPM 극단 `#STOP` 오버플로우 클램프 (`ChartModel.BmsHelpers.cs`·`ChartModel.Bms.cs`·`ChartModel.BmsSegments.cs`):** 공용 `ClampStopMs`를 추출하고, 유한 양수 `#STOP` 값이 저BPM(예: BPM 60, `1e307`)에서 `+Infinity`로 넘칠 때 `0ms`로 버려지지 않고 상한 `999999ms`로 클램프되도록 수정했습니다(단일/구간별 분할 경로 공통).
- **PNG 중복 `PLTE` 청크 거부 (`PngDecoder.cs`):** PNG 규격에 따라 `PLTE` 청크가 두 번 나오면 Unity `ImageConversion.LoadImage` 폴백으로 넘깁니다.
- **Steam ACF `buildid` 정규식 문화권 고정 (`SafePatcher.cs`):** `RegexOptions.CultureInvariant`를 명시했습니다.

### 문서
- 다국어 README(`README.en.md`·`README.ja.md`·`README.zh-CN.md`) 버전 표기(`v0.5.0` → `v0.8.1`) 및 `AGENTS.md`·`README.md`·`docs/handover/verification-history.md`를 동기화했습니다.

### 검증
- 10회차 직교 관점 전수 감사 완료(Do-Not-Touch: `HudMotion.cs`, `Util.ToFileUri`, 판정·싱크·오프라인 보존 로직 무변경).
- `dotnet test tests\PIURiseCustom.Tests` 100/100 통과(신규 1건 + 기존 극단 STOP 테스트 저BPM 케이스 확장), Release `-warnaserror` 빌드 경고 0 / 오류 0(`PIURiseCustom`, `PIURiseSkeleton`).

## [0.8.0] - 2026-12-26

### 추가 · 개선
- **키뷰어 탭 강조 마이크로 인터랙션 (`mod/PIURiseCustom/HudMotion.cs`):** 키를 누른 첫 순간 `TapSteps`(10) 흰빛 강조로 더 선명하게 뜨고 `TapSeconds`(0.05초) 동안 홀드 단계(`KeySteps`=8)로 부드럽게 가라앉습니다. `StepWhileHeld`/`KeyMix` 확장은 5개 리듬게임 모드 공통 규격(네임스페이스 제외 해시 일치)입니다.
- **최근 판정 평균 마커 밀집도 연동 (`mod/PIURiseCustom/HudMotion.cs`, `mod/PIURiseCustom/InGameOverlayUI.cs`):** `OffsetTrend.Tightness`(최근 오차 흔들림 기반 0..1)를 평균 마커(`_trendMark`/`_trendEdge`)의 선명도/불투명도에 은은하게 반영하고 `_trendLastTightness` 캐시로 불필요한 IL2CPP 색 세터 호출을 줄입니다. 판정 틱 위치와 판정 자체는 건드리지 않습니다.
- **스테이지 정리 초기화 (`mod/PIURiseCustom/InGameOverlayUI.cs`):** `OffsetTrend.Reset()`, `SteadyGlow.Reset()`, `KeyGlow.Reset()`을 추가하고 `DestroyCanvas()`에서 명시적으로 비웁니다.

### 수정
- **BMS 예약 슬롯 키 차단 (`mod/PIURiseCustom/ChartModel.BmsHelpers.cs`):** `IsValidBmsSlotKey`가 `00`/`000` 빈 슬롯 키를 거부하도록 보강해 `#WAV000`/`#BPM000`/`#STOP000`가 3자리 토큰 길이 전환을 유발하지 않게 수정했습니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 99/99 통과(신규 테스트 3건 추가: `StepWhileHeld`, `OffsetTrend.Tightness`/`Reset`, `ZeroSlotKeys`).
- `PIURiseCustom`·`PIURiseSkeleton` Release `-warnaserror` 빌드 경고 0 / 오류 0.
- 인게임 실기 실행은 이번 패치에서 수행하지 않았습니다(판정·싱크 공식 및 보호 구역 미변경).

## [0.7.0] - 2026-12-25

### 추가
- **정확한 판정이 이어질 때의 빛:** 가장 높은 판정이 이어질수록 판정바의 0ms 기준선 뒤가 은은하게 밝아집니다. 24개쯤 이어지면 가장 밝고, 빗나간 판정이 나면 바로 줄며, 1.5초 동안 판정이 없으면 서서히 사라집니다. 번쩍이지 않고, 기준선·판정 틱의 위치와 판정 자체는 그대로입니다. 판정바를 끄면 함께 꺼집니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 96/96 통과(1건 추가).
- `dotnet test` 96/96. 무인 게임 점검 `PASS`: Steam판과 1.6.0 사본 두 곳에서 커스텀 곡 두 번씩, 훅 66개 정상. 콤보 19에서 기준선 둘레가 밝아지고 콤보 7과 곡 시작에서는 꺼져 있는 것을 화면의 픽셀 값으로 확인했습니다. PERFECT 구간 색이 이미 하늘색이라 빛은 은은하게 보입니다.

## [0.6.0] - 2026-12-25

### 추가
- **최근 판정 평균 표시:** 판정바 바깥쪽 가장자리의 작은 흰 표시가 최근 판정이 빠른 쪽인지 늦은 쪽인지를 부드럽게 따라갑니다. 판정이 4개 쌓이면 나타나고, 1.5초 동안 판정이 없으면 서서히 사라집니다. 어두운 테두리가 있어 밝은 배경에서도 보입니다. 판정 틱의 위치와 판정 자체는 그대로이고, 판정바를 끄면 함께 꺼집니다.

### BPM 999를 넘는 구간이 있는 채보의 노트 밀림 수정
- 이 게임의 블록은 BPM을 999까지만 받습니다. 그보다 빠른 구간(갑자기 튀는 변속 기믹)이 있으면 그 뒤의 노트가 모두 밀렸습니다(시험 차트에서 최대 1.5초).
- 이제 그런 구간은 BPM을 정수로 나누고 분할을 같은 배수로 늘려 원래 시각에 맞춥니다(예: BPM 2400 → 800에 분할 3배). 분할 상한(128)에 닿으면 구간별 분할로 넘깁니다. 고친 뒤 최대 오차 0.23ms입니다.
- v0.5.1에서 이 부분을 고쳤다고 적었지만 사실은 기준 시각까지 999로 깎아 더 많이 밀리게 했습니다. v0.5.1은 게시하지 않았습니다. BPM 999 이하인 채보는 결과가 그대로입니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 95/95 통과(잘못된 동작을 고정하던 시험 1건을 빼고 5건 추가), 1.6.0·1.7.0 인터롭 양쪽 `-warnaserror` 빌드 경고 0 / 오류 0.
- 시각을 아는 무작위 차트 430곡에서 2ms를 넘는 차이 없음, 실제 채보 44곡은 v0.5.0과 결과가 같음, 망가뜨린 차트 300곡에서 예외·멈춤 없음.
- **게임에서 확인:** `tools/smoke.ps1` 통과(Steam판과 1.6.0 사본, 커스텀 곡 두 번씩 자동 연주). 화면 갈무리로 평균 표시를 확인했습니다. 손으로 친 판정과 BPM 999를 넘는 실제 채보는 게임에서 확인하지 않았습니다.

## [0.5.1] - 2026-12-24 (게시하지 않음)

### 10회차 풀코스 감사 — BMS 극단값·지시어 파싱 방어 강화
- **`ChartModel.Bms.cs`:** `#BPMxx`·`#STOPxx` 파싱 시 유한한 양수 값 검증이 통과된 뒤에만 3자리 토큰 길이(`extBpmKeyLen`/`extStopKeyLen`)로 전환하도록 수정하고, `#STOPMAX`/`#STOPMIN`/`#STOPCMD`/`#STOPVOL`/`#STOPPAN`/`#STOPINFO` 지시어 오인 방어 추가.
- **`ChartModel.Bms.cs`:** 변속곡 `exactRowMs` 계산에서도 `baseBpm`·`bc.bpm`을 `[0.1, 999.0]`으로 클램프해 실제 블록 BPM(`blk.Bpm`)과 불일치하여 허위 `DelayMs`가 생기던 문제 수정.
- **`ChartModel.Bms.cs`·`ChartModel.BmsSegments.cs`:** 동일 행에 매우 큰 `#STOP`이 중복될 때 합산이 `Infinity`로 넘쳐 `0ms`로 버려지거나 후속 구간 시각이 깨지지 않도록 `999999.0ms` 상한으로 개별·누적 클램프하고, 구간별 분할(`BuildSegments`)의 `bpm`도 `[0.1, 999.0]`으로 통일.
- 전수 감사 결과 경로/URI(`Util.ToFileUri`), 리소스 수명(`VideoHandlers`/`LoadOrGetJacket`/`EnsureSprites`), 업데이트 내성(`SafePatcher`/열거형 검증/`TryGetSongSafe`), 핫패스 GC, Harmony 예외 격리·오프라인 가드(`UnlockAllDlc=0`, `Send`/`SendAuth` fail-closed)는 기존 불변 규칙대로 양호 확인.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 91/91 통과(회귀 테스트 3건 + URI 테스트 케이스 1건 추가).
- `PIURiseCustom`·`PIURiseSkeleton` Release `-warnaserror` 빌드 경고 0 / 오류 0(배포 차단 기본값 `Deploy=false`). 실기 미확인(게임 폴더 미변경).

## [0.5.0] - 2026-12-24

### 판정바·키뷰어 반응 추가
- **판정바:** 판정이 난 순간 새 틱이 밝고 길게 보였다가 0.12초 만에 제 색으로 돌아옵니다. 틱의 위치(오차)는 그대로입니다.
- **키뷰어:** 누르면 바로 켜지고, 떼면 바로 어두워진 뒤 남은 빛이 0.12초 동안 빠집니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 87/87 통과(7건 추가), 1.6.0·1.7.0 인터롭 양쪽 `-warnaserror` 빌드 경고 0 / 오류 0.
- 게임에서 `tools/smoke.ps1` 통과: Steam판과 1.6.0 사본에서 커스텀 곡을 두 번씩 자동 연주. 화면 갈무리로 새 틱이 밝게 나왔다가 돌아오는 것을 확인했습니다. 키뷰어의 반응은 직접 친 키로만 나와 확인하지 못했습니다.

## [0.4.11] - 2026-12-24

### v0.4.10에서 드물게 노트가 10ms쯤 일찍 나오던 문제 수정
- 구간마다 분할을 고를 때 계산의 소수점 잡음 때문에 확인이 첫 노트에서 끝나, 맞지 않는 분할을 고르는 경우가 있었습니다. 변속이 마디 안 어중간한 자리에 있는 차트의 일부 노트가 최대 반 칸(예: 10ms) 어긋났습니다.
- `pump-it-up-rise-bms-viewer`로 뽑은 5키 채보 1,952개(노트 1,072,247개)를 모두 다시 읽어 원본 시각과 비교했습니다: 빠진 노트 0개, 최대 오차 1.22ms(v0.4.9에서는 3ms를 넘는 노트가 1,312개).

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 80/80 통과(회귀 시험 1건 추가, 고치기 전 코드에서는 실패), 1.6.0·1.7.0 인터롭 양쪽 `-warnaserror` 빌드 경고 0 / 오류 0.
- 실기 확인(2026-12-24, 무인 자동 연주): 1.6.0 사본에서 `tools\smoke.ps1` PASS(실제 커스텀 곡 2회 플레이, MISS 0, 훅 66개 정상). 직접 친 판정은 미확인입니다.

## [0.4.10] - 2026-12-24

### 연음과 변박이 섞인 BMS의 노트 시각 수정
- 지금까지는 곡 전체를 한 가지 분할(4~96)로만 표현했습니다. 13연음이나 서로 다른 연음(5·7·3)이 섞이거나, 박자가 바뀌는 마디(채널 `02`)가 있어 하나로 안 맞으면 모든 노트를 48~96 격자로 반올림해 **최대 10ms 어긋나고, 가까운 두 노트가 한 칸에 겹쳐 하나가 사라지기도** 했습니다.
- 이제 그런 차트만 마디·변속·정지 자리마다 블록을 나눠 분할을 따로 고릅니다(`ChartModel.BmsSegments.cs`). 32분음표 이하의 박자와 연음은 0.001ms 안으로 맞습니다. 게임의 분할 상한(128) 때문에 192분음표처럼 극단적으로 촘촘한 자리는 최대 약 3.6ms까지 어긋날 수 있습니다.
- **정지(`#STOPxx` + 채널 `09`):** 위와 같은 차트에서 정지 자리가 격자에 안 맞으면 정지가 앞뒤 노트와 어긋나던 것을 고쳤습니다. 정지와 같은 자리의 노트는 멈추기 전에, 바로 뒤의 노트는 멈춘 뒤에 옵니다.
- 한 분할로 정확히 표현되던 차트는 결과가 그대로입니다(실제 차트 42개 중 40개, 무작위 차트 1,200개로 대조). 달라진 2개는 13연음이 있는 같은 곡입니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 79/79 통과(4건 추가), 1.6.0·1.7.0 인터롭 양쪽 `-warnaserror` 빌드 경고 0 / 오류 0.
- 정확한 시각을 아는 무작위 차트를 다른 리듬게임 모드 6종의 해석기와 함께 대조했습니다.
- 실기 확인(2026-12-24, 무인 자동 연주): 5·7·3·13연음, 변박, 변속, 정지가 섞인 시험 곡을 1.6.0 사본에서 41초까지 쳐 판정 수가 계산값과 같음(41.3초 182개, 다시 하기 7.1초 26개, 모두 PERFECT·MISS 0). 실제 곡 `summertime (Arrange ver.)`은 1.6.0 사본과 Steam판 `27638235` 모두 `tools\smoke.ps1` PASS. 직접 친 판정과 변속 자리 스크롤 모양은 확인하지 않았습니다.

## [0.4.9] - 2026-12-24

### 새 Steam 빌드 27638235 실기 확인
- 12-24에 올라온 빌드(버전 표기는 그대로 `1.7.0`)에서 부팅부터 커스텀 곡 2회 플레이·결과창·선곡 복귀까지 확인하고, `SafePatcher`의 검증 빌드 상수(buildid `27638235`, `GameAssembly.dll` `77,087,232B`, `global-metadata.dat` `17,899,300B`)를 갱신했습니다. 훅은 고칠 것이 없었습니다(66/66).

### 무인 실기 점검 (`tools\smoke.ps1`, `config.txt` `SmokeTest`)
- **`SmokeTest.cs`·`SmokeVerdict.cs`(신규)**: 명령 하나로 게임을 띄워 타이틀 → 모드 선택 → CUSTOM 탭 → 커스텀 곡 → 결과창 → 「다시 하기」 → 결과창 → 선곡 복귀를 사람 손 없이 돌고, 채보·음원·BGA·판정을 재서 `PASS`/`FAIL` 한 줄로 알려 줍니다. 버튼이 부르는 게임 메서드를 그대로 부르므로 사람이 하는 것과 같은 길을 지납니다.
- 점검 중에는 창을 맨 뒤로 보내고 입력을 잠가 PC를 계속 쓸 수 있습니다(앞에 두려면 `-Front`). 자동 연주·기록 저장 차단·소리 끔을 강제하고 `OfflineMode=1`일 때만 돕니다. 끝나면 스크립트가 설정을 되돌리고 자기가 띄운 게임만 닫습니다.
- 「빌드는 되는데 게임 안에서만 깨지는」 일이 업데이트마다 반복돼 넣었습니다.

### 켤 때 기다리는 시간 줄이기
- **`SkipIntro`(신규 설정, 기본 `0`)**: `1`로 두면 경고문 → 로고 3장 → 오프닝 영상(합쳐서 약 40초)을 자동으로 넘깁니다(`IntroSkipper.cs`). 타이틀에 닿으면 멈추므로 한참 두면 나오는 데모 영상은 그대로입니다.
- **`tools\rewrite-slow-files.ps1`(신규)**: Steam 업데이트가 큰 데이터 파일을 디스크 곳곳에 흩어 써서 하드디스크에서 읽는 속도가 1/5까지 떨어지는 일이 있습니다. 300MB 이상 파일의 읽기 속도를 재고 느린 것만 한 덩어리로 다시 씁니다(내용은 SHA-256으로 대조). 이 PC에서는 첫 장면까지 72초 → 29초가 됐습니다. `-CheckOnly`로 재기만 할 수도 있습니다.

### 그 밖에
- `[ChartPerf]` 로그에 채보의 노트 수를 함께 남깁니다(`ParsedChart.NoteCount`).

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 75/75 통과(12건 추가), 1.6.0·1.7.0 인터롭 양쪽 `-warnaserror` 빌드 경고 0 / 오류 0.
- **실기 확인(2026-12-24)**: Steam판 `27638235`에서 점검 3회 중 뒤의 2회 `PASS`(첫 회는 점검 코드가 결과창을 못 연 것이 원인이라 고침), 1.6.0 사본에서 `PASS`. 두 곳 모두 노트 343개, 자동 연주 전부 PERFECT, 음악·BGA 재생, 훅 66개 정상. 창을 뒤로 보내고 입력을 잠근 최종 코드로는 Steam판에서 한 번 더 `PASS`했고, 1.6.0 사본은 빌드만 다시 확인했습니다.

## [0.4.8] - 2026-12-24

### 이름에 `%41` 같은 조각이 든 폴더의 BGA가 열리지 않던 문제 수정
- **`CustomMediaPatches.FileUrl` → `Util.ToFileUri` (`Util.Text.cs`)**: BGA 주소를 `new Uri(path).AbsoluteUri`로 만들면 경로 안의 `%41` 같은 조각이 이스케이프로 풀려(.NET 6 실측: `a%41b` → `aAb`) 없는 파일을 열었습니다. 이제 경로를 구간마다 직접 인코딩합니다. 공백·한글·`#`·`?`와 `100%`처럼 뒤에 16진수가 오지 않는 이름의 주소는 이전과 같습니다.
- GRC2 v0.11.5·sxtg2 v1.6.10·STARGAZER에서 먼저 고친 것과 같은 결함입니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 63/63 통과(회귀 테스트 4건 추가). **실기 미확인**.

## [0.4.7] - 2026-12-23

### BMS 파서 `#BPMMAX`/`#BPMMIN` 등 표시·제어용 지시어 오인 수정 (풀코스 5회차, 배치 B)
- **`ChartModel.Bms.cs`:** `#BPMMAX`·`#BPMMIN`·`#BPMCMD`·`#BPMINFO`를 3자리 `#BPMxxx` 정의로 오인해 `extBpmKeyLen`을 `3`으로 바꾸고 `extBpm` 테이블에 넣던 문제를 수정했습니다(2자리 `08` 채널 줄의 길이가 6의 배수일 때 변속 위치가 어긋나던 버그 차단).
- `tests/PIURiseCustom.Tests/ChartModelTests.cs`에 회귀 테스트 `BpmDisplayDirectives_DoNotSwitchExtBpmTokenLengthToThree`를 추가했습니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 59/59 통과, Release `-warnaserror` 빌드 경고 0 / 오류 0. **실기 미확인**.

## [0.4.6] - 2026-12-23

### 변속 곡에서 변속 뒤 노트가 통째로 밀리던 문제 수정
- **BMS 변속 위치 보정 (`ChartModel.Bms.cs`)**: 변속(`03`/`08`)이 행 격자에 딱 맞지 않는 자리(마디의 1/768 등)에 있으면 가장 가까운 행으로 반올림하면서, 그 반올림만큼 뒤의 노트가 전부 음악과 어긋났습니다(공식 채보를 BMS로 뽑아 다시 읽은 비교에서 `10027` Single 23은 약 12.5ms, `10119` Single 23은 곡 끝에서 약 317ms). 이제 변속의 실제 시각을 따로 계산해, 행으로 옮기며 생긴 차이를 해당 블록의 지연(`DelayMs`)으로 메웁니다. 지연이 음수가 되지 않도록 빨라지는 변속은 앞 행, 느려지는 변속은 뒤 행에 둡니다.
- 변속이 행 격자에 맞는 채보와 변속 없는 채보는 결과가 이전과 같습니다(실제 채보 30건, 생성 채보 60건 비교에서 차이 없음).
- 행 격자(최대 1박 96분할)보다 잘게 놓인 노트 하나하나의 반올림 오차는 그대로입니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 58/58 통과(변속 위치 회귀 테스트 3건 추가). **실기 미확인**.

## [0.4.5] - 2026-12-21

### 풀코스 1~5회차 — 동시성 경합 수정·리소스 정리·업데이트 내성·IL2CPP 최적화·회귀 테스트 보강
- **정확성·예외 격리·리소스 안전성 (`SongTableInjectorPatches.JacketCache.cs`, `CustomChannelPatches.cs`, `NoteVisualPatches.cs`, `CustomPack.cs`, `CustomPackManager.Metadata.cs`)**:
  - `PrefetchHoverImage`에서 백그라운드 디코딩 스레드가 `_decodeLock` 안에서 비우는 `_hoverPrefetchPath`를 잠금 밖에서 읽어 `TakePending(null)`(`ArgumentNullException`)으로 샐 수 있던 경합을 수정하고 `TakePending`에도 null/빈 경로 가드를 추가했습니다.
  - `LoadOrGetJacket`·`GetCustomChannelSprite`·`LoadSpriteFromPng`에서 `Sprite.Create` 직후 예외(`hideFlags`·로그 등)가 발생해도 `Texture2D`뿐 아니라 생성된 `Sprite`도 함께 `Destroy`하도록 보강했습니다.
  - `SongIdRegistry.SaveIfChanged`가 이미 읽어 둔 `path` 지역 변수를 임시 파일·이동 경로에 재사용하도록 정리했습니다.
  - `TryReadImageDimensions` JPEG `SOFn` 읽기에서 4바이트 모두 EOF(`< 0`)를 검사하도록 보강하고 구형 주석(`SOF0/SOF1/SOF2` → `SOFn`)을 현행 코드에 맞췄습니다.
- **업데이트 내성 (`OfflineStubPatches.cs`)**:
  - `getGameStartTime` ISO-8601 응답 생성에 `CultureInfo.InvariantCulture`를 명시해 런타임 문화권 설정이 바뀌어도 `DateTime.Parse` 호환성이 유지되도록 보강했습니다(1.7.0 스텁·`UnlockAllDlc=0`·fail-closed·`[OnlineGuard]`는 변경 없음).
- **IL2CPP 병목 최적화 (`InGameOverlayUI.cs`, `InGameOverlayUI.Update.cs`)**:
  - `KeyTables` 캐시 유효성 판정을 `_cachedKeyTables.K5 == null`에서 `_cachedKeyTablesValid` 플래그로 바꿔, `keyTbl5k`가 null인 상황에서도 매 프레임 IL2CPP 필드 4종을 반복 조회하지 않도록 개선했습니다.
- **회귀 테스트 및 문서 동기화 (`tests/`, `AGENTS.md`, `docs/handover/`)**:
  - `NoteCoverMathTests`(서든+히든 동시 적용), `ChartModelTests`(`#WAV` 재정의 마지막 우선) 단위 테스트 2건을 추가했습니다.
  - `AGENTS.md`·`docs/handover/verification-history.md`·`docs/handover/pipeline-and-release.md`의 버전 표기를 `v0.4.5`로 동기화했습니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 55/55 통과, `PIURiseCustom` Release `-warnaserror` 빌드 경고 0 / 오류 0(1.6.0·1.7.0 인터롭 양쪽), `PIURiseSkeleton` Release `-warnaserror` 빌드 경고 0 / 오류 0. 실기 부팅 확인(2026-12-22, 1.7.0·1.6.0 양쪽 `[Patch] 66/66`·파일 지문 일치), **플레이는 미확인**.

## [0.4.4] - 2026-12-19

### 서든·페이드 인에서 누르는 롱노트가 안 보이던 문제 수정 (`NoteVisualPatches.Visuals.cs`, `NoteCoverMath.cs`)
- 게임은 롱노트 오브젝트를 **끝 줄**에 붙여 만들어서(`LineBase.CreateSplits`) `note.transform`이 꼬리 위치입니다. 이 값 하나로 투명도를 재고 있어서 `Sudden`/`FadeIn`을 켜면 꼬리가 화면에 들어올 때까지 머리를 누르고 있어도 롱노트가 통째로 안 보였고, `Hidden`/`FadeOut`은 내려오는 롱노트 머리를 가리지 않았습니다.
- 내려오는 동안은 머리(`LongSpliteScript._startTrans`)로 재고, 머리가 판정선에 닿은 뒤로는 나타나는 효과(`Sudden`·`FadeIn`)는 머리로, 사라지는 효과(`Hidden`·`FadeOut`)는 꼬리로 재서 더 옅은 쪽을 씁니다. 일반 노트는 전과 같습니다.
- 투명도 계산을 게임 참조가 없는 `NoteCoverMath.cs`로 옮겨 단위 테스트 8건을 추가했습니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 53/53 통과, `PIURiseCustom` Release `-warnaserror` 빌드 경고 0 / 오류 0(1.6.0·1.7.0 인터롭 양쪽). **실기 미확인**, GitHub 릴리즈는 만들지 않았습니다.

## [0.4.3] - 2026-12-18

### ISIL 1.6.0 vs 1.7.0 전수 감사 · 예외 격리·진단 로그 보강 (`OfflineStubPatches.Hooks.cs`, `SongTableInjectorPatches.UIPatches.cs`, `Mod.cs`, `AGENTS.md`)
- **ISIL 1.6.0 vs 1.7.0 66개 훅 전수 비교**: `isil_dump/IsilDump`(1.6.0)과 `isil_dump/1.7.0/IsilDump`(1.7.0)을 대조해 66개 패치 대상의 시그니처 변경 0건, 본문 크기 변동 5건(`EyeCatchUI.UpdateSong` +195, `NewChannelListUI.InitializeListForBoxes` +236, `MainStation.CheckSongLock` +84, `IngameSongInfoUI.SetInfoData` +44, `MSListBox.UpdateLevels` -40)과 1.7.0 신규 메서드(`MainStation.CheckMultiSongLock`, `NetworkManager.BuySkillUpShopItem`/`GetSkillUpStepOwn`, `setBossClear` 시그니처 변경)를 확인했으며, 커스텀 곡·오프라인 스텁과 충돌하는 파괴적 변경이 없음을 검증했습니다.
- **`CommonUtil.SetPlayLogAtServer` fail-closed 예외 관찰 로그 보강**: 판정 예외 시 조용히 `return false` 하던 경로에 최초 1회 `[OnlineGuard]` 경고 로그를 추가해, 향후 업데이트 회귀로 공식 온라인 플레이 로그가 숨어 차단되는 상황을 즉시 드러냅니다.
- **`SteamManager.CheckTicket` `Task.CompletedTask` 예외 격리**: `__result = Task.CompletedTask` 대입을 `try/catch`로 감싸 런타임 변경 시에도 오프라인 관문(`return false`)이 명시적으로 유지되도록 보강했습니다.
- **`IngameSongInfoUI.OnShow` Postfix 전체 예외 격리**: `try/catch` 밖에 있던 `CustomPackManager.ResolveBySongId(Util.CurrentSongId())` 호출을 예외 격리 내부로 이동해 로딩 커튼 UI 안전성을 높였습니다.

### 검증
- `dotnet test tests\PIURiseCustom.Tests` 45/45 통과, `PIURiseCustom` 및 `PIURiseSkeleton` Release 빌드 경고 0 / 오류 0.

## [0.4.2] - 2026-12-18

### 1.7.0 대응 · 인게임 크래시 수정 · 크래시 빨간 로그 · 병목 개선 (`OfflineStubPatches.cs`, `SongTableInjectorPatches.cs`, `SongTableInjectorPatches.UIPatches.cs`, `CustomMarathonPatches.cs`, `CustomChannelPatches.cs`, `GameplayOptionPatches.cs`, `NoteVisualPatches.cs`, `CustomMediaPatches.Video.cs`, `Mod.cs`, `SafePatcher.cs`)
- **1.7.0 오프라인 스텁 대응**: `State_000_Loading`에서 새로 연결된 `getSkillUpBossSongs` 응답을 `{"ok":true,"stages":[]}`로 수정하고, 1.7.0 신규 `NetCommand`(`getSkillUpStepOwn` → `{"ok":true,"steps":[]}`, `buySkillUpShopItem` → `{"ok":true}`)를 이름 매칭으로 처리해 1.6.0·1.7.0 양쪽에서 단일 DLL로 경고·예외 없이 부팅되도록 보강했습니다.
- **인게임 진입 `coreclr.dll 0xc0000005` 크래시 수정**: `Il2CppSystem.Collections.Generic.Dictionary<string, Song>.TryGetValue`가 비블리터블 값 형식(`Song`)을 `out` 인자로 받을 때 스택을 덮어쓰던 문제를 `ContainsKey` + 인덱서(`TryGetSongSafe`)로 교체하고, 코드베이스 전체의 나머지 Il2Cpp `Dictionary.TryGetValue` 지점(`_channelCache`, `_buffers`, `candidate.Levels`)도 모두 동일 패턴으로 통일했습니다.
- **크래시·예외 빨간 로그(`Log.Error`) 상시 감시**: `AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`, `UnityEngine.Application.logMessageReceived`(`Exception`/`Assert`, 씬당 중복 억제)를 등록하고 `MainStation_GAMESTART_Patch` 실패 로그를 `Error`로 승격했습니다.
- **병목 제거**:
  - `NoteVisualPatches`: `CustomNotes=1`이어도 `CustomNotes/`에 로드된 PNG 스킨이 0개이면(`_hasAnyCustomNoteSprite == false`) `SpliteScript.LateUpdate`/`LongSpliteScript.LateUpdate` 훅을 부착하지 않고 `SpliteScript.Init`도 즉시 반환해, 매 프레임 수천 회 발생하던 불필요한 IL2CPP↔Managed 트램펄린 호출을 제거했습니다.
  - `CustomMediaPatches` / `SongTableInjectorPatches`: `CacheSongTable` 직후 첫 커스텀 곡을 백그라운드 선읽기하고 `EyeCatchUI.PreparePreviewVideo`에서도 `PrefetchPack`을 호출해, 첫 선곡 프리뷰 진입 시 메인 스레드에서 발생하던 ~70ms 동기 디스크 읽기 렉을 제거했습니다.
- **빌드 지문·열거형 검증 갱신**: `SafePatcher`와 `Mod.ExpectedNetCommandNames`가 1.7.0 (`27467199`, `GameAssembly 77085696`, `metadata 17898844`, `NetCommand` 44개)과 1.6.0 사본(`26399668`, `NetCommand` 42개)을 모두 실기 검증 빌드로 인식합니다.

### 검증
- Steam 1.7.0 (`27467199`) 실기 부팅 → 선곡 → 커스텀 차트 인게임 플레이 정상 확인.
- 1.6.0·1.7.0 양쪽 interop 기준 Release `-warnaserror` 빌드 경고 0 / 오류 0, `dotnet test` 45/45 통과.

## [0.4.1] - 2026-12-17

### 풀코스 5회차 — 차트 프리페치 미관찰 예외 차단 · 문서 동기화 · 릴리즈 (`CustomChartParsers.cs`, `Mod.cs`, `AGENTS.md`, `README.md`, `docs/handover/verification-history.md`)
- `CustomChartParsers.GetOrStartParse`의 백그라운드 프리페치(`bgTask`)에 `OnlyOnFaulted` 관찰 컨티뉴에이션을 붙여, 선곡 중 깨진 차트에 커서를 올렸다 넘어가도 `UnobservedTaskException`이 GC 파이널라이저에 남지 않도록 보강했습니다(`LoadFromFile` 대기자는 기존과 동일하게 원본 예외 수신).
- 버전 번호를 `v0.4.1`로 갱신하고 `AGENTS.md`·`README.md`·`docs/handover/verification-history.md`·`CHANGELOG.md`를 동기화했습니다.

### 풀코스 4회차 — 리소스 누수·부팅 스캔 방어·PNG 필터 최적화 및 단위 테스트 보강 (`SongTableInjectorPatches.JacketCache.cs`, `CustomMediaPatches.cs`, `CustomPackManager.Metadata.cs`, `PngDecoder.cs`, `tests/`)
- `SongTableInjectorPatches.TextureFromDecoded`에서 `tex.Apply(false, false)`까지 `try/catch`로 감싸 업로드·적용 실패 시 생성한 네이티브 `Texture2D`가 누수되지 않도록 보강했습니다.
- `CustomMediaPatches.PrefetchAudio`의 백그라운드 `Task.Run` 내부 예외를 잡아 캐시 축출 시 미관찰 작업 예외(`UnobservedTaskException`)가 남지 않도록 정리했습니다.
- `CustomPackManager.TryReadImageDimensions`의 JPEG 마커 스캔에 스텝·바이트 상한(`4096` 스텝 / `256 KB`)을 도입해 손상된 `.jpg` 파일이 부팅 스캔을 길게 지연시키는 경로를 차단했습니다.
- `PngDecoder.Decode`의 Average(필터 3) 행 복원 루프에서 `y == 0`·`i < bpp` 경계 분기를 루프 밖으로 분리해 바이트당 분기 2회를 제거했습니다.
- `tests/PIURiseCustom.Tests`에 PNG Average/Paeth 필터·RGB24 `tRNS` 색 키·BMS 3자리 `#BPM/#STOP`과 2자리 `03` 채널 혼용 회귀 테스트 3건을 추가했습니다(42 → 45개).

### 풀코스 3회차 — 오프라인·세이브 보호 내성 강화 및 마라톤/일시정지 엣지케이스 보강 (`OfflineStubPatches.cs`, `SafePatcher.cs`, `GameplayOptionPatches.cs`, `CustomMarathonPatches.cs`, `CustomChannelPatches.cs`)
- `OfflineStubPatches.WriteVerbPrefixes`에 `upload`·`record`·`report`·`send`·`log`·`delete`·`remove` 접두사를 추가해, 향후 게임 업데이트로 신설되는 기록 전송 명령을 `[OnlineGuard]`가 자동으로 보류하도록 업데이트 내성을 보강했습니다. `AppendCapture`의 디렉터리 생성도 1회 캐싱해 반복 I/O를 줄였습니다.
- `SafePatcher.ApplyAll`의 도우미 사전 JIT 점검이 `GameplayOptionPatches` 실패도 `[SaveGuard]` Error로 승격해 보고하도록 보강했습니다.
- `GameplayOptionPatches.InGameUI_callMenu_AllowPause_Patch`의 `_showNoteEnd` 복구를 `Postfix`에서 `Finalizer`로 전환해 `callMenu` 예외 시에도 플래그가 영구 해제되지 않도록 보장했습니다.
- `CustomMarathonPatches.StartNextMarathonSong`이 현재 `EInputType`과 더블 전용 팩(`SingleLevel == 0`)을 반영해 레벨을 선택하고, `DoReplay()` 직전에 마라톤 배너를 즉시 정리하도록 보강했습니다.
- `CustomChannelPatches.GetCustomChannelSprite`에서 그림자 픽셀이 이미 그려진 전경 픽셀을 덮어쓰지 않도록 알파 가드를 추가했습니다.

### 풀코스 2회차 — 부팅 전용 설정 잠금 · 곡 ID 충돌 보호 (`SaveCustomConfig.cs`, `SongTableInjectorPatches.cs`, `ChartModelTests.cs`)
- `SaveCustomConfig`의 부팅 전용 설정(`OfflineMode`·`CustomEnabled`·`UnlockAllDlc`) 잠금 기준을 `_loadedOnce`(첫 읽기 성공)에서 `_bootDone`(`InitAndLoad` 완료 `finally`)으로 전환해, 부팅 시 `config.txt` 잠금·생성 실패 뒤 다음 곡 핫리로드에서 오프라인 모드가 실행 중 해제되는 경로를 차단했습니다.
- `SongTableInjectorPatches.InjectIntoTable`에 `IsForeignSongAt` 충돌 가드를 추가해, 향후 게임 업데이트로 동일 ID 공식 곡이 추가돼도 커스텀 곡이 기존 공식 곡을 조용히 덮어쓰지 않고 오류 로그로 안내하며 건너뛰도록 업데이트 내성을 보강했습니다.
- `ChartModelTests.cs`의 `xUnit2029` 경고를 `Assert.DoesNotContain`으로 정리했습니다.

### 풀코스 1회차 — 순수 로직 단위 테스트 도입 (`Util.Text.cs`, `tests/PIURiseCustom.Tests`, `tools/release.ps1`)
- `Util.cs`의 파일 읽기·인코딩 판별(`ReadAllBytesShared`·`ReadAllLinesSmart`·`ReadFirstLinesSmart`·`DecodeSmart`·`SplitLines`)을 Il2Cpp 의존이 없는 `Util.Text.cs`로 분리했습니다(동작 변경 없음, `partial class`).
- xUnit 테스트 프로젝트 `tests/PIURiseCustom.Tests`(42개)를 추가했습니다: UTF-8/UTF-16/CP949/Shift-JIS 판별·헤더 부분 읽기 경계, UCS 멀티블록·Double·헤더 오류/클램프, BMS 레인 매핑·Split 선택(4/12)·키음 이름 롱노트(2/3자리, 헤더 후치)·짝 없는 홀드·03/08 변속·STOP 지연·채널 02 마디 길이·미지원 채널 경고, PNG RGBA/팔레트+tRNS/필터/다중 IDAT/인터레이스·gAMA·손상 폴백.
- `tools/release.ps1`이 DLL 빌드 전에 단위 테스트를 실행하고 실패하면 중단합니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` + `H:\pump it up hwa\Mods\` 배포, `PIURiseSkeleton`), `dotnet test` 45/45 통과.

## [0.4.0] - 2026-12-16

### 마이너 버전 승격 · 버저닝 규칙 정립
- 패치 번호가 50 이상을 넘으면 중간(마이너) 버전을 올리는 규칙(`0.3.x` → `0.4.0`)을 프로젝트 릴리스 규칙([AGENTS.md](AGENTS.md), [docs/handover/pipeline-and-release.md](docs/handover/pipeline-and-release.md))에 명문화하고 `v0.4.0`으로 승격했습니다.
- `v0.3.85`~`v0.3.114` 30회 연속 전수 감사(BMS `ArrayPool`/witness/STOP 딜레이 블록, 차트 파서 LRU/빈 행 고속 경로, `SafePatcher`·`PIURiseSkeleton` 업데이트 내성 강화, 오프라인 비동기 캡처/WebSocket 차단, PNG Zero-Copy IDAT, 색상 Span 무할당 파싱 및 전 문서 동기화)를 포함한 정식 `0.4.0` 마일스톤 빌드입니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` + `H:\pump it up hwa\Mods\` 배포 및 `PIURiseSkeleton`).

## [0.3.114] - 2026-12-16

### 최종 문서 동기화 · 30회 연속 감사 마무리 (`AGENTS.md`, `README.md`, `docs/handover/*`, `PROGRESS.md`, 94차 감사)
- `AGENTS.md`, `README.md`, `docs/handover/pipeline-and-release.md`, `docs/handover/verification-history.md`, `PROGRESS.md`에 `v0.3.105`~`v0.3.114`(85차~94차, 30회 연속 감사) 이력과 최신 버전(`v0.3.114`)을 최종 동기화했습니다.
- `docs/handover/pipeline-and-release.md`에 `release.ps1`의 양 프로젝트 DLL 파일 버전 자동 대조 절차를 반영했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` + `H:\pump it up hwa\Mods\` 배포 및 `PIURiseSkeleton`).

## [0.3.113] - 2026-12-16

### 스켈레톤 종료 요약 · 릴리즈 산출물 대조 확장 (`PIURiseSkeleton/Mod.cs`, `tools/release.ps1`, 93차 감사)
- `PIURiseSkeleton/Mod.cs`에 `OnApplicationQuit` 마지막 판정 카운트 요약 로그를 추가했습니다(`v0.1.2`).
- `tools/release.ps1`가 `PIURiseCustom.dll`뿐 아니라 `PIURiseSkeleton.dll`의 산출 파일 버전도 `PIURiseSkeleton/Mod.cs`의 `Version` 상수와 일치하는지 게시 전에 자동 검증하도록 확장했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.112] - 2026-12-16

### 색상 파싱 무할당 · 경로 정규화 캐싱 · PNG Span 판별 (`SaveCustomConfig.cs`, `ModConfig.cs`, `PngDecoder.cs`, 92차 감사)
- `SaveCustomConfig.ParseColor`의 `R,G,B[,A]` 파싱을 `ReadOnlySpan<char>` 쉼표 분할로 전환해 `string.Split` 배열·문자열 할당을 제거했습니다.
- `ModConfig.ResolvedCustomRoot`가 입력 경로(`GameRootDirectory`·`CustomRootFolder`)가 같을 때 정규화된 `Path.GetFullPath` 결과를 캐싱해 재사용하도록 최적화했습니다.
- `PngDecoder.IsPng(ReadOnlySpan<byte>)` 오버로드를 추가해 슬라이스 기반 헤더 판별을 지원했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.111] - 2026-12-16

### 노트 비주얼·키뷰어 핫패스 인라인 최적화 (`NoteVisualPatches.Visuals.cs`, `InGameOverlayUI.Update.cs`, 91차 감사)
- `NoteVisualPatches.Visuals.cs`의 `Clamp01`에 `AggressiveInlining`을 적용하고 `ApplyVisuals`의 `Sudden`/`Hidden`/`LaneCoverDebug` 설정을 지역 변수에 한 번만 읽어 재사용하도록 정리했습니다.
- `InGameOverlayUI.Update.cs`의 매 프레임 키뷰어 입력 조회 `IsBtnDown`에 `AggressiveInlining`을 적용했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.110] - 2026-12-16

### 프리페치 선검사 · 게임플레이 훅 선행 필터 (`CustomMediaPatches.cs`, `GameplayOptionPatches.cs`, 90차 감사)
- `CustomMediaPatches.PrefetchPack`에서 차트 프리페치 전 `File.Exists`를 확인해 실행 중 삭제·이동된 파일의 불필요한 백그라운드 예외 생성을 방지했습니다.
- `GameplayOptionPatches.PUMPPlayer_JudgeNote_AllPerfect_Patch`에서 관리 조건(`AllPerfect`·`grade` 범위)을 `note != null`(IL2CPP 호출)보다 먼저 평가해 일반 플레이의 판정 경로 오버헤드를 줄였습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.109] - 2026-12-16

### 자켓 캐시 빠른 경로 · GAMESTART 레벨 일관성 (`SongTableInjectorPatches*.cs`, 89차 감사)
- `SongTableInjectorPatches.PrefetchCatalogJackets`에 빈 목록·항목 null 가드를 추가하고, `LoadOrGetJacket` 캐시 조회 시 관리 `is not null` 선행 검사를 보강했습니다.
- `MainStation_GAMESTART_Patch`의 `OrigLevel`을 `LastCustomSelectedLevel`과 동일한 양수 보정(`playLevel > 0 ? playLevel : 10`)으로 통일했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.108] - 2026-12-16

### 오프라인 쓰기 명령 캐시 상한 · 멀티 차단 진단 통일 (`OfflineStubPatches*.cs`, 88차 감사)
- `OfflineStubPatches.IsUnknownWriteCommand`의 `_unknownWriteCache`에 상한(`MaxSeenEntries = 512`)을 적용하고 `Enum.GetName` 우선 조회로 미정의 정수 값의 불필요한 문자열화를 방지했습니다.
- `NetworkManager_InitMultiCon_Patch`에서 기존 `_mc`의 호스트를 로컬로 덮어쓸 때도 1회 진단 로그가 남도록 통일했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.107] - 2026-12-16

### 사전 JIT 최적화 · 종료 정리 (`SafePatcher.cs`, `Mod.cs`, 87차 감사)
- `SafePatcher.WalkJittable`에서 `type.IsEnum` 열거형 타입을 조기 제외해 불필요한 리플렉션 순회를 생략했습니다.
- `Mod.OnApplicationQuit`에서 `ClearAllStageSubsystems()`를 호출해 게임 종료 시 이벤트 핸들러·오버레이 리소스를 깔끔하게 정리하도록 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.106] - 2026-12-16

### 팩 스캐너 가드 · BuildStep 멀티블록 할당 정리 (`CustomPackManager.cs`, `CustomChartParsers.cs`, 86차 감사)
- `CustomChartParsers.BuildStep`의 `emptyRowPattern` 생성을 블록 루프 바깥으로 이동해 다중 변속 블록 차트에서 블록당 문자열 재할당을 제거했습니다.
- `CustomPackManager.RegisterPack`에 `SongId` 빈 문자열 가드를, `GetFilesSorted`·`GetDirectoriesSorted`에 빈 `dir` 조기 반환 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.105] - 2026-12-16

### UCS 오프셋 클램프 · BMS 헬퍼 인라인 (`ChartModel.cs`, `ChartModel.BmsHelpers.cs`, 85차 감사)
- `ChartModel.ParseUcs`에서 빈 줄을 `ReadOnlySpan<char>`로 먼저 건너뛰고, 첫 블록에 `extraOffsetMs` 합산 후 `±999999ms` 상한 클램프를 일관 적용했습니다.
- `ChartModel.BmsHelpers`의 고빈도 헬퍼(`IsValidBmsSlotKey`, `IsZeroToken`, `MapBmsChannelToPiuLane`)에 `AggressiveInlining`을 적용했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.104] - 2026-12-16

### 문서화 강화 · 20차 중간 동기화 (`docs/handover/rationale.md`, `AGENTS.md`, `README.md`, `verification-history.md`, `PROGRESS.md`, 84차 감사)
- `docs/handover/rationale.md`에 `v0.3.85`~`v0.3.103`의 버퍼 풀링·Zero-Copy·비동기 캡처·세대 취소·스켈레톤 격리 패치 설계 근거를 추가했습니다.
- `AGENTS.md`, `README.md`, `docs/handover/pipeline-and-release.md`, `docs/handover/verification-history.md`, `PROGRESS.md`의 버전 및 감사 이력을 `v0.3.104`로 동기화했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.103] - 2026-12-16

### 설정 템플릿 캐싱 · PNG 인라인 · 순차 읽기 최적화 (`SaveCustomConfig.cs`, `PngDecoder.cs`, `Util.cs`, `CustomMarathonPatches.cs`, 83차 감사)
- `SaveCustomConfig`에서 `DefaultTemplateMap`을 1회 파싱·캐싱해 `ReloadIfChanged` 핫리로드마다 기본 템플릿을 반복 파싱·`HashSet` 할당하지 않도록 최적화했습니다.
- `PngDecoder`의 `Sample`·`ScaleTo8`에 `AggressiveInlining`을 적용하고 팔레트 인덱스 음수/상한 검사를 보강했습니다.
- `Util.ReadAllBytesShared`에 `FileOptions.SequentialScan`을 지정해 순차 파일 읽기 효율을 높이고, `CustomMarathonPatches`를 `Random.Shared`로 전환했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.102] - 2026-12-16

### 노트 비주얼·오버레이 경계 방어 및 미세 최적화 (`NoteVisualPatches*.cs`, `InGameOverlayUI*.cs`, 82차 감사)
- `NoteVisualPatches.InitLaneChaosMultipliers`를 `Random.Shared`로 전환하고, `ApplyVisuals`의 `NoteSway` 진폭이 0에 가까울 때 삼각함수·IL2CPP 위치 갱신을 생략하도록 최적화했습니다.
- `InGameOverlayUI.CreateMaskSprite`에 `size <= 0` 가드를 추가하고, `LaneCoverDebug` 진단선 갱신 좌표(`jy`/`sy`/`hy`)에 `float.IsFinite` 검사를 추가해 `NaN` 좌표 전달을 차단했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.101] - 2026-12-16

### 미디어·코루틴 탐색 안전성 (`CustomMediaPatches*.cs`, `GameplayOptionPatches.cs`, 81차 감사)
- `CustomMediaPatches.Step_LoadBytes_Patch`에서 구성된 `Step_t`의 `pBlock`/`nBlock` 유효성을 덮어쓰기 전에 검증하고, `BGAPlayer.Load`·`EyeCatchUI.PreparePreviewVideo`에서 `FileUrl`이 빈 문자열일 때 안전하게 폴백하도록 가드를 추가했습니다.
- `GameplayOptionPatches.PlayBase_CoShowNoMiss_MoveNext_Patch.TargetMethod`의 `GetNestedTypes` 탐색을 `try/catch`로 격리하고, `RemoveCustomSongsFromMainLog`에 `log.Count == 0` 조기 반환을 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.100] - 2026-12-16

### 자켓 원시 버퍼 검증 · IL2CPP 리스트 용량 최적화 (`SongTableInjectorPatches*.cs`, `CustomChannelPatches.cs`, 80차 감사)
- `SongTableInjectorPatches.TextureFromDecoded`에서 네이티브 `LoadRawTextureData` 호출 전 `img.Rgba` 길이와 `width * height * 4` 경계를 검증해 버퍼 불일치로 인한 네이티브 메모리 침범을 원천 차단했습니다.
- `SongTableInjectorPatches.InjectIntoTable`과 `CustomChannelPatches.BuildCustomContentList`의 IL2CPP 리스트 초기 용량을 사전 지정해 곡 테이블·채널 구성 시 불필요한 배열 재할당을 줄였습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.99] - 2026-12-16

### 비동기 네트워크 캡처 · 메모리 상한 방어 (`OfflineStubPatches*.cs`, 79차 감사)
- `OfflineStubPatches.AppendCapture`의 디스크 기록을 스레드 풀(`Task.Run` + `_captureLock` 직렬화)로 분리해 온라인 응답 캡처 활성 시 메인 스레드 프레임 끊김을 제거했습니다.
- `_sendSeen`·`_onlineGuardSeen`·`_unmodeledSeen` 중복 로깅 집합에 상한(`MaxSeenEntries = 512`)을 추가해 장시간 세션 메모리 누적을 방지하고, `CheckAllDLCStatus`의 IL2CPP 리스트 초기 용량을 지정했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.98] - 2026-12-16

### 업데이트 내성 · 공유 파일 읽기 (`SafePatcher.cs`, `Mod.cs`, 78차 감사)
- `SafePatcher.TryReadSteamBuildId`가 `appmanifest_2756930.acf`를 `Util.ReadAllBytesShared` 공유 읽기로 열도록 변경해 Steam 클라이언트가 매니페스트를 갱신하는 중에도 잠금 충돌 없이 빌드 번호를 읽도록 보강했습니다.
- `Mod.VerifyJudgeEnumLayout`에 `CommonEnums.Channel.ALLTUNES` 정의 검증을 추가해 게임 업데이트로 채널 enum이 변경될 경우 부팅 시 조기 경고하도록 강화했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.97] - 2026-12-16

### 파일 캐시 예열 풀링·취소 · 메타데이터 Span 최적화 (`CustomPackManager*.cs`, 77차 감사)
- `CustomPackManager.WarmFiles`의 64KB 읽기 버퍼를 `ArrayPool<byte>.Shared`로 전환하고, `_warmGeneration` 세대 번호로 재스캔 시 이전 예열 스레드를 즉시 중단해 동시 디스크 I/O 경합을 방지했습니다.
- `CustomPackManager.Metadata.cs`의 `ScanHeaderLines` 헤더 파싱을 `ReadOnlySpan<char>` 기반으로 전환해 `#PLAYLEVEL`·`:Mode=`·빈 헤더 줄의 불필요한 문자열 할당을 제거했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.96] - 2026-12-16

### Step_t 구성 최적화 · 곡 ID 표 경로 가드 (`CustomChartParsers.cs`, `CustomPack.cs`, 76차 감사)
- `CustomChartParsers.BuildStep`에서 빈 행 고속 경로를 분리하고 `PackedFor`에 `AggressiveInlining`을 적용해 Il2Cpp 노트 배열 구성 시 문자별 분기 비용을 줄였습니다.
- `SongIdRegistry.FilePath`에 `SaveCustomConfig.ConfigDir` 빈 문자열 방어 가드를 추가해 `Load`·`SaveIfChanged`의 빈 경로 예외를 차단했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.95] - 2026-12-16

### BMS 분할 탐색 최적화 · 경계 가드 (`ChartModel.BmsHelpers.cs`, `ChartModel.Bms.cs`, 75차 감사)
- `ChartModel.ChooseBeatSplit`에 직전 실패 노트 인덱스(witness) 우선 검사 및 소형 `stackalloc double[32]` 타이밍 버퍼를 도입해 5·7연음 등 비정규 리듬 BMS의 분할 탐색 비용과 힙 할당을 줄였습니다.
- `ChartModel.Bms.cs`와 `ChooseBeatSplit`의 `measureStartBeat` 인덱싱에 부호 없는 범위 검사(`(uint)measure + 1u < Length`)를 추가해 경계 안전성을 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.94] - 2026-12-16

### 문서화 강화 · 최종 동기화 (`AGENTS.md`, `README.md`, `docs/handover/*`, `PROGRESS.md`, 74차 감사)
- `AGENTS.md`, `README.md`, `docs/handover/pipeline-and-release.md`, `docs/handover/verification-history.md`, `PROGRESS.md`에 `v0.3.85`~`v0.3.94` 10회 연속 감사 개선 내역과 최신 버전 표기를 동기화했습니다.
- `README.md`의 BMS 기능 설명과 문제 해결 표를 최신 `STOP(09)` 딜레이 블록 및 미정의 `#STOPxx` 토큰 경고 동작에 맞게 갱신했습니다.
- `docs/handover/pipeline-and-release.md`에 `tools/release.ps1`의 `gh` CLI 설치·인증 사전 점검 절차를 반영했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` + `H:\pump it up hwa\Mods\` 배포 및 `PIURiseSkeleton`).

## [0.3.93] - 2026-12-16

### 스켈레톤 업데이트 내성 · 릴리즈 스크립트 사전 검증 (`PIURiseSkeleton/*`, `tools/release.ps1`, 73차 감사)
- `PIURiseSkeleton/Mod.cs`에 `[assembly: HarmonyDontPatchAll]`과 패치 클래스별 격리 적용을 도입해, 게임 업데이트로 훅 1개가 깨져도 나머지 진단 훅이 유지되도록 강화했습니다(`v0.1.1`).
- `PIURiseSkeleton.csproj`가 `Mod.cs`의 `Version` 상수를 읽어 산출 DLL 파일 버전에 반영하도록 맞췄습니다.
- `tools/release.ps1`의 `-Publish` 사전 점검에 `gh` CLI 설치 및 `gh auth status` 인증 확인을 추가해 태그만 원격에 푸시되고 릴리즈 생성이 실패하는 반쪽 게시를 원천 차단했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.92] - 2026-12-16

### PNG Zero-Copy · 스캔 버퍼 풀링 · 설정/마라톤 가드 (`PngDecoder.cs`, `Util.cs`, `SaveCustomConfig.cs`, `CustomMarathonPatches.cs`, 72차 감사)
- `PngDecoder.Decode`에서 단일 `IDAT` 청크 PNG는 `MemoryStream` 버퍼 복사 없이 원본 배열 슬라이스를 직접 읽도록 Zero-Copy 최적화하고, `IHDR` 이전 `PLTE`/`tRNS`/`IDAT` 청크가 나타나는 손상 파일을 거부하도록 보강했습니다.
- `Util.ReadFirstLinesSmart`를 `ArrayPool<byte>.Shared` + `DecodeSmart(ReadOnlySpan<byte>)` 경로로 전환해 부팅 스캔 시 차트당 최대 64KB 힙 할당을 제거하고, 미사용 `StrictUtf8` 정적 필드를 정리했습니다.
- `SaveCustomConfig.ConfigDir`·`ConfigPath`에 `GameRootDirectory` null/빈 문자열 방어 가드를 추가하고, `CustomMarathonPatches.StartNextMarathonSong` 실패 경로의 `_resultShownTime` 초기화를 일관되게 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.91] - 2026-12-16

### 노트 비주얼 · 오버레이 UI 성능/안전성 (`NoteVisualPatches*.cs`, `InGameOverlayUI*.cs`, 71차 감사)
- `NoteVisualPatches.cs`의 `CustomNotesDir`에 `GameRootDirectory` null 가드를 추가하고, `LoadSpriteFromPng`에 빈 파일 조기 반환 및 `Texture2D` 예외 해제 범위를 보강했습니다.
- `NoteVisualPatches.Visuals.cs`의 `SetSpriteAlphaIfChanged`에 `float.IsFinite(alpha)` 가드를 추가해 투영 이상 시 `NaN` 알파 전파를 차단했습니다.
- `InGameOverlayUI.Update.cs`의 판정바 틱 페이드에 `LastAlpha` 임계값(`0.004f`) 비교와 `Math.Clamp`를 적용해 고주사율 환경의 불필요한 `Image.color` IL2CPP 호출·UI 리빌드를 줄였습니다.
- `InGameOverlayUI.cs`의 `EnsureSprites`·`CreateMaskSprite` GPU 텍스처 예외 해제 범위를 넓히고, `BuildCanvasIfNeeded` 실패 시 반쪽 캔버스를 즉시 정리(`DestroyCanvas`)하도록 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.90] - 2026-12-16

### 미디어 안전성 · 게임플레이 가드 (`CustomMediaPatches*.cs`, `GameplayOptionPatches.cs`, 70차 감사)
- `CustomMediaPatches.cs`의 `ClearStage`에서 `_pendingCustomPack` 잔여 슬롯을 함께 비우고, `PrefetchAudio`·`GetAudioIl2Cpp`에 0바이트·부재 음원 파일 방어 가드를 추가해 FMOD 빈 버퍼 전달을 방지했습니다.
- `CustomMediaPatches.Video.cs`의 `BGAPlayer.Load`·`EyeCatchUI.PreparePreviewVideo`에 `File.Exists` 선검사를 추가해 실행 중 BGA 파일 삭제·이동 시 불필요한 `VideoPlayer.Prepare` 오류 대기를 제거했습니다.
- `GameplayOptionPatches.cs`의 `JudgeLine` 오차 계산에 `float.IsFinite(deltaMs)` 선검사를 추가하고, `JudgeStep_AutoPlaySfx`의 범위 검사를 `(uint)__1 > 3u` 단일 비교로 정리했으며 `ResolveNoteSfxKey` 들여쓰기를 정돈했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.89] - 2026-12-16

### 자켓 프리페치 · UI · 채널 안전성 (`SongTableInjectorPatches*.cs`, `CustomChannelPatches.cs`, 69차 감사)
- `SongTableInjectorPatches.JacketCache.cs`의 백그라운드 자켓 프리페치가 실패할 때 `_decodePending` 항목과 96MB RGBA 예산을 즉시 반환하도록 개선해 후속 곡 프리페치 차단을 방지했습니다.
- `LoadOrGetJacket`에 빈 이미지 파일 및 텍스처 0 크기 가드를 추가하고, `SetSpriteIfChanged`에 관리 `is null` 빠른 경로를 추가했습니다.
- `IngameSongInfoUI_OnShow_Patch`에 `titleTmp.gameObject` null 가드를 추가하고, `CustomChannelPatches.GetCustomChannelSprite`의 그림자 픽셀 4면 경계 검사 및 `Texture2D` 예외 해제 범위를 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.88] - 2026-12-16

### 오프라인 스텁 · WebSocket 차단 · 캡처 최적화 (`OfflineStubPatches*.cs`, 68차 감사)
- `NetworkManager_InitMultiCon_Patch`에서 `_mc`가 이미 생성돼 있는 경우에도 `SetHost(OfflineMultiHost)`를 적용해, 실행 중 오프라인 전환 시 외부 WebSocket 접속 가능성을 원천 차단했습니다.
- `OfflineStubPatches.BuildStubResponse`에 1.6.0 `NetCommand` 42종 중 누락됐던 4종(`trialDlcPlay`, `trialWorldMaxPlay`, `buyHighlight`, `tryampassConnect`)을 명시적으로 추가해 오프라인에서 불필요한 미확인 경고를 제거했습니다.
- `AppendCapture`에 `GameRootDirectory` null/빈 문자열 가드를 추가하고, `StringBuilder` 초기 용량을 요청·응답 길이에 맞춰 사전 확보해 캡처 시 반복 재할당을 줄였습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.87] - 2026-12-16

### 업데이트 내성 · 안전성 (`SafePatcher.cs`, `Mod.cs`, 67차 감사)
- `SafePatcher.PrecompileHelperType`의 `WalkJittable` 호출을 `try/catch`로 격리해, 게임 업데이트로 interop 타입 자체가 삭제되어 `GetMethods`/`GetNestedTypes`가 `TypeLoadException`을 던져도 나머지 도우미 사전 JIT 점검이 중단되지 않도록 강화했습니다.
- `SafePatcher.DescribeRoot`가 중첩 예외의 근본 원인 메시지까지 함께 출력하도록 개선하고, `TryGetFileSize`·`TryReadSteamBuildId`에 `GameRootDirectory` null/빈 문자열 가드를 추가했습니다.
- `Mod.cs`의 `PUMPPlayer_JudgeStep_PostProcess_Patch`를 단일 부호 없는 범위 검사(`(uint)j < (uint)Length`)로 통일하고, 부팅·씬 전환·열거형 검증 로깅을 모두 `Log?.` null-safe 호출로 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.86] - 2026-12-16

### 파서 캐시 · 스캔 병목 · 스레드 안전성 (`CustomChartParsers.cs`, `CustomPack.cs`, `CustomPackManager*.cs`, 66차 감사)
- `CustomChartParsers` 캐시 히트 시 `_cacheOrder`를 LRU로 갱신해 반복 재플레이 곡이 먼저 방출되지 않도록 개선하고, 백그라운드 프리페치 실패 시 캐시 슬롯에서 즉시 제거하도록 보강했습니다.
- `CustomPackManager.FlushWarmCacheLog`를 `Volatile`/`Interlocked.Exchange` 원자적 소비로 교체해 재스캔 경합 시 로그 유실을 방지했습니다.
- `CustomPackManager.Metadata.cs`의 `TryReadImageDimensions`를 `stackalloc byte[24]` 무할당 읽기로 전환하고 빈 경로 가드를 추가했으며, `FindBgm`에서 음원 후보가 1개일 때 불필요한 `FileInfo` 디스크 조회를 생략했습니다.
- `SongIdRegistry.RelativeKey` 및 `GetOrAssign`에 `null`/빈 문자열 방어 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.85] - 2026-12-16

### BMS 파서 개선 · 병목 해결 · 구조 정리 (`ChartModel.Bms.cs`, `ChartModel.BmsHelpers.cs`, 65차 감사)
- 비변속 곡 단일 블록 유지, 유효 BPM 변경 필터링(`FilterEffectiveBpmChanges`), `STOP(09)` 딜레이 블록 지원 및 대형 파일 `partial` 분할 리팩터링을 포함해 정식 릴리즈에 반영했습니다.
- `ChartModel.Bms.cs`의 그리드 버퍼를 `ArrayPool<char>.Shared` 대여/반환으로 전환해 대형 BMS 파싱 시 LOH(85KB+) 할당 및 Gen2 GC 병목을 제거했습니다.
- `STOP(09)` 지연 계산 시 매 정지마다 `bpmEvents`를 처음부터 순회하던 `O(S * B)` 루프를 정렬 리스트 투포인터 `O(S + B)`로 최적화하고, 누적 `blockDelay`에 `double.IsFinite` 및 `±999999ms` 상한 가드를 추가했습니다.
- `ReportIgnoredChannels`의 `IgnoredStop` 경고 문구를 실제 동작(미정의 `#STOPxx` 토큰 누락)에 맞게 교정했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.84] - 2026-12-10

### 안전성 · 문서 동기화 (`PIURiseSkeleton/Mod.cs`, `AGENTS.md`, `README.md`, 64차 감사)
- `PIURiseSkeleton/Mod.cs`의 `OnInitializeMelon` 로깅을 `Log?.Msg` null-safe 호출로 보강하고, `OnLateInitializeMelon`의 `RegisteredMelons` null 가드 및 `JudgeStep_PostProcess` 단일 부호 없는 범위 검사(`(uint)j < (uint)Length`)를 적용했습니다.
- `AGENTS.md` 및 `README.md`(저장소 구조 내 구버전 표기 포함)의 버전 표기를 `v0.3.84`로 최종 동기화했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.83] - 2026-12-10

### 안전성 · 성능 (`PngDecoder.cs`, `Util.cs`, 63차 감사)
- `PngDecoder.Decode`에서 `idat.Length == 0`일 때 `ArrayPool` 대여 전에 즉시 조기 반환하도록 개선하고, 팔레트 `tRNS` 청크 길이 상한(`<= 256`) 검사를 추가했습니다.
- `Util.ReadAllBytesShared`·`ReadFirstLinesSmart`에 빈 경로(`null`/빈 문자열) 방어 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.82] - 2026-12-10

### 안전성 · 정리 (`SaveCustomConfig.cs`, `ModConfig.cs`, 62차 감사)
- `ModConfig.ResolvedCustomRoot`에서 `GameRootDirectory` null 가드와 따옴표 제거 후 앞뒤 공백 재정리(`.Trim()`)를 보강했습니다.
- `SaveCustomConfig.InitAndLoad`에 `ConfigDir` null/빈 문자열 가드를 추가하고, `ParseLines`의 리터럴 탭 문자를 명시적 `"\t#"` 이스케이프로 정리했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.81] - 2026-12-10

### 안전성 · 경계값 방어 (`CustomMarathonPatches.cs`, 61차 감사)
- `OnUpdate`·`UpdateBannerUI`의 `CustomMarathonAutoNext` 타이머 계산에 `float.IsFinite` 및 `Math.Clamp(rem, 0f, 9999f)` 가드를 추가해 `NaN`/오버플로를 방지했습니다.
- `HasRemainingCustomSongs`·`PickNextRandomSong`에 `CatalogSongs` 및 `SongId` null/빈 문자열 가드를 추가했습니다.
- `OnCustomSongStarted` 및 Esc 종료 시 `_resultShownTime = -1f` 상태 초기화를 일관되게 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.80] - 2026-12-10

### 안전성 · 성능 (`InGameOverlayUI.cs`, 60차 감사)
- `RecordJudgment`에 `float.IsFinite(deltaMs)` 가드를 추가해 `NaN`/`Infinity`가 `RectTransform.anchoredPosition`으로 전달되지 않도록 했으며, 틱 이미지 생존 검사(`t.Img != null`)를 보강했습니다.
- `EnsureSprites`의 2x2 흰색 텍스처 픽셀 배열(`White2x2Pixels`)을 정적 상수로 승격해 재생성 시 불필요한 배열 할당을 제거했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.79] - 2026-12-10

### 안전성 · 성능 (`NoteVisualPatches.cs`, 59차 감사)
- `ApplyVisuals`의 `NoteSwayDamping` 계산에서 `NoteSwayDampingTime <= 0.001f`일 때 0 나누기(`NaN`/`Infinity`)가 발생하지 않도록 가드를 추가했습니다.
- `ApplyVisuals`에 `note.transform` null 가드, `LoadSpriteFromPng`에 `tex.width <= 0 || tex.height <= 0` 가드를 추가하고, `CustomLaneFileCandidates`를 정적 상수 배열로 승격해 폴더 재로드 시 불필요한 배열 할당을 제거했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.78] - 2026-12-10

### 안전성 (`GameplayOptionPatches.cs`, 58차 감사)
- `ResolveNoteSfxKey`에서 `PlayerEquipInfo` 접근 전 명시적 null 검사를 추가해 불필요한 예외 발생·포획을 방지했습니다.
- `PlayBase_CoShowNoMiss_MoveNext_Patch`와 `ShouldAllowPauseDuringRemainingBgm`에서 `MusicPlayer`의 `len`·`cur` 값에 `double.IsFinite` 가드를 추가해 `NaN`/`Infinity` 비교 오동작을 막았습니다.
- `ClearStage`에서도 `_stageNoteSfxKey`를 초기화하도록 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.77] - 2026-12-10

### 안전성 (`CustomMediaPatches.cs`, 57차 감사)
- `CustomMediaPatches.cs` 내 모든 `ModConfig.CustomEnabled` 접근과 `Mod.Log` 호출을 `?.Value`·`Mod.Log?.` null-safe 호출로 통일했습니다.
- `FileUrl`에 빈 경로(`null`/빈 문자열) 방어 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.76] - 2026-12-10

### 안전성 (`SongTableInjectorPatches.cs`, 56차 감사)
- `SongTableInjectorPatches.cs` 내 모든 `ModConfig.CustomEnabled` 접근을 `?.Value` null-safe 호출로 통일했습니다.
- `SongTableInjectorPatches.cs` 전역의 `Mod.Log` 호출을 `Mod.Log?.` null-safe 호출로 통일했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.75] - 2026-12-10

### 리소스 정리 · 안전성 (`CustomChannelPatches.cs`, 55차 감사)
- `GetCustomChannelSprite`에서 텍스처가 회수되어 재생성할 때 기존 고아 `Sprite` 래퍼를 `UnityEngine.Object.Destroy`로 정리하도록 보강하고, 5x7 글리프 배열을 정적 상수(`CustomWordGlyphs`)로 승격해 재생성 시 불필요한 배열 할당을 제거했습니다.
- `UpdateChannelSprite`·`StartSelectedChannelAni`의 로깅을 `Mod.Log?.Warning` null-safe 호출로 통일했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.74] - 2026-12-10

### 안전성 · 성능 (`CustomPackManager.cs`, 54차 감사)
- `EnsureSampleFoldersAndScan`·`Scan`에 `ResolvedCustomRoot` null/빈 문자열 가드를 추가하고, `CustomPack.IsOverrideSlot`에 `FolderName` null 가드를 추가했습니다.
- `SongIdRegistry.Load`의 `ContainsKey` + 인덱서 2회 조회를 `TryAdd` 1회로 통합하고, `SaveIfChanged`에 `Path.GetDirectoryName` null/빈 문자열 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.73] - 2026-12-10

### 안전성 · 경계값 방어 (`ChartModel.cs`, 53차 감사)
- `ParseUcs`에서 `:Beat=` 및 `:Split=` 헤더 값이 `int.MaxValue`를 초과할 때 `(int)fval` 캐스팅 오버플로로 최소값 `1`로 꺾이던 문제를 `float` 단계 선행 클램핑(`(int)Math.Clamp(fval, ...)`)으로 수정했습니다.
- `ChartModel.Parse`에 빈 경로 가드를 추가하고, `ParsedChart.TotalRows`의 `b?.Rows` null 가드 및 `PlaceHold`의 레인·행 범위 검증을 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.72] - 2026-12-10

### 안전성 · 경계값 방어 (`CustomChartParsers.cs`, 52차 감사)
- `CacheKey`·`GetOrStartParse`에서 빈 경로 및 비유한 `extraOffsetMs`(`NaN`/`Infinity`)를 방어해 캐시 키 오염을 방지했습니다.
- `CreateEmptyStep`의 `laneCount`, `bpm`, `durationSeconds` 경계값 가드를 추가했습니다.
- `BuildStep`에서 `chart == null`, `Blocks`/`Rows` null, 비유한 `startMs`/`msGap`/`curTimeMs` 및 `bpm <= 0` 경계값을 방어해 Il2Cpp `Div` 필드에 비정상 부동소수점이 유입되지 않게 했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.71] - 2026-12-10

### 안전성 (`OfflineStubPatches.cs`, 51차 감사)
- `OfflineStubPatches.cs` 전역의 `Mod.Log` 호출을 `Mod.Log?.` null-safe 호출로 통일했습니다.
- `AppendCapture`에서 `Path.GetDirectoryName(CaptureFilePath)` null/빈 문자열 가드를 추가하고, `Send`/`SendAuth` 온라인 응답 캡처 래퍼의 `orig?.Invoke(res)` null-safe 호출을 보강했습니다.
- `CommonUtil.SetPlayLogAtServer` 로그 출력 시 `songID ?? "(null)"` 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.70] - 2026-12-10

### 업데이트 내성 · 안전성 (`SafePatcher.cs`, `Mod.cs`, 50차 감사)
- `SafePatcher.ApplyAll`에 `harmony == null` 가드 및 `AccessTools.GetTypesFromAssembly` 반환 배열 내 `null` 타입(게임 업데이트로 일부 interop 타입 로드 실패 시 `ReflectionTypeLoadException` 결과) 필터링을 추가했습니다.
- `SafePatcher.WalkJittable`에 `type == null` 및 `nested == null` 가드를 추가하고, `SafePatcher.cs`와 `Mod.cs`의 로깅 호출을 `Mod.Log?.` null-safe 호출로 통일했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.69] - 2026-12-10

### 안전성 · 문서 동기화 (`PIURiseSkeleton/Mod.cs`, `AGENTS.md`, `README.md`, 49차 감사)
- `PIURiseSkeleton/Mod.cs`의 `MainStage.Start`·`MainStage.SaveResult` 패치에 `try/catch` 예외 격리와 `Log?.` null-safe 호출을 보강했습니다.
- `AGENTS.md` 및 `README.md`의 최신 버전 표기를 `v0.3.69`로 동기화했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.68] - 2026-12-10

### 안전성 · 성능 (`SongTableInjectorPatches.cs`, 48차 감사)
- `InjectIntoTable`, `Mk2SongLoader_CacheSongTable_Patch.Postfix`, `MainStation_GAMESTART_Patch.Postfix`에서 IL2CPP 딕셔너리 `ContainsKey` + 인덱서 2회 조회를 `TryGetValue` 1회와 null 가드로 통합했습니다.
- `LoadOrGetJacket`에서 텍스처가 회수된 캐시 스프라이트(`cached != null && cached.texture == null`)를 제거할 때 고아 `Sprite` 래퍼를 `UnityEngine.Object.Destroy`로 정리하도록 보강했습니다.
- `ModConfig` 항목 접근에 `?.Value` null 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.67] - 2026-12-10

### 안전성 (`NoteVisualPatches.cs`, 47차 감사)
- `ReloadCustomNotesIfFolderChanged`에서 캐시된 `_customLaneSprites` 중 파괴되었거나 내부 `texture == null`인 스프라이트가 있으면 폴더 타임스탬프와 무관하게 재로드하도록 보강했습니다.
- `ApplyVisuals`에서 프레임당 1회 `Camera.main` 조회 시 Unity 생존 검사(`mainCam != null ? mainCam : null`)로 정규화해, 파괴된 카메라 참조가 노트 루프에 전달되지 않게 했습니다.
- `LateUpdateHooks.Sync`에 `Mod.Log?.` null 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.66] - 2026-12-10

### 안전성 · 리소스 정리 (`InGameOverlayUI.cs`, 46차 감사)
- `EnsureSprites`에서 텍스처가 회수되어 스프라이트를 재생성할 때, 고아 `Sprite` 래퍼 객체가 남지 않도록 `DestroyOrphanSprite`로 기존 객체를 정리한 뒤 새로 생성하게 했습니다.
- `UpdateOverlay`의 키뷰어 입력 테이블 캐시(`_cachedKeyTables`) 갱신 조건에 `K5 == null` 검사를 추가해, 첫 프레임에 `GameInputManager` 키 테이블이 아직 비어 있었더라도 이후 프레임에 정상 재수집되도록 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.65] - 2026-12-10

### 안전성 · 성능 (`GameplayOptionPatches.cs`, 45차 감사)
- `ResolveNoteSfxKey`에서 `_buffers` 조회를 `TryGetValue` 1회로 통합해 IL2CPP 딕셔너리 중복 조회를 제거했습니다.
- `PlayBase_CoShowNoMiss_MoveNext_Patch`의 `TargetMethod` 재호출 시 캐시된 리플렉션/델리게이트 필드를 초기화하고, `Prefix` 진입 시 `__instance == null` 가드를 추가했습니다.
- `Mod.Log?.` null-safe 호출을 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.64] - 2026-12-10

### 안전성 (`CustomMediaPatches.cs`, 44차 감사)
- `VideoHandlers.Detach`에서 `vp is not null` 대신 Unity 생존 검사(`vp != null`)를 사용해 이미 파괴된 `VideoPlayer`의 이벤트 해제 예외를 방지했습니다.
- `GetAudioIl2Cpp`에서 프리페치 `Task`가 실패했을 때 `e.Read = null`로 비워 실패한 작업 참조가 남지 않도록 보강하고, 이미 준비된 프리뷰 영상을 재사용할 때도 `_previewHandlers.Detach()`로 이전 핸들러를 정리했습니다.
- `ModConfig` 항목 접근 전반에 `?.Value` null 가드를 적용했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.63] - 2026-12-10

### 성능 · 안전성 (`CustomMarathonPatches.cs`, 43차 감사)
- `PickNextRandomSong`에서 미플레이 곡 후보 `List<CustomPack>` 할당을 저수지 샘플링(Reservoir Sampling)으로 제거했습니다.
- `StartNextMarathonSong`에서 `db.songTable`의 `ContainsKey` + 인덱서 2회 조회를 `TryGetValue` 1회와 `song == null` 가드로 통합했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.62] - 2026-12-10

### 안전성 · 성능 (`CustomChannelPatches.cs`, 42차 감사)
- `GetCustomChannelSprite`에서 `_customLabelSelected`·`_customLabelUnselected` 캐시 확인 시 내부 `spr.texture != null`까지 검사하는 `IsSpriteAlive`를 적용해, 텍스처가 회수되어도 CUSTOM 탭 라벨이 투명해지지 않고 재생성되도록 보강했습니다.
- `new Color32[w * h]`의 중복 0 초기화 루프를 제거하고, `_channelCache` 조회를 `TryGetValue` 1회로 통합했으며, `ModConfig.CustomEnabled?.Value`·`Mod.Log?.` null 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.61] - 2026-12-10

### 성능 · 안전성 (`OfflineStubPatches.cs`, 41차 감사)
- `AppendCapture`에서 필드 5개마다 개별 `StringBuilder`와 문자열을 조립하던 `JsonString`을 단일 `StringBuilder`에 직접 쓰는 `AppendJsonString`으로 통합해 캡처 로그 할당을 줄였습니다.
- `SendAuth`·`Send`의 `ModConfig.CaptureOnlineResponses?.Value == true` 및 `InvokeGuarded`의 `Mod.Log?.Warning`에 `null` 가드를 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.60] - 2026-12-10

### 성능 · 안전성 (`CustomPackManager.cs`, 40차 감사)
- `FindBgm`, `FindJacket`, `FindInfoTxt`, `FindFirstByExt`의 `Where`/`FirstOrDefault`/`ToArray` LINQ 호출과 `System.Linq` 의존을 직접 루프 및 `AsSpan()` 비교로 대체해 부팅 스캔 시 대량 파일 폴더의 할당을 줄였습니다.
- `ResolveBySongId`, `Resolve`에 `ModConfig.CustomEnabled?.Value != true` 가드를 추가하고, `ScanHeaderLines`·`ReadInfoTxt`·`SongIdRegistry.Load`의 줄 순회에 `null` 가드를 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.59] - 2026-12-10

### 성능 · 안전성 (`ChartModel.cs`, 39차 감사)
- `ParseBms`의 `#WAVxx` 홀드 키음 판별에서 매 줄마다 `ToLowerInvariant`/`Replace`로 4개 이상 문자열을 할당하던 부분을 `stackalloc` + `ReadOnlySpan<char>` 기반 `ClassifyHoldWav`로 대체해 키음 수가 많은 BMS 파싱 시 힙 할당을 대폭 줄였습니다.
- `ParseUcs` 헤더 키/값 파싱 및 `ParseBms` `#BPM` 값 파싱에 `ReadOnlySpan<char>` 슬라이스를 적용하고, `ParsedChart.TotalRows`와 행 루프에 `null` 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.58] - 2026-12-10

### 안전성 · 할당 최적화 (`SaveCustomConfig.cs`, 38차 감사)
- `ParseLines`에 `lines`/`raw` `null` 가드를 추가하고, `ReloadIfChanged`의 `finally` 블록에서 `_invalidEntries`를 정리해 예외 발생 시에도 임시 오류 목록이 남지 않도록 개선했습니다.
- `ParseColor`에서 `#RRGGBB`/`#RRGGBBAA` 및 `R,G,B[,A]` 파싱 시 `Substring`/`Trim` 문자열 할당 대신 `ReadOnlySpan<char>` 슬라이스를 사용하도록 개선했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.57] - 2026-12-10

### 성능 · 안전성 (`PngDecoder.cs`, `CustomChartParsers.cs`, 37차 감사)
- `PngDecoder.Decode`에서 압축 해제·필터 복원용 임시 버퍼 `raw`를 매번 LOH에 새로 할당하지 않고 `ArrayPool<byte>.Shared.Rent/Return`으로 재사용하도록 개선했습니다.
- `CustomChartParsers.BuildStep`에서 행 문자열 `rowStr`이 `null`이어도 `NullReferenceException` 없이 빈 레인(`'.'`)으로 처리되도록 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.56] - 2026-12-10

### 성능 · 안전성 (`SafePatcher.cs`, 36차 감사)
- `SafePatcher.ApplyAll`에서 어셈블리 타입 목록(`allTypes`)을 1회만 조회해 패치 적용과 도우미 사전 JIT 점검이 재사용하도록 개선하고, `System.Linq` 의존 및 실패 그룹 요약 문자열의 LINQ 할당을 `StringBuilder` 루프로 제거했습니다.
- `SafePatcher.DescribeRoot`에 `null` 예외 가드를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.55] - 2026-12-10

### 안전성 (`ModConfig.cs`, `Util.cs`, 35차 감사)
- `ModConfig.ResolvedCustomRoot`에서 `Path.Combine`과 `Path.IsPathRooted` 호출까지 `try/catch`로 감싸, `MelonPreferences.cfg`의 `CustomRootFolder`에 잘못된 경로 문자가 들어있어도 예외 대신 기본 `hwa` 경로로 안전하게 폴백하도록 보강했습니다.
- `Util.DecodeSmart`, `Util.TryDecodeUtf8Strict`, `Util.SplitLines`에 `null`/빈 입력 가드를 추가하고, `Util.ReadFirstLinesSmart`에서 `maxLines <= 0`, `maxBytes <= 0`, 빈 파일 시 불필요한 버퍼 할당 없이 즉시 반환하도록 개선했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.54] - 2026-12-10

### 안전성 (`InGameOverlayUI.cs`, 34차 감사)
- `EnsureSprites`에서 `_sprWhite`·`_sprCapsule`·`_sprDiamond` 캐시 확인 시 `IsSpriteAlive`(스프라이트 및 내부 `texture != null`)를 검사해, 텍스처가 회수된 경우에도 판정바가 투명하게 깨지지 않고 재성성되도록 보강했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.53] - 2026-12-10

### 안전성 · 부팅 최적화 (33차 감사)
- **`LoadOrGetJacket` 자켓 텍스처 생존 검사 (`SongTableInjectorPatches.cs`)**: 캐시 히트 시 `cached != null`뿐 아니라 `cached.texture != null`까지 검사하고, 파괴된 항목은 캐시에서 제거해 재로드되도록 보강했습니다.
- **`SafePatcher.ApplyAll` LINQ 제거**: 패치 타입 수집·정렬에서 `Where`/`OrderBy`/`ToList`를 직접 루프와 `List.Sort`로 대체했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.52] - 2026-12-10

### 버그 수정 · 성능 (`CustomPackManager.cs`, 32차 감사)
- `SongIdRegistry.SaveIfChanged()`가 `song_ids.json` 저장 성공 후 `_changed = false`로 초기화하지 않아 이후 재스캔마다 동일 파일을 불필요하게 다시 쓰던 문제를 수정했습니다.
- 저장 시 `_byKey.OrderBy(...)` LINQ 정렬을 `List.Sort`로 대체해 할당을 줄였습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.51] - 2026-12-10

### 성능 (`Sprite.Create` FullRect 최적화, 31차 감사)
- 자켓(`SongTableInjectorPatches`), 노트 스킨(`NoteVisualPatches`), 커스텀 채널 라벨(`CustomChannelPatches`), 인게임 판정바/마스크(`InGameOverlayUI`) 5곳의 `Sprite.Create`에 `SpriteMeshType.FullRect`를 지정해 `Tight` 윤곽 메시 생성 부하를 제거했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.50] - 2026-12-10

### 인수인계 문서
- `AGENTS.md` 불변 규칙: 통신 관문(`Send`/`SendAuth`) 예외 시 오프라인 차단·온라인 진행(v0.3.43), 새 빌드 검증 때 `Mod` 열거형 기대값(`ExpectedJudgeNames`·`VerifiedJudgeNameCount`·`ExpectedNetCommandNames`) 갱신(v0.3.42·v0.3.49), 버전 원본은 `Mod.cs` 하나(v0.3.48)를 반영했습니다.
- `hooks.md` §5 업데이트 점검 7단계에 열거형 기대값 갱신을 넣었습니다.
- `environment-and-offline.md`에 MelonLoader 런타임이 Invariant 모드(`Microsoft.NETCore.App 6.0.36`)라는 사실을 적었습니다.
- `verification-history.md`에 v0.3.41~v0.3.50 중 플레이가 필요한 미실기 항목을, `PROGRESS.md` 다음 할 일에 4l(설정 오타·앨범 안 `override`·무손실 JPEG 썸네일 실기)을 추가했습니다.

### 정리
- 머지된 감사 브랜치는 모두 지웠고 원격 추적 브랜치를 정리했습니다(`git remote prune`). 코드 변경은 버전 번호뿐입니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`). v0.3.49 실기 부팅 결과는 v0.3.49 항목 참고.

## [0.3.49] - 2026-12-10

### 버그 수정 (`Mod.cs`)
- v0.3.42에서 넣은 열거형 점검이 "값이 끝에 추가됐다"를 **대조한 이름 수**와 비교해, 1.6.0부터 이름이 17개인 `JUDGE`(모드는 0~4만 대조)에 업데이트가 없는데도 부팅마다 `[Build] JUDGE 열거형에 검증 빌드보다 값 12개가 끝에 추가됐습니다` 정보 줄을 남겼습니다(동작 영향 없음). 이제 1.6.0 전체 이름 수(`JUDGE` 17, `NetCommand` 42)와 `Enum.GetNames` 수를 비교하고, 다를 때만 `… 열거형 이름 수가 검증 빌드와 다릅니다(17 → N …)`를 남깁니다.

### 인수인계 문서
- `dead-ends.md`에 이 오탐(일부만 대조하는 열거형은 전체 이름 수를 따로 둘 것)을, `hooks.md` §5·`rationale.md`에 바뀐 정보 줄 형식을, `verification-history.md`에 실기 부팅 결과를 기록했습니다.

### 검증
- 실기 부팅(독립 사본 1.6.0, `OfflineMode=1`, v0.3.48 DLL): `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`, `사전 JIT 점검 통과 — 메서드 450개`, `NetCommand` 순서 경고 없음, `SteamManager.CheckTicket 가로챔`, `[Config]` 해석 불가 경고 없음, 파일 캐시 예열 완료. 여기서 `JUDGE` 오탐 정보 줄을 발견.
- 실기 재부팅(v0.3.49 DLL): 오탐 정보 줄 없음 확인(아래 기록).
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.48] - 2026-12-10

### 도구 (`PIURiseCustom.csproj`, `tools/release.ps1`)
- 빌드 때 `Mod.cs`의 `Version` 상수를 읽어 DLL 파일 버전·제품 버전으로 넣습니다. 예전엔 `1.0.0.0`이라 배포된 `PIURiseCustom.dll`이 어느 버전인지 파일 속성으로 알 수 없었습니다. 버전 원본은 여전히 `Mod.cs` 하나입니다.
- `release.ps1`이 게시 전에 ① 산출 DLL 파일 버전이 `Mod.cs` 버전과 같은지(오래된 산출물 게시 방지) ② `PIURiseSkeleton`이 `-warnaserror`로 빌드되는지 ③ CHANGELOG 해당 항목 본문이 비어 있지 않은지 확인하고, 하나라도 어긋나면 멈춥니다.

### 인수인계 문서
- `rationale.md`에 버전 원본을 `Mod.cs`에 두고 csproj가 읽어 쓰는 이유와 게시 전 검사 목록을 추가했습니다.

### 검증
- `release.ps1`(패키지 모드)로 새 검사 3종 통과, 산출 DLL 파일 버전 `0.3.48.0` 확인.
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.47] - 2026-12-10

### 버그 수정 (`CustomPackManager.cs`)
- 덮어쓰기 슬롯 조회용 폴더 이름 키에 앨범 안 곡 폴더까지 이름만으로 등록돼, `hwa/<앨범>/override/`라는 곡이 있으면 **모든 공식 곡**의 차트·음원·BGA·자켓이 그 곡으로 바뀌었고 `hwa/<앨범>/<공식 곡 ID>/`는 그 공식 곡을 덮어썼습니다. 같은 이름 곡 폴더가 여러 앨범에 있으면 마지막 것이 이기는 충돌도 있었습니다. 이제 이름 키는 `hwa/` 바로 아래 폴더만 등록하고, 앨범 곡은 `앨범/폴더` 키로만 찾습니다. 앨범 안의 `override`·숫자 이름 폴더는 일반 커스텀 곡으로 등록하며 그렇다고 한 줄 알립니다.

### 문서
- README `hwa/` 구조 설명과 `pipeline-and-release.md`에 공식 곡 덮어쓰기 슬롯(`hwa/override/`, `hwa/<공식 곡 ID>/`) 규칙을 처음 적었습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`). 현재 팩(`hwa/` 바로 아래 곡 1개)은 등록 키가 바뀌지 않습니다.

## [0.3.46] - 2026-12-10

### 부팅 스캔 병목 (`CustomPackManager.cs`)
- 곡/앨범 폴더 판별(`IsSongFolder`·`HasStrongSongFile`), 음원 2순위 탐색, 자켓 폴백, 로딩 썸네일 후보에서 파일마다 `Path.GetExtension(f).ToLowerInvariant()` 문자열을 새로 만들고 LINQ `Contains`로 찾던 것을, `Path.GetExtension(ReadOnlySpan<char>)`로 한 번만 잘라 대소문자 무시 비교하도록 바꿨습니다(같은 확장자 규칙이라 판정 동일). 미리듣기 제외·`bg`/`bg_` 제외 판정도 소문자 사본 없이 span으로 비교합니다.

### 검증
- 오프라인 대조(net6 + Invariant, 함수 원문 추출): 키음 0~3,000개 + 차트·음원·자켓·영상·txt 조합 7개 폴더에서 폴더 판별·강한 파일·음원·자켓 결과 기존과 차이 0.
- 키음 `.wav` 3,000개 폴더 판별 2종: 0.743ms·328KB → 0.319ms·0KB, 자켓 폴백·스템 색인 포함 1.124ms·819KB → 0.606ms·397KB(200회 평균).
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.45] - 2026-12-10

### 팩 스캐너 (`CustomPackManager.cs`)
- 이미지 헤더 크기 읽기(`TryReadImageDimensions`)가 JPEG 프레임 시작 마커를 SOF0~SOF2(`C0`~`C2`)만 봤습니다. 무손실·계층·산술 부호화 JPEG(`C3`, `C5`~`C7`, `C9`~`CB`, `CD`~`CF`)는 크기를 못 읽어 16:9 로딩 썸네일 후보와 자켓 크기 판정(`SongTableInjectorPatches`)에서 빠졌습니다. 이제 `DHT(C4)`·`JPG(C8)`·`DAC(CC)`를 뺀 모든 SOFn을 읽습니다(배치는 모두 정밀도 1 + 높이 2 + 너비 2바이트).

### 검증
- 오프라인 대조: Pillow로 만든 JPEG 60개(5가지 크기 × 기본·프로그레시브·최적화·EXIF·70KB ICC, 그리고 기본 파일의 SOF 마커를 7종으로 바꾼 35개)를 기존·수정 함수로 읽어 기대 크기와 비교 — 기존 25/60, 수정 60/60, 기존에 맞던 25개는 결과 동일.
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.44] - 2026-12-10

### 설정 (`SaveCustomConfig.cs`)
- `JudgmentBarSide`에 알 수 없는 값을 넣으면 예전엔 별도 경고를 내고 `Center`로 되돌렸습니다. 이제 다른 항목처럼 **직전 값을 유지**하고 로드 끝의 `[Config] 해석할 수 없는 값 N개` 한 줄에 모읍니다(핫리로드 중 오타 하나로 쓰던 위치가 바뀌지 않음). 빈 값은 직전 값 유지, 한글 `왼쪽`/`오른쪽`/`가운데`(`중앙`)도 받습니다.
- 색을 `R,G,B,A`로 적을 때 알파만 숫자가 아니면 예전엔 조용히 직전 색을 썼습니다. 이제 `해석할 수 없는 값`으로 보고합니다.
- 경고 안내문에 `JudgmentBarSide는 Left/Right/Center`를 덧붙였습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.43] - 2026-12-10

### 오프라인 가드 (`OfflineStubPatches.cs`)
- 서버 통신 관문 `NetworkManager.Send`·`SendAuth`의 Prefix 본문을 `PrefixCore`로 옮기고 전체를 `try/catch`로 감쌌습니다. 스텁 응답 조립·로그·캡처 래핑 중 예상 못 한 예외가 나도, 오프라인이면 전송을 차단하고 `{}`로 콜백하며(fail-closed) 온라인이면 원본대로 진행합니다. 예전엔 이 경우 원본 실행 여부가 Il2CppInterop 트램펄린 기본 처리에 맡겨져 오프라인에서 실제 서버로 나가거나 콜백이 불리지 않아 화면이 멈출 수 있었습니다. 처음 한 번만 `[OfflineStub] … 관문 처리 중 예외` 오류를 남깁니다.

### 인수인계 문서
- `rationale.md`에 관문 Prefix 예외 처리 방침(오프라인 차단 / 온라인 진행)과 이유를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`). 정상 경로의 동작은 바뀌지 않습니다(패치 클래스·대상 메서드 수 동일).

## [0.3.42] - 2026-12-10

### 업데이트 내성 (`Mod.cs`)
- 부팅 때 interop `NetCommand` 열거형 0~41의 이름을 1.6.0 덤프 기준과 대조합니다. 오프라인 스텁 응답 표와 `[OnlineGuard]` 결과 전송 목록은 명령을 숫자로 컴파일해 두므로, 게임 업데이트로 중간에 명령이 끼면 패치는 정상 적용된 채 다른 명령에 스텁·보류가 걸릴 수 있습니다. 다르면 `[Build] NetCommand 열거형 순서가 검증 빌드와 다릅니다` 경고를, 끝에 값만 추가됐으면 정보 줄을 남깁니다(동작은 바꾸지 않음).
- `JUDGE` 점검(v0.3.39)과 같은 공용 함수 `VerifyEnumLayout`으로 합쳤습니다(`JUDGE`도 끝에 값이 추가되면 정보 줄).

### 인수인계 문서
- `hooks.md` §5에 새 경고 신호와 대응(`Mod.ExpectedNetCommandNames` 갱신 후 두 목록 재대조, 고치기 전 온라인 접속 금지)을, `rationale.md`에 이유를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.41] - 2026-12-10

### 업데이트 내성 (`SaveCustomConfig.cs`, `CustomPackManager.cs`)
- 문자열 리터럴 비교(`StartsWith("#")`, `EndsWith("\n")`, `StartsWith("bg_")` 등)를 `char` 비교·`StringComparison.Ordinal`로 바꿨습니다. 게임의 MelonLoader 런타임은 `System.Globalization.Invariant=true`라 지금은 결과가 같지만, 이 설정이 꺼지면 ICU 문화권 비교에서 `"…\r\n".EndsWith("\n")`가 `false`가 되어 `config.txt` 새 키 덧붙이기에 빈 줄이 하나 더 붙습니다.

### 인수인계 문서
- `rationale.md`: MelonLoader 런타임 Invariant 모드 확인 근거(runtimeconfig, `Runtime Type: net6`, 6.0.36)와 서수 비교 통일 이유, .NET 6 Invariant 모드 대소문자 변환이 ASCII만 바꾼다는 점을 추가했습니다.

### 검증
- 같은 설정(net6 + Invariant)의 콘솔 프로그램으로 `"A=1\r\n".EndsWith("\n") == True` 확인(현재 게임 동작 불변).
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.40] - 2026-12-09

### 인수인계 문서
- `rationale.md`: 인코딩 판별을 예외 없이 하는 이유와 U+FFFD 판정의 전제(새 코드 페이지를 넣을 때 확인할 것, v0.3.37~v0.3.38), 열거형 값을 이름으로 대조하는 이유(숫자로 컴파일된 상수는 패치 적용·사전 JIT으로 못 잡음, v0.3.39)를 추가했습니다.
- `verification-history.md`: v0.3.39 실기 부팅 결과(66/66, 사전 JIT 441개, `JUDGE` 점검 경고 없음, `CheckTicket` 가로챔)와, 부팅 로그의 `[Il2CppInterop] Class::Init signatures have been exhausted` 경고가 첫 실행부터 나오던 메시지임을 기록했습니다.

### 검증
- 실기 부팅(독립 사본 1.6.0, `OfflineMode=1`, v0.3.39 DLL): `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`, `사전 JIT 점검 통과 — 메서드 441개`, `CheckTicket 가로챔`, `JUDGE` 열거형 점검 통과.
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`). 코드 변경은 버전 번호뿐입니다.

## [0.3.39] - 2026-12-09

### 업데이트 내성 강화 (`Mod.cs`)
- **JUDGE 열거형 순서 점검**: 모드는 판정 값을 숫자(`(JUDGE)0`=Perfect … 4=Miss)로 컴파일해 두므로, 게임 업데이트로 열거형 순서가 밀리면 패치는 모두 정상 적용되는데 판정 집계(`MainStage.SaveResult` 로그·오버레이)와 AutoPlay의 Perfect 주입만 조용히 틀어질 수 있었습니다. 이제 부팅 때 MelonLoader가 다시 만든 interop 열거형의 0~4 이름을 1.6.0 기준(`ePerfect`/`eGreat`/`eGood`/`eBad`/`eMiss`)과 대조해, 다르면 `[Build] JUDGE 열거형 순서가 검증 빌드와 다릅니다 …` 경고를 남깁니다(동작 변경 없음, 점검 실패도 격리).

### 문서
- `docs/hooks.md` §5 업데이트 점검 신호에 위 경고와 대응 위치를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.38] - 2026-12-09

### 부팅 병목 해결 (`Util.cs`)
- **예외 없는 CP949/CP932 판별**: UTF-8이 아닌 파일은 CP949 → Shift-JIS 순으로 디코딩을 시도하는데, 코드 페이지 디코더가 `ExceptionFallback`이라 Shift-JIS(일본어) 파일은 CP949 시도에서 매번 예외를 던졌습니다. 이제 잘못된 바이트를 U+FFFD로 바꾸는 디코더를 쓰고 결과에 U+FFFD가 있으면 "이 인코딩이 아님"으로 판단합니다(v0.3.37의 UTF-8 판별에 이어 인코딩 판별 전 구간에서 예외 제거).
- 오프라인 대조(CP949·CP932 각각 무작위 바이트 20만 건 + 2바이트 조합 전수 65,536건 + 실제 곡 파일, 총 531,076건): 판정·디코딩 문자열 불일치 0건, 판별 시간 4,548ms → 123ms.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.37] - 2026-12-09

### 부팅 병목 해결 (`Util.cs`, `SaveCustomConfig.cs`)
- **예외 없는 UTF-8 판별**: 텍스트 인코딩 자동 판별이 UTF-8이 아님을 `DecoderFallbackException`으로 알아내, EUC-KR/Shift-JIS로 저장된 `info.txt`·BMS가 많은 팩은 부팅 스캔에서 파일마다 예외를 치렀습니다. 이제 `Utf8.ToUtf16(replaceInvalidSequences: false)`의 상태 코드로 같은 규칙(잘못된 바이트·과잉 표현·서로게이트 거부)을 판별하고, 디코딩 버퍼는 `ArrayPool`에서 빌립니다. `config.txt` 인코딩 확인도 같은 헬퍼를 씁니다.
- 오프라인 대조(실제 곡 파일 + 경계 사례 8건 + 무작위 바이트 20,000건): 판별 결과·디코딩 문자열 불일치 0건, 비UTF-8 17,868건 기준 판별 시간 298ms → 3.7ms.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.36] - 2026-12-09

### 차트 진단 (`ChartModel.cs`)
- **UCS 타이밍 헤더 오류 경고**: `:BPM=`·`:Delay=`·`:Beat=`·`:Split=` 값이 숫자가 아니면(쉼표 소수점, 글자 섞임) 예전엔 조용히 무시되고 이전 블록 값으로 이어져 싱크만 어긋났습니다. 이제 개수와 첫 줄을 `[UCS Parser] … 숫자로 읽을 수 없는 타이밍 헤더` 경고로 한 번 알립니다. 변환 결과는 같습니다.

### 업데이트 내성 (`CustomChartParsers.cs`)
- `BuildStep`이 블록의 `Split`·BPM·Delay를 한 번 더 검사해(Split≥1, 유한값), 파서가 바뀌어도 0 나누기나 NaN 시각이 게임 `Step_t`로 넘어가지 않게 했습니다. 현재 파서 출력에서는 결과가 같습니다.

### 마라톤 (`CustomMarathonPatches.cs`)
- **배너 생성 실패 격리**: 결과창 진행 배너 생성이 실패하면 예전엔 예외를 조용히 삼켜 반쯤 만든 캔버스가 남을 수 있었습니다. 이제 객체를 지우고 경고 1회 후 이번 실행 동안 배너만 끕니다. Enter/Esc와 자동 진행 타이머는 그대로 동작합니다.
- `ResultUI.DoEscape` 관문 Prefix를 한 줄 식으로 정리했습니다(동작 동일).

### 문서
- README 문제 해결 표에 UCS 타이밍 헤더 경고 행을 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.35] - 2026-12-06

### 업데이트 점검 문서화 (`docs/hooks.md`)
- 업데이트 점검 절차(§5)의 로그 신호 목록에 이번 감사 시리즈에서 생긴 경고 3종을 추가했습니다: `[Patch] … 대상 메서드 0개`(v0.3.26), `[CustomChannel] 게임이 채널 값 99을(를) 정의…`(v0.3.32), `[OnlineGuard] 목록에 없는 쓰기 명령 …`(v0.3.34)과 각각의 대응 방법.

### 릴리즈 도구 (`tools/release.ps1`)
- **게시 후 에셋 검증**: `gh release create` 직후 `gh release view --json assets`로 `PIURiseCustom.dll`이 실제로 붙었는지 확인하고, 없으면 재업로드 명령과 함께 실패로 끝냅니다(업로드가 끊겨 DLL 없는 릴리즈가 남는 것 방지).
- **지난 노트 초안 자동 정리**: `dist\`의 이전 버전 `release-notes-v*.md`를 지우고 최신 DLL과 이번 노트만 남깁니다.

### 스켈레톤 (`PIURiseSkeleton`)
- `PIURiseCustom`과 함께 로드되면 `OnLateInitializeMelon`에서 경고를 남깁니다(같은 메서드에 판정 집계 훅이 두 벌 걸리는 동시 배치 금지 규칙을 런타임에서도 알림, 동작 변경 없음).

### 인수인계 문서
- `dead-ends.md`에 보류한 최적화(빈 칸 `Note` 객체 공유)와 보류 사유·선행 조건을 기록했습니다.
- `verification-history.md`에 v0.3.35 실기 부팅 확인 결과와 v0.3.26~v0.3.35 변경분의 실기 확인 항목을 추가했습니다.

### 검증
- 실기 부팅(독립 사본 1.6.0, `OfflineMode=1`): `파일 지문 일치`, `Harmony 패치 66/66개 적용 완료`, `사전 JIT 점검 통과 — 메서드 439개`, `PIURiseCustom v0.3.35 loaded`, `CheckTicket 가로챔` 확인.
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`), `release.ps1` PowerShell 구문 분석 통과.

## [0.3.34] - 2026-12-06

### 업데이트 내성 강화 (`OfflineStubPatches.cs`)
- **미등록 쓰기 명령도 `[OnlineGuard]` 대상**: `OfflineMode=0`에서 커스텀 곡·AutoPlay·AllPerfect 결과를 서버로 보내지 않는 보호가 고정 목록 14종에만 걸려, 게임 업데이트로 새 기록 전송 명령(예: `setXxxResult`)이 생기면 그대로 서버로 나갈 수 있었습니다. 이제 목록에 없는 `NetCommand`도 이름이 쓰기 동사(`set`/`add`/`update`/`claim`/`submit`/`save`/`post`)로 시작하면 결과 전송으로 간주해 보류하고, 처음 만난 명령은 `[OnlineGuard] 목록에 없는 쓰기 명령 …` 경고로 목록 점검을 알립니다. 장비 저장(`setPlayerEquip`)은 명시적으로 제외했고, 공식 곡 일반 플레이에는 영향이 없습니다.
- 현재 빌드(1.6.0) interop `NetCommand` 43종을 대조해, 새 규칙으로 추가 보류되는 기존 명령은 0개임을 확인했습니다(`buyHighlight`/`trialDlcPlay`/`trialWorldMaxPlay`/`tryampassConnect`는 쓰기 동사가 아니어서 영향 없음).

### 인게임 핫패스 최적화 (`InGameOverlayUI.cs`)
- **판정 창 값 캐시**: 판정마다 `JudgeTiming.Perfect`·`Interval`을 IL2CPP로 2~3번 읽던 것을, 래퍼의 네이티브 포인터(관리 필드)가 바뀔 때만 읽도록 바꿨습니다(스테이지마다 초기화). 판정 창 읽기도 오버레이 존재 확인 뒤로 옮기고 `try` 안으로 넣어 격리했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.33] - 2026-12-06

### 인게임 핫패스 최적화
- **판정바 수집 조건 순서 (`GameplayOptionPatches.cs`)**: 판정마다 불리는 `PUMPPlayer.JudgeLine` Prefix가 판정바 설정을 보기 전에 Unity 객체 비교 2회(IL2CPP 호출)부터 하던 것을, 관리 값(`EnableJudgmentBar`·등급 범위)을 먼저 보도록 바꿨습니다. 판정바를 끈 사용자는 판정당 IL2CPP 호출이 0이 됩니다.
- **노트 생성 훅 조기 반환 (`NoteVisualPatches.cs`)**: 노트가 생길 때마다 불리는 상시 훅 `SpliteScript.Init` Postfix가 `CustomNotes=0`이어도 Unity 비교와 `Split` 읽기를 하던 것을 설정 확인 뒤로 옮겼습니다.

### 기능 개선 (`NoteVisualPatches.cs`)
- **커스텀 노트 스킨 다시 읽기**: `CustomNotes/` 폴더를 한 번 읽으면(빈 폴더였어도) 게임을 다시 켤 때까지 그대로였던 것을, 폴더 수정 시각이 바뀌면(PNG 추가·삭제·이름 변경) 다음 곡 시작 때 이전 스프라이트·텍스처를 `Destroy`하고 다시 읽도록 했습니다. 스킨 PNG도 공유 읽기(`ReadAllBytesShared`)로 엽니다.

### 문서
- `README.md` 비주얼 모디파이어 항목에 `CustomNotes/` 파일 이름 규칙과 다시 읽기 동작을 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.32] - 2026-12-06

### 업데이트 내성 강화 (`CustomChannelPatches.cs`)
- **CUSTOM 채널 값 충돌 방지**: CUSTOM 탭은 게임 enum에 없는 `Channel` 값 99를 상수로 써 왔습니다. 게임 업데이트로 99번 채널이 새로 생기면 공식 채널과 CUSTOM 목록이 섞이므로, 부팅 후 처음 쓸 때 interop enum(게임 메타데이터에서 생성)을 확인해 정의되지 않은 값을 99부터 위로 찾아 씁니다. 99가 아니게 되면 `[CustomChannel] … 채널 값` 경고로 업데이트를 알립니다.

### 코드 정리
- **스프라이트 대입 도우미 통합**: `CustomChannelPatches`의 중복 도우미(`SetSpriteOnlyIfChanged`)와 수동 포인터 비교 2곳을 `SongTableInjectorPatches.SetSpriteIfChanged(img, sprite, resetColor: false)` 하나로 합쳤습니다(채널 라벨은 게임 틴트를 유지하도록 색 초기화 생략). 동작은 같습니다.

### 감사
- `CustomMarathonPatches`: 결과창 소멸·Esc/Enter 입력 폴백·자동 진행 실패 경로를 재점검했고 변경이 필요한 결함은 없었습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.31] - 2026-12-06

### 미디어 I/O 견고성 (`CustomMediaPatches.cs`)
- **음원 공유 읽기·길이 검증**: 선곡 미리 읽기와 메인 스레드 폴백 모두 `File.ReadAllBytes` 대신 `Util.ReadAllBytesShared`(`FileShare.ReadWrite | Delete`)로 읽어, 오디오 편집기·플레이어가 음원을 열어 둔 상태에서도 커스텀 BGM이 원본으로 폴백되지 않게 했습니다. 미리 읽은 바이트 길이가 현재 파일 크기와 다르면(읽는 도중 파일이 바뀜) 다시 읽어 잘린 음원이 FMOD에 들어가지 않게 했습니다.

### 성능 (`PngDecoder.cs`)
- **IDAT 버퍼 선할당**: 압축 IDAT를 모으는 `MemoryStream`을 파일 크기(상한 64MB)로 미리 잡아, 큰 자켓·로딩 썸네일 PNG에서 두 배씩 늘리며 복사하던 재할당(LOH 할당 여러 번)을 백그라운드 디코딩 1건당 1회로 줄였습니다. 디코딩 결과는 동일합니다.

### 확인
- BGA·프리뷰 영상 `file://` URL이 `#`·`%`·공백·한글 경로를 올바르게 이스케이프하는지 .NET 런타임에서 확인했습니다(`%23`, `%25`, `%20`, UTF-8 퍼센트 인코딩).

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.30] - 2026-12-06

### 버그 수정 및 안정성 (`SongTableInjectorPatches.cs`)
- **로딩 커튼 제목 상태 키를 포인터 → 인스턴스 ID로 교체**: `IngameSongInfoUI` 제목 TMP의 원래 글꼴 크기·마퀴 비활성화 기록을 IL2CPP 포인터로 기억하던 것을 `GetInstanceID()`로 바꿨습니다. 씬 전환으로 파괴된 TMP의 주소를 새 TMP가 재사용하면 마퀴(스크롤) 컴포넌트 비활성화 스캔을 건너뛰어 긴 제목이 다시 흐르거나, 이전 객체의 글꼴 크기를 물려받을 수 있던 잠재 버그를 막습니다. 기록은 256개 상한에서 비우고 다시 채웁니다.
- **자켓·썸네일 공유 읽기**: 백그라운드 PNG 디코딩과 메인 스레드 폴백 모두 `File.ReadAllBytes` 대신 `Util.ReadAllBytesShared`(`FileShare.ReadWrite | Delete`)로 읽어, 이미지 편집기가 파일을 열어 둔 상태에서도 자켓이 "실패"로 기록돼 재시작 전까지 안 나오는 일을 막았습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.29] - 2026-12-06

### 부팅 스캔 병목 해결 (`CustomPackManager.cs`)
- **폴더별 파일 이름 색인**: 음원·미리듣기·자켓 우선 이름 탐색(5×4 + 3×4 + 10×3 = 62조합)이 조합마다 폴더 전체를 훑으며 파일마다 `GetFileNameWithoutExtension`을 새로 할당하던 것을, 폴더당 한 번 만드는 `확장자 뺀 이름 → 파일` 색인(`BuildStemIndex`) 조회로 바꿨습니다. 키음 `.wav`가 수백~수천 개인 BMS 폴더에서 곡당 수만 번이던 문자열 할당·비교가 파일 수만큼으로 줄어듭니다. 선택 결과(우선 이름 → 확장자 → 정렬 순 첫 파일)는 예전과 같습니다.
- **로딩 썸네일 탐색 상한**: 16:9 로딩 썸네일을 찾을 때 폴더의 모든 이미지 헤더를 열던 것을 정렬 순 앞 32장까지로 제한했습니다. 이미지 BGA 프레임(PNG 수백 장)이 든 BMS 폴더에서 부팅 때 파일을 수백 번 여는 일을 막습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.28] - 2026-12-06

### 차트 파서 진단 강화 (`ChartModel.cs`)
- **BMS 미지원 채널 경고**: 예전엔 조용히 버리던 채널 중 플레이 결과가 달라지는 것을 파일당 한 줄로 알립니다 — `STOP`(09, 이후 노트 타이밍이 밀림), 2P 레인(2x), 표준 롱노트 채널(5x/6x, 키음 이름 방식만 지원), 5키 밖 레인(15/17~19). "노트가 빠졌다/싱크가 밀린다"는 제보의 원인을 로그만으로 바로 가릴 수 있습니다. 변환 결과는 바뀌지 않습니다.
- **행 상한 밖 노트 개수 경고**: 비정상적으로 긴 BMS가 20만 행 상한으로 잘릴 때 상한 밖에 놓여 생략된 노트 수를 함께 기록합니다.
- **UCS 행 너비 검사**: `:Mode=`의 레인 수(5/10)와 길이가 다른 행 개수를 경고합니다(모자란 칸은 빈 칸, 넘치는 칸은 버리는 기존 동작 유지). `:Mode=` 헤더 누락·손상 파일 진단용입니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`). 행 변환 로직은 변경 없음(진단 카운터만 추가).

## [0.3.27] - 2026-12-06

### 설정 파일 진단 강화 (`SaveCustomConfig.cs`)
- **해석 불가 값 경고**: `AutoPlay=O`, `Sudden=30%`, `NoteSwaySpeed=0,8` 같은 형식 오류가 조용히 무시돼 "설정이 왜 안 먹는지" 로그로 알 수 없던 문제를 고쳤습니다. 키별로 모아 로드 끝에 `[Config] 해석할 수 없는 값 N개는 직전 값을 유지합니다: 키=값, …` 한 줄로 경고합니다(파싱 도우미 38곳에 키 이름 전달).
- **공백 뒤 `#` 인라인 주석 지원**: `Sudden=30 # 메모`가 숫자 해석 실패로 무시되던 것을 고쳤습니다. 기존 `//` 인라인 주석과 함께 처리하며, 색상값 첫 글자 `#`은 공백이 앞에 없어 보호됩니다.
- **`NoteSwayDampingTime` 상한 추가**: 하한(0.001초)만 있던 값을 `[0.001, 60]`초로 클램프해 거대한 값으로 흔들림 감쇠가 사실상 멈추는 설정을 막았습니다.

### 문서
- `README.md` 문제 해결 표에 `[Config] 해석할 수 없는 값` 행과 인라인 주석 규칙을 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.26] - 2026-12-06

### 업데이트 내성 강화
- **"대상 0개" 패치를 실패로 집계 (`SafePatcher.cs`)**: 게임 업데이트로 `TargetMethod(s)`가 아무 메서드도 찾지 못하면 Harmony가 예외 없이 0개 패치로 끝나 `AppliedCount`에 성공으로 잡히던 맹점을 막았습니다. 이제 `Patch()` 결과가 비면 실패로 처리해 그룹별 경고와 `[OnlineGuard]`/`[SaveGuard]` `Error` 승격 경로를 그대로 탑니다.
- **매 프레임 예외 경고 씬별 재허용 (`Mod.cs`)**: `OverlayUI`/`Marathon` 매 프레임 예외 경고 플래그를 씬 로드마다 리셋해, 첫 씬의 일시적 예외 하나 때문에 이후 씬에서 새로 생긴 오류가 로그에 영영 묻히지 않게 했습니다(씬당 최대 1회).

### 코드 정리
- **사전 JIT 순회 단일화 (`SafePatcher.cs`)**: 패치 클래스용(첫 실패 즉시 예외)과 도우미용(실패 수집) 사전 JIT가 같은 순회 코드를 두 벌 갖고 있던 것을 `WalkJittable` 하나로 합쳐 순회 규칙(메서드 → 생성자 → 중첩 타입, 패치 클래스 제외)이 어긋날 여지를 없앴습니다.
- **커스텀 루트 경로 정규화 (`ModConfig.cs`)**: `CustomRootFolder` 값의 앞뒤 공백·따옴표를 제거하고 `Path.GetFullPath`로 `..\` 상대 경로를 정규화해 부팅 로그의 `Root=`와 실제 스캔 경로가 같은 문자열이 되게 했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.25] - 2026-12-02

### 최종 교차 감사 및 문서 체계 정합
- **전 파일 불변 규칙 교차 검증**: 속성 기반 `[HarmonyPatch]` 66개(동적 `LateUpdate` 2개 별도)가 `docs/hooks.md` §4 표와 1:1 일치함, 값 형식(`struct`/`Nullable<T>`/`ValueTuple`) 훅 0건, `.Pointer == IntPtr.Zero` 파괴 검사 0건, `SaveCustomConfig` 속성 기본값과 `DefaultTemplate` 일치(`UnlockAllDlc=0`), `SafePatcher` 검증 빌드 상수 4개(`26399668` / `1.6.0` / `76827648` / `17858588`) 무결성을 전수 확인했습니다.
- **문서·주석 링크 전면 정합**: `docs/handover/*.md`, `docs/hooks.md`, `docs/offline_feasibility.md` 및 소스 코드 주석에 남아 있던 구형 `AGENTS.md §` 참조를 현재 허브-스포크 상대 마크다운 링크로 교체했습니다.
- **인수인계 및 사용자 문서 정돈 (`docs/handover/verification-history.md`, `README.md`)**: `verification-history.md`의 중복 제목을 제거하고 단일 줄 버전 요약 문단을 버전별 목록(`v0.3.4`~`v0.3.25`)으로 가독성 있게 정돈했습니다(내용 손실 없음). `README.md`에는 `[OnlineGuard]`/`[SaveGuard]` 오류 해결 행과 `docs/handover/`·`tools/release.ps1` 트리를 반영하고 중복 구분선을 정리했습니다.

### 저장소 및 배포 산출물 청소
- `dist/` 내 구형 `release-notes-v0.3.7.md`~`v0.3.24.md` 파일을 정리해 최신 `PIURiseCustom.dll`과 `release-notes-v0.3.25.md`만 유지합니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.24] - 2026-12-02

### 성능 및 핫패스 최적화
- **노트 비주얼 핫패스 IL2CPP 호출 추가 절감 (`NoteVisualPatches.cs`)**: `ApplyVisuals` 진입 시 `note.Split`과 `note.GetInstanceID()`를 1회만 읽어 `ApplyCustomNoteSprite`·`GetChaosMultiplier` 등에 전달하고, `NoteSwayDamping`의 `playBase._player.msCurTime`도 프레임당 1회 캐시(`_frameCurTimeMs`)로 전환했습니다.
- **오버레이 소멸 틱 차단 및 진단선 변경 감지 (`InGameOverlayUI.cs`)**: 판정바 틱이 소멸(`img == null`)된 경우 즉시 `_ticks[i].Active = false`로 꺼 매 프레임 Unity `== null` 비교를 막았습니다. `LaneCoverDebug`는 `Camera.main`·`Screen.height` 지역 캐시와 상태/Y좌표 변경 감지 후에만 `SetActive`·`anchoredPosition`을 갱신하며, `DestroyCanvas()` 시 진단선 참조·상태 캐시를 함께 초기화하고 `ResetForNewStage()`에서 `_loggedError`를 리셋합니다.
- **클리어 연출 코루틴 상태 접근 컴파일 (`GameplayOptionPatches.cs`)**: `PlayBase_CoShowNoMiss_MoveNext_Patch`가 `Expression` 델리게이트(`_getState`, `_setCurrent`)를 초기화 시 1회 컴파일해 BGM 대기 중 매 프레임 리플렉션·박싱을 제거했습니다(실패 시 기존 리플렉션 폴백, `__1__state` 부재 시 `TargetMethod`가 `null`을 반환해 `SafePatcher`가 즉시 감지).

### 안정성 및 온라인/세이브 가드 강화
- **마라톤 소멸 객체 및 예외 격리 (`CustomMarathonPatches.cs`)**: 결과창이 외부에서 파괴(`_activeResultUI == null`)되면 참조를 즉시 `null`로 비워 매 프레임 Unity 비교 누수를 막고, `ResultUI.OnShow`/`OnHide` Postfix를 `try/catch`로 격리하며 완주 종료 시 즉시 배너를 정리합니다.
- **점수 클램프·로그 널 안전·텍스처 정리 (`GameplayOptionPatches.cs`, `NoteVisualPatches.cs`, `InGameOverlayUI.cs`)**: `MaxScore` 스케일 결과를 `[0, int.MaxValue]`로 클램프하고, `RemoveCustomSongsFromMainLog`의 `log[i]?.log?.SongID`를 널 안전화했으며, `ResetForNewStage`에서 `_lastNoteSfxTime`을 리셋했습니다. `LoadSpriteFromPng`, `EnsureSprites`, `CreateMaskSprite`는 `Sprite.Create` 예외 시 생성한 `Texture2D`를 즉시 `Destroy`합니다.
- **오프라인 스텁·캡처·온라인 가드 정교화 (`OfflineStubPatches.cs`)**: `BuildStubResponse`의 no-op 그룹에 `claimDailyQuestReward`를 추가해 `IsResultSubmission`(14종)과 일치시켰고, `InitMultiCon`에 `__instance == null` 가드를, `AppendCapture`에 디렉터리 보장 및 UTF-8 인코딩을 추가했습니다. `[OnlineGuard]` 로그는 `(NetCommand, 사유)` 단위로 1회씩 출력해 사유 전환 시에도 명확히 기록됩니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.23] - 2026-12-02

### 성능 및 메모리 안전성
- **PNG 디코더 고속 경로 및 청크 방어 (`PngDecoder.cs`)**: 24비트 불투명 RGB 전용 행 변환 경로를 추가하고 Paeth 필터의 첫 행·첫 픽셀 분기를 분리해 내부 루프를 단순화했습니다. 또한 `MemoryStream` `using` 정리, 중복 `IHDR`/`len != 13` 거부, `PLTE` 길이 검증, `IDAT` 총량 64MB 상한으로 손상·악성 파일의 OOM을 차단했습니다.
- **공식 곡 UI 핫패스 IL2CPP 호출 축소 (`CustomMediaPatches.cs`, `SongTableInjectorPatches.cs`, `CustomChannelPatches.cs`)**: `EyeCatchUI.UpdateSong`, `ResultDefaultGameInfo.SetData`, `IngameSongInfoUI.SetInfoData`에서 커스텀 곡 여부를 Unity `== null` 비교보다 먼저 확인해 공식 곡 스크롤·화면 전환 시 불필요한 네이티브 호출을 줄였습니다. `NewChannelListBox.UpdateChannelSprite` 및 `NewChannelListUI.StartSelectedChannelAni`도 동일 포인터 스프라이트 재대입을 생략하며, `GetCustomChannelSprite`는 `Sprite.Create` 실패 시 `Texture2D`를 즉시 `Destroy`합니다.

### 버그 수정 및 안정성
- **프리뷰/인게임 BGA 수명 및 슬롯 누수 차단 (`CustomMediaPatches.cs`)**: 공식 곡이나 BGA 없는 커스텀 곡으로 이동할 때 직전 프리뷰 `VideoPlayer` 핸들러를 `Detach()`(BGM 전용 곡은 `Stop()` 포함)해 이전 곡 준비 콜백이 늦게 발화하는 현상을 막았습니다. `BGAPlayer.Load` 콜백에는 `__instance != null` 가드를, `Prepare()` 실패 `catch`에는 `Detach()`를 추가했으며, `Step.Load`가 실패(`__result == false`)해도 `_pendingCustomPack`을 비우도록 수정했습니다.
- **로딩 커튼 제목 크기 축소 고착 수정 및 자켓 잠금 통합 (`SongTableInjectorPatches.cs`)**: 재사용되는 `IngameSongInfoUI._titleText`의 최초 `fontSize`를 포인터별로 기억해 긴 제목 뒤 다음 곡의 최대 글꼴 크기가 작아진 채 남지 않게 하고, 마퀴 컴포넌트 비활성화 스캔도 최초 1회만 수행합니다. `_jacketCache`/`_jacketFailed` 접근을 `_decodeLock`으로 통일 보호하고, `TakePending`의 `_decodePendingBytes` 음수 방지 및 템플릿 곡 미확보 시 경고 로그를 추가했습니다.

### 검증
- 오프라인 `PngDecoder` 픽셀 비교(RGBA8/16, RGB8/16+tRNS, Gray 1/2/4/8/16+tRNS, GrayAlpha 8/16, Palette 1/4/8+tRNS × 5종 필터 185건) 100% 일치 및 손상·인터레이스·비표준 감마·잘못된 PLTE·중복 IHDR 5종 폴백 확인.
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.22] - 2026-12-02

### 성능 및 메모리 최적화
- **BMS 데이터 파싱 무할당 전환 (`ChartModel.cs`)**: `BmsNote`의 `string Id`를 `byte Kind` (`Tap`/`HoldStart`/`HoldEnd`)로 바꾸고, `ParseBmsDataLine`에서 `ReadOnlySpan<char>` 비교(`ContainsSpan` / `TryGetSpan`)로 홀드 키음·확장 BPM을 판별해 노트당 `Substring` 문자열 할당을 제거했습니다. `ChooseBeatSplit`도 노트 전체 `double[]` 복사를 없애고 `BmsNote.Beat`를 직접 순회합니다.
- **차트 파싱 캐시 FIFO 축출 및 스캔 LOH 회피 (`CustomChartParsers.cs`, `CustomPackManager.cs`)**: 캐시 상한(8개) 도달 시 전체 `_cache.Clear()` 대신 완료된 가장 오래된 항목 1건만 제거해 진행 중인 프리페치를 보호하며, `WarmFiles` 버퍼를 1MB(LOH) → 64KB(일반 힙)로 축소하고 `ReadInfoTxt`/`ParseLevelList`의 구분자 배열 할당을 정적 필드로 옮겼습니다.

### 정확성 및 견고성
- **파서·캐시·빌드 안전장치 보강 (`ChartModel.cs`, `CustomChartParsers.cs`)**: `#WAVxx` 재정의 시 이전 홀드 분류를 지워 마지막 정의만 반영하고, `CreateEmpty`에 `float.IsFinite`·레인 수 방어를 추가했습니다. 동기 파싱 예외 시 실패 키를 캐시에서 즉시 제거하며, `BuildStep`의 `nBeatSplit`/`nBeatPerMeasure`에 `[1, 255]` 클램프를 적용했습니다.
- **이미지 헤더·메타데이터·ID 표 안정화 (`CustomPackManager.cs`)**: `TryReadImageDimensions`에 공유 파일 열기, `ReadExact`, PNG `IHDR` 청크 확인, JPEG 무길이 마커 건너뛰기 및 `segLen` 경계 검사를 추가했습니다. `ScanHeaderLines`는 UCS `:BPM=`의 첫 유효 값만 채택하고 `CultureInfo.InvariantCulture`를 일관 적용하며, `SongIdRegistry`는 스마트 인코딩 읽기 및 이동 실패 시 `.tmp` 정리를 수행합니다.

### 검증
- 오프라인 BMS/UCS 회귀 비교(2/3자리 `#WAV`, 홀드/고아 홀드/꼬리 보존, `#BPM03`/`#BPM08`, 셋잇단, 뒤쪽 헤더, 무작위 50건 등 총 58건) 100% 일치 확인.
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.21] - 2026-12-02

### 업데이트 내성 및 코어 안정성
- **스테이지 정리 일원화 및 `NoteVisualPatches` 참조 해제 (`Mod.cs`, `NoteVisualPatches.cs`)**: `NoteVisualPatches.ClearStage()`를 추가해 스테이지 종료·씬 전환 시 `_noteBase`/`_noteChaosMult`와 캐시된 `Camera` 참조를 즉시 비우고, `Mod.ClearAllStageSubsystems()`가 4개 서브시스템(`InGameOverlayUI`, `GameplayOptionPatches`, `CustomMediaPatches`, `NoteVisualPatches`)을 각각 `try/catch`로 격리 정리하도록 통합했습니다.
- **`[SaveGuard]` 실패 오류 승격 및 도우미 사전 JIT 다중 수집 (`SafePatcher.cs`)**: `PlayerData_SaveUserPlayResult_BlockSave_Patch` 또는 `PlayerData_TrimMainLog_Guard_Patch` 패치 실패 시 `[SaveGuard]` `Error` 로그를 남기도록 강화했습니다. 도우미 타입 사전 JIT 점검(`PrecompileHelperType`)은 첫 실패에서 중단하지 않고 한 도우미 클래스 내 모든 깨진 메서드를 한 번의 부팅 로그에 전부 보고하며, LINQ 할당 없이 메서드·생성자를 직접 순회합니다.
- **릴리스 스크립트 `git fetch` 안정화 (`tools/release.ps1`)**: Windows PowerShell 5.1의 `$ErrorActionPreference = "Stop"` 상태에서 `git fetch`의 stderr 진행 출력으로 스크립트가 중단되지 않도록 종료 코드 기반 판정으로 보강했습니다.

### 파일 I/O · 설정 견고성
- **공유 파일 읽기 및 헤더 절단 보정 (`Util.cs`)**: `ReadAllBytesShared` / `ReadFirstLinesSmart`가 `FileShare.ReadWrite | FileShare.Delete`로 열어 에디터가 열어 둔 `config.txt`·차트 읽기 충돌을 막습니다. `ReadFirstLinesSmart`에서 `maxBytes` 절단 시 UTF-16 BOM은 짝수 바이트 경계로 정렬하고, UTF-8은 `\n`·`\r`이 없더라도 불완전한 끝 멀티바이트 시퀀스를 잘라내 잘못된 인코딩 폴백을 방지합니다.
- **설정 감지·검증·클램프 강화 (`SaveCustomConfig.cs`)**: `ReloadIfChanged`가 수정 시각과 함께 파일 크기도 비교해 같은 시각 틱 내 변경을 감지하며, `DefaultTemplateLines`와 `Util.StrictUtf8`/`Util.Utf8NoBom`을 재사용합니다. `JudgmentBarSide`는 `Left`/`Right`/`Center` 외 입력 시 경고 후 `Center`로 정규화하고, `ParseColor`의 R,G,B,A 파싱에 `float.IsFinite`·`[0, 1]` 클램프를 적용했습니다. 또한 `CustomChartOffsetMs`, `NoteSwayAmplitude`/`Speed`, `NoteSpeedChaosMax`, `LaneCoverSoftness`, `CustomMarathonAutoNext`에 극단적 오타 방어 상한을 추가했습니다.

### 문서 및 저장소 정리
- `docs/handover/pipeline-and-release.md`의 `CustomChartOffsetMs` 부팅 전용 오기를 핫리로드 지원으로 정정하고, `dist/`에 남아 있던 구형 `PIURiseCustom-v*.zip` 아카이브를 정리했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.20] - 2026-11-30

### 버그 수정 및 안정성
- **Unity 소멸 객체 판정 수정 (`CustomMarathonPatches.cs`, `InGameOverlayUI.cs`, `SongTableInjectorPatches.cs`)**: Il2CppInterop에서 파괴된 Unity 객체는 관리 래퍼의 `.Pointer`가 `IntPtr.Zero`가 되지 않아(네이티브 `m_CachedPtr`만 0), `.Pointer == IntPtr.Zero` 검사 대신 Unity `== null` / `!= null` 비교(`_cachedBannerFont != null`, `img == null`, `cur == null`)로 교체해 씬 전환 시 소멸된 폰트·이미지·스프라이트 접근을 정확히 차단했습니다.
- **선곡 프리뷰 비디오 안정성 보강 (`CustomMediaPatches.cs`)**: `ClearStage()`에서 `_previewHandlers`도 함께 분리(`Detach`)하고, `EyeCatchUI.PreparePreviewVideo`의 `onPrepared` 콜백에 `__instance == null` 가드와 `try/catch`를 추가했으며, `errorReceived` 핸들러를 연결해 커스텀 영상 재생 실패 시에도 `_isVideoLoaded = true`로 `WaitForMediaAndPlay`가 멈추지 않게 했습니다. `EyeCatchUI.UpdateSong` 자켓 교체도 `SetSpriteIfChanged`로 통일하고, 빈 차트 BPM 파싱에 `float.IsFinite` 가드를 추가했습니다.
- **차트 파서·메타데이터·캐시 정확성 개선 (`ChartModel.cs`, `CustomPackManager.cs`, `CustomChartParsers.cs`, `SaveCustomConfig.cs`)**:
  - `ChartModel.ParseBms`에서 `#WAVCMD`/`#WAVVOL`/`#WAVPAN` 등 `#WAV*` 지시어를 걸러 유효한 2~3자리 영숫자 슬롯 키만 `wavKeyLen`을 바꾸도록 수정했습니다.
  - `ParseBmsDataLine`에서 마디 번호 파싱에 `NumberStyles.None`을 적용하고, 쓰지 않는 채널을 걸러낸 뒤 `maxMeasure`를 갱신하며, `MaxChartRows`(200,000행) 초과 노트·BPM 이벤트를 마지막 행에 몰아넣지 않고 생략하도록 수정했습니다. 또한 같은 행의 `holdEnd` + `holdStart`에서 직전 홀드 꼬리(`'W'`)가 덮어쓰이지 않도록 보존하고, `ParseUcs`에도 200,000행 상한과 `float.IsFinite` 가드를 추가했습니다(`ParseBms`·`SaveCustomConfig.ParseFloat` 포함).
  - `CustomPackManager.ReadChartHeaderMetadata`에서 `ReadFirstLinesSmart`가 200줄 상한에 걸린 경우 파일 크기가 32KB 이하라도 `ReadAllLinesSmart`로 전체 헤더를 다시 읽도록 보강했습니다.
  - `CustomChartParsers.GetOrStartParse`에서 미시작 상태(`TaskStatus.Created`)의 `Task`를 `_cache`에 넣지 않도록 `Task.Run` / `TaskCompletionSource`로 교체해 동시 조회 데드락 위험을 제거했습니다.
- **자켓 프리페치·텍스처 누수·로딩 UI·템플릿 선곡 개선 (`SongTableInjectorPatches.cs`)**:
  - `PrefetchImage`에서 `_decodeLock` 재획득 후 `_decodePending`/`_jacketFailed`/`_jacketCache`를 다시 확인해 중복 예산 누수를 방지했습니다.
  - `LoadOrGetJacket`에서 `Sprite.Create` 예외 시 생성한 `Texture2D`를 `catch`에서 즉시 `Destroy`합니다.
  - `IngameSongInfoUI.OnShow`에서 자켓/썸네일이 없는 커스텀 곡에서도 긴 제목 마퀴 비활성화·자동 축소가 건너뛰어지지 않도록 분리했습니다.
  - 공식 템플릿 곡 선택 시 잠기지 않고(`LockValue == 0`) `Single` 난이도가 있는 비커스텀 곡을 우선 선택합니다.
- **마라톤 세션 정리 (`CustomMarathonPatches.cs`)**: Esc, `ResultUI.OnHide`(전환 중 제외), 마라톤 중단/비활성/공식 곡 진입 시 `_playedIds`를 빠짐없이 비웁니다.

### 세이브 보호 및 업데이트 내성
- **로컬 세이브·`mainLog` 보호 강화 (`GameplayOptionPatches.cs`)**: `BlockSave=0`이어도 커스텀 곡·`AutoPlay`·`AllPerfect` 플레이에서는 `PlayerData.SaveUserPlayResult`를 차단하고, `PlayerData.TrimMainLog`·`SaveUserPlayResult` 진입 시 `PlayerData.mainLog`에서 커스텀 곡 기록을 제거해 로컬 기록 오염을 방지합니다(패치 수 65 → 66).
- **온라인 보호 확대 (`OfflineStubPatches.cs`, `SafePatcher.cs`)**: `[OnlineGuard]` `IsResultSubmission`에 `setPlayerInfo`, `setSeasonPassInfo`, `addPlayerInven`, `claimDailyQuestReward`, `setUseSeasonPoint` 5종을 추가하고, `OfflineMode=0`에서도 `[OnlineGuard]` 패치/도우미 실패를 `Error`로 기록합니다. `LogGameBuildInfo`에서 `metaSize == -1` 등 파일 지문 누락을 불일치로 판정합니다.

### 성능 및 정리
- **핫패스 최적화**: `NoteVisualPatches`에서 `Camera.main`/`Screen.height`를 서든·히든·페이드·디버그가 켜진 경우에만 지연 조회하고 `TargetArrow` Y를 프레임·레인별로 캐시했습니다. `InGameOverlayUI.KeyTables.Fetch`는 5~6개 `BTN_MEMBER` 배열을 관리 배열로 복사하고, `CustomMarathonPatches.UpdateBannerUI`는 0.1초 단위(`tenths`) 변경 시에만 문자열을 할당하며, `PngDecoder`는 8비트 RGBA(`colorType == 6 && bitDepth == 8`) 행을 `Buffer.BlockCopy`로 복사합니다.
- **코드·저장소 정리**: 미사용 `PadBlocksToMinDuration`/`minDurationSeconds`, `NoteVisualPatches.LateUpdateHooks.Attached`, `CustomPack.InfoPath`, `ScanHeaderLines` 불필요 중괄호, 미사용 `using` 2건을 제거하고 `.gitignore`에 `*.bak`, `TestResults/`, `.claude/`를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (`PIURiseCustom` 및 `PIURiseSkeleton`).

## [0.3.19] - 2026-11-28

### 안정성 및 스레드 안전성 강화
- **자켓 프리페치 스레드 경합 원천 차단 (`SongTableInjectorPatches.cs`)**: 자켓 백그라운드 디코딩 큐(`_decodePending`, `_decodePendingBytes`)에 `lock (_decodeLock)`을 도입하여, 메인 스레드와 백그라운드 프리페치 태스크 간의 잠재적 레이스 컨디션을 완전히 제거했습니다.
- **BMS 파서 마디 번호 및 배율 한계 가드 (`ChartModel.cs`)**: `ParseBmsDataLine`에서 마디 번호 음수/초과(`measure < 0 || measure > 999`) 방어 및 채널 02 마디 길이 배율에 대해 유효 수치 검증(`double.IsFinite`)과 `Math.Clamp(ratio, 0.001, 64.0)`를 적용하여, 손상된 차트 파일로 인한 인덱스 초과 예외 및 시간 축 폭주를 원천 방어했습니다.
- **파괴된 Unity 스프라이트 포인터 비교 방어 (`SetSpriteIfChanged`)**: `cur.Pointer == IntPtr.Zero` 검사를 추가하여 씬 전환 중 이미 소멸된 Image 스프라이트 객체에 대한 포인터 비교 오작동을 차단했습니다.
- **오버레이 판정바 틱 소멸 객체 방어 (`InGameOverlayUI.cs`)**: 틱 페이드 갱신 시 `img.Pointer == IntPtr.Zero` 검사를 보강하여 씬 전환 중 파괴된 Image 네이티브 객체 접근을 방지했습니다.

### 성능 최적화
- **마라톤 랜덤 선곡 리스트 할당 최적화 (`CustomMarathonPatches.cs`)**: `PickNextRandomSong`에서 후보 곡 리스트(`pool`) 생성 시 전체 카탈로그 곡 수를 초기 용량 힌트로 전달하여 리스트 내부 재할당을 방지하고, 곡 전환 실패 시 배너 및 상태를 즉시 정리(`DestroyBanner()`)하여 무한 재시도 결함을 방어했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (스켈레톤 포함).

## [0.3.18] - 2026-11-27

### 성능 및 메모리 최적화
- **텍스트 디코딩 인코딩 인스턴스 정적 싱글톤 캐싱 (`Util.cs`)**: 차트 파싱(BMS/UCS), `info.txt`, `song_ids.txt` 등 텍스트 파일 디코딩 시 UTF-8 폴백으로 호출되던 `GetCodePage(949)` 및 `GetCodePage(932)`에 대해 `Encoding.GetEncoding`의 반복 할당을 방지하고, 스레드 세이프 `Lazy<Encoding>` 싱글톤 인스턴스(`_cp949`, `_cp932`)를 재사용하도록 최적화하여 GC 압력을 대폭 줄였습니다.
- **노트 비주얼 스테이지 종료 시 딕셔너리 메모리 회수 (`TrimExcess`)**: 고난도 곡에서 수천 개의 노트 오브젝트가 등록되었던 `_noteBase`와 `_noteChaosMult` 딕셔너리에 대해 새 스테이지 시작 시 `TrimExcess()`를 호출하여 내부 버킷 크기를 반환하도록 개선했습니다.
- **BGA 파일 URL 캐시 상한 안전장치 (`CustomMediaPatches.cs`)**: BGA 파일 경로 URL 캐시(`_fileUrlCache`)에 128개 상한 제한을 적용하여 장시간 연속 플레이 시 메모리 누수를 원천 차단했습니다.

### 수치 안정성 및 예외 방어
- **Il2Cpp Step 구성 시 행 간격 0으로 나누기 방어 (`CustomChartParsers.cs`)**: `BuildStep`에서 행별 시간 간격(`msPerLine = 60000f / Math.Max(0.001f, (b.Split * b.Bpm))`) 계산 시 비정상적인 BPM이나 분할값으로 인한 DivideByZero/NaN 발생을 원천 차단했습니다.
- **BMS 파서 총 행 수 최소값 보장 (`ChartModel.cs`)**: BMS 파싱 시 `totalRows = Math.Max(1, ...)`로 최소 1행을 보장하여, 손상된 빈 차트 파일에서도 `Math.Clamp`의 `min > max` 예외가 발생하지 않도록 방어했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (스켈레톤 포함).

## [0.3.17] - 2026-11-27

### 성능
- **마라톤 배너 폰트 캐싱 (`FindObjectOfType` 씬 전수 검색 제거)**: 마라톤 배너 생성 시 씬의 모든 오브젝트를 검색하던 `UnityEngine.Object.FindObjectOfType<TextMeshProUGUI>()` 호출을 최초 1회만 수행하도록 `_cachedBannerFont`에 캐시하여 배너 생성 시의 프리징을 방지했습니다.
- **전체 UI 자켓/커튼 스프라이트 재대입 방지 확대 (`SetSpriteIfChanged`)**: `MSListBox`에 적용했던 동일 스프라이트 재대입 방지 패턴(`cur.Pointer != sprite.Pointer`일 때만 대입)을 `SongDataCell`, `IngameSongInfoUI`, `ResultDefaultGameInfo`, `BGAPlayerLoader`, `MultiStageCreateRoomPopup` 등 모든 UI 자켓 적용 지점에 일괄 적용하여 불필요한 네이티브 호출 및 UI 그래픽 리빌드를 최소화했습니다.
- **오버레이 매 프레임 관리 null 비교 선행**: `InGameOverlayUI.UpdateOverlay`에서 `MainStage.Instance` 및 `StageController.Instance`에 대해 관리 `is null` 체크를 먼저 수행해, 씬 전환 및 스테이지 종료 시 매 프레임 불필요한 Unity `== null` 연산자 호출(IL2CPP interop)을 제거했습니다.
- **마라톤 잔여 곡 O(1) 빠른 판정**: `HasRemainingCustomSongs`에서 `_playedIds.Count >= songs.Count` 비교를 선행하여 전체 카탈로그 순회 없이 O(1)로 조기 반환합니다.

### 안정성 및 자원 관리
- **파싱 실패 Task 캐시 즉시 제거**: `CustomChartParsers`에서 차트 파싱 중 실패한 작업(`task.IsFaulted`)이 캐시에 방치되지 않도록 즉시 제거하여 캐시 슬롯 낭비를 방지하고 다음 시도 시 재파싱이 정상 동작하도록 보장했습니다.
- **차트 파서 수치 안정성 및 행 상한 안전장치**: UCS/BMS 분할 계산 시 0으로 나누기(DivideByZero/NaN)를 방어하고, 손상된 BMS 파일의 비정상적인 마디 번호로 인한 메모리 폭주를 막기 위해 최대 200,000행 상한 안전장치를 추가했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (스켈레톤 포함).

## [0.3.16] - 2026-11-26

### 성능
- **선곡 리스트 박스 자켓 중복 대입 및 UI 리빌드 차단**: 선곡 화면에서 스크롤할 때 `MSListBox.UpdateDisplayContent` 및 `UpdateLevels` Postfix가 호출되는데, 이미 같은 자켓 스프라이트가 적용되어 있는 셀(`cur.Pointer == sprite.Pointer`)인 경우 프로퍼티 재대입과 UI 리빌드를 건너뛰도록 최적화했습니다. 빠른 스크롤 시 발생하는 불필요한 Unity 네이티브 호출을 완전히 제거했습니다.

### 버그 수정 및 안정성
- **BMS 파서 안정 정렬(Stable Sort) 보장**: C# `List<T>.Sort`는 불안정 정렬이라, 같은 박(Beat)에 여러 노트나 홀드 시작/끝이 위치할 때 순서가 뒤집힐 수 있었습니다. `BmsNote`에 파일 출현 순서 `Order`를 기록하고, 박이 같으면 `Order`로 정렬하도록 2차 비교를 추가하여 동시치기 및 홀드 노트의 페어링 순서를 100% 보존합니다.
- **BGA VideoPlayer 핸들러 수명 주기 완전 격리**: 인게임 BGA 재생 시 붙였던 `VideoPlayer` 델리게이트가 씬 전환 또는 곡 종료 후에도 남아 있을 위험을 제거하기 위해, `CustomMediaPatches.ClearStage()`를 추가하고 씬 로드(`OnSceneWasLoaded`) 및 스테이지 종료(`SaveResult`, `OnDisable`, `OnDestroy`) 시점에 명시적으로 핸들러를 분리(`Detach`)합니다.

### 업데이트 내성
- **오프라인 모드 질의 일관성 정합**: `OfflineStubPatches` 내부 16곳의 오프라인 상태 확인을 `SaveCustomConfig.OfflineMode` 기반의 `IsOffline` 속성으로 일원화하여 부팅 전용 설정값 반영의 일관성과 안전성을 강화했습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0 (스켈레톤 포함).

## [0.3.15] - 2026-11-26

### 업데이트 내성
- **마라톤 Enter/Esc를 Unity InputSystem으로 읽음**: 결과창 마라톤 키를 구식 `UnityEngine.Input.GetKeyDown`으로만 읽었습니다. 게임 입력은 InputSystem(`GameInputManager`) 기반이라, 플레이어 설정이 "Input System 전용"이거나 업데이트로 그렇게 바뀌면 호출마다 예외가 나 마라톤이 통째로 멈췄습니다(`[Marathon] 매 프레임 갱신 중 예외`). 이제 `Keyboard.current`(InputSystem)를 먼저 쓰고, 안 되면 구식 Input으로, 둘 다 안 되면 경고 1회 후 키만 끄고 자동 진행 타이머(`CustomMarathonAutoNext`)는 계속 동작합니다. 모드가 `Unity.InputSystem` interop을 참조합니다.

### 버그 수정
- **BMS 헤더가 파일 뒤쪽에 있으면 목록 제목이 폴더 이름으로 나오던 문제**: v0.3.13부터 차트 파서는 헤더가 데이터 뒤에 있어도 읽지만, 부팅 스캔(목록 제목·아티스트·BPM·레벨)은 앞 32KB만 봤습니다. 앞부분에 `#TITLE`이 없고 파일이 더 크면(8MB 이하) 전체를 한 번 더 훑습니다.

### 성능
- **노트 비주얼(서든·히든·페이드·커스텀 노트) 켠 상태의 노트당 Unity 비교 축소**: 알파 설정 대상 렌더러와 커스텀 노트 스킨 경로의 Unity null 비교·스프라이트 비교(IL2CPP 호출)를 관리 비교·포인터 비교로 바꿨습니다. 노트마다 매 프레임 2~5회 → 0회.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0.
- 시험용 곡 폴더 실기 부팅(2026-11-26 16:17, 사용자 설정은 백업 후 복구): `hwa/MyAlbum/cover.png` + 하위 곡 2개 → `990002 [MyAlbum] 'Header At End Test'`·`990003 [MyAlbum] 'Album Song B'`로 앨범 곡 2개 인식(v0.3.14 앨범 판정 실증, 예전 방식이면 표지만 있는 곡 1개), 35KB BMS의 끝에 있는 `#TITLE`·`#ARTIST`·`#BPM 150` 읽음 → `[Patch] 65/65` → `사전 JIT 점검 통과 — 메서드 411개`(InputSystem 참조 포함) → `v0.3.15 loaded` → 오프라인 스텁·DLC 처리 정상. 마라톤 키 입력과 노트 비주얼은 미실기.

## [0.3.14] - 2026-11-25

### 버그 수정
- **앨범 폴더에 표지 이미지가 있으면 앨범 곡이 통째로 빠지던 문제**: `hwa/<앨범>/<곡>/` 배치에서 앨범 폴더에 `cover.png`·설명 `.txt` 하나만 있어도 앨범 폴더를 곡 폴더로 판정해, 하위 곡 폴더를 읽지 않고 표지만 있는 가짜 곡이 목록에 올라갔습니다. 이제 차트·음원(.ogg/.mp3/.flac)·영상이 있으면 곡 폴더, 이미지·txt만 있으면 하위 곡 폴더가 있는지 먼저 보고 앨범으로 읽습니다. 하위 곡이 없으면 예전처럼 곡 폴더입니다(자켓만 있는 뼈대 테스트 폴더 유지). 기존 곡 폴더 판정·곡 ID는 바뀌지 않습니다.
- **오디오 로드 콜백 예외 시 커스텀 음원이 공식 곡 음원으로 덮이던 문제**: `AudioManager.LoadMusicSound` 가로채기에서 커스텀 음원을 올린 뒤 게임 콜백이 예외를 던지면 전체 catch로 떨어져 원본을 실행(템플릿 공식 곡 음원을 다시 올리고 콜백을 한 번 더 호출)했습니다. 콜백 예외를 따로 잡아 경고만 남깁니다.
- **CP949(EUC-KR) 인코딩 등록 경쟁**: 차트를 백그라운드에서 미리 파싱하는 경로(v0.3.10~)와 메인 스레드가 동시에 처음 디코딩하면, 한쪽이 인코딩 공급자 등록 전에 CP949를 찾다 실패해 Latin1로 읽을 수 있었습니다(EUC-KR 제목·키음 이름 깨짐 → 홀드 키음 인식 실패 가능). 등록을 스레드 안전한 1회 초기화로 바꿨습니다.
- **오프라인 `CheckTicket` 콜백 예외 시 DLC 목록 보강 누락**: 콜백이 예외를 던지면 `PlayerData.DLCEntrys` 빈 배열 보강을 건너뛰었습니다(멀티 방 생성 창 ESC/ENTER 먹통의 원인). 콜백을 격리해 항상 보강합니다.

### 업데이트 내성
- **예전 config.txt에 새 설정 항목 자동 추가**: 이전 버전이 만든 `SaveCustomKey/config.txt`에는 이후 생긴 항목(예: v0.3.13 `UnlockAllDlc`)이 없어 설정이 있는 줄도 알 수 없었습니다. 부팅 때 빠진 키를 파일 끝에 **기본값**과 설명 주석으로 덧붙입니다(기존 줄·주석·순서는 그대로, 덧붙이기만). UTF-16 파일은 건드리지 않고, UTF-8이 아닌 파일(CP949 등)에는 인코딩이 섞이지 않게 `키=값` 줄만 붙입니다. 로그 `[Config] config.txt에 없던 새 설정 항목 N개를 파일 끝에 기본값으로 추가: …`.
- **BGA 이벤트 콜백 격리**: 커스텀 BGA `VideoPlayer` 준비/오류 이벤트에서 게임 메서드(`OnBGAPrepared`/`OnVideoError`)를 부를 때 예외를 잡아 경고로 남깁니다.

### 성능
- **키뷰어 매 프레임 Unity null 비교 제거**: 레인·키 테이블마다 `GameInputManager`를 Unity 비교(`== null`, IL2CPP 호출)해 프레임당 최대 35회 호출하던 것을 관리 비교로 바꿨습니다(호출부에서 한 번만 Unity 비교).
- **선곡 리스트 박스 갱신**: `MSListBox.UpdateDisplayContent`/`UpdateLevels` Postfix가 공식 곡에서도 자켓 이미지 Unity 비교를 먼저 하던 것을, 관리 사전 조회로 커스텀 곡인지 먼저 거르도록 순서를 바꿨습니다.

### 검증
- Release `-warnaserror` 빌드 경고 0 / 오류 0(스켈레톤 포함).
- 독립 사본 실기 부팅(2026-11-25 11:15): `[Build] … 파일 지문 일치` → `[Config] … 새 설정 항목 1개 … 추가: UnlockAllDlc` → `[Patch] 65/65` → `사전 JIT 점검 통과 — 메서드 407개` → `v0.3.14 loaded` → `CheckTicket` → `DLCEntrys` 보강 → `CheckAllDLCStatus … DLC 없음으로 처리 (UnlockAllDlc=0)` → 파일 캐시 예열 완료. 선곡·플레이는 미실기.

## [0.3.13] - 2026-11-25

### 기능
- **DLC 해금을 설정으로 켜고 끔 (`UnlockAllDlc`, 기본 0=끔)**: v0.3.9부터 오프라인 모드에서는 공식 DLC 11개를 무조건 소유 처리했습니다. 이제 `SaveCustomKey/config.txt`의 `UnlockAllDlc=1`일 때만 그렇게 하고, 기본값(0)에서는 DLC 없음으로 처리합니다. 오프라인 모드는 Steam을 초기화하지 않으므로 어느 쪽이든 Steamworks 조회는 하지 않습니다. 부팅 때만 적용되며(실행 중 변경은 `[Config] … 다시 시작해야` 경고), `OfflineMode=0`이면 예전처럼 게임 원본 확인을 씁니다. 기존 `config.txt`에 줄이 없으면 기본값(끔)이 적용됩니다.

### 버그 수정
- **BMS 헤더가 데이터 뒤에 있으면 잘못 읽던 문제**: 파일을 한 번에 읽으며 데이터 줄을 바로 처리해, `#WAV`/`#BPM` 정의가 데이터 뒤에 오거나 섞여 있으면 토큰 자릿수(2/3자리)·확장 BPM 값·홀드 키음 이름을 모르는 채로 앞쪽 데이터를 잘랐습니다. 이제 헤더를 모두 읽은 뒤 데이터 줄을 처리합니다.
  - 오프라인 회귀 비교: 헤더가 앞에 있는 파일(실곡 `hwa2.bms` + 무작위 40개 × 옵션 3종 = 123건)은 수정 전후 결과가 완전히 같음. 같은 내용에서 헤더를 뒤로 옮긴 120건은 예전 파서가 114건을 다르게 읽었고, 새 파서는 120건 모두 원본과 같음.

## [0.3.12] - 2026-11-25

### 성능
- **자켓·로딩 썸네일 PNG 백그라운드 디코딩**: 커스텀 곡 자켓과 로딩 썸네일을 `ImageConversion.LoadImage`가 메인 스레드에서 동기로 풀어, 선곡 리스트가 처음 그려질 때와 곡 시작 때 프레임이 멈췄습니다(실곡 1024×1024 자켓 약 30ms, 1888×1056 로딩 썸네일 약 60ms — 같은 파일의 관리 디코딩 시간). 새 순수 관리 코드 `PngDecoder`가 스레드 풀에서 RGBA까지 풀어 두고, 메인 스레드는 `Texture2D.LoadRawTextureData`로 픽셀만 올립니다. 자켓은 부팅 때(패치 적용 1초 동안), 로딩 썸네일은 선곡 커서가 곡에 올라갈 때 미리 풉니다. 아직 안 쓴 결과는 96MB까지만 들고 있고, 커서가 다른 곡으로 가면 직전 곡 썸네일은 버립니다.
  - PNG가 아니거나(JPEG), 인터레이스·비표준 감마·손상 파일이면 예전 `LoadImage` 경로로 폴백합니다.
  - 디코더 검증: PIL과 픽셀 단위 비교 13종(사용자 실곡 자켓 2장, RGBA/RGB/회색/회색+알파/1비트/4비트 팔레트/8비트 팔레트+tRNS/RGB 색 키/16비트 회색) 전부 일치, 잘린·손상·무작위·인터레이스·비표준 gAMA 파일 5종은 전부 폴백.
  - 로그 `[CustomJacket] 자켓 로드 성공: … — 미리 디코딩됨, 업로드 Nms` / `메인 스레드 디코딩 Nms`로 경로와 시간을 남깁니다. MelonPreferences `BackgroundImageDecode=false`로 예전 방식 복귀.

### 문서
- Steam 클라이언트 없이 부팅되는 것은 v0.3.9에서 사용자가 실기로 확인한 사항이라, v0.3.11 문서에 "미확인"으로 적었던 부분(AGENTS.md §1·§5·§6, README)을 정정했습니다.

## [0.3.11] - 2026-11-25

> v0.3.10(로딩 성능, 아래 항목)은 따로 게시하지 않았으므로 이 릴리즈에 함께 들어 있습니다.

### 업데이트 내성
- **게임 파일 지문 검사**: 부팅 `[Build]` 로그가 `GameAssembly.dll`·`global-metadata.dat` 바이트 크기를 검증 빌드 값과 비교합니다(`파일 지문 일치/불일치`). Steam이 관리하지 않는 독립 사본은 appmanifest가 없어 buildid를 읽지 못하고 `Application.version`은 패치 업데이트에도 그대로일 수 있어, 다른 빌드의 게임 파일을 덮어써도 지금까지는 경고가 없었습니다.
- **템플릿 곡은 `songTable` 곡 우선**: 커스텀 곡을 시작할 때 거쳐 가는 공식 템플릿 곡을 `acSongTable`(아케이드 표)이 먼저 캐시되는 빌드에서도 `songTable`에서 다시 정합니다(아케이드 전용 곡이 템플릿으로 남으면 GAMESTART 검사를 통과하지 못할 수 있음). 다시 정할 때 이전 템플릿의 난이도가 남지 않게 초기화합니다.
- **UI Postfix 예외 격리 마무리**: `SongDataCell.Init`, `IngameSongInfoUI.OnShow`(커튼 이미지 부분), `BGAPlayerLoader.SetInfoData`를 `try/catch`로 감싸고, 곡 ID는 `Util.SongId`로 읽습니다. 공식 곡은 Unity 객체 비교보다 먼저 관리 사전 조회로 걸러 셀 갱신마다의 IL2CPP 호출도 줄였습니다.
- **오프라인 관문 콜백 격리**: `MaintenanceManager.TitleCheck`·`MaintenanceCheck`·`NetworkManager.SendAuth` 스텁이 게임 콜백을 대신 부를 때 콜백 예외를 잡아 경고로 남깁니다(Prefix 밖으로 새면 트램펄린이 삼켜 원본 실행 여부가 기본값으로 떨어짐).

### 버그 수정
- **미디어 없는 폴더가 곡 ID를 쓰던 문제**: 차트·음원·영상·자켓이 하나도 없는 폴더(예: `info.txt`만 있음)는 등록되지 않는데도 곡 ID를 먼저 받아 `song_ids.txt`에 쓰지 않는 번호가 쌓였습니다. 이제 등록되는 폴더만 ID를 받습니다. 기존 `song_ids.txt` 번호는 그대로입니다.
- **마라톤 다음 곡 실패 시 매 프레임 재시도**: 다음 곡을 곡 표에서 찾지 못하면 조용히 돌아가, `CustomMarathonAutoNext`가 켜져 있으면 매 프레임 다시 시도했습니다. 이제 경고를 남기고 마라톤을 멈춥니다.

### 성능
- **부팅 직후 파일 캐시 예열**: 낮은 우선순위 백그라운드 스레드가 커스텀 곡의 미리듣기 음원·자켓·차트·본곡 음원·로딩 썸네일을 한 번 읽어 OS 파일 캐시에 올립니다(최대 512MB, 데이터는 들고 있지 않음, 영상 제외). 선곡 화면에서 처음 커서를 올렸을 때 미리듣기 음원을 메인 스레드가 디스크에서 직접 읽던 지연(실기 6.6MB 72ms)을 줄이기 위한 것입니다. 로그 `[hwa] 파일 캐시 예열 완료 — N개 …`.
- **매 프레임·매 판정 경로의 Unity null 비교 축소**: 오버레이(캔버스·판정바·키뷰어·진단선 루트, 판정 틱), 마라톤 결과창 참조, 노트 비주얼의 롱노트 인자처럼 모드가 직접 만들고 비우는 참조는 관리 비교(`is null`)로 바꿨습니다.

### 문서
- `docs/hooks.md` 패치 목록을 v0.3.9 이후 65개 기준으로 고치고 Steam 초기화·DLC 소유 처리 훅 5개를 오프라인 행에 추가했습니다("DLC 확인은 우회하지 않는다" 문구 정정). README 버전·오프라인 설명, AGENTS.md의 Steam 클라이언트 관련 서술(§5·§6)을 v0.3.9 이후 동작에 맞췄습니다.

## [0.3.10] - 2026-11-24

### 성능 (BMS 파싱 · BGM · BGA 로딩)
- **선곡 미리듣기를 FMOD 스트림으로 연다**: 게임의 `AudioManager.LoadMusic`은 `MusicPlayer.Load(p, CREATESAMPLE|OPENMEMORY)`라 곡 전체를 PCM으로 미리 풀었고, 미리듣기 파일이 따로 없는 커스텀 곡은 커서를 올릴 때마다 본곡 전체를 디코딩했다. 미리듣기만 `CREATESTREAM|OPENMEMORY`로 열어 FMOD 열기가 약 305ms → 약 1ms(실기). 본게임 BGM은 판정 싱크를 위해 게임 기본값 그대로. MelonPreferences `PreviewAudioStream=false`로 예전 방식 복귀 가능.
- **차트 파싱을 두 단계로 분리**: 파일 → 행 블록(`ChartModel`, 순수 관리 코드)과 행 블록 → Il2Cpp `Step_t`(`CustomChartParsers.BuildStep`, 메인 스레드). 선곡 커서가 곡에 올라가면 관리 파싱을 백그라운드에서 미리 돌리고 (경로·크기·수정 시각·오프셋) 키로 캐시해, 본게임 로딩 때는 Il2Cpp 구성(실곡 1.1~3.8ms)만 한다. 파서 로그는 모았다가 메인 스레드에서 출력.
- **BMS 관리 파싱 정리**: 빈 토큰은 문자열을 만들지 않고, 노트 박 위치는 한 번만 계산해 정렬·분할 선택·행 배치에 재사용, 빈 행은 문자열 하나를 공유. 92KB 무작위 차트 45ms → 22ms. 예전 파서와 결과가 102건(실곡·경계 사례·무작위 26개 × 옵션 3종) 모두 동일함을 오프라인 비교로 확인.
- **노트 객체 필드 쓰기 3회 → 1회**: `Note.dw`(mAttr·mVisualEffect·mBank_Param 공용체)에 한 번에 쓴다.
- **오디오 미리 읽기·Il2Cpp 배열 캐시**: 선곡 커서가 곡에 올라가면 오디오 파일을 백그라운드에서 읽고, 게임에 넘기는 Il2Cpp byte[]까지 캐시해 같은 곡을 다시 불러도 수 MB 할당·복사를 하지 않는다(FMOD는 OPENMEMORY 데이터를 복사하므로 재사용 안전).
- **BGA**: 파일 URL 캐시, 미리듣기 영상이 이미 같은 URL로 준비돼 있으면 Prepare 생략.
- **구간별 소요 시간 로그**: `[ChartPerf]`, `[CustomBGM] … FMOD 열기(스트림/전체 디코딩) Nms`, `[PreviewBGA]/[CustomBGA] 준비 완료 (Nms)`.

## [0.3.9] - 2026-11-24

### 기능·오프라인 보존 (Steam DRM 우회 & 공식 DLC 11종 전면 해금)
- **로컬 Steam API 후킹 (`OfflineStubPatches`)**: Steam 클라이언트가 켜져 있지 않아도 게임이 꺼지지 않고 완전 독립 구동되도록 C# 모드 레벨에서 Steam 종속성을 가로챕니다.
  - `SteamManager.InitManager` Prefix: 오프라인 모드일 때 `IsUseSteam = false`를 강제 설정해, 내부의 `SteamAPI_RestartAppIfNecessary`(`Application.Quit`) 및 `Steamworks.SteamClient.Init` 실행을 원천적으로 건너뛰고 세이브 로드 및 `CheckTicket`으로 직행합니다.
  - `SteamManager.CheckUseSteam` / `GetIsUseSteam` Prefix: 항상 `false` 반환.
  - `SteamManager.CheckAllDLCStatus` Prefix: Steamworks API 호출 없이 11개 공식 DLC AppID(5344930 EZ2ON, 3932570 REMIX, 4445930 VOL.2, 4528900 PHOENIX 2023, 4744660 PHOENIX 2024, 4446060/5344920 RHYTHM PASS S1/S2, OST 4종)를 `dlcOwnedList`에 직접 주입.
  - `SteamManager.IsDLCInstalled` Prefix: 항상 `true` 반환하여 게임 내 모든 DLC 소유 처리.
- **Steamless 및 Goldberg 검증**:
  - `PUMP IT UP RISE.exe`의 PE 섹션 분석 결과 SteamStub DRM(`.bind`, `.steam`)이 없는 순수 Unity 바이너리임을 확인(Steamless 언패킹 불필요).
  - 불안정한 외부 Goldberg DLL 대신 정품 원본 `steam_api64.dll`을 복원하고 모드 레벨에서 안정적으로 100% 우회하도록 구축.
- **패치 수치**: Harmony 패치 클래스 총 65개 (오프라인/DLC 패치 5개 추가).

## [0.3.8] - 2026-11-24

### 안전·버그 수정
- **온라인 플레이 로그 보호 일관화**: `OfflineMode=0`에서 `AutoPlay` 또는 `AllPerfect`로 공식 곡을 플레이할 때도 `CommonUtil.SetPlayLogAtServer` 앞단에서 전송을 보류합니다(`[OnlineGuard]`, 기존엔 커스텀 곡만 차단).
- **텍스처 디코딩 실패 누수 방지**: `LoadOrGetJacket`·`LoadSpriteFromPng`에서 `ImageConversion.LoadImage`가 실패하면 생성한 `Texture2D`를 즉시 `Destroy`합니다.
- **스테이지 종료 시 참조 정리**: `MainStage` 종료(`SaveResult`·`OnDisable`·`OnDestroy`·씬 전환) 시 `GameplayOptionPatches.ActivePlayBase` 참조와 클리어 연출 대기 상태를 함께 정리합니다.

### 업데이트 내성
- **관문 Prefix·UI Postfix 예외 격리 확대**: `AudioManager.LoadMusicSound`, `BGAPlayer.NeedCommonBgaChecker`·`Load`, `GlobalFunc.DoesAssetExists`, `EyeCatchUI.PreparePreviewVideo`·`UpdateSong`, `MainStation.CheckSongLock`, `Mk2SongLoader.IsEmpty`, `PUMPPlayer.JudgeNote`·`DrawStep`, `PlayBase.StartSong`, `IngameSongInfoUI`·`ResultDefaultGameInfo`·`MSListBox` 패치에 `try/catch`를 보강해, 게임 업데이트로 필드가 바뀌어도 원본 실행이나 공식 UI가 깨지지 않게 했습니다.
- **미사용 Unity 모듈 참조 정리**: `PIURiseCustom.csproj`에서 실제로 쓰지 않는 `UnityEngine.IMGUIModule`·`UnityEngine.TextRenderingModule` 참조를 제거했습니다.
- `SaveCustomConfig`의 `Mathf.Clamp`/`Mathf.Max`를 관리 코드 `Math.Clamp`/`MathF.Max`로 교체했습니다.

### 성능
- **노트 비주얼 핫패스 최적화**: 판정선 `WorldToScreenPoint` 투영 결과를 프레임·판정선 Y 기준으로 캐시해 노트당 카메라 투영 호출을 2회 → 1회로 절반 축소했습니다. 알파 값이 변하지 않은 노트는 `SpriteRenderer.color` setter를 건너뛰고, `NoteSway`+`NoteSpeedChaos` 동시 활성 시 `localPosition`·`position` 중복 읽기를 제거했습니다.
- **오버레이 매 프레임 비용 절감**: 판정바 틱의 기본 색을 관리 쪽에 저장해 페이드 갱신 때 `Image.color` getter(IL2CPP 호출)를 없앴고, 키뷰어의 `GameInputManager` 키 테이블 4종은 스테이지당 1회만 조회해 매 프레임 `Il2CppStructArray` 래퍼 4개 할당을 제거했습니다.
- **마라톤 배너 텍스트 캐시**: 결과창 배너 문자열이 실제로 바뀔 때만 `TextMeshProUGUI.text`를 갱신합니다.
- **부팅 스캔 I/O 절감**: 차트 헤더 메타데이터를 읽을 때 거대한 BMS 전체 대신 앞 200줄(최대 32KB)만 읽는 `Util.ReadFirstLinesSmart`를 사용합니다. `FindBgm` 3순위 정렬의 중복 `FileInfo` 조회도 제거했습니다.

### 문서
- `README.md`에 `info.txt` 작성 예시와 `SaveCustomKey/config.txt` 주요 항목 표를 추가하고, 커스텀 곡 ID 고정(`song_ids.txt`) 설명 및 `docs/hooks.md` 버전을 최신화했습니다.

## [0.3.7] - 2026-11-24

### 제거
- 표준 BMS 롱노트 지원(LNTYPE 1의 `56 51 52 53 54` 채널, `#LNOBJ`)을 뺐습니다. 쓰지 않는 방식이라 v0.3.5에서 들어간 것을 되돌립니다. 롱노트는 예전처럼 `#WAV` 키음 이름(`홀드 시작`/`홀드 끝` 등)으로만 만듭니다. 홀드 끝이 없는 시작을 단타로 남기는 처리는 유지합니다.

## [0.3.6] - 2026-11-24

### 업데이트 내성
- **부팅 시 사전 JIT 점검**: 패치를 걸기 전에 패치 본문과 도우미 메서드를 미리 컴파일해, 게임 업데이트로 사라진 필드·메서드 참조를 부팅 로그에서 바로 드러냅니다. 깨진 패치는 아예 걸지 않아 원본이 그대로 동작합니다(예전에는 처음 불릴 때 예외가 삼켜져, Prefix라면 원본까지 조용히 건너뛰었음). 첫 판정·첫 곡 진입 때의 JIT 지연도 부팅 시간으로 옮겨집니다. 로그 `[Patch] 사전 JIT 점검 통과 — 메서드 N개`.

### 기능·수정
- **커스텀 곡 ID 고정**: `SaveCustomKey/song_ids.txt`에 폴더별 곡 ID를 기억합니다. `hwa/`에 폴더를 끼워 넣거나 지워도 다른 곡의 ID(990001…)가 밀리지 않습니다. 표가 없는 첫 실행은 예전과 같은 번호를 매깁니다.
- **config.txt 줄 삭제 = 기본값 복귀**: 핫리로드 때 기본 템플릿 값을 먼저 깔고 파일 값을 덮습니다. 이 모드가 쓰지 않는 키(오타·다른 게임 전용)는 `[Config] … 무시합니다` 한 줄로 알려줍니다.
- BMS `#LNOBJ`: 앞에 단타가 없는 끝 표식이 단타로 하나 더 생기던 문제(이제 무시하고 경고).

### 성능
- AutoPlay 키음 이름을 판정마다가 아니라 곡마다 한 번만 찾습니다(판정당 IL2CPP 사전 조회 2~3회 제거).

### 검증
- 게임 실행(Steam 26399668 / 1.6.0): `[Patch] 60/60`, 사전 JIT 점검 352개 통과, 기존 곡 ID 990001 유지, 오프라인 스텁 정상. 선곡~플레이 구간은 미실기.

## [0.3.5] - 2026-11-23

> 클라우드 감사 세션의 초안 PR #9(같은 날 v0.3.4로 작성)를 v0.3.4 위에 통합한 버전입니다. 게임 PC에서 빌드 경고 0/오류 0 확인, 실기 전.

### 수정
- BMS: 3자리 `#WAV`(`#WAV001`) 차트에서 BPM 채널 `03`도 3자리로 잘라 엉뚱한 BPM(예: `780000` → 1920)으로 읽던 문제. `03`은 항상 2자리, `08`은 `#BPMxx` 자릿수를 따릅니다.
- BMS: 끝(홀드 끝 키음)이 없는 롱노트 시작이 노트째로 사라지던 문제 → 단타로 남기고 경고합니다. 끝 없이 같은 레인에서 다시 시작하면 앞의 시작도 단타가 됩니다.
- BMS: 탭으로 구분한 헤더(`#BPM\t140`, `#WAV01\t홀드 시작.wav`, `#TITLE\t…`)를 읽지 못하던 문제.
- 마라톤: v0.3.4의 전환 플래그 해제에 더해, 곡 시작 때 지난 결과창 참조(`_activeResultUI`)도 비웁니다.
- `config.txt`를 저장하는 순간 읽기가 실패하면 수정 시각만 기록되어 다음 저장 전까지 다시 읽지 않던 문제(읽기에 성공한 뒤에만 기록).
- override 슬롯(`hwa/override/`)도 "커스텀 곡"으로 판정되던 문제(`IsCatalogSongId`가 실제 목록 주입 곡만 봄). 곡 번호 부여는 그대로라 기존 ID는 바뀌지 않습니다.
- 차트 주입 슬롯(`_pendingCustomPack`)을 한 번 쓰면 비웁니다. `LoadStep`을 거치지 않는 다음 `Step.Load`에 지난 커스텀 차트가 들어갈 여지를 없앴습니다.

### 추가
- BMS 표준 롱노트: LNTYPE 1 채널(`56 51 52 53 54`)과 `#LNOBJ`. 키음 이름 방식과 함께 쓸 수 있습니다.

### 안전
- **온라인 모드(`OfflineMode=0`)에서도** 커스텀 곡·`AutoPlay`·`AllPerfect` 플레이의 결과/기록 전송(`setRankResult`, `playLog` 등 9종)은 서버로 보내지 않습니다(`[OnlineGuard]` 로그). 커스텀 곡은 템플릿 공식 곡을 거쳐 시작하므로 결과가 공식 기록에 섞일 수 있었습니다.
- `OfflineMode`·`CustomEnabled`는 부팅 때만 적용합니다. 실행 중에 바꾸면 경고만 남깁니다(곡 주입·가짜 JWT가 부팅 때 정해져 실행 중 전환은 커스텀 곡 시작 실패나 오프라인 토큰으로 서버 접속을 일으킴).
- 로그 전용 `PlayBase.GetScoreAndAccuracy` 훅 제거: 한 번도 불리지 않았고 반환형이 값 형식(`ValueTuple`)이라 `ConnectAsync` 크래시와 같은 박싱 위험이 있었습니다. 패치 수 61 → **60**.
- 반환값이 있는 자켓 Postfix(`SongListContent.GetEyecatchSprite`·`GetArcadeEyecatchSprite`)를 try로 격리(예외 시 공식 곡 자켓까지 null이 되던 위험). `MainStage.Start` Postfix 단계별 격리.

### 성능
- 판정마다 도는 `JudgeLine` Prefix에서 `Mathf.Abs`(IL2CPP 호출)를 `Math.Abs`로 교체.

### 릴리즈 도구
- `tools/release.ps1`: Mod.cs·CHANGELOG 버전 일치 확인 → 경고를 오류로 보는 Release 빌드 → `dist/` zip(DLL·CHANGELOG·README)·SHA256·릴리즈 노트 → `-Publish`로 태그·`gh release`.

## [0.3.4] - 2026-11-23

### 버그 수정
- 커스텀 마라톤: 결과창에서 다음 곡으로 넘어가다 그 곡을 도중에 나가고 공식 곡을 치면, 공식 곡 결과창에서 ESC가 계속 막히던 문제. 전환 플래그를 곡 시작(`MainStage.Start`)과 결과창 표시 때 항상 풉니다.
- 선곡 화면에서 커스텀 곡 사이를 오갈 때마다 프리뷰 영상(`VideoPlayer`)의 준비 완료 핸들러가 하나씩 쌓이던 문제. 인게임 BGA도 같은 방식으로 직전 핸들러를 떼고 붙입니다.

### 업데이트 내성
- 오프라인 스텁 패치가 하나라도 적용에 실패하면 `[Patch] 오프라인 스텁 패치 N개 적용 실패` **오류**를 남깁니다(그 경로는 실제 서버로 나갈 수 있음). 실패 요약에 기능 그룹별 개수(`[OfflineStubPatches 1개, …]`)도 붙습니다.
- 매 프레임 경로(오버레이·마라톤)에서 예외가 나면 첫 1회만 경고하고 나머지 기능은 계속 동작합니다(이전에는 프레임마다 스택이 찍혀 로그가 폭주할 수 있었음).
- `MainStation.GAMESTART`·`IngameSongInfoUI.OnShow` Prefix를 try/catch로 격리(예외가 새면 원본까지 건너뛰어 공식 곡도 시작되지 않음).
- 노트 비주얼 훅이 반쯤 붙다 실패하면 붙은 쪽을 되돌립니다(기능을 꺼도 떼지 못하는 상태 방지).
- `PIURiseSkeleton.csproj`에도 interop 미생성 시 원인을 알려주는 `CheckGameReferences` 추가.

### 성능
- 판정바 틱의 표시 상태를 관리 쪽에 기억해 매 프레임 `gameObject.activeSelf` 조회(틱 24개 × IL2CPP 호출 2회)를 없앴습니다.
- 판정바 알약·다이아몬드 모양 스프라이트를 픽셀마다 `SetPixel`·`Mathf` 대신 관리 배열 + `SetPixels32` 한 번으로 생성(첫 곡 시작 때 약 3만 번의 IL2CPP 호출 제거).
- 판정바·키뷰어·진단선이 모두 꺼져 있으면 오버레이 갱신이 매 프레임 `MainStage`/`StageController` 조회 없이 바로 끝납니다. 마라톤이 꺼져 있으면 배너 정리도 건너뜁니다.

## [0.3.3] - 2026-11-23

### 성능
- 노트 비주얼 `LateUpdate` 훅(`SpliteScript`·`LongSpliteScript`)을 항상 걸지 않고, `NoteSway`·`NoteSpeedChaos`·`Sudden`/`Hidden`·`FadeIn`/`FadeOut`·`CustomNotes`·`LaneCoverDebug` 중 하나라도 켜졌을 때만 곡 시작(`MainStage.Start`) 때 붙입니다. 모두 꺼져 있으면 매 프레임 × 노트 수만큼 돌던 Harmony 트램펄린 비용이 사라집니다.
- 기능을 켠 경우에도 노트마다 부르던 `Mathf.*`·`Time.time`·`Camera.main`·`Screen.height`(모두 IL2CPP 호출)를 `MathF`와 프레임당 1회 캐시로 바꿨습니다.

### 로그
- 오프라인 모드의 `NetworkManager.Send` 차단 로그를 명령별 첫 1회만 남깁니다.
- 부팅 시 `[Patch] Harmony 패치 61/61개`(v0.3.2는 63개)로 보이는 것은 위 동적 훅 2개가 집계에서 빠졌기 때문입니다.

## [0.3.2] - 2026-11-23

- 멀티 WebSocket 접속 대상을 로컬(`127.0.0.1:1`)로 교체해 오프라인에서 외부 통신 0 (`NetworkManager.InitMultiCon`).
- 오프라인에서 `PlayerData.DLCEntrys`가 null이라 방 생성 창 ESC/ENTER가 먹통이던 문제 수정.
- `MaxScore`를 결과 화면 표시 경로(`NumberRoller.RollCombo(Score)`)에서 적용.
- 방 생성 창 커스텀 곡 제목·자켓 표시, 노트 풀링 재사용 방어, 응답 형식 미확인 서버 명령 경고.

## [0.3.1] - 2026-11-23

- 패치 클래스별 격리 적용(`SafePatcher`), 검증 빌드 대조 경고, 관문 Prefix 예외 격리.
- 자켓·오디오 캐시, 키뷰어 갱신 최소화, BMS 분할 자동 선택(셋잇단 정확도), 텍스트 인코딩 자동 판별.

## [0.3.0] - 2026-11-22

- 첫 실기 동작 버전: `CUSTOM` 채널, `hwa/` 커스텀 곡, 자체 UCS/BMS 파서, 커스텀 BGM·BGA·자켓, 오프라인 서버 스텁, 플레이 옵션·오버레이.
