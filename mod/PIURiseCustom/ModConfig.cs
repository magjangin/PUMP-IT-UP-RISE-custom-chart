using System.IO;
using MelonLoader;
using MelonLoader.Utils;

namespace PIURiseCustom
{
    /// <summary>
    /// MelonPreferences(UserData/MelonPreferences.cfg) 항목.
    /// OfflineMode / CustomEnabled / CustomChartOffsetMs는 SaveCustomKey/config.txt가 원본이며,
    /// config.txt를 읽을 때마다 이 값들을 덮어쓴다(SaveCustomConfig.ReloadIfChanged). cfg에서 바꿔도 config.txt 값이 이긴다.
    /// </summary>
    internal static class ModConfig
    {
        private static MelonPreferences_Category _cat;

        public static MelonPreferences_Entry<bool> OfflineMode;
        public static MelonPreferences_Entry<bool> CustomEnabled;
        public static MelonPreferences_Entry<bool> CaptureOnlineResponses;
        public static MelonPreferences_Entry<bool> OverridePreviewAudio;
        public static MelonPreferences_Entry<bool> PreviewAudioStream;
        public static MelonPreferences_Entry<bool> BackgroundImageDecode;
        public static MelonPreferences_Entry<float> CustomChartOffsetMs;
        public static MelonPreferences_Entry<string> CustomRootFolder;

        private static string _cachedBaseDir;
        private static string _cachedRawRoot;
        private static string _cachedResolvedRoot;

        public static string ResolvedCustomRoot
        {
            get
            {
                string baseDir = MelonEnvironment.GameRootDirectory ?? "";
                string rawVal = CustomRootFolder?.Value;
                if (_cachedResolvedRoot != null &&
                    string.Equals(_cachedBaseDir, baseDir, System.StringComparison.Ordinal) &&
                    string.Equals(_cachedRawRoot, rawVal, System.StringComparison.Ordinal))
                {
                    return _cachedResolvedRoot;
                }

                string fallback = Path.Combine(baseDir, "hwa");
                string resolved;
                try
                {
                    string val = rawVal?.Trim().Trim('"').Trim();
                    string path = string.IsNullOrWhiteSpace(val)
                        ? fallback
                        : (Path.IsPathRooted(val) ? val : Path.Combine(baseDir, val));
                    // 따옴표·앞뒤 공백·"..\" 상대 경로를 정규화해 로그와 스캔 경로가 같은 문자열이 되게 한다(v0.3.26)
                    resolved = Path.GetFullPath(path);
                }
                catch { resolved = fallback; }

                _cachedBaseDir = baseDir;
                _cachedRawRoot = rawVal;
                _cachedResolvedRoot = resolved;
                return resolved;
            }
        }

        public static void Init()
        {
            _cat = MelonPreferences.CreateCategory("PIURiseCustom", "PIU RISE Custom & Offline");

            OfflineMode = _cat.CreateEntry("OfflineMode", true,
                "오프라인 서버 스텁 활성화",
                "true: 게임 서버 통신을 전부 차단하고 로컬 스텁 응답을 반환합니다(커스텀 플레이 시 온라인 기록 오염 방지).");

            CustomEnabled = _cat.CreateEntry("CustomEnabled", true,
                "커스텀 차트/BGM/BGA 주입 활성화",
                "SaveCustomKey/config.txt의 CustomEnabled 값이 우선합니다. hwa/ 폴더 변경은 게임 재시작 시 반영됩니다.");

            CaptureOnlineResponses = _cat.CreateEntry("CaptureOnlineResponses", false,
                "온라인 응답 JSON 캡처 (OfflineMode=false 일 때만 동작)",
                "true로 켜고 1회 정상 접속하면 MelonLoader/net_capture.jsonl에 서버 응답 형식을 기록합니다.");

            OverridePreviewAudio = _cat.CreateEntry("OverridePreviewAudio", true,
                "선곡 미리듣기 BGM도 커스텀으로 교체");

            PreviewAudioStream = _cat.CreateEntry("PreviewAudioStream", true,
                "선곡 미리듣기 BGM을 스트리밍으로 재생",
                "true: 미리듣기는 FMOD 스트림(CREATESTREAM)으로 열어 곡 전체를 PCM으로 미리 풀지 않는다(커서 이동 끊김 감소). " +
                "false: 게임 기본값(CREATESAMPLE, 전체 디코딩)과 같게 연다. 본게임 BGM은 판정 싱크를 위해 항상 게임 기본값을 쓴다.");

            BackgroundImageDecode = _cat.CreateEntry("BackgroundImageDecode", true,
                "커스텀 자켓·로딩 썸네일 PNG를 백그라운드에서 미리 디코딩",
                "true: 부팅 때 자켓, 곡에 커서를 올릴 때 로딩 썸네일을 스레드 풀에서 풀어 두고 메인 스레드는 픽셀 업로드만 한다(v0.3.12). " +
                "false: 예전처럼 처음 쓸 때 메인 스레드에서 ImageConversion.LoadImage로 디코딩한다.");

            CustomChartOffsetMs = _cat.CreateEntry("CustomChartOffsetMs", 0f,
                "커스텀 차트 공통 싱크 오프셋 (ms)");

            CustomRootFolder = _cat.CreateEntry("CustomRootFolder", "hwa",
                "커스텀 곡 루트 폴더 (게임 폴더 기준 상대경로 또는 절대경로, 기본값: hwa)");
        }
    }
}
