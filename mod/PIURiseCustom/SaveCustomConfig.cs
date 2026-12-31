using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MelonLoader.Utils;
using UnityEngine;

namespace PIURiseCustom
{
    /// <summary>
    /// SaveCustomKey/config.txt 설정 파일 로더 (Sixtar Gate: STARTRAIL / DEFLATE 통합 표준 규격).
    /// - 저장하면 다음 곡(MainStage 진입 시) 자동 핫리로드된다.
    /// - 켜기/끄기 값: 1/0, true/false, 켜짐/꺼짐, on/off, yes/no 모두 지원.
    /// - # 또는 // 로 시작하는 줄은 주석.
    /// </summary>
    internal static class SaveCustomConfig
    {
        public static string ConfigDir
        {
            get
            {
                string root = MelonEnvironment.GameRootDirectory;
                return string.IsNullOrEmpty(root) ? string.Empty : Path.Combine(root, "SaveCustomKey");
            }
        }
        public static string ConfigPath => string.IsNullOrEmpty(ConfigDir) ? string.Empty : Path.Combine(ConfigDir, "config.txt");

        private static DateTime _lastWriteUtc = DateTime.MinValue;
        private static long _lastLength = -1;
        // 부팅 로드(InitAndLoad)가 끝났는가. 부팅 전용 값(OfflineMode·CustomEnabled·UnlockAllDlc)의 "실행 중 변경 금지"는
        // 읽기 성공 여부가 아니라 이 값으로 판정한다(풀코스 2회차). 예전엔 "첫 읽기 성공" 플래그로 판정해, 부팅 때 config.txt가 잠겨 있거나
        // 만들지 못해 첫 읽기가 실패하면 그 플래그가 false로 남아, 다음 곡의 핫리로드가 OfflineMode=0을 실행 중에 그대로 적용했다
        // (오프라인 토큰·커스텀 곡 목록이 부팅 때 정해진 채 온라인 통신이 열리는 경로). 이제 부팅 때 쓴 값(실패 시 기본값)을 끝까지 유지한다.
        private static bool _bootDone;

        // ===== [기본 / 오프라인] =====
        public static bool OfflineMode { get; private set; } = true;
        public static bool CustomEnabled { get; private set; } = true;
        public static float CustomChartOffsetMs { get; private set; } = 0f;
        // 오프라인 모드에서 공식 DLC를 전부 소유한 것으로 처리할지(v0.3.13, 기본 꺼짐). 부팅 때만 적용.
        public static bool UnlockAllDlc { get; private set; } = false;
        // 부팅 때 경고문·로고·오프닝 영상을 자동으로 넘길지(IntroSkipper.cs, 기본 꺼짐). 부팅 때만 적용
        public static bool SkipIntro { get; private set; } = false;

        // ===== [플레이] =====
        public static bool AutoPlay { get; private set; } = false;
        public static bool AllPerfect { get; private set; } = false;
        public static bool BlockSave { get; private set; } = true;
        public static int MaxScore { get; private set; } = 1000000;

        // ===== [판정바] =====
        public static bool EnableJudgmentBar { get; private set; } = true;
        public static bool JudgmentBarVertical { get; private set; } = true;
        public static int JudgmentBarShape { get; private set; } = 0; // 0=사각, 1=알약, 2=삼각/다이아몬드
        public static int JudgmentBarRangeShape { get; private set; } = -1; // -1=따라감
        public static string JudgmentBarSide { get; private set; } = "Center"; // Left / Right / Center

        // ===== [키뷰어] =====
        public static bool EnableKeyViewer { get; private set; } = true;
        public static Color KeyViewerPressedColor { get; private set; } = new Color(0x26 / 255f, 0xBF / 255f, 0xD9 / 255f, 0xD9 / 255f);
        public static Color KeyViewerNormalColor { get; private set; } = new Color(0x14 / 255f, 0x14 / 255f, 0x14 / 255f, 0xA6 / 255f);
        public static Color KeyViewerGatePressedColor { get; private set; } = new Color(0xFF / 255f, 0x40 / 255f, 0x81 / 255f, 0xE6 / 255f);

        // ===== [노트 흔들림] =====
        public static bool NoteSway { get; private set; } = false;
        public static float NoteSwayAmplitude { get; private set; } = 20f;
        public static float NoteSwaySpeed { get; private set; } = 0.8f;
        public static bool NoteSwayDamping { get; private set; } = true;
        public static float NoteSwayDampingTime { get; private set; } = 0.4f;

