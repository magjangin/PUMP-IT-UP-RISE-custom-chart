using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader.Utils;

namespace PIURiseCustom
{
    /// <summary>
    /// 게임 업데이트 내성용 패치 적용기.
    ///
    /// MelonLoader 기본 동작(HarmonyInstance.PatchAll)은 패치 클래스 하나가 실패하면(업데이트로 메서드가 사라지거나
    /// 이름·시그니처가 바뀐 경우) 예외로 중단되어 그 뒤의 패치가 전부 빠지거나 모드 초기화가 통째로 실패한다.
    /// 그래서 [assembly: HarmonyDontPatchAll]로 일괄 패치를 끄고, 여기서 패치 클래스마다 따로 적용·격리한다.
    /// 실패한 패치는 로그에 이름을 남기고 나머지 기능은 그대로 동작한다.
    /// </summary>
    internal static class SafePatcher
    {
        // 실기 검증을 마친 최신 빌드(1.7.0) + 이전 호환 빌드(1.6.0, 독립 사본 H:\pump it up hwa).
        // 둘 중 어느 쪽에도 맞지 않으면 경고만 하고 계속 진행한다.
        internal const string VerifiedSteamBuildId = "27638235";
        internal const string VerifiedGameVersion = "1.7.0";
        internal const long VerifiedGameAssemblySize = 77087232;
        internal const long VerifiedMetadataSize = 17899300;

        private const string LegacyVerifiedSteamBuildId = "26399668";
        private const string LegacyVerifiedGameVersion = "1.6.0";
        private const long LegacyVerifiedGameAssemblySize = 76827648;
        private const long LegacyVerifiedMetadataSize = 17858588;

        private static readonly BuildFingerprint VerifiedBuild = new(VerifiedSteamBuildId, VerifiedGameVersion, VerifiedGameAssemblySize, VerifiedMetadataSize);
        private static readonly BuildFingerprint LegacyVerifiedBuild = new(LegacyVerifiedSteamBuildId, LegacyVerifiedGameVersion, LegacyVerifiedGameAssemblySize, LegacyVerifiedMetadataSize);
        private static readonly BuildFingerprint[] KnownVerifiedBuilds = { LegacyVerifiedBuild, VerifiedBuild };

        /// <summary>검증한 빌드 하나. 빌드 번호·게임 버전은 못 읽었으면(null) 어긋난 것으로 보지 않고, 파일 크기는 둘 다 같아야 한다.</summary>
        private readonly struct BuildFingerprint
        {
            private readonly string _buildId, _gameVersion;
            private readonly long _assemblySize, _metadataSize;

            public BuildFingerprint(string buildId, string gameVersion, long assemblySize, long metadataSize)
            {
                _buildId = buildId;
                _gameVersion = gameVersion;
                _assemblySize = assemblySize;
                _metadataSize = metadataSize;
            }

            public string Label => $"{_buildId} / {_gameVersion}";

            public bool HasFiles(long assemblySize, long metadataSize) => assemblySize == _assemblySize && metadataSize == _metadataSize;

            public bool Matches(string buildId, string gameVersion, long assemblySize, long metadataSize) =>
                (buildId == null || buildId == _buildId) && (gameVersion == null || gameVersion == _gameVersion) && HasFiles(assemblySize, metadataSize);
        }

        internal static readonly List<string> FailedPatches = new();
        internal static int AppliedCount { get; private set; }
        internal static bool BuildFingerprintMatched { get; private set; }

        private sealed class PatchFailureStats
        {
            public readonly SortedDictionary<string, int> ByGroup = new(StringComparer.Ordinal);
            public int OfflineFailed;
            public int OnlineGuardFailed;
            public int SaveGuardFailed;

            public void Record(Type type)
            {
                // 패치 클래스는 기능별 정적 클래스(OfflineStubPatches 등) 안에 중첩돼 있다 → 바깥 클래스 이름이 곧 기능 그룹
                string group = type.DeclaringType?.Name ?? "Mod";
                ByGroup[group] = ByGroup.TryGetValue(group, out int n) ? n + 1 : 1;
                if (type.DeclaringType == typeof(OfflineStubPatches))
                {
                    OfflineFailed++;
                    if (type == typeof(OfflineStubPatches.NetworkManager_Send_Patch) ||
                        type == typeof(OfflineStubPatches.CommonUtil_SetPlayLogAtServer_Patch))
                        OnlineGuardFailed++;
                }
                else if (type == typeof(GameplayOptionPatches.PlayerData_SaveUserPlayResult_BlockSave_Patch) ||
                         type == typeof(GameplayOptionPatches.PlayerData_TrimMainLog_Guard_Patch))
                {
                    SaveGuardFailed++;
                }
            }
        }

