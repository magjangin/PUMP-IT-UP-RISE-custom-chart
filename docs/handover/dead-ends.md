# PUMP IT UP RISE — 시도했다가 실패한 것들 (Dead Ends)

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 개발·실기 과정에서 시도했다가 실패해 우회한 사례(Dead Ends)와 진단 도구를 기록합니다.

---

## 시도했다가 실패한 것들 (Dead Ends)
- Git Bash에서 `cmd //c "ilspycmd.CMD ... \"경로 공백\""` → 경로가 공백에서 잘려 EXIT 64. **PowerShell `& "…ilspycmd.CMD" 인자`로 실행할 것**
- pe_slice `--method "PUMPPlayer::JudgeNote"` → "메서드를 찾지 못함". **네임스페이스 포함** `"PIUMobileStepDLL.PUMPPlayer::JudgeNote"` 필요
- REA `open_binary` provider 자동 선택 실패(ghidra/ida 모호) → `provider_id: "ghidra"` 지정
- GameAssembly.dll(76.8MB) 원본을 REA로 열지 말 것(타임아웃) — pe_slice 조각만
- `AddressableManager.LoadAsset<Sprite>` 제네릭 수동 패치 → IL2CPP 공유 제네릭(`LoadAsset<object>`)이 함께 걸려 부팅 시 `GameData` 로드가 깨짐. **제네릭 패치 대신 `MainStation.GAMESTART` Prefix에서 템플릿 곡으로 통과 후 Postfix에서 `PlayerData.Song`·`SelectedLevel`·`Curtain` 복원**할 것
- `NetworkManager.SendData`만 후킹하면 `GetGameStartTime` 등이 `private NetworkManager.Send`를 직접 호출해 오프라인 우회 실패 → **`NetworkManager.Send`를 직접 후킹**할 것
- `getGameStartTime` 응답을 JSON으로 주면 `DateTime.Parse` 예외 → 순수 ISO-8601 문자열(`yyyy-MM-ddTHH:mm:ssZ`) 반환
- `StepLoader.LoadUserStep` 게임 내장 UCS 파서는 멀티블록(변속) 시 `pBlock[1..]`이 `null`이 되는 원본 버그 존재 → 자체 `CustomChartParsers`로 `Step_t` 직접 구성
- `MainStage.PauseAllow` getter 패치만으로는 부분 채보 마지막 노트 이후 ESC 일시정지 해제 불가(IL2CPP가 `InGameUI.callMenu` 내부에 `get_PauseAllow`를 인라인함) → **`InGameUI.callMenu`를 직접 패치**해 호출 중 `SoloPlayer._showNoteEnd` 임시 해제할 것
- 인게임 실시간 키 입력은 구식 `KeyInput.isButtonPress`가 아니라 Unity InputSystem 기반 **`GameInputManager.Instance`**(`keyTbl5k`/`keyTbl5kSub`/`keyTbl6k`/`keyTbl6kSub` + `GetButtonState`)에서 읽을 것. (v0.3.1에서 미사용 `KeyInput.Awake` 추적 훅 제거)
- **방 생성 창 ESC/ENTER 먹통을 "서버 접속"이나 "커스텀 곡" 탓으로 오진** → 진짜 원인은 오프라인에서 `PlayerData.Instance.DLCEntrys`(DLC 목록, @0x80)가 null이라 `MultiStageCreateRoomPopup.SetSongInit`이 DLC 태그를 순회하다 NullReferenceException(곡 ID와 무관: 공식 템플릿 곡으로도 동일). 그 예외로 호출한 `MultiStageRoomListUI.DoCreateRoom`이 중단되어 창의 `SetKeyAction`(키 등록)이 실행되지 않아 키가 전부 죽었다. 온라인에서는 로그인 응답(JWT의 dlc)으로 채워지므로 **오프라인 스텁은 `NetworkManager._token`뿐 아니라 `PlayerData.DLCEntrys`도 빈 배열로 채워야 한다**(`OfflineStubPatches.EnsureOfflineDlcEntries`, CheckTicket 직후). 진단은 "값을 바꾸지 않는 로그 훅"(스택의 `at …SetSongInit`와 직후 `SetKeyAction` 로그 부재)으로 했다. 도구: ISIL 덤프(`dump_game_isil` → `inspect_isil_method`)로 UI 메서드 본문을 읽을 수 있다
- **`InitMultiCon`이 끝나지 않는 Task(`Task.Delay(-1)`)를 돌려주게 막기** → 멀티 방 생성 창이 `await InitMultiCon()`에서 영원히 대기해 ESC/ENTER 입력이 먹통(2026-11-23 실기). 접속 차단은 "보류"가 아니라 "로컬에서 즉시 실패"로 해 게임의 접속 실패 처리 경로를 타게 할 것
- **`MultiplayController.ConnectAsync(string, CancellationToken)`를 직접 Harmony 후킹** → 멀티 메뉴(F2)를 여는 순간 게임이 죽는다(2026-11-23 실기: `AccessViolationException at IL2CPP.il2cpp_value_box ← (il2cpp -> managed) ConnectAsync`, WER `coreclr.dll 0xc0000005`). **struct 인자(`CancellationToken`)를 받는 메서드는 Il2CppInterop 트램펄린이 박싱하다 크래시**한다. 패치 본문(Prefix)이 실행되기 전에 죽으므로 우리 로그가 한 줄도 안 남아 "새 훅은 무관"으로 오판하기 쉽다. **값 형식(struct) 인자·`Nullable<T>` 인자를 가진 메서드는 후킹하지 말고 인자 없는 상위 메서드를 후킹할 것**(`InitMultiCon`). 부팅 `62/62`가 나와도 호출 시점에야 터진다
- **MaxScore를 `CalcNewBestScore`/`ACCalcNewBestScore` Postfix에서 `_stat[0,13]`에 곱하기** → v0.3.0~v0.3.1 내내 전혀 적용되지 않았다(2026-11-23 실기: `MaxScore=2000000`인데 1,000,000 표시, v0.3.2 `[MaxScore]` 로그 0줄). 의사코드(REA)로 확인: 두 메서드는 `PlayerData.SelectedSongId/Level`로 저장된 기록을 조회해 **신기록인지 비교**할 뿐 점수를 쓰지 않고, 저장 흐름이라 `BlockSave`가 켜져 있으면 호출조차 되지 않는다. 점수 누적은 `JudgeStep_PostProcess` → `AddCount(bank, 13, 점수×factor)`(`_stat[bank,13]`·`_stat[3,13]`·`_statLocal[13]` 합산, 음수는 0으로 보정)이고, `factor`는 `1 + (노트값/…)×GameModifier+0x58`인 **보너스 배율**이지 1,000,000 정규화가 아니다. 그래서 `factor`를 곱하는 방식도 쓰지 않았다
- **MaxScore를 `PlayBase.GetScoreAndAccuracy` Postfix에서 스케일** → v0.3.2 1차 시도, 이름과 달리 결과 화면이 이 메서드를 쓰지 않아 한 번도 호출되지 않았다(실기 `[MaxScore]` 로그에 없음). **의사코드·이름만 보고 "점수 출처"를 단정하지 말고, 먼저 로그만 남기는 훅으로 실제 호출 경로를 확인할 것**
- `ScoreRoller.InitData(string)` Prefix로 표시 문자열을 다시 스케일하던 코드도 제거했다(다른 경로와 겹치면 이중 스케일, `MaxScore<1,000,000`이면 특히 위험)
- `F9`(ON/OFF)·`F10`(재스캔) 단축키는 문서에만 있었고 **구현된 적이 없다**(v0.3.1 감사에서 확인, 문서에서 삭제). F10을 구현하려면 단순 `CustomPackManager.Scan()`으로는 안 된다: 곡 ID가 스캔 순서로 다시 매겨져 이미 주입된 `songTable` 항목과 어긋나고, 새 곡은 `Mk2SongLoader.CacheSongTable`을 다시 돌리기 전엔 목록에 안 나온다
- **(보류, v0.3.35 감사) `BuildStep`에서 빈 칸 `Note` 객체를 한 개로 공유** → 행×레인마다 Il2Cpp `Note`를 새로 만드는 것이 Il2Cpp 구성 시간의 대부분이지만, 게임이 판정 중 노트 객체(`mExtra` 등)에 쓰는지 실측하지 않아 넣지 않았다. 시도하려면 먼저 빈 칸 노트가 판정·이펙트 경로에서 쓰이지 않는다는 것을 ISIL로 확인할 것
- **Windows PowerShell 5.1 + `$ErrorActionPreference = "Stop"`에서 `git push` 실행** → git이 진행 메시지(`To https://…`)를 stderr로 쓰는 것만으로 `NativeCommandError`가 나 스크립트가 멈춘다(2026-11-23 v0.3.5 게시: 태그만 푸시되고 `gh release create` 전에 중단, 릴리즈는 수동 생성). `tools/release.ps1` 게시 단계는 `Continue`로 바꾸고 `$LASTEXITCODE`로만 판정한다. 같은 이유로 `Set-Content -Encoding UTF8`은 BOM을 붙이므로 노트는 BOM 없는 UTF-8로 쓴다
- 컴퓨터 제어로 인게임 플레이를 검증하려 할 때 다른 Claude 세션이 화면 제어를 쥐고 있으면 `request_access`가 거부된다 → 로그 기반 부팅 검증 + 오프라인 재현 스크립트로 대체했음
- **(v0.3.9 이전) 독립 사본(`H:\pump it up hwa`)을 Steam 클라이언트가 꺼진 상태에서 실행** → `Scene loaded: [0] PIUGame` 약 1초 뒤 `Preferences Saved!`로 조용히 종료된다(2026-11-24 14:18 실기 2회: Steam이 14:17:57~14:18:05에 종료된 뒤). 모드는 정상 로드(60/60)됐고 `CheckTicket` 전에 꺼지며 Player.log에도 오류가 없다. `steam_appid.txt`는 `SteamAPI_RestartAppIfNecessary`만 피할 뿐 `SteamAPI_Init`에는 Steam 클라이언트가 필요하다(**추정**: 게임 `SteamManager`가 Init 실패 시 종료). 같은 사본이 Steam이 켜져 있던 14:14·14:17에는 선곡까지 정상. → **v0.3.9에서 해결**: `SteamManager.InitManager` 훅(`IsUseSteam=false`)이 이 종료 경로(`SteamClient.Init`)를 건너뛰어 Steam 없이 부팅된다(사용자 실기 확인). `OfflineMode=0`이면 이 훅이 꺼지므로 다시 Steam이 필요하다
- **열거형 "값 추가" 판정을 대조 개수로 한 것 (v0.3.42~v0.3.48)**: `VerifyEnumLayout`이 `Enum.GetValues(...).Length > 대조 이름 수`면 "값이 끝에 추가됐다"고 알렸는데, `JUDGE`는 1.6.0부터 이름이 17개(`eZoneMax`·`eStepG`~`eStepC`·`eJudgeNone` 등, 값 중복 포함)이고 모드는 0~4만 대조한다. 그래서 업데이트가 없는데도 부팅마다 `[Build] JUDGE 열거형에 검증 빌드보다 값 12개가 끝에 추가됐습니다` 정보 줄이 나왔다(2026-12-10 v0.3.48 실기 부팅에서 발견). v0.3.49에서 1.6.0 전체 이름 수(`JUDGE` 17, `NetCommand` 42)와 `Enum.GetNames` 수를 비교하도록 고쳤다 — 일부만 대조하는 열거형은 전체 이름 수를 따로 상수로 둘 것.
