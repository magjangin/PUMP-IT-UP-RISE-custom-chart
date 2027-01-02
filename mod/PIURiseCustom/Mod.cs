using HarmonyLib;
using Il2Cpp;
using Il2CppPIUMobileStepDLL;
using MelonLoader;

[assembly: MelonInfo(typeof(PIURiseCustom.Mod), "PIURiseCustom", PIURiseCustom.Mod.Version, "화영왕")]
[assembly: MelonGame("ANDAMIRO", "PUMP IT UP RISE")]
// 일괄 PatchAll 대신 SafePatcher가 패치 클래스별로 격리 적용한다 (업데이트 내성, SafePatcher.cs 참고)
[assembly: HarmonyDontPatchAll]

namespace PIURiseCustom
{
    public class Mod : MelonMod
    {
        public const string Version = "0.8.20";

        internal static MelonLogger.Instance Log;
        internal static HarmonyLib.Harmony PatchHarmony;
        // 관리 쪽 프레임 번호(OnUpdate마다 +1). 매 노트 경로에서 Time.frameCount 같은 IL2CPP 호출 없이 "이번 프레임에 이미 읽었나"를 판정한다.
        internal static int FrameIndex;
        internal static readonly int[] JudgeCounts = new int[5];

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            HookFault.Sink = static msg => Log?.Warning(msg);
            PatchHarmony = HarmonyInstance;
            InstallCrashLogging();
            SafePatcher.LogGameBuildInfo();
            VerifyJudgeEnumLayout();

            ModConfig.Init();
            SaveCustomConfig.InitAndLoad();
            SmokeTest.Init();
            IntroSkipper.Init();
            CustomPackManager.EnsureSampleFoldersAndScan();
            // 자켓 PNG를 패치 적용(약 1초) 동안 스레드 풀에서 미리 푼다 — 선곡 리스트가 처음 그려질 때 메인 스레드 디코딩 제거(v0.3.12)
            try { SongTableInjectorPatches.PrefetchCatalogJackets(); }
            catch (System.Exception ex) { Log?.Warning($"[CustomJacket] 자켓 미리 디코딩 시작 실패(기존 방식으로 동작): {ex.Message}"); }

            SafePatcher.ApplyAll(HarmonyInstance);

            Log?.Msg($"PIURiseCustom v{Version} loaded | Offline={SaveCustomConfig.OfflineMode} | Custom={SaveCustomConfig.CustomEnabled} | Root={ModConfig.ResolvedCustomRoot} | Songs={CustomPackManager.CatalogSongs.Count} | Patches={SafePatcher.AppliedCount} (실패 {SafePatcher.FailedPatches.Count}, 노트 비주얼 훅은 MainStage.Start 때 필요 시 부착)");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            ClearAllStageSubsystems();
            // 매 프레임 예외 경고는 씬마다 1회씩 다시 허용한다 — 첫 씬의 일시적 예외 하나로 이후 씬의 새 오류가 영영 묻히지 않게(v0.3.26)
            _overlayTickFailed = _marathonTickFailed = _smokeTickFailed = false;
            lock (_unityCrashLock) _seenUnityCrashes.Clear();
            Log?.Msg($"Scene loaded: [{buildIndex}] {sceneName}");
        }

        public override void OnApplicationQuit()
        {
            UninstallCrashLogging();
            ClearAllStageSubsystems();
            HookFault.Sink = null;
        }

        private static bool _crashLoggingInstalled;
        private static UnityEngine.Application.LogCallback _unityLogCallback;
        private static readonly object _unityCrashLock = new();
        private static readonly System.Collections.Generic.HashSet<string> _seenUnityCrashes = new();
        private const int MaxUnityCrashLogsPerScene = 16;

        /// <summary>
        /// 처리되지 않은 .NET 예외·백그라운드 Task 예외·Unity Exception/Assert를 MelonLoader 빨간 오류 로그([ERROR])로 즉시 남긴다.
        /// </summary>
        private static void InstallCrashLogging()
        {
            if (_crashLoggingInstalled)
                return;
            _crashLoggingInstalled = true;
            try
            {
                System.AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
                System.Threading.Tasks.TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
                _unityLogCallback = new System.Action<string, string, UnityEngine.LogType>(OnUnityLogMessage);
                UnityEngine.Application.add_logMessageReceived(_unityLogCallback);
            }
            catch (System.Exception ex)
            {
                _unityLogCallback = null;
                Log?.Warning($"[Crash] 크래시 로거 등록 실패(무시): {ex.Message}");
            }
        }

        private static void UninstallCrashLogging()
        {
            if (!_crashLoggingInstalled)
                return;
            _crashLoggingInstalled = false;
            try { System.AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException; } catch { }
            try { System.Threading.Tasks.TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException; } catch { }
            try
            {
                if (_unityLogCallback != null)
                {
                    UnityEngine.Application.remove_logMessageReceived(_unityLogCallback);
                    _unityLogCallback = null;
                }
            }
            catch { }
        }