        public static void ApplyAll(HarmonyLib.Harmony harmony)
        {
            FailedPatches.Clear();
            AppliedCount = 0;

            if (harmony == null)
            {
                Mod.Log?.Error("[Patch] Harmony 인스턴스가 null이어서 패치를 적용할 수 없습니다.");
                return;
            }

            var allTypes = AccessTools.GetTypesFromAssembly(typeof(SafePatcher).Assembly);
            var patchTypes = CollectPatchTypes(allTypes);
            var stats = new PatchFailureStats();

            var sw = System.Diagnostics.Stopwatch.StartNew();
            int preparedMethods = 0;

            foreach (var type in patchTypes)
                ApplySinglePatch(harmony, type, stats, ref preparedMethods);

            LogPatchSummary(patchTypes.Count, stats);
            PrecompileAllHelpers(allTypes, patchTypes, sw, preparedMethods);
        }

        private static List<Type> CollectPatchTypes(Type[] allTypes)
        {
            var patchTypes = new List<Type>();
            foreach (var t in allTypes)
            {
                if (t == null) continue;
                if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)
                    patchTypes.Add(t);
            }
            patchTypes.Sort((a, b) => string.CompareOrdinal(a.FullName, b.FullName));
            return patchTypes;
        }

        private static void ApplySinglePatch(HarmonyLib.Harmony harmony, Type type, PatchFailureStats stats, ref int preparedMethods)
        {
            try
            {
                // 패치 본문을 걸기 전에 미리 JIT한다(v0.3.6). 게임 업데이트로 interop에서 필드·메서드가 사라지면
                // 예전엔 그 패치가 처음 불릴 때 MissingFieldException 등이 나고, Il2CppInterop 트램펄린이 예외를 삼켜
                // Prefix라면 원본 메서드까지 조용히 건너뛰었다. 여기서 실패하면 패치를 아예 걸지 않아 원본이 그대로 돈다.
                preparedMethods += PrecompileType(type);
                var patched = harmony.CreateClassProcessor(type).Patch();
                // 업데이트로 TargetMethod(s)가 빈 목록·null을 돌려주면 Harmony는 예외 없이 "0개 패치"로 끝날 수 있다.
                // 그 경우를 '적용 성공'으로 세면 기능이 조용히 빠진다 → 실패로 집계해 그룹별 경고·Error 승격 경로를 그대로 탄다(v0.3.26).
                if (patched == null || patched.Count == 0)
                    throw new InvalidOperationException("대상 메서드 0개 — TargetMethod가 업데이트 후 아무 메서드도 찾지 못했습니다");
                AppliedCount++;
            }
            catch (Exception ex)
            {
                FailedPatches.Add(type.Name);
                stats.Record(type);
                Mod.Log?.Warning($"[Patch] 적용 실패(해당 기능만 비활성): {type.FullName} — {DescribeRoot(ex)}");
            }
        }

