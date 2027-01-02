using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PIURiseCustom
{
    internal static partial class CustomPackManager
    {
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
                AlbumName = albumName == null ? null : TextNormalizer.Compose(albumName), // 맥에서 복사한 앨범 폴더명 자모 분리 복원
                ChartPath = chartPath,
                BgmPath = bgmPath,
                PreviewBgmPath = previewPath,
                BgaPath = bgaPath,
                JacketPath = jacketPath,
                LoadingThumbnailPath = loadingThumbPath,
                Title = TextNormalizer.Compose(folderName), // 맥에서 압축한 폴더는 한글 이름이 자모로 풀려 있다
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
            var audioNonWav = CollectNonPreviewMainAudio(files);
            string byKeyword = FindByPreferredSubstring(audioNonWav, BgmPreferredNames);
            if (byKeyword != null) return byKeyword;

            // 3순위: 가장 큰 .ogg → 그 외 가장 큰 .mp3/.flac (후보가 1개뿐이면 FileInfo 디스크 조회를 생략)
            return PickLargestMainAudio(audioNonWav);
        }

        private static List<string> CollectNonPreviewMainAudio(string[] files)
        {
            var audioNonWav = new List<string>();
            foreach (string f in files)
            {
                if (IsMainAudio(f) && Path.GetFileNameWithoutExtension(f.AsSpan()).IndexOf("preview", StringComparison.OrdinalIgnoreCase) < 0)
                    audioNonWav.Add(f);
            }
            return audioNonWav;
        }

        private static string FindByPreferredSubstring(List<string> candidates, string[] preferredNames)
        {
            foreach (string pref in preferredNames)
            {
                foreach (string f in candidates)
                {
                    if (Path.GetFileNameWithoutExtension(f.AsSpan()).IndexOf(pref.AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0)
                        return f;
                }
            }
            return null;
        }

        private static string PickLargestMainAudio(List<string> audioNonWav)
        {
            if (audioNonWav.Count == 1)
                return audioNonWav[0];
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

        private static bool ReadExact(Stream fs, Span<byte> buf)
        {
            int read = 0;
            while (read < buf.Length)
            {
                int n = fs.Read(buf.Slice(read));
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        internal static bool TryReadImageDimensions(string path, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length < 24) return false;

                Span<byte> header = stackalloc byte[24];
                if (!ReadExact(fs, header)) return false;

                if (TryReadPngDimensions(header, out width, out height))
                    return true;

                if (header[0] == 0xFF && header[1] == 0xD8)
                    return TryReadJpegDimensions(fs, out width, out height);
            }
            catch { }
            return false;
        }

        private static bool TryReadPngDimensions(ReadOnlySpan<byte> header, out int width, out int height)
        {
            width = 0;
            height = 0;
            // PNG: 8바이트 시그니처 + IHDR(49 48 44 52), width@16..19 height@20..23 (big-endian)
            if (!PngDecoder.IsPng(header) ||
                header[12] != 0x49 || header[13] != 0x48 || header[14] != 0x44 || header[15] != 0x52)
                return false;
            width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            return width > 0 && height > 0;
        }

        // JPEG: FF D8 -> scan SOFn markers (손상 파일에서 수 MB 바이트 단위 스캔으로 부팅이 밀리지 않도록 상한을 둔다)
        private static bool TryReadJpegDimensions(Stream fs, out int width, out int height)
        {
            width = 0;
            height = 0;
            const int maxMarkerSteps = 4096;
            const long maxScanBytes = 256L * 1024;
            int steps = 0;
            long scanned = 0;
            fs.Position = 2;
            while (fs.Position + 4 < fs.Length && ++steps <= maxMarkerSteps)
            {
                int b = fs.ReadByte();
                if (b < 0) break;
                if (b != 0xFF)
                {
                    if (++scanned > maxScanBytes) break;
                    continue;
                }
                int marker = fs.ReadByte();
                while (marker == 0xFF)
                {
                    if (++scanned > maxScanBytes) { marker = -1; break; }
                    marker = fs.ReadByte();
                }
                if (marker < 0 || marker == 0xD9 || marker == 0xDA) break;
                // 0x00(stuffed), 0x01(TEM), 0xD0..0xD8(RST/SOI)은 길이 필드가 없는 마커
                if (marker == 0x00 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                    continue;

                int lenHi = fs.ReadByte();
                int lenLo = fs.ReadByte();
                if (lenHi < 0 || lenLo < 0) break;
                int segLen = (lenHi << 8) | lenLo;
                if (segLen < 2 || fs.Position + (segLen - 2L) > fs.Length) break;

                if (IsJpegFrameHeader(marker))
                    return segLen >= 7 && TryReadJpegFrameSize(fs, out width, out height);
                fs.Position += segLen - 2;
            }
            return false;
        }

        // SOFn 전부(C0~CF 중 DHT C4·JPG C8·DAC CC 제외). 예전엔 C0~C2만 봐서 무손실·계층·산술 부호화 JPEG(C3, C5~C7, C9~CB, CD~CF)는
        // 크기를 못 읽고 로딩 썸네일 후보에서 빠졌다(v0.3.45). 모든 SOFn은 같은 배치(정밀도 1 + 높이 2 + 너비 2)다.
        private static bool IsJpegFrameHeader(int marker) =>
            marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;

        private static bool TryReadJpegFrameSize(Stream fs, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (fs.ReadByte() < 0) return false; // precision
            int hHi = fs.ReadByte(); int hLo = fs.ReadByte();
            int wHi = fs.ReadByte(); int wLo = fs.ReadByte();
            if (hHi < 0 || hLo < 0 || wHi < 0 || wLo < 0) return false;
            height = (hHi << 8) | hLo;
            width = (wHi << 8) | wLo;
            return width > 0 && height > 0;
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
                bool isUcs = ExtOf(chartPath).Equals(".ucs", StringComparison.OrdinalIgnoreCase);
                // 부팅 스캔 시 거대한 BMS 전체를 읽지 않고 헤더 앞부분(최대 200줄 / 32KB)만 읽는다
                const int headerMaxLines = 200;
                const int headerMaxBytes = 32768;
                string[] headLines = Util.ReadFirstLinesSmart(chartPath, maxLines: headerMaxLines, maxBytes: headerMaxBytes);
                bool sawTitle = ScanHeaderLines(headLines, isUcs, pack);
                // BMS 파서는 v0.3.13부터 헤더가 데이터 뒤에 있어도 읽는데, 목록 제목은 앞부분만 봐서 폴더 이름으로 나왔다(v0.3.15).
                // 앞부분에 #TITLE이 없고 파일이 32KB를 넘거나 200줄 상한에 걸렸다면(8MB 이하) 전체를 한 번 더 훑는다.
                if (!sawTitle && !isUcs)
                {
                    long len = new FileInfo(chartPath).Length;
                    if ((len > headerMaxBytes || headLines.Length >= headerMaxLines) && len <= 8L * 1024 * 1024)
                        ScanHeaderLines(Util.ReadAllLinesSmart(chartPath), false, pack);
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 차트 헤더 읽기 실패 ({Path.GetFileName(chartPath)}): {ex.Message}");
            }
        }

        private static readonly char[] InfoSeparators = { ':', '=', '：', '＝' }; // 중국어·일본어 입력기의 전각 기호 포함
        private static readonly char[] LevelSeparators = { ',', '/', '|', ' ', '\t', '，', '、', '／', '　' };

        // 헤더 줄에서 제목·아티스트·BPM·레벨을 읽는다. #TITLE을 봤으면 true.
        private static bool ScanHeaderLines(string[] lines, bool isUcs, CustomPack pack)
        {
            bool sawTitle = false;
            bool ucsBpmSet = false;
            foreach (string raw in lines)
            {
                if (raw == null) continue;
                ReadOnlySpan<char> span = raw.AsSpan().Trim();
                if (span.IsEmpty) continue;

                // 대형 BMS 전체 재스캔 시 대부분을 차지하는 데이터 줄(#MMMCC:)과 무관한 줄에서 문자열 할당을 건너뛴다
                if (isUcs)
                {
                    if (span[0] != ':') continue;
                }
                else
                {
                    if (span[0] != '#' || (span.Length > 6 && span[6] == ':')) continue;
                }

                ReadOnlySpan<char> line = Util.NormalizeHeaderBlanks(span);

                if (isUcs)
                    ScanUcsHeaderLine(line, pack, ref ucsBpmSet);
                else if (ScanBmsHeaderLine(line, pack))
                    sawTitle = true;
            }
            return sawTitle;
        }

        private static void ScanUcsHeaderLine(ReadOnlySpan<char> line, CustomPack pack, ref bool ucsBpmSet)
        {
            if (line.StartsWith(":Mode=", StringComparison.OrdinalIgnoreCase))
            {
                var mode = line.Slice(6).Trim();
                if (mode.IndexOf('D') >= 0 || mode.IndexOf('d') >= 0)
                    pack.DoubleLevel = Math.Max(pack.DoubleLevel, 10);
            }
            else if (!ucsBpmSet && line.StartsWith(":BPM=", StringComparison.OrdinalIgnoreCase))
            {
                var b = line.Slice(5).Trim();
                if (!b.IsEmpty)
                {
                    pack.BpmText = b.ToString();
                    ucsBpmSet = true;
                }
            }
        }

        private static bool ScanBmsHeaderLine(ReadOnlySpan<char> line, CustomPack pack)
        {
            if (line.StartsWith("#TITLE ", StringComparison.OrdinalIgnoreCase))
            {
                var t = line.Slice(7).Trim();
                if (!t.IsEmpty) { pack.Title = t.ToString(); return true; }
            }
            else if (line.StartsWith("#ARTIST ", StringComparison.OrdinalIgnoreCase))
            {
                var a = line.Slice(8).Trim();
                if (!a.IsEmpty) pack.Artist = a.ToString();
            }
            else if (line.StartsWith("#BPM ", StringComparison.OrdinalIgnoreCase))
            {
                var b = line.Slice(5).Trim();
                if (!b.IsEmpty) pack.BpmText = b.ToString();
            }
            else if (line.StartsWith("#PLAYLEVEL ", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(line.Slice(11).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int lv) && lv > 0)
                    pack.SingleLevel = Math.Clamp(lv, 1, 28);
            }
            return false;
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
                    if (string.IsNullOrEmpty(line) || line[0] == '#' || line.StartsWith("//", StringComparison.Ordinal)) continue;

                    int sep = line.IndexOfAny(InfoSeparators);
                    if (sep < 0) continue;

                    string key = line.Substring(0, sep).Trim().ToLowerInvariant();
                    string val = line.Substring(sep + 1).Trim();
                    if (string.IsNullOrEmpty(val)) continue;

                    ApplyInfoEntry(key, val, pack);
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] info.txt 읽기 실패 ({infoPath}): {ex.Message}");
            }
        }

        private enum InfoField { Title, Artist, Bpm, SingleLevel, DoubleLevel }

        // 같은 곡 폴더를 다른 커스텀 모드와 함께 쓰므로 한국어·영어·중국어·일본어 이름표를 같은 목록으로 받는다. 키는 소문자로 바꿔 찾는다.
        private static readonly Dictionary<string, InfoField> InfoFields = BuildInfoFields(
            (InfoField.Title, new[] { "title", "name", "곡 제목", "곡제목", "제목", "曲名", "歌名", "曲目", "标题", "標題", "タイトル" }),
            (InfoField.Artist, new[] { "artist", "composer", "아티스트", "작곡", "艺术家", "藝術家", "作曲", "曲师", "曲師", "作者", "アーティスト" }),
            (InfoField.Bpm, new[] { "bpm" }),
            (InfoField.SingleLevel, new[] { "level", "levels", "single", "lv", "difficulty", "레벨", "난이도", "난이도 설정", "难度", "難度", "難易度", "レベル" }),
            (InfoField.DoubleLevel, new[] { "double", "더블", "더블 난이도", "더블 난이도 설정" }));

        private static Dictionary<string, InfoField> BuildInfoFields(params (InfoField Field, string[] Keys)[] groups)
        {
            var map = new Dictionary<string, InfoField>(StringComparer.Ordinal);
            foreach (var (field, keys) in groups)
                foreach (string key in keys)
                    map.Add(key, field);
            return map;
        }

        private static void ApplyInfoEntry(string key, string val, CustomPack pack)
        {
            if (!InfoFields.TryGetValue(key, out InfoField field))
                return;

            switch (field)
            {
                case InfoField.Title:
                    pack.Title = val;
                    break;
                case InfoField.Artist:
                    pack.Artist = val;
                    break;
                case InfoField.Bpm:
                    pack.BpmText = val;
                    break;
                case InfoField.SingleLevel:
                    if (TryParseLevels(val, out var singles))
                    {
                        pack.SingleLevels = singles;
                        pack.SingleLevel = singles[0];
                    }
                    break;
                case InfoField.DoubleLevel:
                    if (TryParseLevels(val, out var doubles))
                    {
                        pack.DoubleLevels = doubles;
                        pack.DoubleLevel = doubles[0];
                    }
                    break;
            }
        }

        private static bool TryParseLevels(string val, out List<int> levels)
        {
            levels = ParseLevelList(val);
            return levels.Count > 0;
        }

        private static List<int> ParseLevelList(string raw)
        {
            var result = new List<int>();
            if (string.IsNullOrWhiteSpace(raw))
                return result;

            string[] tokens = raw.Split(LevelSeparators, StringSplitOptions.RemoveEmptyEntries);
            foreach (string tok in tokens)
            {
                if (Util.TryReadLevel(tok, out int lv))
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
    }
}