        // ===== [노트 속도 카오스] =====
        public static bool NoteSpeedChaos { get; private set; } = false;
        public static float NoteSpeedChaosMin { get; private set; } = 0.6f;
        public static float NoteSpeedChaosMax { get; private set; } = 1.8f;
        public static bool NoteSpeedChaosPerLane { get; private set; } = true;

        // ===== [커스텀 노트 스킨] =====
        public static bool CustomNotes { get; private set; } = false;

        // ===== [서든 / 히든] =====
        public static float Sudden { get; private set; } = 0f;
        public static float Hidden { get; private set; } = 0f;
        public static float LaneCoverSoftness { get; private set; } = 24f;

        // ===== [페이드 인 / 페이드 아웃] =====
        public static bool FadeIn { get; private set; } = false;
        public static float FadeInStart { get; private set; } = 100f;
        public static float FadeInLength { get; private set; } = 20f;
        public static bool FadeOut { get; private set; } = false;
        public static float FadeOutStart { get; private set; } = 20f;
        public static float FadeOutLength { get; private set; } = 20f;

        // ===== [커스텀 곡 마라톤] =====
        public static bool CustomMarathon { get; private set; } = false;
        public static float CustomMarathonAutoNext { get; private set; } = 0f;

        // ===== [진단] =====
        public static bool LaneCoverDebug { get; private set; } = false;
        // 무인 실기 점검(SmokeTest.cs). 부팅 때만 적용
        public static bool SmokeTest { get; private set; } = false;

        private const string DefaultTemplate =
@"# PIURiseCustom 모드 설정 파일 (SaveCustomKey/config.txt)
# Sixtar Gate: STARTRAIL / DEFLATE 통합 규격과 호환됩니다.
# 저장하면 다음 곡(플레이 씬에 들어갈 때)부터 적용됩니다. 게임을 다시 켤 필요는 없습니다.
# 켜기/끄기 값: 1/0, true/false, 켜짐/꺼짐, on/off 모두 됩니다. # 또는 // 로 시작하는 줄은 주석입니다.

# ===== [기본 / 오프라인] =====
OfflineMode=1
CustomEnabled=1
CustomChartOffsetMs=0
# 오프라인 모드에서 공식 DLC 곡을 전부 소유한 것으로 처리 (0=끔: DLC 없음으로 처리, 1=켬). 게임을 다시 켜야 적용
UnlockAllDlc=0
# 게임을 켤 때 나오는 경고문·로고·오프닝 영상(약 40초)을 자동으로 넘김 (0=끔, 1=켬). 게임을 다시 켜야 적용
SkipIntro=0

# ===== [플레이] =====
AutoPlay=0
AllPerfect=0
BlockSave=1
MaxScore=1000000

# ===== [판정바] =====
EnableJudgmentBar=1
JudgmentBarVertical=1
JudgmentBarShape=0
JudgmentBarRangeShape=-1
JudgmentBarSide=Center

# ===== [키뷰어] =====
EnableKeyViewer=1
KeyViewerPressedColor=#26BFD9D9
KeyViewerNormalColor=#141414A6
KeyViewerGatePressedColor=#FF4081E6

# ===== [노트 흔들림] =====
NoteSway=0
NoteSwayAmplitude=20
NoteSwaySpeed=0.8
NoteSwayDamping=1
NoteSwayDampingTime=0.4

# ===== [노트 속도 카오스] =====
NoteSpeedChaos=0
NoteSpeedChaosMin=0.6
NoteSpeedChaosMax=1.8
NoteSpeedChaosPerLane=1

# ===== [커스텀 노트 스킨] =====
CustomNotes=0

# ===== [서든 / 히든] =====
Sudden=0
Hidden=0
LaneCoverSoftness=24

# ===== [페이드 인 / 페이드 아웃] =====
FadeIn=0
FadeInStart=100
FadeInLength=20
FadeOut=0
FadeOutStart=20
FadeOutLength=20

# ===== [커스텀 곡 마라톤] =====
CustomMarathon=0
CustomMarathonAutoNext=0

# ===== [진단] =====
LaneCoverDebug=0
# 무인 점검: 1로 두고 게임을 켜면 커스텀 곡을 자동으로 두 번 플레이해 보고 로그에 [SmokeTest] PASS/FAIL을 남김(소리 끔). 평소엔 0
SmokeTest=0
";

        private static readonly string[] DefaultTemplateLines = Util.SplitLines(DefaultTemplate);
        private static readonly Dictionary<string, string> DefaultTemplateMap = BuildDefaultTemplateMap();

        private static Dictionary<string, string> BuildDefaultTemplateMap()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Util.ParseKeyValueLines(DefaultTemplateLines, map);
            return map;
        }

        public static void InitAndLoad()
        {
            try
            {
                InitAndLoadCore();
            }
            finally
            {
                _bootDone = true;
            }
        }