        private static void LogPatchSummary(int totalCount, PatchFailureStats stats)
        {
            if (totalCount == 0 || AppliedCount == 0)
            {
                Mod.Log?.Error($"[Patch] 적용된 Harmony 패치가 없습니다({AppliedCount}/{totalCount}) — MelonLoader·Harmony 호환성 또는 게임 빌드를 점검하세요.");
            }
            else if (FailedPatches.Count == 0)
            {
                Mod.Log?.Msg($"[Patch] Harmony 패치 {AppliedCount}/{totalCount}개 적용 완료");
            }
            else
            {
                var groupSb = new StringBuilder();
                foreach (var kv in stats.ByGroup)
                {
                    if (groupSb.Length > 0) groupSb.Append(", ");
                    groupSb.Append(kv.Key).Append(' ').Append(kv.Value).Append('개');
                }
                Mod.Log?.Warning($"[Patch] Harmony 패치 {AppliedCount}/{totalCount}개 적용, 실패 {FailedPatches.Count}개 [{groupSb}]: {string.Join(", ", FailedPatches)} " +
                                "— 게임 업데이트로 대상 메서드가 바뀌었을 수 있습니다. docs/hooks.md 업데이트 점검 절차를 따르세요.");
            }

            // 오프라인 관문 또는 OnlineGuard가 하나라도 빠지면 실제 서버로 기록이 나갈 수 있다. 다른 기능 실패와 달리 조용히 넘기면 안 된다.
            if (stats.OfflineFailed > 0 && SaveCustomConfig.OfflineMode)
                Mod.Log?.Error($"[Patch] 오프라인 스텁 패치 {stats.OfflineFailed}개 적용 실패 — OfflineMode=1이어도 일부 통신이 실제 서버로 나갈 수 있습니다. " +
                              "고치기 전에는 온라인 계정으로 플레이하지 마세요 (docs/hooks.md §5-6).");
            else if (stats.OnlineGuardFailed > 0)
                Mod.Log?.Error($"[OnlineGuard] 온라인 결과 보호 패치 {stats.OnlineGuardFailed}개 적용 실패 — OfflineMode=0 상태에서 커스텀 곡·AutoPlay·AllPerfect 기록이 서버로 전송될 수 있습니다. " +
                              "고치기 전에는 온라인 계정으로 플레이하지 마세요 (docs/hooks.md §5-6).");
            if (stats.SaveGuardFailed > 0)
                Mod.Log?.Error($"[SaveGuard] 로컬 세이브 보호 패치 {stats.SaveGuardFailed}개 적용 실패 — 커스텀 곡·AutoPlay·AllPerfect 기록이 로컬 세이브/mainLog에 저장될 수 있습니다.");
        }

        // 패치가 부르는 도우미(파서·오버레이·스텁 응답 등)도 같은 방식으로 미리 JIT한다.
        // 한 도우미 타입 안의 모든 깨진 메서드를 한 번에 모아 보고하고, 정상 메서드는 계속 JIT한다(v0.3.21).
        private static void PrecompileAllHelpers(Type[] allTypes, List<Type> patchTypes, System.Diagnostics.Stopwatch sw, int preparedMethods)
        {
            var helperFailures = new List<string>();
            bool offlineHelperFailed = false;
            bool saveGuardHelperFailed = false;
            var patchTypeSet = new HashSet<Type>(patchTypes);
            foreach (var type in allTypes)
            {
                if (type == null || type.IsNested || patchTypeSet.Contains(type))
                    continue; // 중첩 타입은 바깥 타입에서 함께 처리, 패치 클래스는 위에서 처리
                int before = helperFailures.Count;
                PrecompileHelperType(type, patchTypeSet, helperFailures, ref preparedMethods);
                if (helperFailures.Count > before)
                {
                    if (type == typeof(OfflineStubPatches))
                        offlineHelperFailed = true;
                    else if (type == typeof(GameplayOptionPatches))
                        saveGuardHelperFailed = true;
                }
            }
            sw.Stop();
            LogHelperSummary(helperFailures, offlineHelperFailed, saveGuardHelperFailed, preparedMethods, sw.ElapsedMilliseconds);
        }

        private static void LogHelperSummary(List<string> helperFailures, bool offlineHelperFailed, bool saveGuardHelperFailed, int preparedMethods, long elapsedMs)
        {
            if (helperFailures.Count == 0)
                Mod.Log?.Msg($"[Patch] 사전 JIT 점검 통과 — 메서드 {preparedMethods}개 (패치 적용 포함 {elapsedMs}ms)");
            else
                Mod.Log?.Warning($"[Patch] 사전 JIT 점검에서 도우미 {helperFailures.Count}곳이 게임 interop과 맞지 않습니다(해당 기능 오동작 가능): " +
                                string.Join(" | ", helperFailures));
            if (offlineHelperFailed)
            {
                if (SaveCustomConfig.OfflineMode)
                    Mod.Log?.Error("[Patch] 오프라인 스텁 도우미가 게임 interop과 맞지 않습니다 — 고치기 전에는 온라인 계정으로 플레이하지 마세요.");
                else
                    Mod.Log?.Error("[OnlineGuard] 온라인 결과 보호 도우미가 게임 interop과 맞지 않습니다 — OfflineMode=0 상태에서 커스텀 곡·AutoPlay·AllPerfect 기록이 서버로 전송될 수 있습니다.");
            }
            if (saveGuardHelperFailed)
                Mod.Log?.Error("[SaveGuard] 플레이 옵션·로컬 세이브 보호 도우미가 게임 interop과 맞지 않습니다 — 커스텀 곡·AutoPlay·AllPerfect 기록이 로컬 세이브/mainLog에 저장될 수 있습니다.");
        }