        private static void OnUnhandledException(object sender, System.UnhandledExceptionEventArgs e)
        {
            try
            {
                Log?.Error($"[Crash] 처리되지 않은 예외 (종료={e.IsTerminating}): {e.ExceptionObject}");
            }
            catch { }
        }

        private static void OnUnobservedTaskException(object sender, System.Threading.Tasks.UnobservedTaskExceptionEventArgs e)
        {
            try
            {
                Log?.Error($"[Crash] 백그라운드 Task 예외: {e.Exception}");
                e.SetObserved();
            }
            catch { }
        }

        private static void OnUnityLogMessage(string condition, string stackTrace, UnityEngine.LogType type)
        {
            if (type != UnityEngine.LogType.Exception && type != UnityEngine.LogType.Assert)
                return;
            try
            {
                string key = condition ?? "(null)";
                lock (_unityCrashLock)
                {
                    if (_seenUnityCrashes.Count >= MaxUnityCrashLogsPerScene || !_seenUnityCrashes.Add(key))
                        return;
                }
                string msg = string.IsNullOrWhiteSpace(stackTrace)
                    ? $"[Crash][Unity:{type}] {key}"
                    : $"[Crash][Unity:{type}] {key}\n{stackTrace.TrimEnd()}";
                Log?.Error(msg);
            }
            catch { }
        }

        internal static void ClearAllStageSubsystems()
        {
            ClearSubsystem("OverlayUI", InGameOverlayUI.ClearStage);
            ClearSubsystem("GameplayOption", GameplayOptionPatches.ClearStage);
            ClearSubsystem("CustomMedia", CustomMediaPatches.ClearStage);
            ClearSubsystem("NoteVisual", NoteVisualPatches.ClearStage);
        }

        private static void ClearSubsystem(string tag, System.Action action)
        {
            try { action(); }
            catch (System.Exception ex) { Log?.Warning($"[{tag}] 스테이지 정리 중 예외(무시): {ex.Message}"); }
        }

        public override void OnUpdate()
        {
            FrameIndex++;
            // 백그라운드 파일 캐시 예열 결과는 메인 스레드에서 한 번만 출력한다(관리 필드 읽기뿐이라 매 프레임 비용 없음)
            if (CustomPackManager.WarmCacheSummary != null)
            {
                try { CustomPackManager.FlushWarmCacheLog(); }
                catch { }
            }
            // 매 프레임 경로: 예외가 새면 MelonLoader가 프레임마다 스택을 찍어 로그가 폭주한다(게임 업데이트로 필드·입력 API가 바뀐 경우 등).
            // 서브시스템별로 격리해 첫 예외만 남기고 나머지 기능은 계속 돈다(v0.3.4).
            try { InGameOverlayUI.UpdateOverlay(); }
            catch (System.Exception ex) { WarnOnce(ref _overlayTickFailed, "OverlayUI", ex); }
            try { CustomMarathonPatches.OnUpdate(); }
            catch (System.Exception ex) { WarnOnce(ref _marathonTickFailed, "Marathon", ex); }
            if (IntroSkipper.Active)
                IntroSkipper.OnUpdate(); // 예외는 안에서 처리하고 스스로 꺼진다
            if (SmokeTest.Enabled)
            {
                try { SmokeTest.OnUpdate(); }
                catch (System.Exception ex) { WarnOnce(ref _smokeTickFailed, "SmokeTest", ex); }
            }
        }

        private static bool _overlayTickFailed, _marathonTickFailed, _smokeTickFailed;

        private static void WarnOnce(ref bool flag, string tag, System.Exception ex)
        {
            if (flag) return;
            flag = true;
            Log?.Warning($"[{tag}] 매 프레임 갱신 중 예외(이후 같은 예외는 기록 생략): {ex.GetType().Name}: {ex.Message}");
        }

        // 판정 집계(JudgeCounts)·오버레이·AutoPlay/AllPerfect가 가정하는 JUDGE 값 0~4의 이름(1.6.0 덤프 기준).
        private static readonly string[] ExpectedJudgeNames = { "ePerfect", "eGreat", "eGood", "eBad", "eMiss" };