        private static void InitAndLoadCore()
        {
            try
            {
                if (string.IsNullOrEmpty(ConfigPath))
                    return;
                if (!string.IsNullOrEmpty(ConfigDir))
                    Directory.CreateDirectory(ConfigDir);
                if (!File.Exists(ConfigPath))
                {
                    Util.WriteAllTextAtomic(ConfigPath, DefaultTemplate, Util.Utf8NoBom);
                    Mod.Log?.Msg($"[Config] 기본 설정 파일 생성: {ConfigPath}");
                }
                else
                {
                    AppendMissingKeys();
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[Config] 설정 파일 생성 실패: {ex.Message}");
            }

            ReloadIfChanged(force: true);
        }

        /// <summary>
        /// 예전 버전이 만든 config.txt에는 그 뒤에 생긴 항목(예: v0.3.13 UnlockAllDlc)이 없어 사용자가 설정이 있는 줄도 모른다.
        /// 부팅 때 템플릿에 있는데 파일에 없는 키를 파일 끝에 <b>기본값</b>으로 덧붙인다(v0.3.14). 값이 기본값이라 동작은 바뀌지 않고,
        /// 기존 줄·주석·순서는 건드리지 않는다(덧붙이기만). UTF-16 파일은 건드리지 않고, UTF-8이 아닌 파일(CP949 등)에는
        /// 인코딩이 섞이지 않게 ASCII 줄(키=값)만 붙인다.
        /// </summary>
        private static void AppendMissingKeys()
        {
            try
            {
                byte[] bytes = Util.ReadAllBytesShared(ConfigPath);
                // UTF-16 LE/BE 및 UTF-32 LE/BE 파일에는 UTF-8 바이트를 덧붙이지 않는다(인코딩 손상 방지)
                if (Util.IsMultiByteBom(bytes))
                    return;

                bool utf8 = Util.IsUtf8Bom(bytes) || Util.TryDecodeUtf8Strict(bytes, out _);

                string text = Util.DecodeSmart(bytes);
                var fileMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Util.ParseKeyValueLines(Util.SplitLines(text), fileMap);

                var block = CollectMissingTemplateLines(fileMap, utf8, out var missing);
                if (missing.Count == 0)
                    return;

                string payload = FormatMissingSettingsBlock(text, utf8, block);
                using (var fs = new FileStream(ConfigPath, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    byte[] add = Util.Utf8NoBom.GetBytes(payload);
                    fs.Write(add, 0, add.Length);
                    fs.Flush(flushToDisk: true);
                }
                Mod.Log?.Msg($"[Config] config.txt에 없던 새 설정 항목 {missing.Count}개를 파일 끝에 기본값으로 추가: {string.Join(", ", missing)}");
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[Config] 새 설정 항목 덧붙이기 실패(기본값으로 동작): {ex.Message}");
            }
        }

        // 템플릿에서 키마다 바로 위의 설명 주석(섹션 머리 "# =====" 제외)을 같이 가져온다
        private static List<string> CollectMissingTemplateLines(Dictionary<string, string> fileMap, bool includeComments, out List<string> missing)
        {
            missing = new List<string>();
            var block = new List<string>();
            var pendingComments = new List<string>();
            foreach (string raw in DefaultTemplateLines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("# =====", StringComparison.Ordinal))
                {
                    pendingComments.Clear();
                    continue;
                }
                if (line[0] == '#')
                {
                    pendingComments.Add(line);
                    continue;
                }
                int sep = line.IndexOf('=');
                if (sep <= 0)
                {
                    pendingComments.Clear();
                    continue;
                }
                string key = line.Substring(0, sep).Trim();
                if (!fileMap.ContainsKey(key))
                {
                    missing.Add(key);
                    if (includeComments) block.AddRange(pendingComments);
                    block.Add(line);
                }
                pendingComments.Clear();
            }
            return block;
        }

        private static string FormatMissingSettingsBlock(string existingText, bool utf8, List<string> block)
        {
            // 문자열 비교는 전부 서수(char) 비교로 한다(v0.3.41). 지금 MelonLoader 런타임은 Invariant 모드라 결과가 같지만,
            // ICU 문화권 비교에서는 "…\r\n".EndsWith("\n")가 false라 빈 줄이 하나 더 붙는다(docs/handover/rationale.md).
            string nl = existingText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n"
                : existingText.Contains('\r') ? "\r"
                : "\n";
            var sb = new StringBuilder();
            if (existingText.Length > 0 && existingText[existingText.Length - 1] != '\n' && existingText[existingText.Length - 1] != '\r')
                sb.Append(nl);
            sb.Append(nl);
            sb.Append(utf8
                ? $"# ===== [v{Mod.Version} 자동 추가: 이 config.txt에 없던 새 설정 항목 (기본값)] ====="
                : $"# ===== [Added by PIURiseCustom v{Mod.Version}: new settings (defaults)] =====");
            sb.Append(nl);
            foreach (string l in block)
                sb.Append(l).Append(nl);
            return sb.ToString();
        }

        public static void ReloadIfChanged(bool force = false)
        {
            if (string.IsNullOrEmpty(ConfigPath) || !File.Exists(ConfigPath))
                return;

            try
            {
                var fi = new FileInfo(ConfigPath);
                DateTime writeUtc = fi.LastWriteTimeUtc;
                long length = fi.Length;
                if (!force && writeUtc == _lastWriteUtc && length == _lastLength)
                    return;

                var map = LoadMergedConfigMap(out var unknown);
                if (unknown.Count > 0)
                    Mod.Log?.Msg($"[Config] 이 모드가 쓰지 않는 키 {unknown.Count}개는 무시합니다: {string.Join(", ", unknown)}");

                ApplyConfigMap(map);

                if (_invalidEntries.Count > 0)
                    Mod.Log?.Warning($"[Config] 해석할 수 없는 값 {_invalidEntries.Count}개는 직전 값을 유지합니다: {string.Join(", ", _invalidEntries)} " +
                                     "(켜기/끄기는 1/0, 숫자는 소수점 '.', 색은 #RRGGBB[AA] 또는 R,G,B[,A], JudgmentBarSide는 Left/Right/Center)");
                _invalidEntries.Clear();

                // 읽기에 성공한 뒤에만 수정 시각과 파일 크기를 기록한다(저장 중 잠긴 파일을 읽다 실패하면 다음 곡에서 다시 읽음)
                _lastWriteUtc = writeUtc;
                _lastLength = length;

                SyncModConfig();

                Mod.Log?.Msg(
                    $"[Config] 로드 완료 — UnlockAllDlc={UnlockAllDlc}, AutoPlay={AutoPlay}, AllPerfect={AllPerfect}, BlockSave={BlockSave}, MaxScore={MaxScore}, " +
                    $"JudgeBar={EnableJudgmentBar}, KeyViewer={EnableKeyViewer}, Sway={NoteSway}, Chaos={NoteSpeedChaos}, " +
                    $"CustomNotes={CustomNotes}, Sudden={Sudden}%, Hidden={Hidden}%, FadeIn={FadeIn}, FadeOut={FadeOut}, Marathon={CustomMarathon}");
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[Config] 설정 파일 읽기 실패: {ex.Message}");
            }
            finally
            {
                _invalidEntries.Clear();
            }
        }

        private static Dictionary<string, string> LoadMergedConfigMap(out List<string> unknown)
        {
            // 기본 템플릿 값을 먼저 깔고 파일 값으로 덮는다(v0.3.6). 예전엔 "파일에 있는 키만" 덮어써서,
            // 줄을 지운 항목은 기본값으로 돌아가지 않고 게임을 다시 켤 때까지 마지막 값이 남았다.
            var map = new Dictionary<string, string>(DefaultTemplateMap, StringComparer.OrdinalIgnoreCase);
            var fileMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Util.ParseKeyValueLines(Util.ReadAllLinesSmart(ConfigPath), fileMap);
            unknown = new List<string>();
            _invalidEntries.Clear();
            foreach (var kv in fileMap)
            {
                map[kv.Key] = kv.Value;
                if (!DefaultTemplateMap.ContainsKey(kv.Key)) unknown.Add(kv.Key);
            }
            return map;
        }

        private static void ApplyConfigMap(Dictionary<string, string> map)
        {
            ApplyCoreSettings(map);
            ApplyPlaySettings(map);
            ApplyJudgmentBarSettings(map);
            ApplyKeyViewerSettings(map);
            ApplyVisualSettings(map);
            ApplyMarathonAndDiagnosticSettings(map);
        }

        private static void ApplyCoreSettings(Dictionary<string, string> map)
        {
            // [기본 / 오프라인]
            // OfflineMode·CustomEnabled는 부팅 때만 적용한다. 곡 목록 주입과 서버 스텁(가짜 JWT)이 부팅 시점에 정해지므로
            // 실행 중에 바꾸면 커스텀 곡이 목록에 남은 채 템플릿 우회가 꺼지거나, 오프라인 토큰으로 실제 서버에 접속하게 된다.
            if (map.TryGetValue("OfflineMode", out string v)) OfflineMode = BootOnly("OfflineMode", ParseBool("OfflineMode", v, OfflineMode), OfflineMode);
            if (map.TryGetValue("CustomEnabled", out v)) CustomEnabled = BootOnly("CustomEnabled", ParseBool("CustomEnabled", v, CustomEnabled), CustomEnabled);
            if (map.TryGetValue("CustomChartOffsetMs", out v)) CustomChartOffsetMs = Math.Clamp(ParseFloat("CustomChartOffsetMs", v, CustomChartOffsetMs), -10000f, 10000f);
            // DLC 소유 목록은 부팅 때(SteamManager.CheckAllDLCStatus) 정해지므로 실행 중 변경은 다음 실행부터
            if (map.TryGetValue("UnlockAllDlc", out v)) UnlockAllDlc = BootOnly("UnlockAllDlc", ParseBool("UnlockAllDlc", v, UnlockAllDlc), UnlockAllDlc);
            if (map.TryGetValue("SkipIntro", out v)) SkipIntro = BootOnly("SkipIntro", ParseBool("SkipIntro", v, SkipIntro), SkipIntro);
        }

        private static void ApplyPlaySettings(Dictionary<string, string> map)
        {
            // [플레이]
            if (map.TryGetValue("AutoPlay", out string v)) AutoPlay = ParseBool("AutoPlay", v, AutoPlay);
            if (map.TryGetValue("AllPerfect", out v)) AllPerfect = ParseBool("AllPerfect", v, AllPerfect);
            if (map.TryGetValue("BlockSave", out v)) BlockSave = ParseBool("BlockSave", v, BlockSave);
            if (map.TryGetValue("MaxScore", out v)) MaxScore = Math.Max(1, ParseInt("MaxScore", v, MaxScore));
        }

        private static void ApplyJudgmentBarSettings(Dictionary<string, string> map)
        {
            // [판정바]
            if (map.TryGetValue("EnableJudgmentBar", out string v)) EnableJudgmentBar = ParseBool("EnableJudgmentBar", v, EnableJudgmentBar);
            if (map.TryGetValue("JudgmentBarVertical", out v)) JudgmentBarVertical = ParseBool("JudgmentBarVertical", v, JudgmentBarVertical);
            if (map.TryGetValue("JudgmentBarShape", out v)) JudgmentBarShape = Math.Clamp(ParseInt("JudgmentBarShape", v, JudgmentBarShape), 0, 2);
            if (map.TryGetValue("JudgmentBarRangeShape", out v)) JudgmentBarRangeShape = Math.Clamp(ParseInt("JudgmentBarRangeShape", v, JudgmentBarRangeShape), -1, 2);
            if (map.TryGetValue("JudgmentBarSide", out v)) JudgmentBarSide = NormalizeSide("JudgmentBarSide", v, JudgmentBarSide);
        }

        private static void ApplyKeyViewerSettings(Dictionary<string, string> map)
        {
            // [키뷰어]
            if (map.TryGetValue("EnableKeyViewer", out string v)) EnableKeyViewer = ParseBool("EnableKeyViewer", v, EnableKeyViewer);
            if (map.TryGetValue("KeyViewerPressedColor", out v)) KeyViewerPressedColor = ParseColor("KeyViewerPressedColor", v, KeyViewerPressedColor);
            if (map.TryGetValue("KeyViewerNormalColor", out v)) KeyViewerNormalColor = ParseColor("KeyViewerNormalColor", v, KeyViewerNormalColor);
            if (map.TryGetValue("KeyViewerGatePressedColor", out v)) KeyViewerGatePressedColor = ParseColor("KeyViewerGatePressedColor", v, KeyViewerGatePressedColor);
        }

        private static void ApplyMarathonAndDiagnosticSettings(Dictionary<string, string> map)
        {
            // [커스텀 곡 마라톤]
            if (map.TryGetValue("CustomMarathon", out string v)) CustomMarathon = ParseBool("CustomMarathon", v, CustomMarathon);
            if (map.TryGetValue("CustomMarathonAutoNext", out v)) CustomMarathonAutoNext = Math.Clamp(ParseFloat("CustomMarathonAutoNext", v, CustomMarathonAutoNext), 0f, 3600f);

            // [진단]
            if (map.TryGetValue("LaneCoverDebug", out v)) LaneCoverDebug = ParseBool("LaneCoverDebug", v, LaneCoverDebug);
            if (map.TryGetValue("SmokeTest", out v)) SmokeTest = BootOnly("SmokeTest", ParseBool("SmokeTest", v, SmokeTest), SmokeTest);
            if (SmokeTest)
            {
                // 점검은 사람 손 없이 끝까지 가야 하고 기록을 남기면 안 된다. 파일은 그대로 두고 이번 실행에만 덮는다.
                AutoPlay = true;
                AllPerfect = false;
                BlockSave = true;
                CustomMarathon = false;
            }
        }

        private static void ApplyVisualSettings(Dictionary<string, string> map)
        {
            // [노트 흔들림]
            if (map.TryGetValue("NoteSway", out string v)) NoteSway = ParseBool("NoteSway", v, NoteSway);
            if (map.TryGetValue("NoteSwayAmplitude", out v)) NoteSwayAmplitude = Math.Clamp(ParseFloat("NoteSwayAmplitude", v, NoteSwayAmplitude), 0f, 500f);
            if (map.TryGetValue("NoteSwaySpeed", out v)) NoteSwaySpeed = Math.Clamp(ParseFloat("NoteSwaySpeed", v, NoteSwaySpeed), 0f, 50f);
            if (map.TryGetValue("NoteSwayDamping", out v)) NoteSwayDamping = ParseBool("NoteSwayDamping", v, NoteSwayDamping);
            if (map.TryGetValue("NoteSwayDampingTime", out v)) NoteSwayDampingTime = Math.Clamp(ParseFloat("NoteSwayDampingTime", v, NoteSwayDampingTime), 0.001f, 60f);

            // [노트 속도 카오스]
            if (map.TryGetValue("NoteSpeedChaos", out v)) NoteSpeedChaos = ParseBool("NoteSpeedChaos", v, NoteSpeedChaos);
            if (map.TryGetValue("NoteSpeedChaosMin", out v)) NoteSpeedChaosMin = Math.Clamp(ParseFloat("NoteSpeedChaosMin", v, NoteSpeedChaosMin), 0.1f, 20f);
            if (map.TryGetValue("NoteSpeedChaosMax", out v)) NoteSpeedChaosMax = Math.Clamp(ParseFloat("NoteSpeedChaosMax", v, NoteSpeedChaosMax), NoteSpeedChaosMin, 20f);
            if (map.TryGetValue("NoteSpeedChaosPerLane", out v)) NoteSpeedChaosPerLane = ParseBool("NoteSpeedChaosPerLane", v, NoteSpeedChaosPerLane);

            // [커스텀 노트 스킨]
            if (map.TryGetValue("CustomNotes", out v)) CustomNotes = ParseBool("CustomNotes", v, CustomNotes);

            // [서든 / 히든]
            if (map.TryGetValue("Sudden", out v)) Sudden = Math.Clamp(ParseFloat("Sudden", v, Sudden), 0f, 90f);
            if (map.TryGetValue("Hidden", out v)) Hidden = Math.Clamp(ParseFloat("Hidden", v, Hidden), 0f, 90f);
            if (Sudden + Hidden > 90f)
                Hidden = MathF.Max(0f, 90f - Sudden);
            if (map.TryGetValue("LaneCoverSoftness", out v)) LaneCoverSoftness = Math.Clamp(ParseFloat("LaneCoverSoftness", v, LaneCoverSoftness), 0f, 500f);

            // [페이드 인 / 페이드 아웃]
            if (map.TryGetValue("FadeIn", out v)) FadeIn = ParseBool("FadeIn", v, FadeIn);
            if (map.TryGetValue("FadeInStart", out v)) FadeInStart = Math.Clamp(ParseFloat("FadeInStart", v, FadeInStart), 0f, 100f);
            if (map.TryGetValue("FadeInLength", out v)) FadeInLength = Math.Clamp(ParseFloat("FadeInLength", v, FadeInLength), 0.1f, 100f);
            if (map.TryGetValue("FadeOut", out v)) FadeOut = ParseBool("FadeOut", v, FadeOut);
            if (map.TryGetValue("FadeOutStart", out v)) FadeOutStart = Math.Clamp(ParseFloat("FadeOutStart", v, FadeOutStart), 0f, 100f);
            if (map.TryGetValue("FadeOutLength", out v)) FadeOutLength = Math.Clamp(ParseFloat("FadeOutLength", v, FadeOutLength), 0.1f, 100f);
        }

        private static void SyncModConfig()
        {
            if (ModConfig.OfflineMode != null) ModConfig.OfflineMode.Value = OfflineMode;
            if (ModConfig.CustomEnabled != null) ModConfig.CustomEnabled.Value = CustomEnabled;
            if (ModConfig.CustomChartOffsetMs != null) ModConfig.CustomChartOffsetMs.Value = CustomChartOffsetMs;
        }

        // 알 수 없는 값은 다른 항목처럼 직전 값을 유지하고 "해석할 수 없는 값" 한 줄에 모은다(v0.3.44).
        // 예전엔 따로 경고하고 Center로 되돌려, 핫리로드 때 오타 하나로 쓰던 위치가 바뀌고 경고 형식도 달랐다. 빈 값은 직전 값 유지.
        private static string NormalizeSide(string key, string raw, string fallback)
        {
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return fallback;
            if (s.Equals("Left", StringComparison.OrdinalIgnoreCase) || s == "왼쪽") return "Left";
            if (s.Equals("Right", StringComparison.OrdinalIgnoreCase) || s == "오른쪽") return "Right";
            if (s.Equals("Center", StringComparison.OrdinalIgnoreCase) || s == "가운데" || s == "중앙") return "Center";
            return Invalid(key, raw, fallback);
        }

        private static bool BootOnly(string key, bool requested, bool current)
        {
            if (!_bootDone || requested == current)
                return requested;
            Mod.Log?.Warning($"[Config] {key}={(requested ? 1 : 0)} 변경은 게임을 다시 시작해야 적용됩니다(현재 {(current ? 1 : 0)} 유지)");
            return current;
        }

        private static bool ParseBool(string key, string raw, bool fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            return Util.TryParseSwitch(raw, out bool on) ? on : Invalid(key, raw, fallback);
        }

        private static int ParseInt(string key, string raw, int fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            return int.TryParse(TextNormalizer.ToHalfWidth(raw).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val)
                ? val
                : Invalid(key, raw, fallback);
        }

        private static float ParseFloat(string key, string raw, float fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            return float.TryParse(TextNormalizer.ToNumberText(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out float val) && float.IsFinite(val)
                ? val
                : Invalid(key, raw, fallback);
        }

        // 해석할 수 없는 값은 직전 값을 유지하되 어떤 키가 무시됐는지 모아 로드 끝에 한 줄로 알린다(v0.3.27).
        // 예전엔 "Sudden=30%"·"AutoPlay=O" 같은 오타가 조용히 무시돼 설정이 왜 안 먹는지 로그로 알 수 없었다.
        private static readonly List<string> _invalidEntries = new();

        private static bool IsAllHex(ReadOnlySpan<char> hex)
        {
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
                if (!ok) return false;
            }
            return hex.Length > 0;
        }

        private static T Invalid<T>(string key, string raw, T fallback)
        {
            _invalidEntries.Add($"{key}={raw}");
            return fallback;
        }

        private static Color ParseColor(string key, string raw, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;

            string s = raw.Trim();
            if (TryParseNamedColor(s, out Color named)) return named;
            if (TryParseHexColor(s, out Color hexColor)) return hexColor;
            if (TryParseRgbColor(s, out Color rgbColor)) return rgbColor;
            return Invalid(key, raw, fallback);
        }

        private static bool TryParseNamedColor(string s, out Color color)
        {
            if (s.Equals("시안", StringComparison.Ordinal) || s.Equals("cyan", StringComparison.OrdinalIgnoreCase)) { color = new Color(0f, 1f, 1f, 0.85f); return true; }
            if (s.Equals("마젠타", StringComparison.Ordinal) || s.Equals("magenta", StringComparison.OrdinalIgnoreCase)) { color = new Color(1f, 0f, 1f, 0.85f); return true; }
            if (s.Equals("노랑", StringComparison.Ordinal) || s.Equals("yellow", StringComparison.OrdinalIgnoreCase)) { color = new Color(1f, 0.92f, 0.016f, 0.85f); return true; }
            if (s.Equals("빨강", StringComparison.Ordinal) || s.Equals("red", StringComparison.OrdinalIgnoreCase)) { color = new Color(1f, 0.2f, 0.2f, 0.85f); return true; }
            if (s.Equals("파랑", StringComparison.Ordinal) || s.Equals("blue", StringComparison.OrdinalIgnoreCase)) { color = new Color(0.2f, 0.45f, 1f, 0.85f); return true; }
            if (s.Equals("초록", StringComparison.Ordinal) || s.Equals("green", StringComparison.OrdinalIgnoreCase)) { color = new Color(0.2f, 0.9f, 0.35f, 0.85f); return true; }
            if (s.Equals("흰색", StringComparison.Ordinal) || s.Equals("white", StringComparison.OrdinalIgnoreCase)) { color = new Color(1f, 1f, 1f, 0.9f); return true; }
            if (s.Equals("검정", StringComparison.Ordinal) || s.Equals("black", StringComparison.OrdinalIgnoreCase)) { color = new Color(0.08f, 0.08f, 0.08f, 0.85f); return true; }
            if (s.Equals("주황", StringComparison.Ordinal) || s.Equals("orange", StringComparison.OrdinalIgnoreCase)) { color = new Color(1f, 0.55f, 0.1f, 0.85f); return true; }
            if (s.Equals("보라", StringComparison.Ordinal) || s.Equals("purple", StringComparison.OrdinalIgnoreCase)) { color = new Color(0.65f, 0.25f, 1f, 0.85f); return true; }
            if (s.Equals("분홍", StringComparison.Ordinal) || s.Equals("pink", StringComparison.OrdinalIgnoreCase)) { color = new Color(1f, 0.4f, 0.7f, 0.85f); return true; }
            if (s.Equals("하늘", StringComparison.Ordinal) || s.Equals("sky", StringComparison.OrdinalIgnoreCase)) { color = new Color(0.35f, 0.8f, 1f, 0.85f); return true; }
            if (s.Equals("민트", StringComparison.Ordinal) || s.Equals("mint", StringComparison.OrdinalIgnoreCase)) { color = new Color(0.25f, 0.95f, 0.75f, 0.85f); return true; }
            color = default;
            return false;
        }

        private static bool TryParseHexByte(ReadOnlySpan<char> hex, int start, out byte value) =>
            byte.TryParse(hex.Slice(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);

        private static bool TryParseHexColor(string s, out Color color)
        {
            color = default;
            // #RRGGBB 또는 #RRGGBBAA (NumberStyles.HexNumber의 공백 허용 오인 방지를 위해 전 문자 16진수 확인)
            if (s[0] != '#')
                return false;
            ReadOnlySpan<char> hex = s.AsSpan(1);
            if (!IsAllHex(hex) || (hex.Length != 6 && hex.Length != 8))
                return false;
            if (!TryParseHexByte(hex, 0, out byte r) ||
                !TryParseHexByte(hex, 2, out byte g) ||
                !TryParseHexByte(hex, 4, out byte b))
                return false;
            byte a = 255;
            if (hex.Length == 8 && !TryParseHexByte(hex, 6, out a))
                return false;
            color = new Color(r / 255f, g / 255f, b / 255f, a / 255f);
            return true;
        }

        private static bool TryParseRgbColor(string s, out Color color)
        {
            color = default;
            // R,G,B 또는 R,G,B,A (0..255 또는 0..1) — ReadOnlySpan 쉼표 분할로 배열·문자열 할당 제거
            ReadOnlySpan<char> span = s.AsSpan();
            int c1 = span.IndexOf(',');
            if (c1 < 0) return false;
            ReadOnlySpan<char> rest1 = span.Slice(c1 + 1);
            int c2Rel = rest1.IndexOf(',');
            if (c2Rel < 0) return false;

            ReadOnlySpan<char> p0 = span.Slice(0, c1).Trim();
            ReadOnlySpan<char> p1 = rest1.Slice(0, c2Rel).Trim();
            ReadOnlySpan<char> rest2 = rest1.Slice(c2Rel + 1);
            int c3Rel = rest2.IndexOf(',');
            bool hasAlpha = c3Rel >= 0;
            ReadOnlySpan<char> p2 = (hasAlpha ? rest2.Slice(0, c3Rel) : rest2).Trim();
            ReadOnlySpan<char> p3 = hasAlpha ? rest2.Slice(c3Rel + 1).Trim() : ReadOnlySpan<char>.Empty;
            if (hasAlpha && p3.IndexOf(',') >= 0) return false;

            if (!float.TryParse(p0, NumberStyles.Float, CultureInfo.InvariantCulture, out float cr) || !float.IsFinite(cr) ||
                !float.TryParse(p1, NumberStyles.Float, CultureInfo.InvariantCulture, out float cg) || !float.IsFinite(cg) ||
                !float.TryParse(p2, NumberStyles.Float, CultureInfo.InvariantCulture, out float cb) || !float.IsFinite(cb))
                return false;

            bool scale255 = cr > 1f || cg > 1f || cb > 1f;
            float ca;
            if (hasAlpha)
            {
                // 알파만 잘못된 값도 조용히 넘기지 않고 "해석할 수 없는 값"에 모은다(v0.3.44)
                if (!float.TryParse(p3, NumberStyles.Float, CultureInfo.InvariantCulture, out ca) || !float.IsFinite(ca))
                    return false;
                if (ca > 1f) scale255 = true;
            }
            else
            {
                ca = scale255 ? 255f : 1f;
            }

            float div = scale255 ? 255f : 1f;
            color = new Color(
                Math.Clamp(cr / div, 0f, 1f),
                Math.Clamp(cg / div, 0f, 1f),
                Math.Clamp(cb / div, 0f, 1f),
                Math.Clamp(ca / div, 0f, 1f));
            return true;
        }
    }
}