        private const BindingFlags AllDeclared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        private static bool IsJittable(MethodBase m)
        {
            if (m.IsAbstract || m.ContainsGenericParameters)
                return false;
            var impl = m.GetMethodImplementationFlags();
            return (impl & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) == 0;
        }

        /// <summary>
        /// 타입(과 그 안의 람다·중첩 타입)의 메서드를 전부 JIT해, 게임 업데이트로 사라진 interop 멤버 참조를 지금 드러낸다.
        /// 패치 클래스용: 첫 실패에서 예외를 던진다. 제네릭 정의·추상·대리자 타입처럼 JIT할 본문이 없는 것은 건너뛴다.
        /// </summary>
        private static int PrecompileType(Type type, HashSet<Type> skip = null)
        {
            int count = 0;
            WalkJittable(type, skip, (owner, m) =>
            {
                try { RuntimeHelpers.PrepareMethod(m.MethodHandle); count++; }
                catch (Exception ex) { throw new InvalidOperationException($"{owner.Name}.{m.Name} JIT 실패 — {DescribeRoot(ex)}", ex); }
            });
            return count;
        }

        // 도우미 타입용: 실패를 모두 모으고 정상 메서드는 계속 JIT한다(v0.3.21).
        // 게임 업데이트로 시그니처 내 interop 타입이 통째로 삭제돼 GetMethods/GetNestedTypes가 TypeLoadException을 던져도 전체 점검이 중단되지 않게 격리한다.
        private static void PrecompileHelperType(Type type, HashSet<Type> skip, List<string> failures, ref int prepared)
        {
            int count = 0;
            try
            {
                WalkJittable(type, skip, (owner, m) =>
                {
                    try { RuntimeHelpers.PrepareMethod(m.MethodHandle); count++; }
                    catch (Exception ex) { failures.Add($"{owner.Name}.{m.Name}: {DescribeRoot(ex)}"); }
                });
            }
            catch (Exception ex)
            {
                failures.Add($"{type?.Name ?? "(null)"}: {DescribeRoot(ex)}");
            }
            prepared += count;
        }

