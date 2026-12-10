using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PIURiseCustom
{
    internal sealed class CustomPack
    {
        // 선곡 목록 주입용 ID: "990001"부터 SaveCustomKey/song_ids.txt(SongIdRegistry)에 폴더 경로별로 고정 저장된다.
        public string SongId;
        public string FolderPath;
        public string FolderName;
        public string AlbumName;     // 2단 깊이일 때 상위 앨범 폴더명 (없으면 null)

        public string Title;
        public string Artist;
        public string BpmText;
        public int SingleLevel;      // 기본 10 (대표 레벨)
        public int DoubleLevel;      // 더블 차트면 > 0, 아니면 0
        public List<int> SingleLevels = new(); // 다중 싱글 레벨 (예: 5,5,5,5,5)
        public List<int> DoubleLevels = new(); // 다중 더블 레벨 (미지정 시 SingleLevels 폴백)

        public string ChartPath;       // .ucs / .bms / .bme / .bml
        public string BgmPath;         // .ogg / .mp3 / .wav / .flac
        public string PreviewBgmPath;  // music_preview.* 등 (없으면 BgmPath 폴백)
        public string BgaPath;         // .mp4 / .webm
        public string JacketPath;           // cover.png / jacket.png / Thumbnail.png 등
        public string LoadingThumbnailPath; // 해당 폴더의 첫 번째 16:9 비율 이미지 (로딩 씬 썸네일)

        public bool IsOverrideSlot => !string.IsNullOrEmpty(FolderName) && FolderName.Equals("override", StringComparison.OrdinalIgnoreCase);
        public bool HasPlayableMedia => ChartPath != null || BgmPath != null || BgaPath != null || JacketPath != null;
    }

    /// <summary>
    /// 기존 DEFLATE / STARGAZER 모드와 동일한 hwa/ 폴더 규격 스캐너.
    /// 지원 배치:
    ///   1) hwa/ 루트 직접 배치 (곡 1개)
    ///   2) hwa/<곡 폴더>/ (1단계 하위폴더 = 곡 1개)
    ///   3) hwa/<앨범 폴더>/<곡 폴더>/ (2단계 하위폴더 = 앨범 내 곡들)
    ///   + hwa/override/ 또는 hwa/<공식SongID>/ 는 공식 곡 덮어쓰기 슬롯으로도 동작.
    /// </summary>
    internal static class CustomPackManager
    {
        private static readonly string[] ChartExts = { ".ucs", ".bms", ".bme", ".bml" };
        private static readonly string[] AudioExts = { ".ogg", ".mp3", ".wav", ".flac" };
        private static readonly string[] VideoExts = { ".mp4", ".webm" };
        private static readonly string[] ImageExts = { ".png", ".jpg", ".jpeg" };

        private static readonly string[] BgmPreferredNames = { "music", "bgm", "audio", "song", "track" };
        private static readonly string[] PreviewPreferredNames = { "music_preview", "preview", "bgm_preview" };
        private static readonly string[] JacketPreferredNames =
            { "jacket", "cover", "thumbnail", "자켓", "커버", "썸네일", "封面", "封套", "曲绘", "插图" };

        private static readonly List<CustomPack> _catalogSongs = new();
        private static readonly Dictionary<string, CustomPack> _bySongId = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, CustomPack> _byFolderKey = new(StringComparer.OrdinalIgnoreCase);
        // 선곡 목록에 실제로 주입한 곡 ID만. override 슬롯 팩도 ID는 받지만(번호 유지) 목록에는 없으므로 여기서 뺀다.
        private static readonly HashSet<string> _catalogIds = new(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyList<CustomPack> CatalogSongs => _catalogSongs;

        public static void EnsureSampleFoldersAndScan()
        {
            string root = ModConfig.ResolvedCustomRoot;
            if (string.IsNullOrEmpty(root))
                return;
            try
            {
                if (!Directory.Exists(root))
                {
                    Directory.CreateDirectory(root);
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 폴더 생성 중 오류: {ex.Message}");
            }

            Scan();
        }

        public static void Scan()
        {
            _catalogSongs.Clear();
            _bySongId.Clear();
            _byFolderKey.Clear();
            _catalogIds.Clear();

            string root = ModConfig.ResolvedCustomRoot;
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                return;

            int failed = 0;
            var ids = SongIdRegistry.Load(root);

            // 폴더 하나가 깨져 있어도(권한·잠금·이상한 파일) 나머지 곡은 계속 등록한다.
            // 여기서 예외가 새면 OnInitializeMelon이 실패해 모드 전체가 꺼진다.
            void TryAdd(string dir, string folderName, string albumName, string[] files, bool catalogUnlessOverride)
            {
                try
                {
                    var pack = BuildPack(dir, folderName, albumName, files);
                    // 차트·음원·영상·자켓이 하나도 없는 폴더(예: info.txt만 있음)는 등록하지 않으므로 곡 ID도 주지 않는다(v0.3.11).
                    // 예전엔 ID를 먼저 받아 song_ids.txt에 쓰지 않는 번호가 쌓였다.
                    if (!pack.HasPlayableMedia)
                        return;
                    pack.SongId = ids.GetOrAssign(SongIdRegistry.RelativeKey(root, dir));
                    RegisterPack(pack, isCatalogSong: !catalogUnlessOverride || !pack.IsOverrideSlot);
                }
                catch (Exception ex)
                {
                    failed++;
                    Mod.Log?.Warning($"[hwa] 곡 폴더 건너뜀 ({dir}): {ex.Message}");
                }
            }

            // 1) hwa/ 루트에 직접 곡 파일이 배치된 경우 (구방식)
            var rootFiles = GetFilesSorted(root);
            if (IsSongFolder(rootFiles))
                TryAdd(root, "hwa", null, rootFiles, catalogUnlessOverride: false);

            // 2) 1단계 하위 폴더 스캔 (곡 폴더 또는 앨범 폴더 자동 판별)
            foreach (string dir in GetDirectoriesSorted(root))
            {
                string dirName = Path.GetFileName(dir);
                var files = GetFilesSorted(dir);

                // 차트·음원·영상이 있으면 곡 폴더. 이미지·txt만 있으면 앨범 표지·설명일 수 있으므로 하위 곡 폴더가 있는지 먼저 본다(v0.3.14).
                // 예전엔 앨범 폴더에 cover.png 하나만 있어도 곡 폴더로 보고 continue해, 그 앨범의 곡이 전부 빠지고
                // 표지만 있는 가짜 곡이 목록에 올라갔다.
                if (HasStrongSongFile(files))
                {
                    TryAdd(dir, dirName, null, files, catalogUnlessOverride: true);
                    continue;
                }

                // 하위 폴더에 곡이 있으면 앨범 폴더로 간주
                bool albumHasSongs = false;
                foreach (string subDir in GetDirectoriesSorted(dir))
                {
                    var subFiles = GetFilesSorted(subDir);
                    if (IsSongFolder(subFiles))
                    {
                        albumHasSongs = true;
                        TryAdd(subDir, Path.GetFileName(subDir), dirName, subFiles, catalogUnlessOverride: false);
                    }
                }

                // 하위 곡이 없고 이미지·txt만 있는 폴더는 예전처럼 곡 폴더(자켓만 있는 뼈대 테스트 폴더 등)
                if (!albumHasSongs && IsSongFolder(files))
                    TryAdd(dir, dirName, null, files, catalogUnlessOverride: true);
            }

            if (failed > 0)
                Mod.Log?.Warning($"[hwa] 읽기 실패로 건너뛴 곡 폴더 {failed}개");

            ids.SaveIfChanged();

            Mod.Log?.Msg($"[hwa] 스캔 완료: {root} — 목록 주입 곡 {_catalogSongs.Count}개, 전체 등록 팩 {_bySongId.Count}개");
            WarmFileCacheInBackground();
        }

        // ===== 부팅 직후 파일 캐시 예열 (v0.3.11) =====
        // 선곡 화면에서 커스텀 곡에 처음 커서를 올리면 미리듣기 로드(PreparePreviewVideoAndAudio)가 미리 읽기 시작 지점
        // (EyeCatchUI.UpdateSong Postfix)보다 먼저 와서, 음원 파일을 메인 스레드가 디스크에서 직접 읽었다(실기 6.6MB 72ms).
        // 부팅 때 낮은 우선순위 스레드로 음원·차트·이미지를 한 번 읽어 두면 OS 파일 캐시에 올라가, 그 첫 읽기도 메모리 복사 속도가 된다.
        // 데이터를 들고 있지 않으므로(읽고 버림) 모드 메모리는 늘지 않는다. 영상(BGA)은 크고 VideoPlayer가 스트리밍하므로 제외.
        private const long WarmCacheBudgetBytes = 512L * 1024 * 1024;
        internal static volatile string WarmCacheSummary; // 예열 스레드가 끝나면 채움 → 메인 스레드(CacheSongTable Postfix)에서 한 번 출력

        private static void WarmFileCacheInBackground()
        {
            var paths = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string path) { if (!string.IsNullOrEmpty(path) && seen.Add(path)) paths.Add(path); }
            // 선곡 화면에서 먼저 쓰는 것부터: 미리듣기 음원 → 자켓 → 차트 → 본게임 음원 → 로딩 썸네일
            foreach (var p in _catalogSongs) Add(p.PreviewBgmPath ?? p.BgmPath);
            foreach (var p in _catalogSongs) Add(p.JacketPath);
            foreach (var p in _catalogSongs) Add(p.ChartPath);
            foreach (var p in _catalogSongs) Add(p.BgmPath);
            foreach (var p in _catalogSongs) Add(p.LoadingThumbnailPath);
            if (paths.Count == 0)
                return;

            try
            {
                var t = new System.Threading.Thread(() => WarmFiles(paths))
                {
                    IsBackground = true,
                    Priority = System.Threading.ThreadPriority.BelowNormal,
                    Name = "PIURiseCustom.WarmFileCache"
                };
                t.Start();
            }
            catch { } // 예열은 최적화일 뿐 — 실패해도 기능에는 영향 없음
        }

        private static void WarmFiles(List<string> paths)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] buf = new byte[65536];
            long total = 0;
            int files = 0, skipped = 0;
            foreach (string path in paths)
            {
                try
                {
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
                    if (total + fs.Length > WarmCacheBudgetBytes) { skipped++; continue; }
                    int n;
                    while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                        total += n;
                    files++;
                }
                catch { skipped++; }
            }
            WarmCacheSummary = $"[hwa] 파일 캐시 예열 완료 — {files}개 {total / 1024} KB, {sw.ElapsedMilliseconds}ms (건너뜀 {skipped}개, 상한 {WarmCacheBudgetBytes / (1024 * 1024)} MB)";
        }

        /// <summary>예열 결과를 메인 스레드에서 한 번만 로그로 남긴다(백그라운드 스레드 로깅 회피).</summary>
        internal static void FlushWarmCacheLog()
        {
            string s = WarmCacheSummary;
            if (s == null) return;
            WarmCacheSummary = null;
            Mod.Log?.Msg(s);
        }

        private static void RegisterPack(CustomPack pack, bool isCatalogSong)
        {
            if (pack == null || !pack.HasPlayableMedia)
                return;

            _bySongId[pack.SongId] = pack;
            // 폴더 이름 키(덮어쓰기 슬롯 hwa/override/, hwa/<공식SongID>/ 조회용)는 hwa/ 바로 아래 폴더만 쓴다(v0.3.47).
            // 예전엔 앨범 안 곡 폴더도 이름만으로 등록해, hwa/<앨범>/override/ 가 있으면 모든 공식 곡의 차트·음원이 그 곡으로 바뀌고
            // hwa/<앨범>/<공식SongID>/ 는 그 공식 곡을 덮어썼다(문서상 슬롯은 hwa/ 바로 아래뿐). 같은 이름 곡 폴더가 여러 앨범에 있으면
            // 마지막 것이 이기는 충돌도 있었다. 앨범 곡은 "앨범/폴더" 키로만 찾는다.
            if (string.IsNullOrEmpty(pack.AlbumName))
            {
                _byFolderKey[pack.FolderName] = pack;
            }
            else
            {
                _byFolderKey[$"{pack.AlbumName}/{pack.FolderName}"] = pack;
                if (pack.IsOverrideSlot || IsAllDigits(pack.FolderName))
                    Mod.Log?.Msg($"[hwa] '{pack.AlbumName}/{pack.FolderName}'은(는) 앨범 안 폴더라 덮어쓰기 슬롯이 아닌 일반 커스텀 곡으로만 등록합니다(슬롯은 hwa/ 바로 아래)");
            }

            if (isCatalogSong)
            {
                _catalogSongs.Add(pack);
                _catalogIds.Add(pack.SongId);
            }

            string albumTag = string.IsNullOrEmpty(pack.AlbumName) ? "" : $"[{pack.AlbumName}] ";
            Mod.Log?.Msg(
                $"[hwa] {pack.SongId} {albumTag}'{pack.Title}' by {pack.Artist} (BPM {pack.BpmText}) — " +
                $"Chart={NameOrNone(pack.ChartPath)}, BGM={NameOrNone(pack.BgmPath)}, " +
                $"BGA={NameOrNone(pack.BgaPath)}, Jacket={NameOrNone(pack.JacketPath)}");
        }

        /// <summary>
        /// DEFLATE/STARGAZER 규격: 차트(.ucs/.bms/.bme/.bml), info.txt(readme 제외 .txt), .png/.jpg, .mp4/.webm,
        /// 또는 지정 이름의 음원(.ogg/.mp3)이 직접 존재할 때만 곡 폴더로 인정 (.wav 키음 폴더 제외).
        /// </summary>
        private static string[] GetFilesSorted(string dir)
        {
            try
            {
                var files = Directory.GetFiles(dir);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                return files;
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 파일 목록 읽기 실패 ({dir}): {ex.Message}");
                return Array.Empty<string>();
            }
        }

        private static string[] GetDirectoriesSorted(string dir)
        {
            try
            {
                var dirs = Directory.GetDirectories(dir);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                return dirs;
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 하위 폴더 목록 읽기 실패 ({dir}): {ex.Message}");
                return Array.Empty<string>();
            }
        }

        // 확장자는 할당 없는 span으로 한 번만 잘라 비교한다(v0.3.46). 예전엔 파일마다 Path.GetExtension + ToLowerInvariant로 문자열을
        // 새로 만들고 LINQ Contains로 찾아, 키음 .wav가 수천 개인 BMS 폴더에서는 폴더 판별·음원·자켓·썸네일 탐색마다 파일 수만큼 할당했다.
        // 같은 Path.GetExtension 규칙 + 대소문자 무시 비교라 판정은 예전과 같다(오프라인 대조 차이 0).
        private static readonly string[] MainAudioExts = { ".ogg", ".mp3", ".flac" };

        private static ReadOnlySpan<char> ExtOf(string path) => Path.GetExtension(path.AsSpan());

        private static bool ExtIn(ReadOnlySpan<char> ext, string[] exts)
        {
            foreach (string e in exts)
                if (ext.Equals(e, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool HasAnyExt(string path, string[] exts) => ExtIn(ExtOf(path), exts);

        private static bool IsMainAudio(string path) => ExtIn(ExtOf(path), MainAudioExts);

        private static bool IsSongFolder(string[] files)
        {
            foreach (string f in files)
            {
                var ext = ExtOf(f);
                if (ExtIn(ext, ChartExts) || ExtIn(ext, VideoExts) || ExtIn(ext, ImageExts) || ExtIn(ext, MainAudioExts)) return true;
                if (ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) &&
                    !Path.GetFileName(f.AsSpan()).Equals("readme.txt", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // 곡 폴더임이 확실한 파일(차트·영상·음원 .ogg/.mp3/.flac). 이미지·txt는 앨범 폴더에도 있을 수 있어 뺀다.
        private static bool HasStrongSongFile(string[] files)
        {
            foreach (string f in files)
            {
                var ext = ExtOf(f);
                if (ExtIn(ext, ChartExts) || ExtIn(ext, VideoExts) || ExtIn(ext, MainAudioExts)) return true;
            }
            return false;
        }

        // 디렉터리 목록은 Scan에서 한 번만 읽어 넘긴다 (예전엔 IsSongFolder/BuildPack이 폴더마다 두 번 읽었음)
        private static CustomPack BuildPack(string dir, string folderName, string albumName, string[] files)
        {
            var byStem = BuildStemIndex(files);
            string chartPath = FindFirstByExt(files, ChartExts);
            string bgmPath = FindBgm(files, byStem);
            string previewPath = FindPreviewBgm(byStem);
            string bgaPath = FindFirstByExt(files, VideoExts);
            string jacketPath = FindJacket(files, byStem);
            string loadingThumbPath = FindLoadingThumbnail(files);
            string infoPath = FindInfoTxt(files);

            var pack = new CustomPack
            {
                FolderPath = dir,
                FolderName = folderName,
                AlbumName = albumName,
                ChartPath = chartPath,
                BgmPath = bgmPath,
                PreviewBgmPath = previewPath,
                BgaPath = bgaPath,
                JacketPath = jacketPath,
                LoadingThumbnailPath = loadingThumbPath,
                Title = folderName,
                Artist = "화영왕",
                BpmText = "120",
                SingleLevel = 10,
                DoubleLevel = 0
            };

            // 1) BMS / UCS 헤더에서 기본 메타데이터 읽기
            if (chartPath != null)
                ReadChartHeaderMetadata(chartPath, pack);

            // 2) info.txt가 있으면 최우선 덮어쓰기
            if (infoPath != null)
                ReadInfoTxt(infoPath, pack);

            return pack;
        }

        // 파일 이름(확장자 제외) → 파일 목록. 폴더당 한 번만 만든다(v0.3.29).
        // 예전엔 우선 이름(음원 5×4, 미리듣기 3×4, 자켓 10×3 = 62조합)마다 폴더 전체를 훑으며 파일마다 GetFileNameWithoutExtension을
        // 새로 할당해, 키음 .wav가 수백~수천 개인 BMS 폴더에서는 곡 하나에 수만 번의 문자열 할당·비교가 부팅 스캔에 들었다.
        private static Dictionary<string, List<string>> BuildStemIndex(string[] files)
        {
            var index = new Dictionary<string, List<string>>(files.Length, StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                string stem = Path.GetFileNameWithoutExtension(f);
                if (!index.TryGetValue(stem, out var list))
                    index[stem] = list = new List<string>(1);
                list.Add(f); // files가 정렬돼 있으므로 목록도 정렬 순서를 유지한다
            }
            return index;
        }

        // 우선 이름 × 확장자 순서로 찾는다. 예전 "우선 이름 → 확장자 → 폴더 정렬 순 첫 파일" 결과와 같다.
        private static string FindPreferred(Dictionary<string, List<string>> byStem, string[] preferredNames, string[] exts)
        {
            foreach (string pref in preferredNames)
            {
                if (!byStem.TryGetValue(pref, out var candidates))
                    continue;
                foreach (string ext in exts)
                    foreach (string f in candidates)
                        if (f.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                            return f;
            }
            return null;
        }

        private static string FindBgm(string[] files, Dictionary<string, List<string>> byStem)
        {
            // 1순위: music / bgm / audio / song / track 이름 매칭 (확장자 ogg/mp3/wav/flac)
            string preferred = FindPreferred(byStem, BgmPreferredNames, AudioExts);
            if (preferred != null) return preferred;

            // 2순위: 프리뷰 제외하고 이름에 키워드가 들어간 파일 (ogg/mp3/flac 우선, wav 제외해 키음 오인식 방지)
            var audioNonWav = new List<string>();
            foreach (string f in files)
            {
                if (IsMainAudio(f) && Path.GetFileNameWithoutExtension(f.AsSpan()).IndexOf("preview", StringComparison.OrdinalIgnoreCase) < 0)
                    audioNonWav.Add(f);
            }

            foreach (string pref in BgmPreferredNames)
            {
                foreach (string f in audioNonWav)
                {
                    if (Path.GetFileNameWithoutExtension(f.AsSpan()).IndexOf(pref.AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0)
                        return f;
                }
            }

            // 3순위: 첫 번째 .ogg → .mp3 → .flac (용량 큰 파일 우선, 파일당 FileInfo 1회만 조회)
            string bestOgg = null;
            long bestOggLen = -1;
            string bestAny = null;
            long bestAnyLen = -1;
            foreach (string f in audioNonWav)
            {
                long len;
                try { len = new FileInfo(f).Length; } catch { len = 0; }
                if (f.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) && len > bestOggLen)
                {
                    bestOgg = f;
                    bestOggLen = len;
                }
                if (len > bestAnyLen)
                {
                    bestAny = f;
                    bestAnyLen = len;
                }
            }
            return bestOgg ?? bestAny;
        }

        private static string FindPreviewBgm(Dictionary<string, List<string>> byStem)
        {
            return FindPreferred(byStem, PreviewPreferredNames, AudioExts);
        }

        private static string FindJacket(string[] files, Dictionary<string, List<string>> byStem)
        {
            string preferred = FindPreferred(byStem, JacketPreferredNames, ImageExts);
            if (preferred != null) return preferred;

            // 폴백: bg.* 제외한 첫 번째 이미지
            foreach (string f in files)
            {
                if (!HasAnyExt(f, ImageExts)) continue;
                var stem = Path.GetFileNameWithoutExtension(f.AsSpan());
                if (!stem.Equals("bg", StringComparison.OrdinalIgnoreCase) && !stem.StartsWith("bg_", StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            return null;
        }

        /// <summary>
        /// 해당 곡 폴더의 이미지 중 맨 첫 번째 16:9 비율 이미지를 로딩 씬 썸네일로 선택한다.
        /// </summary>
        private static string FindLoadingThumbnail(string[] files)
        {
            const float target16By9 = 16f / 9f; // 1.7778
            const float tolerance = 0.15f;      // 1.63 ~ 1.93 (1920x1080, 1888x1056, 1280x720 등)
            // BMS 이미지 BGA(프레임 PNG 수백 장) 폴더에서 부팅 스캔이 이미지마다 파일을 여는 것을 막는다(v0.3.29).
            // 로딩 썸네일은 보통 폴더 앞쪽 몇 장 안에 있으므로 정렬 순 앞 32장까지만 헤더를 읽는다.
            const int maxProbe = 32;
            int probed = 0;

            foreach (string f in files)
            {
                if (!HasAnyExt(f, ImageExts)) continue;
                if (++probed > maxProbe) break;

                if (TryReadImageDimensions(f, out int w, out int h) && w > 0 && h > 0)
                {
                    float ratio = (float)w / h;
                    if (Math.Abs(ratio - target16By9) <= tolerance)
                        return f;
                }
            }
            return null;
        }

        private static bool ReadExact(Stream fs, byte[] buf, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = fs.Read(buf, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        internal static bool TryReadImageDimensions(string path, out int width, out int height)
        {
            width = 0;
            height = 0;
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length < 24) return false;

                byte[] header = new byte[24];
                if (!ReadExact(fs, header, 24)) return false;

                // PNG: 89 50 4E 47 0D 0A 1A 0A + IHDR(49 48 44 52), width@16..19 height@20..23 (big-endian)
                if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                    header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A &&
                    header[12] == 0x49 && header[13] == 0x48 && header[14] == 0x44 && header[15] == 0x52)
                {
                    width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                    height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                    return width > 0 && height > 0;
                }

                // JPEG: FF D8 -> scan SOF0/SOF1/SOF2 markers
                if (header[0] == 0xFF && header[1] == 0xD8)
                {
                    fs.Position = 2;
                    while (fs.Position + 4 < fs.Length)
                    {
                        int b = fs.ReadByte();
                        if (b < 0) break;
                        if (b != 0xFF) continue;
                        int marker = fs.ReadByte();
                        while (marker == 0xFF) marker = fs.ReadByte();
                        if (marker < 0 || marker == 0xD9 || marker == 0xDA) break;
                        // 0x00(stuffed), 0x01(TEM), 0xD0..0xD8(RST/SOI)은 길이 필드가 없는 마커
                        if (marker == 0x00 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                            continue;

                        int lenHi = fs.ReadByte();
                        int lenLo = fs.ReadByte();
                        if (lenHi < 0 || lenLo < 0) break;
                        int segLen = (lenHi << 8) | lenLo;
                        if (segLen < 2 || fs.Position + segLen - 2 > fs.Length) break;

                        // SOFn 전부(C0~CF 중 DHT C4·JPG C8·DAC CC 제외). 예전엔 C0~C2만 봐서 무손실·계층·산술 부호화 JPEG(C3, C5~C7, C9~CB, CD~CF)는
                        // 크기를 못 읽고 로딩 썸네일 후보에서 빠졌다(v0.3.45). 모든 SOFn은 같은 배치(정밀도 1 + 높이 2 + 너비 2)다.
                        if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                        {
                            if (segLen < 7) break;
                            fs.ReadByte(); // precision
                            int hHi = fs.ReadByte(); int hLo = fs.ReadByte();
                            int wHi = fs.ReadByte(); int wLo = fs.ReadByte();
                            if (wLo < 0) break;
                            height = (hHi << 8) | hLo;
                            width = (wHi << 8) | wLo;
                            return width > 0 && height > 0;
                        }
                        fs.Position += segLen - 2;
                    }
                }
            }
            catch { }
            return false;
        }

        private static string FindInfoTxt(string[] files)
        {
            string fallback = null;
            foreach (string f in files)
            {
                var name = Path.GetFileName(f.AsSpan());
                if (name.Equals("info.txt", StringComparison.OrdinalIgnoreCase))
                    return f;
                if (fallback == null &&
                    ExtOf(f).Equals(".txt", StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals("readme.txt", StringComparison.OrdinalIgnoreCase))
                    fallback = f;
            }
            return fallback;
        }

        private static void ReadChartHeaderMetadata(string chartPath, CustomPack pack)
        {
            try
            {
                string ext = Path.GetExtension(chartPath)?.ToLowerInvariant();
                // 부팅 스캔 시 거대한 BMS 전체를 읽지 않고 헤더 앞부분(최대 200줄 / 32KB)만 읽는다
                const int headerMaxLines = 200;
                const int headerMaxBytes = 32768;
                string[] headLines = Util.ReadFirstLinesSmart(chartPath, maxLines: headerMaxLines, maxBytes: headerMaxBytes);
                bool sawTitle = ScanHeaderLines(headLines, ext, pack);
                // BMS 파서는 v0.3.13부터 헤더가 데이터 뒤에 있어도 읽는데, 목록 제목은 앞부분만 봐서 폴더 이름으로 나왔다(v0.3.15).
                // 앞부분에 #TITLE이 없고 파일이 32KB를 넘거나 200줄 상한에 걸렸다면(8MB 이하) 전체를 한 번 더 훑는다.
                if (!sawTitle && ext != ".ucs")
                {
                    long len = new FileInfo(chartPath).Length;
                    if ((len > headerMaxBytes || headLines.Length >= headerMaxLines) && len <= 8L * 1024 * 1024)
                        ScanHeaderLines(Util.ReadAllLinesSmart(chartPath), ext, pack);
                }
            }
            catch { }
        }

        private static readonly char[] InfoSeparators = { ':', '=' };
        private static readonly char[] LevelSeparators = { ',', '/', '|', ' ', '\t' };

        // 헤더 줄에서 제목·아티스트·BPM·레벨을 읽는다. #TITLE을 봤으면 true.
        private static bool ScanHeaderLines(string[] lines, string ext, CustomPack pack)
        {
            bool sawTitle = false;
            bool ucsBpmSet = false;
            foreach (string raw in lines)
            {
                if (raw == null) continue;
                string line = raw.Trim();
                if (line.IndexOf('\t') >= 0)
                    line = line.Replace('\t', ' ');

                if (ext == ".ucs")
                {
                    if (line.StartsWith(":Mode=", StringComparison.OrdinalIgnoreCase))
                    {
                        string mode = line.Substring(6).Trim();
                        if (mode.IndexOf('D', StringComparison.OrdinalIgnoreCase) >= 0)
                            pack.DoubleLevel = Math.Max(pack.DoubleLevel, 10);
                    }
                    else if (!ucsBpmSet && line.StartsWith(":BPM=", StringComparison.OrdinalIgnoreCase))
                    {
                        string b = line.Substring(5).Trim();
                        if (!string.IsNullOrEmpty(b))
                        {
                            pack.BpmText = b;
                            ucsBpmSet = true;
                        }
                    }
                }
                else
                {
                    if (line.StartsWith("#TITLE ", StringComparison.OrdinalIgnoreCase))
                    {
                        string t = line.Substring(7).Trim();
                        if (!string.IsNullOrEmpty(t)) { pack.Title = t; sawTitle = true; }
                    }
                    else if (line.StartsWith("#ARTIST ", StringComparison.OrdinalIgnoreCase))
                    {
                        string a = line.Substring(8).Trim();
                        if (!string.IsNullOrEmpty(a)) pack.Artist = a;
                    }
                    else if (line.StartsWith("#BPM ", StringComparison.OrdinalIgnoreCase))
                    {
                        string b = line.Substring(5).Trim();
                        if (!string.IsNullOrEmpty(b)) pack.BpmText = b;
                    }
                    else if (line.StartsWith("#PLAYLEVEL ", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(line.Substring(11).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int lv) && lv > 0)
                            pack.SingleLevel = Math.Clamp(lv, 1, 28);
                    }
                }
            }
            return sawTitle;
        }

        private static void ReadInfoTxt(string infoPath, CustomPack pack)
        {
            try
            {
                if (new FileInfo(infoPath).Length > 16 * 1024 * 1024)
                    return;

                foreach (string raw in Util.ReadAllLinesSmart(infoPath))
                {
                    if (raw == null) continue;
                    string line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line[0] == '#') continue;

                    int sep = line.IndexOfAny(InfoSeparators);
                    if (sep < 0) continue;

                    string key = line.Substring(0, sep).Trim().ToLowerInvariant();
                    string val = line.Substring(sep + 1).Trim();
                    if (string.IsNullOrEmpty(val)) continue;

                    switch (key)
                    {
                        case "title":
                        case "name":
                        case "곡 제목":
                        case "제목":
                        case "曲名":
                        case "歌名":
                        case "标题":
                            pack.Title = val;
                            break;
                        case "artist":
                        case "composer":
                        case "아티스트":
                        case "작곡":
                        case "艺术家":
                        case "作曲":
                        case "曲师":
                            pack.Artist = val;
                            break;
                        case "bpm":
                            pack.BpmText = val;
                            break;
                        case "level":
                        case "levels":
                        case "single":
                        case "lv":
                        case "레벨":
                        case "난이도":
                        case "난이도 설정":
                            {
                                var parsed = ParseLevelList(val);
                                if (parsed.Count > 0)
                                {
                                    pack.SingleLevels = parsed;
                                    pack.SingleLevel = parsed[0];
                                }
                            }
                            break;
                        case "double":
                        case "더블":
                        case "더블 난이도":
                        case "더블 난이도 설정":
                            {
                                var parsed = ParseLevelList(val);
                                if (parsed.Count > 0)
                                {
                                    pack.DoubleLevels = parsed;
                                    pack.DoubleLevel = parsed[0];
                                }
                            }
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] info.txt 읽기 실패 ({infoPath}): {ex.Message}");
            }
        }

        private static List<int> ParseLevelList(string raw)
        {
            var result = new List<int>();
            if (string.IsNullOrWhiteSpace(raw))
                return result;

            string[] tokens = raw.Split(LevelSeparators, StringSplitOptions.RemoveEmptyEntries);
            foreach (string tok in tokens)
            {
                if (int.TryParse(tok.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int lv) && lv > 0)
                    result.Add(Math.Clamp(lv, 1, 28));
            }
            return result;
        }

        private static string FindFirstByExt(string[] files, string[] exts)
        {
            foreach (string ext in exts)
            {
                foreach (string f in files)
                    if (f.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                        return f;
            }
            return null;
        }

        private static bool IsAllDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if (c < '0' || c > '9') return false;
            return true;
        }

        private static string NameOrNone(string path) =>
            path == null ? "(없음)" : Path.GetFileName(path);

        public static bool IsCatalogSongId(string songId)
        {
            return !string.IsNullOrEmpty(songId) && _catalogIds.Contains(songId);
        }

        public static CustomPack ResolveBySongId(string songId)
        {
            if (ModConfig.CustomEnabled?.Value != true || string.IsNullOrEmpty(songId))
                return null;

            if (_bySongId.TryGetValue(songId, out var byId))
                return byId;

            if (_byFolderKey.TryGetValue(songId, out var byFolder))
                return byFolder;

            return null;
        }

        public static CustomPack Resolve(string songId, string playType = null, int level = 0)
        {
            if (ModConfig.CustomEnabled?.Value != true)
                return null;

            var direct = ResolveBySongId(songId);
            if (direct != null)
                return direct;

            // hwa/override/ 폴더가 있으면 공식 곡 선택 시에도 덮어쓰기 슬롯으로 동작
            if (_byFolderKey.TryGetValue("override", out var globalOverride))
                return globalOverride;

            return null;
        }
    }
    /// <summary>
    /// 커스텀 곡 ID(990001…)를 곡 폴더별로 기억하는 표 — SaveCustomKey/song_ids.txt (v0.3.6).
    /// 예전엔 스캔할 때마다 경로 사전순으로 990001부터 다시 매겨서, hwa/에 폴더를 끼워 넣거나 지우면 뒤쪽 곡 ID가 전부 밀렸다
    /// (게임의 즐겨찾기 등 곡 ID 기반 로컬 데이터가 다른 곡을 가리킴). 이제 한 번 받은 ID는 폴더가 그대로인 한 바뀌지 않는다.
    /// - 표가 없는 첫 실행은 예전과 똑같이 스캔 순서대로 990001부터 매긴다(기존 설치와 같은 번호 → 호환).
    /// - 새 폴더는 지금까지 쓴 가장 큰 번호 다음을 받는다. 지운 폴더의 번호는 표에 남겨 두고 다시 쓰지 않는다.
    /// - 폴더 이름을 바꾸면 새 곡으로 취급되어 새 번호를 받는다.
    /// - 표를 읽거나 쓰지 못해도 스캔은 계속된다(그 실행에서는 번호가 저장되지 않을 뿐).
    /// </summary>
    internal sealed class SongIdRegistry
    {
        private const int BaseId = 990000;
        private static string FilePath => Path.Combine(SaveCustomConfig.ConfigDir, "song_ids.txt");

        private readonly Dictionary<string, int> _byKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<int> _usedThisScan = new();
        private int _maxId = BaseId;
        private bool _changed;

        public static string RelativeKey(string root, string dir)
        {
            string rel = Path.GetRelativePath(root, dir).Replace(Path.DirectorySeparatorChar, '/');
            return string.IsNullOrEmpty(rel) ? "." : rel;
        }

        public static SongIdRegistry Load(string root)
        {
            var reg = new SongIdRegistry();
            try
            {
                if (!File.Exists(FilePath))
                    return reg;
                foreach (string raw in Util.ReadAllLinesSmart(FilePath))
                {
                    if (raw == null) continue;
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    if (!int.TryParse(line.Substring(0, eq).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || id <= BaseId) continue;
                    string key = line.Substring(eq + 1).Trim();
                    if (key.Length == 0 || !reg._byKey.TryAdd(key, id)) continue;
                    if (id > reg._maxId) reg._maxId = id;
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 곡 ID 표 읽기 실패({FilePath}) — 이번 실행은 새로 매깁니다: {ex.Message}");
            }
            return reg;
        }

        public string GetOrAssign(string key)
        {
            // 손으로 고친 표에서 두 폴더가 같은 번호를 가리키면 뒤쪽 폴더에 새 번호를 준다
            if (_byKey.TryGetValue(key, out int id) && _usedThisScan.Add(id))
                return id.ToString();

            id = ++_maxId;
            _byKey[key] = id;
            _usedThisScan.Add(id);
            _changed = true;
            return id.ToString();
        }

        public void SaveIfChanged()
        {
            if (!_changed) return;
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine("# PIURiseCustom 커스텀 곡 ID 표 (자동 생성). 곡 ID=hwa 기준 폴더 경로");
                sb.AppendLine("# 지운 폴더의 번호도 남겨 두어 다시 쓰지 않습니다. 지우면 다음 실행 때 스캔 순서대로 다시 매깁니다.");
                var sortedEntries = new List<KeyValuePair<string, int>>(_byKey);
                sortedEntries.Sort((a, b) => a.Value.CompareTo(b.Value));
                for (int i = 0; i < sortedEntries.Count; i++)
                    sb.Append(sortedEntries[i].Value).Append('=').AppendLine(sortedEntries[i].Key);
                string tmp = FilePath + ".tmp";
                try
                {
                    File.WriteAllText(tmp, sb.ToString(), Util.Utf8NoBom);
                    File.Move(tmp, FilePath, overwrite: true);
                    _changed = false;
                }
                catch
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    throw;
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 곡 ID 표 저장 실패({FilePath}) — 다음 실행 때 번호가 달라질 수 있습니다: {ex.Message}");
            }
        }
    }
}
