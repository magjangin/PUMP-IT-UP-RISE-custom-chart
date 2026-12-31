using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PIURiseCustom
{
    /// <summary>
    /// 기존 DEFLATE / STARGAZER 모드와 동일한 hwa/ 폴더 규격 스캐너.
    /// 지원 배치:
    ///   1) hwa/ 루트 직접 배치 (곡 1개)
    ///   2) hwa/<곡 폴더>/ (1단계 하위폴더 = 곡 1개)
    ///   3) hwa/<앨범 폴더>/<곡 폴더>/ (2단계 하위폴더 = 앨범 내 곡들)
    ///   + hwa/override/ 또는 hwa/<공식SongID>/ 는 공식 곡 덮어쓰기 슬롯으로도 동작.
    /// </summary>
    internal static partial class CustomPackManager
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
            var ids = SongIdRegistry.Load();

            // 1) hwa/ 루트에 직접 곡 파일이 배치된 경우 (구방식)
            var rootFiles = GetFilesSorted(root);
            if (IsSongFolder(rootFiles))
                TryAddPack(root, ids, root, "hwa", null, rootFiles, catalogUnlessOverride: false, ref failed);

            // 2) 1단계 하위 폴더 스캔 (곡 폴더 또는 앨범 폴더 자동 판별)
            foreach (string dir in GetDirectoriesSorted(root))
                ScanTopLevelFolder(root, ids, dir, ref failed);

            if (failed > 0)
                Mod.Log?.Warning($"[hwa] 읽기 실패로 건너뛴 곡 폴더 {failed}개");

            ids.SaveIfChanged();

            Mod.Log?.Msg($"[hwa] 스캔 완료: {root} — 목록 주입 곡 {_catalogSongs.Count}개, 전체 등록 팩 {_bySongId.Count}개");
            WarmFileCacheInBackground();
        }

        // 폴더 하나가 깨져 있어도(권한·잠금·이상한 파일) 나머지 곡은 계속 등록한다.
        // 여기서 예외가 새면 OnInitializeMelon이 실패해 모드 전체가 꺼진다.
        private static void TryAddPack(string root, SongIdRegistry ids, string dir, string folderName, string albumName, string[] files, bool catalogUnlessOverride, ref int failed)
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

        private static void ScanTopLevelFolder(string root, SongIdRegistry ids, string dir, ref int failed)
        {
            string dirName = Path.GetFileName(dir);
            var files = GetFilesSorted(dir);

            // 차트·음원·영상이 있으면 곡 폴더. 이미지·txt만 있으면 앨범 표지·설명일 수 있으므로 하위 곡 폴더가 있는지 먼저 본다(v0.3.14).
            // 예전엔 앨범 폴더에 cover.png 하나만 있어도 곡 폴더로 보고 continue해, 그 앨범의 곡이 전부 빠지고
            // 표지만 있는 가짜 곡이 목록에 올라갔다.
            if (HasStrongSongFile(files))
            {
                TryAddPack(root, ids, dir, dirName, null, files, catalogUnlessOverride: true, ref failed);
                return;
            }

            // 하위 폴더에 곡이 있으면 앨범 폴더로 간주
            bool albumHasSongs = false;
            foreach (string subDir in GetDirectoriesSorted(dir))
            {
                var subFiles = GetFilesSorted(subDir);
                if (IsSongFolder(subFiles))
                {
                    albumHasSongs = true;
                    TryAddPack(root, ids, subDir, Path.GetFileName(subDir), dirName, subFiles, catalogUnlessOverride: false, ref failed);
                }
            }

            // 하위 곡이 없고 이미지·txt만 있는 폴더는 예전처럼 곡 폴더(자켓만 있는 뼈대 테스트 폴더 등)
            if (!albumHasSongs && IsSongFolder(files))
                TryAddPack(root, ids, dir, dirName, null, files, catalogUnlessOverride: true, ref failed);
        }

        // ===== 부팅 직후 파일 캐시 예열 (v0.3.11) =====
        // 선곡 화면에서 커스텀 곡에 처음 커서를 올리면 미리듣기 로드(PreparePreviewVideoAndAudio)가 미리 읽기 시작 지점
        // (EyeCatchUI.UpdateSong Postfix)보다 먼저 와서, 음원 파일을 메인 스레드가 디스크에서 직접 읽었다(실기 6.6MB 72ms).
        // 부팅 때 낮은 우선순위 스레드로 음원·차트·이미지를 한 번 읽어 두면 OS 파일 캐시에 올라가, 그 첫 읽기도 메모리 복사 속도가 된다.
        // 데이터를 들고 있지 않으므로(읽고 버림) 모드 메모리는 늘지 않는다. 영상(BGA)은 크고 VideoPlayer가 스트리밍하므로 제외.
        private const long WarmCacheBudgetBytes = 512L * 1024 * 1024;
        private static int _warmGeneration;
        private static string _warmCacheSummary; // 예열 스레드가 끝나면 채움 → 메인 스레드(OnUpdate)에서 원자적으로 한 번 출력
        internal static string WarmCacheSummary => System.Threading.Volatile.Read(ref _warmCacheSummary);

        private static void WarmFileCacheInBackground()
        {
            int gen = System.Threading.Interlocked.Increment(ref _warmGeneration);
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
                var t = new System.Threading.Thread(() => WarmFiles(paths, gen))
                {
                    IsBackground = true,
                    Priority = System.Threading.ThreadPriority.BelowNormal,
                    Name = "PIURiseCustom.WarmFileCache"
                };
                t.Start();
            }
            catch { } // 예열은 최적화일 뿐 — 실패해도 기능에는 영향 없음
        }

        private static void WarmFiles(List<string> paths, int gen)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] buf = ArrayPool<byte>.Shared.Rent(65536);
            long total = 0;
            int files = 0, skipped = 0;
            try
            {
                foreach (string path in paths)
                {
                    if (System.Threading.Volatile.Read(ref _warmGeneration) != gen)
                        return;
                    try
                    {
                        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
                        if (total + fs.Length > WarmCacheBudgetBytes) { skipped++; continue; }
                        int n;
                        while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (System.Threading.Volatile.Read(ref _warmGeneration) != gen)
                                return;
                            total += n;
                        }
                        files++;
                    }
                    catch { skipped++; }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buf);
            }
            if (System.Threading.Volatile.Read(ref _warmGeneration) == gen)
            {
                System.Threading.Volatile.Write(ref _warmCacheSummary,
                    $"[hwa] 파일 캐시 예열 완료 — {files}개 {total / 1024} KB, {sw.ElapsedMilliseconds}ms (건너뜀 {skipped}개, 상한 {WarmCacheBudgetBytes / (1024 * 1024)} MB)");
            }
        }

        /// <summary>예열 결과를 메인 스레드에서 한 번만 로그로 남긴다(백그라운드 스레드 로깅 회피).</summary>
        internal static void FlushWarmCacheLog()
        {
            string s = System.Threading.Interlocked.Exchange(ref _warmCacheSummary, null);
            if (s == null) return;
            Mod.Log?.Msg(s);
        }

        private static void RegisterPack(CustomPack pack, bool isCatalogSong)
        {
            if (pack == null || !pack.HasPlayableMedia || string.IsNullOrEmpty(pack.SongId))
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
            if (string.IsNullOrEmpty(dir))
                return Array.Empty<string>();
            try
            {
                // macOS가 USB·네트워크 폴더에 남기는 부속 파일(._이름)은 확장자가 진짜와 같고 이름순 맨 앞이라, 차트·자켓·음원으로 먼저 골라졌다.
                var files = Array.FindAll(Directory.GetFiles(dir), f => !Util.IsMacSidecarFile(f));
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
            if (string.IsNullOrEmpty(dir))
                return Array.Empty<string>();
            try
            {
                var dirs = Array.FindAll(Directory.GetDirectories(dir), d => !Util.IsMacSidecarFile(d));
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

        public static CustomPack Resolve(string songId)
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
}