        /// <summary>
        /// 게임 업데이트로 JUDGE 열거형 순서가 바뀌었는지 부팅 때 확인한다(v0.3.39). 모드는 (JUDGE)0=Perfect … 4=Miss를 숫자로 컴파일해 두므로,
        /// 값이 밀리면 패치는 정상 적용되는데 판정 집계·AutoPlay(Perfect 주입)만 조용히 틀어진다. MelonLoader가 업데이트 후 다시 만든
        /// interop 열거형의 이름을 읽어 대조하고, 다르면 경고만 남긴다(동작은 바꾸지 않음).
        /// </summary>
        private static void VerifyJudgeEnumLayout()
        {
            VerifyEnumLayout(typeof(JUDGE), ExpectedJudgeNames, VerifiedJudgeNameCount, "판정 집계·AutoPlay가 틀어질 수 있습니다");
            // 오프라인 스텁 응답 표·[OnlineGuard] 결과 전송 목록도 NetCommand 값을 숫자로 컴파일해 둔다(v0.3.42).
            // 게임이 중간에 명령을 끼워 넣으면 패치는 그대로 붙은 채 엉뚱한 명령을 막고 진짜 기록 전송은 통과시킬 수 있다.
            VerifyEnumLayout(typeof(NetCommand), ExpectedNetCommandNames, ExpectedNetCommandNames.Length,
                "오프라인 스텁 응답·[OnlineGuard] 결과 전송 보류가 다른 명령에 적용될 수 있습니다. 고치기 전에는 온라인 계정으로 플레이하지 마세요");
            // CUSTOM 탭 삽입 기준(ALLTUNES)이 업데이트로 바뀌었는지 확인한다
            try
            {
                if (!System.Enum.IsDefined(typeof(Il2CppPIUUtil.CommonEnums.Channel), Il2CppPIUUtil.CommonEnums.Channel.ALLTUNES))
                    Log?.Warning("[Build] CommonEnums.Channel.ALLTUNES 정의가 검증 빌드와 다릅니다 — CUSTOM 채널 탭 위치가 어긋날 수 있습니다");
            }
            catch (System.Exception ex)
            {
                Log?.Warning($"[Build] Channel 열거형 점검 실패(무시): {ex.GetType().Name}: {ex.Message}");
            }
        }

        // 1.6.0 JUDGE에 정의된 이름 수(0~4 판정 + eZoneMax·eStepG~C·eLevel·eCorrect·eIncorrect·eDivTypeMax·eDivLocalTypeMax·eJudgeNone = 17).
        // 모드가 쓰는 건 0~4뿐이라 순서는 그 다섯만 대조하고, 이름 수는 "업데이트로 값이 늘거나 줄었나"를 알리는 데만 쓴다(v0.3.49).
        private const int VerifiedJudgeNameCount = 17;

        // NetCommand 0~43의 이름(1.6.0: 0~41, 1.7.0: 42~43 추가).
        private static readonly string[] ExpectedNetCommandNames =
        {
            "checkPlayerInfoError", "setPlayerInfo", "getPlayerInfos", "setRankResult", "getRank",
            "getPlayerEquips", "setPlayerEquip", "getPlayerInven", "getDivisionInfo", "setDivisionInfo",
            "getDivisionChallengeLog", "setUseSeasonPoint", "setSeasonPassInfo", "getSeasonPassInfo", "getUseSeasonPointList",
            "setBattlePointInfo", "getBattleLeaders", "addPlayerInven", "getMyLeaderBoard", "getMyBattleScore",
            "getMaintenanceSchedule", "getGameStartTime", "heartbeat", "checkTicketAndAuth", "getPlayerWorldMaxMCoin",
            "getPlayerWorldMaxMissionList", "setWorldMaxMissionTry", "setWorldMaxMissionClear", "trialDlcPlay", "trialWorldMaxPlay",
            "playLog", "getHighlightOwnList", "buyHighlight", "getHighlightClearList", "setHighlightClear",
            "getDailyQuest", "updateDailyQuestProgress", "claimDailyQuestReward", "tryampassConnect", "getHighlightCurrency",
            "setBossClear", "getSkillUpBossSongs", "buySkillUpShopItem", "getSkillUpStepOwn"
        };

        // 1.6.0 NetCommand 열거형에 정의된 이름 수 (1.7.0은 44개)
        private const int LegacyNetCommandNameCount = 42;