        // 두 사전 JIT 경로가 같은 순회 규칙(메서드 → 생성자 → 중첩 타입, skip 제외)을 쓰도록 한 곳에 모은다(v0.3.26, 중복 제거).
        private static void WalkJittable(Type type, HashSet<Type> skip, Action<Type, MethodBase> visit)
        {
            if (type == null || type.IsEnum || type.ContainsGenericParameters || typeof(Delegate).IsAssignableFrom(type) || type.IsInterface)
                return;

            foreach (var m in type.GetMethods(AllDeclared))
                if (IsJittable(m)) visit(type, m);
            foreach (var c in type.GetConstructors(AllDeclared))
                if (IsJittable(c)) visit(type, c);

            foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (nested == null || (skip != null && skip.Contains(nested)))
                    continue;
                WalkJittable(nested, skip, visit);
            }
        }

        private static string DescribeRoot(Exception ex)
        {
            if (ex == null) return string.Empty;
            var root = ex;
            for (int depth = 0; depth < 8; depth++)
            {
                if (root.InnerException != null)
                {
                    root = root.InnerException;
                    continue;
                }
                if (root is ReflectionTypeLoadException rtle && rtle.LoaderExceptions != null)
                {
                    Exception firstLoader = null;
                    foreach (var le in rtle.LoaderExceptions)
                    {
                        if (le != null) { firstLoader = le; break; }
                    }
                    if (firstLoader != null && !ReferenceEquals(firstLoader, root))
                    {
                        root = firstLoader;
                        continue;
                    }
                }
                break;
            }
            return root == ex ? $"{ex.GetType().Name}: {ex.Message}" : $"{ex.Message} -> {root.GetType().Name}: {root.Message}";
        }

        /// <summary>
        /// 실행 중인 게임 빌드가 검증 빌드와 같은지 로그로 알린다 (Steam appmanifest의 buildid + Application.version).
        /// 정보 제공용이며 실패해도 아무 영향이 없다.
        /// </summary>
        public static void LogGameBuildInfo()
        {
            string buildId = TryReadSteamBuildId();
            string appVersion = null;
            try { appVersion = UnityEngine.Application.version; } catch { }

            long asmSize = TryGetFileSize("GameAssembly.dll");
            long metaSize = TryGetFileSize(Path.Combine(DataFolderName(), "il2cpp_data", "Metadata", "global-metadata.dat"));

            int matchedIdx = -1;
            bool filesMatched = false;
            for (int i = 0; i < KnownVerifiedBuilds.Length; i++)
            {
                if (KnownVerifiedBuilds[i].Matches(buildId, appVersion, asmSize, metaSize) && matchedIdx < 0)
                    matchedIdx = i;
                if (KnownVerifiedBuilds[i].HasFiles(asmSize, metaSize))
                    filesMatched = true;
            }
            bool matches = matchedIdx >= 0;
            BuildFingerprintMatched = matches;

            string fingerprint = asmSize < 0 && metaSize < 0
                ? "파일 지문 읽기 실패"
                : filesMatched
                    ? "파일 지문 일치"
                    : $"파일 지문 불일치(GameAssembly {asmSize}, metadata {metaSize})";
            BuildFingerprint labelBuild = matches ? KnownVerifiedBuilds[matchedIdx] : VerifiedBuild;
            string info = $"[Build] Steam buildid={buildId ?? "(알 수 없음)"}, 게임 버전={appVersion ?? "(알 수 없음)"}, {fingerprint} " +
                          $"(검증 빌드 {labelBuild.Label})";

            if (!matches)
                Mod.Log?.Warning(info + " — 검증되지 않은 빌드입니다. 패치 실패·오동작 시 AGENTS.md, docs/hooks.md를 참고하세요.");
            else
                Mod.Log?.Msg(info);
        }

        private static long TryGetFileSize(string relativePath)
        {
            try
            {
                string root = MelonEnvironment.GameRootDirectory;
                if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(relativePath))
                    return -1;
                var fi = new FileInfo(Path.Combine(root, relativePath));
                return fi.Exists ? fi.Length : -1;
            }
            catch
            {
                return -1;
            }
        }

        // "<exe 이름>_Data" (Unity 규칙). exe 이름이 바뀌어도 맞게 실행 파일 이름에서 만든다.
        private static string DataFolderName()
        {
            try
            {
                string exe = MelonEnvironment.GameExecutablePath;
                if (!string.IsNullOrEmpty(exe))
                    return Path.GetFileNameWithoutExtension(exe) + "_Data";
            }
            catch { }
            return "PUMP IT UP RISE_Data";
        }

        private static readonly Regex BuildIdRegex = new(
            "\"buildid\"\\s*\"(\\d+)\"",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
            TimeSpan.FromSeconds(1));

        private static string TryReadSteamBuildId()
        {
            try
            {
                // <steamapps>\common\<게임> → <steamapps>\appmanifest_2756930.acf
                string root = MelonEnvironment.GameRootDirectory;
                if (string.IsNullOrEmpty(root)) return null;
                var gameDir = new DirectoryInfo(root);
                var steamApps = gameDir.Parent?.Parent;
                if (steamApps == null) return null;

                string acf = Path.Combine(steamApps.FullName, "appmanifest_2756930.acf");
                if (!File.Exists(acf)) return null;
                // 정상 ACF는 수 KB 수준이다. 손상·비정상 대용량 파일로 부팅이 멈추지 않도록 상한을 둔다.
                const long MaxAcfBytes = 4L * 1024 * 1024;
                if (new FileInfo(acf).Length > MaxAcfBytes) return null;

                string text = Util.DecodeSmart(Util.ReadAllBytesShared(acf));
                var m = BuildIdRegex.Match(text);
                return m.Success ? m.Groups[1].Value : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
