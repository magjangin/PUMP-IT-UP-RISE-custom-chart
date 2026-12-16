using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppPIUMobileStepDLL;
using MelonLoader;

[assembly: MelonInfo(typeof(PIURiseSkeleton.Mod), "PIURiseSkeleton", PIURiseSkeleton.Mod.Version, "magjangin")]
[assembly: MelonGame("ANDAMIRO", "PUMP IT UP RISE")]
// 업데이트 내성: 훅 1개가 깨져도 나머지 진단 훅이 유지되도록 일괄 PatchAll 대신 클래스별로 격리 적용한다
[assembly: HarmonyDontPatchAll]

namespace PIURiseSkeleton
{
    // 읽기 전용 스켈레톤: 판정/점수 값을 바꾸지 않고 로그만 남긴다.
    // 이 게임은 온라인 기록·멀티 기능이 있어 값을 바꾸는 패치는 기록 오염 위험이 있다(docs\hooks.md 참고).
    public class Mod : MelonMod
    {
        public const string Version = "0.1.2";
        internal static MelonLogger.Instance Log;
        // JUDGE 0 Perfect, 1 Great, 2 Good, 3 Bad, 4 Miss
        internal static readonly int[] JudgeCounts = new int[5];

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            int applied = 0;
            Type[] patches =
            {
                typeof(MainStage_Start_Patch),
                typeof(PUMPPlayer_JudgeStep_PostProcess_Patch),
                typeof(MainStage_SaveResult_Patch)
            };
            foreach (var p in patches)
            {
                try
                {
                    var patched = HarmonyInstance?.CreateClassProcessor(p).Patch();
                    if (patched == null || patched.Count == 0)
                        throw new InvalidOperationException("대상 메서드 0개");
                    applied++;
                }
                catch (Exception ex)
                {
                    Log?.Warning($"[PIURiseSkeleton] 패치 적용 실패({p.Name}): {ex.GetType().Name}: {ex.Message}");
                }
            }
            Log?.Msg($"PIURiseSkeleton v{Version} loaded ({applied}/{patches.Length} read-only hooks applied)");
        }

        // PIURiseCustom과 같은 Mods\ 폴더에 두면 같은 메서드에 판정 집계 훅이 두 벌 걸리고 로그가 섞인다(AGENTS.md 빌드 명령 주석).
        // 모든 모드가 등록된 뒤 한 번 확인해 경고만 남긴다(v0.3.35 감사, 동작은 바꾸지 않음).
        public override void OnLateInitializeMelon()
        {
            try
            {
                if (RegisteredMelons == null) return;
                foreach (var m in RegisteredMelons)
                {
                    if (m != null && m.Info != null && m.Info.Name == "PIURiseCustom")
                    {
                        Log?.Warning("PIURiseCustom이 함께 로드되었습니다 — 스켈레톤은 단독 분석용입니다. Mods 폴더에서 둘 중 하나를 빼세요.");
                        break;
                    }
                }
            }
            catch { }
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            Log?.Msg($"Scene loaded: [{buildIndex}] {sceneName}");
        }

        public override void OnApplicationQuit()
        {
            var c = JudgeCounts;
            Log?.Msg($"PIURiseSkeleton quit — last counts: Perfect {c[0]} / Great {c[1]} / Good {c[2]} / Bad {c[3]} / Miss {c[4]}");
        }

        internal static void ResetCounts()
        {
            for (int i = 0; i < JudgeCounts.Length; i++) JudgeCounts[i] = 0;
        }
    }

    [HarmonyPatch(typeof(MainStage), nameof(MainStage.Start))]
    internal static class MainStage_Start_Patch
    {
        private static void Postfix()
        {
            try
            {
                Mod.ResetCounts();
                Mod.Log?.Msg("MainStage.Start — 인게임 스테이지 시작, 판정 카운터 초기화");
            }
            catch { }
        }
    }

    // RVA 0x79A7B0 — 판정 1회마다 호출 (logs\JudgeStep_PostProcess.rea.c)
    [HarmonyPatch(typeof(PUMPPlayer), nameof(PUMPPlayer.JudgeStep_PostProcess))]
    internal static class PUMPPlayer_JudgeStep_PostProcess_Patch
    {
        private static void Postfix(JUDGE __1)
        {
            int j = (int)__1;
            if ((uint)j < (uint)Mod.JudgeCounts.Length) Mod.JudgeCounts[j]++;
        }
    }

    // RVA 0x680FB0 — 곡 종료 후 결과 생성 진입 (logs\SaveResult.rea.c)
    [HarmonyPatch(typeof(MainStage), nameof(MainStage.SaveResult))]
    internal static class MainStage_SaveResult_Patch
    {
        private static void Postfix()
        {
            try
            {
                var c = Mod.JudgeCounts;
                Mod.Log?.Msg($"MainStage.SaveResult — Perfect {c[0]} / Great {c[1]} / Good {c[2]} / Bad {c[3]} / Miss {c[4]}");
            }
            catch { }
        }
    }
}