        /// <summary>
        /// interop 열거형 값 0..n-1의 이름을 검증 빌드 기준과 대조해 다르면 경고 한 줄을 남긴다(동작은 바꾸지 않음).
        /// 대조한 순서가 같고 전체 이름 수만 검증 빌드와 다르면(값이 덧붙거나 빠짐) 정보로만 알린다(v0.3.42).
        /// v0.3.49: 이름 수는 대조 개수가 아니라 1.6.0에 정의된 전체 이름 수와 비교한다 — v0.3.42~0.3.48은 JUDGE(이름 17개 중 0~4만 대조)에
        /// "값 12개가 끝에 추가됐습니다" 정보 줄을 잘못 남겼다(2026-12-10 실기 부팅에서 발견).
        /// </summary>
        private static void VerifyEnumLayout(System.Type enumType, string[] expected, int verifiedNameCount, string impact)
        {
            if (enumType == null || expected == null)
                return;
            try
            {
                int count = System.Enum.GetNames(enumType).Length;
                int checkLen = System.Math.Min(expected.Length, count);
                var mismatches = new System.Collections.Generic.List<string>();
                for (int i = 0; i < checkLen; i++)
                {
                    string actual = System.Enum.GetName(enumType, i);
                    if (!string.Equals(actual, expected[i], System.StringComparison.Ordinal))
                        mismatches.Add($"{i}={actual ?? "(없음)"}(기대 {expected[i]})");
                }
                if (mismatches.Count > 0)
                {
                    Log?.Warning($"[Build] {enumType.Name} 열거형 순서가 검증 빌드와 다릅니다: {string.Join(", ", mismatches)} — {impact}(docs/hooks.md §5)");
                    return;
                }
                // NetCommand는 1.6.0(42개)과 1.7.0(44개) 모두 실기 검증됨
                bool knownLegacyNetCommand = enumType == typeof(NetCommand) && count == LegacyNetCommandNameCount;
                if (count != verifiedNameCount && !knownLegacyNetCommand)
                    Log?.Msg($"[Build] {enumType.Name} 열거형 이름 수가 검증 빌드와 다릅니다({verifiedNameCount} → {count}, 대조한 0~{checkLen - 1} 순서는 같음) — 새 값은 docs/hooks.md §5 점검");
            }
            catch (System.Exception ex)
            {
                Log?.Warning($"[Build] {enumType.Name} 열거형 점검 실패(무시): {ex.GetType().Name}: {ex.Message}");
            }
        }

        internal static void ResetCounts()
        {
            for (int i = 0; i < JudgeCounts.Length; i++) JudgeCounts[i] = 0;
        }
    }

    // 인게임 시작 시 SaveCustomKey/config.txt 자동 핫리로드 + 판정/비주얼/오버레이 초기화
    [HarmonyPatch(typeof(MainStage), nameof(MainStage.Start))]
    internal static class MainStage_Start_Patch
    {
        private static void Prefix()
        {
            try { SaveCustomConfig.ReloadIfChanged(); }
            catch (System.Exception ex) { Mod.Log?.Warning($"[Config] 핫리로드 오류: {ex.Message}"); }
        }

        private static void Postfix()
        {
            // 단계마다 격리: 하나가 예외를 던져도 나머지 초기화(특히 노트 훅 부착·마라톤 상태 리셋)는 진행한다
            Step("판정 카운트", Mod.ResetCounts);
            Step("오버레이", InGameOverlayUI.ResetForNewStage);
            Step("노트 비주얼", NoteVisualPatches.ResetForNewStage);
            Step("노트 훅 동기화", () => NoteVisualPatches.LateUpdateHooks.Sync(Mod.PatchHarmony)); // config 핫리로드 결과에 맞춰 매 노트 훅을 붙이거나 뗀다
            Step("플레이 옵션", GameplayOptionPatches.ResetForNewStage);
            Step("마라톤", () => CustomMarathonPatches.OnCustomSongStarted(Util.CurrentSongId()));
            SmokeTest.OnStageStarted();
            Mod.Log?.Msg("MainStage.Start — 인게임 시작");
        }

        private static void Step(string name, System.Action action)
        {
            try { action(); }
            catch (System.Exception ex) { Mod.Log?.Warning($"[MainStage.Start] {name} 초기화 오류: {ex.Message}"); }
        }
    }

    [HarmonyPatch(typeof(PUMPPlayer), nameof(PUMPPlayer.JudgeStep_PostProcess))]
    internal static class PUMPPlayer_JudgeStep_PostProcess_Patch
    {
        private static void Postfix(JUDGE __1)
        {
            int j = (int)__1;
            if ((uint)j < (uint)Mod.JudgeCounts.Length) Mod.JudgeCounts[j]++;
        }
    }

    [HarmonyPatch(typeof(MainStage), nameof(MainStage.SaveResult))]
    internal static class MainStage_SaveResult_Patch
    {
        private static void Postfix()
        {
            Mod.ClearAllStageSubsystems();
            var c = Mod.JudgeCounts;
            Mod.Log?.Msg($"MainStage.SaveResult — Perfect {c[0]} / Great {c[1]} / Good {c[2]} / Bad {c[3]} / Miss {c[4]}");
        }
    }

    [HarmonyPatch(typeof(MainStage), "OnDisable")]
    internal static class MainStage_OnDisable_Patch
    {
        private static void Postfix() => Mod.ClearAllStageSubsystems();
    }

    [HarmonyPatch(typeof(MainStage), "OnDestroy")]
    internal static class MainStage_OnDestroy_Patch
    {
        private static void Postfix() => Mod.ClearAllStageSubsystems();
    }
}
