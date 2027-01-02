using System;
using System.Collections.Generic;
using System.Buffers;
using System.IO;
using System.Text;

namespace PIURiseCustom
{
    /// <summary>
    /// 텍스트 파일 읽기·인코딩 자동 판별 (Unity·Il2Cpp·MelonLoader 의존 없음).
    /// 풀코스 1회차(v0.4.x)에 Util.cs에서 분리했다 — tests/PIURiseCustom.Tests가 이 파일을 링크해 게임 없이 단위 테스트한다.
    /// 이 파일에 Il2Cpp/Unity/MelonLoader 참조를 추가하면 테스트 프로젝트 빌드가 깨진다.
    /// </summary>
    internal static partial class Util
    {
        /// <summary>macOS가 USB·네트워크 폴더에 복사할 때 파일마다 만드는 부속 파일(<c>._이름</c>)인가. 확장자는 진짜와 같지만 내용은 곡 파일이 아니다.</summary>
        internal static bool IsMacSidecarFile(string path) =>
            Path.GetFileName(path.AsSpan()).StartsWith("._", StringComparison.Ordinal);

        // ===== 텍스트 인코딩 자동 판별 =====
        // UTF-8(BOM 유무) → 실패 시 CP949(EUC-KR)와 Shift-JIS 중 자연스러운 쪽 → Latin1 순으로 시도.
        // 한국어 info.txt·BMS 헤더가 EUC-KR로 저장돼도 제목/아티스트가 깨지지 않게 한다.
        internal static readonly UTF8Encoding Utf8NoBom = new(false, false);
        private static readonly UTF32Encoding Utf32BeNoBom = new(bigEndian: true, byteOrderMark: false);
        private static readonly string[] LineSeparators = { "\r\n", "\n", "\r" };
        // BMS 헤더 이름과 값 사이의 탭·전각 공백(　)·줄바꿈 없는 공백(NBSP)을 일반 공백으로 맞춘다(v0.8.18).
        private static readonly char[] HeaderBlanks = { '\t', '\u3000', '\u00A0' };

        /// <summary>헤더 줄의 탭·전각 공백·줄바꿈 없는 공백을 일반 공백(' ')으로 바꾼다. 해당 문자가 없으면 새 문자열을 만들지 않는다.</summary>
        internal static string NormalizeHeaderBlanks(string line) =>
            string.IsNullOrEmpty(line) || line.IndexOfAny(HeaderBlanks) < 0
                ? line
                : ReplaceHeaderBlanks(line.AsSpan());

        /// <summary>헤더 줄(ReadOnlySpan)의 탭·전각 공백·줄바꿈 없는 공백을 일반 공백(' ')으로 바꾼다. 해당 문자가 없으면 원본 Span을 그대로 돌려준다.</summary>
        internal static ReadOnlySpan<char> NormalizeHeaderBlanks(ReadOnlySpan<char> line) =>
            line.IsEmpty || line.IndexOfAny(HeaderBlanks) < 0
                ? line
                : ReplaceHeaderBlanks(line).AsSpan();

        private static string ReplaceHeaderBlanks(ReadOnlySpan<char> line)
        {
            char[] rented = null;
            Span<char> buf = line.Length <= 256
                ? stackalloc char[line.Length]
                : (rented = ArrayPool<char>.Shared.Rent(line.Length)).AsSpan(0, line.Length);
            try
            {
                for (int i = 0; i < line.Length; i++)
                {
                    char c = line[i];
                    buf[i] = c == '\t' || c == '\u3000' || c == '\u00A0' ? ' ' : c;
                }
                return new string(buf);
            }
            finally
            {
                if (rented != null)
                    ArrayPool<char>.Shared.Return(rented);
            }
        }
        // 차트는 스레드 풀(CustomChartParsers.Prefetch)에서도 디코딩한다. 예전 "bool 플래그 → 등록" 방식은 한 스레드가 플래그만 세우고
        // 등록하기 전에 다른 스레드가 CP949를 찾으면 실패해 Latin1로 떨어져(제목·키음 이름 깨짐) 경쟁이 있었다 → 한 번만, 잠금으로 등록(v0.3.14).
        private static readonly Lazy<bool> _codePagesRegistered = new(() =>
        {
            try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return true; }
            catch { return false; }
        }, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

        // 코드 페이지 디코더는 잘못된 바이트를 U+FFFD로 바꾸게 하고, 결과에 U+FFFD가 있으면 "이 인코딩이 아님"으로 본다(v0.3.38).
        // 예전 ExceptionFallback은 Shift-JIS 파일마다 CP949 시도에서 예외를 던졌다. CP949·CP932 표에는 U+FFFD로 가는 정상 바이트열이 없어
        // 판정이 같다(오프라인 대조: 무작위 40만 건 + 2바이트 전수 13만 건 + 실제 곡 파일, 판정·문자열 불일치 0).
        private const char ReplacementChar = '\uFFFD';

        private static readonly Lazy<Encoding> _cp949 = new(() =>
        {
            _ = _codePagesRegistered.Value;
            return Encoding.GetEncoding(949, EncoderFallback.ReplacementFallback, new DecoderReplacementFallback(ReplacementChar.ToString()));
        }, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

        private static readonly Lazy<Encoding> _cp932 = new(() =>
        {
            _ = _codePagesRegistered.Value;
            return Encoding.GetEncoding(932, EncoderFallback.ReplacementFallback, new DecoderReplacementFallback(ReplacementChar.ToString()));
        }, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

        /// <summary>
        /// VideoPlayer·UnityWebRequest용 file:// URL. <c>new Uri(path).AbsoluteUri</c>는 경로의 <c>%41</c> 같은 조각을 이스케이프로 보고
        /// 풀어 버려 없는 파일을 연다(.NET 6 실측: <c>a%41b</c> → <c>aAb</c>). 구간마다 인코딩하고 드라이브와 UNC 호스트는 그대로 둔다(v0.4.8).
        /// </summary>
        internal static string ToFileUri(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
                return string.Empty;

            string normalized = fullPath.Replace('\\', '/');
            bool isUnc = normalized.StartsWith("//", StringComparison.Ordinal);
            string[] segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var builder = new StringBuilder(isUnc ? "file:/" : "file://", normalized.Length + 16);
            for (int i = 0; i < segments.Length; i++)
            {
                bool keepRaw = i == 0 && (isUnc || (segments[0].Length == 2 && segments[0][1] == ':'));
                builder.Append('/').Append(keepRaw ? segments[i] : Uri.EscapeDataString(segments[i]));
            }
            return builder.ToString();
        }

        internal static byte[] ReadAllBytesShared(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
            long lenLong = fs.Length;
            if (lenLong == 0)
                return Array.Empty<byte>();
            if (lenLong > int.MaxValue)
                throw new IOException($"파일이 너무 큽니다 ({lenLong} bytes): {path}");

            int len = (int)lenLong;
            byte[] buf = new byte[len];
            int read = 0;
            while (read < len)
            {
                int n = fs.Read(buf, read, len - read);
                if (n <= 0) break;
                read += n;
            }
            if (read != buf.Length)
                Array.Resize(ref buf, read);
            return buf;
        }

        /// <summary>임시 파일에 쓰고 디스크까지 반영한 뒤 덮어써, 중간 종료 시 빈/깨진 파일이 남지 않게 한다.</summary>
        internal static void WriteAllTextAtomic(string path, string content, Encoding encoding = null)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            string tmp = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var sw = new StreamWriter(fs, encoding ?? Utf8NoBom))
                {
                    sw.Write(content ?? string.Empty);
                    sw.Flush();
                    fs.Flush(flushToDisk: true);
                }
                File.Move(tmp, path, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }

        public static string[] ReadAllLinesSmart(string path)
        {
            return SplitLines(DecodeSmart(ReadAllBytesShared(path)));
        }

        /// <summary>
        /// 큰 차트 파일의 앞부분 헤더만 빠르게 읽는다(부팅 스캔 시 전체 파일 읽기·디코딩 회피).
        /// UTF-8 멀티바이트 경계가 maxBytes에서 잘릴 수 있으므로, 잘린 끝 1~3바이트를 보정해 디코딩한다.
        /// </summary>
        public static string[] ReadFirstLinesSmart(string path, int maxLines = 200, int maxBytes = 32768)
        {
            if (string.IsNullOrEmpty(path) || maxLines <= 0 || maxBytes <= 0)
                return Array.Empty<string>();

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
            int toRead = (int)Math.Min(fs.Length, maxBytes);
            if (toRead <= 0)
                return Array.Empty<string>();
            byte[] buf = ArrayPool<byte>.Shared.Rent(toRead);
            try
            {
                int read = 0;
                while (read < toRead)
                {
                    int n = fs.Read(buf, read, toRead - read);
                    if (n <= 0) break;
                    read += n;
                }

                // 파일 끝이 아닌 중간에서 잘렸다면 UTF-32는 4바이트, UTF-16은 2바이트 배수 경계로,
                // 그 외는 마지막 개행(없으면 UTF-8 경계)까지만 취해 문자 절단을 막는다
                int sliceLen = read;
                if (fs.Length > read && read > 0)
                {
                    ReadOnlySpan<byte> head = buf.AsSpan(0, read);
                    if (IsUtf32Bom(head))
                    {
                        sliceLen = read & ~3;
                    }
                    else if (IsUtf16Bom(head))
                    {
                        if ((read & 1) != 0)
                            sliceLen = read - 1;
                    }
                    else
                    {
                        int cut = Array.LastIndexOf(buf, (byte)'\n', read - 1, read);
                        if (cut <= 0) cut = Array.LastIndexOf(buf, (byte)'\r', read - 1, read);
                        if (cut > 0)
                            sliceLen = cut;
                        else
                            sliceLen = TrimIncompleteUtf8Tail(buf, read);
                    }
                }

                string[] lines = SplitLines(DecodeSmart(buf.AsSpan(0, sliceLen)));
                if (lines.Length <= maxLines)
                    return lines;
                var trimmed = new string[maxLines];
                Array.Copy(lines, trimmed, maxLines);
                return trimmed;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buf);
            }
        }

        internal static bool IsUtf8Bom(ReadOnlySpan<byte> bytes) =>
            bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;

        internal static bool IsUtf32LeBom(ReadOnlySpan<byte> bytes) =>
            bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00;

        internal static bool IsUtf32BeBom(ReadOnlySpan<byte> bytes) =>
            bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF;

        internal static bool IsUtf32Bom(ReadOnlySpan<byte> bytes) =>
            IsUtf32LeBom(bytes) || IsUtf32BeBom(bytes);

        internal static bool IsUtf16Bom(ReadOnlySpan<byte> bytes) =>
            !IsUtf32Bom(bytes) && bytes.Length >= 2 &&
            ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF));

        /// <summary>UTF-16/UTF-32 BOM 파일 여부(UTF-8 바이트 덧붙이기 금지 판정용).</summary>
        internal static bool IsMultiByteBom(ReadOnlySpan<byte> bytes) =>
            IsUtf32Bom(bytes) || IsUtf16Bom(bytes);

        private static int TrimIncompleteUtf8Tail(byte[] buf, int len)
        {
            // 끝에서 최대 3바이트 이내에 UTF-8 연속 바이트(10xxxxxx)와 선두 바이트가 잘려 있으면 선두 바이트 앞에서 자른다
            int cont = 0;
            while (cont < 3 && cont < len && (buf[len - 1 - cont] & 0xC0) == 0x80)
                cont++;
            int leadIdx = len - 1 - cont;
            if (leadIdx < 0)
                return len;
            byte lead = buf[leadIdx];
            int expected = (lead & 0x80) == 0 ? 1
                : (lead & 0xE0) == 0xC0 ? 2
                : (lead & 0xF0) == 0xE0 ? 3
                : (lead & 0xF8) == 0xF0 ? 4 : 1;
            int have = len - leadIdx;
            return have < expected ? leadIdx : len;
        }

        public static string DecodeSmart(byte[] bytes) =>
            bytes == null || bytes.Length == 0 ? string.Empty : DecodeSmart(bytes.AsSpan());

        /// <summary>인코딩을 알아내 읽고, 맥에서 만든 파일의 풀어 쓴 한글(자모 분리)을 합친다.</summary>
        public static string DecodeSmart(ReadOnlySpan<byte> bytes) => TextNormalizer.Compose(DecodeRaw(bytes));

        private static string DecodeRaw(ReadOnlySpan<byte> bytes)
        {
            if (bytes.IsEmpty)
                return string.Empty;
            if (IsUtf8Bom(bytes))
                return Encoding.UTF8.GetString(bytes.Slice(3));
            // UTF-32 LE BOM(FF FE 00 00)은 UTF-16 LE BOM(FF FE)과 앞 2바이트가 같으므로 반드시 먼저 검사한다
            if (IsUtf32LeBom(bytes))
                return Encoding.UTF32.GetString(bytes.Slice(4));
            if (IsUtf32BeBom(bytes))
                return Utf32BeNoBom.GetString(bytes.Slice(4));
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes.Slice(2));
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes.Slice(2));

            if (TryDecodeUtf8Strict(bytes, out string utf8)) return utf8;

            // CP949와 Shift-JIS는 서로의 바이트를 오류 없이 엉뚱한 글자로 읽는 일이 흔하다. 예전에는 되는 쪽을 순서대로 골라
            // Shift-JIS 제목 "あ"가 "궇"이 됐다. 그 언어에 거의 안 나오는 글자의 비율이 낮은 쪽을 먼저 본다(같으면 예전처럼 CP949).
            bool japaneseFirst = OddRatioAsShiftJis(bytes) < OddRatioAsCp949(bytes);
            if (TryDecodeCodePage(bytes, japaneseFirst ? _cp932 : _cp949, out string first)) return first;
            if (TryDecodeCodePage(bytes, japaneseFirst ? _cp949 : _cp932, out string second)) return second;

            return Encoding.Latin1.GetString(bytes);
        }

        /// <summary>
        /// 엄격한 UTF-8 디코딩을 예외 없이 시도한다(v0.3.37). 예전엔 StrictUtf8.GetString이 던지는 DecoderFallbackException으로
        /// UTF-8이 아님을 알아내, EUC-KR/Shift-JIS info.txt·BMS가 많은 팩은 부팅 스캔에서 파일마다 예외 1~2회를 치렀다.
        /// Utf8.ToUtf16(replaceInvalidSequences: false)은 같은 규칙(잘못된 바이트·과잉 표현·서로게이트 거부)으로 상태 코드만 돌려준다.
        /// </summary>
        internal static bool TryDecodeUtf8Strict(ReadOnlySpan<byte> bytes, out string result)
        {
            if (bytes.IsEmpty)
            {
                result = string.Empty;
                return true;
            }
            char[] rented = ArrayPool<char>.Shared.Rent(bytes.Length); // UTF-16 글자 수는 UTF-8 바이트 수를 넘지 않는다
            try
            {
                var status = System.Text.Unicode.Utf8.ToUtf16(bytes, rented, out _, out int written,
                    replaceInvalidSequences: false, isFinalBlock: true);
                if (status == OperationStatus.Done)
                {
                    result = new string(rented, 0, written);
                    return true;
                }
            }
            finally
            {
                ArrayPool<char>.Shared.Return(rented);
            }
            result = null;
            return false;
        }

        /// <summary>커스텀 모드들이 같은 뜻으로 읽는 낱말. 한 모드의 config.txt에서 되던 낱말이 다른 모드에서 "알 수 없는 값"이 되지 않게 목록을 맞춘다.</summary>
        private static readonly HashSet<string> OnWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "1", "true", "t", "on", "yes", "y", "enable", "enabled", "켜기", "켜짐", "켬", "사용", "활성", "활성화", "참", "트루", "예", "是", "开", "开启", "启用", "对", "オン", "有効"
        };

        private static readonly HashSet<string> OffWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "0", "false", "f", "off", "no", "n", "disable", "disabled", "끄기", "꺼짐", "끔", "미사용", "사용안함", "사용 안함", "사용 안 함", "비활성", "비활성화", "거짓", "폴스", "아니오", "아니요", "否", "关", "关闭", "禁用", "错", "オフ", "無効"
        };

        // 배열 정적 필드로 두지 말 것: v0.8.3은 이것을 쓰는 정적 필드보다 아래에 적어 null을 읽었고, 설정 전체가 멈췄다.
        private const string KeyValueSeparators = "=:＝：";

        /// <summary>config.txt의 "키=값" 줄을 읽어 <paramref name="map"/>에 넣는다(주석·빈 줄은 건너뜀, 같은 키는 뒤엣것).</summary>
        internal static void ParseKeyValueLines(IEnumerable<string> lines, Dictionary<string, string> map)
        {
            if (lines == null) return;
            foreach (string raw in lines)
            {
                if (raw == null) continue;
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line) || line[0] == '#' || line.StartsWith("//", StringComparison.Ordinal))
                    continue;

                int sep = line.AsSpan().IndexOfAny(KeyValueSeparators);
                if (sep <= 0) continue;

                string k = line.Substring(0, sep).Trim();
                string val = line.Substring(sep + 1).Trim();
                // 인라인 주석 제거 (#RRGGBB 색상값의 선두 #은 보호)
                int commentIdx = val.IndexOf("//", StringComparison.Ordinal);
                if (commentIdx >= 0) val = val.Substring(0, commentIdx).Trim();
                // "Sudden=30 # 메모"처럼 공백 뒤 #도 인라인 주석으로 본다(v0.3.27). 값 첫 글자 #(색상)은 공백이 앞에 없어 보호된다.
                int hashIdx = val.IndexOf(" #", StringComparison.Ordinal);
                if (hashIdx < 0) hashIdx = val.IndexOf("\t#", StringComparison.Ordinal);
                if (hashIdx >= 0) val = val.Substring(0, hashIdx).Trim();

                if (!string.IsNullOrEmpty(k))
                    map[k] = val;
            }
        }

        /// <summary>config.txt의 켜기/끄기 값. 모르는 낱말이면 false.</summary>
        internal static bool TryParseSwitch(string value, out bool on)
        {
            string word = TextNormalizer.ToHalfWidth(value ?? string.Empty).Trim();
            on = OnWords.Contains(word);
            return on || OffWords.Contains(word);
        }

        /// <summary>
        /// 난이도 조각의 첫 숫자. "Lv.9"·"9+"·전각 "９"도 읽는다. 전에는 숫자만 있는 조각이 아니면 버려서
        /// "3, 6, 9+, 12"가 난이도 세 개짜리 곡이 됐다. 숫자가 없거나 0·음수면 false(그 칸은 없는 난이도).
        /// </summary>
        internal static bool TryReadLevel(string token, out int level)
        {
            level = 0;
            if (string.IsNullOrEmpty(token)) return false;
            int i = 0;
            while (i < token.Length && LevelDigit(token[i]) < 0) i++;
            if (i == token.Length || (i > 0 && (token[i - 1] is '-' or '－' or '−'))) return false;
            for (; i < token.Length && LevelDigit(token[i]) is var d && d >= 0; i++)
                level = Math.Min(level * 10 + d, 9999);
            return level > 0;
        }

        private static int LevelDigit(char c)
            => c is >= '0' and <= '9' ? c - '0' : c is >= '０' and <= '９' ? c - '０' : -1;

        /// <summary>Shift-JIS로 읽을 때 반각 가타카나가 되는 글자의 비율. 한국어 완성형은 한 음절이 반각 가타카나 두 글자로 바뀐다.</summary>
        internal static double OddRatioAsShiftJis(ReadOnlySpan<byte> bytes)
        {
            int total = 0, odd = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] < 0x80) continue;
                total++;
                if (bytes[i] >= 0xA1 && bytes[i] <= 0xDF) odd++;
                else i++; // 2바이트 글자
            }
            return total == 0 ? 0.0 : (double)odd / total;
        }

        /// <summary>CP949로 읽을 때 확장 완성형(똠·뷁·궠…)이 되는 글자의 비율. Shift-JIS 가나·한자는 대부분 여기에 떨어진다.</summary>
        internal static double OddRatioAsCp949(ReadOnlySpan<byte> bytes)
        {
            int total = 0, odd = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] < 0x80) continue;
                total++;
                if (bytes[i] < 0xA1 || (i + 1 < bytes.Length && bytes[i + 1] < 0xA1)) odd++;
                i++; // CP949의 비ASCII는 모두 2바이트
            }
            return total == 0 ? 0.0 : (double)odd / total;
        }

        private static bool TryDecodeCodePage(ReadOnlySpan<byte> bytes, Lazy<Encoding> lazyEnc, out string result)
        {
            try
            {
                var enc = lazyEnc.Value; // 코드 페이지 공급자를 못 쓰면 여기서 던진다(Lazy가 예외를 캐시)
                if (enc != null)
                {
                    string s = enc.GetString(bytes);
                    if (s.IndexOf(ReplacementChar) < 0)
                    {
                        result = s;
                        return true;
                    }
                }
            }
            catch { }
            result = null;
            return false;
        }

        internal static string[] SplitLines(string text)
        {
            if (string.IsNullOrEmpty(text))
                return Array.Empty<string>();
            return text.Split(LineSeparators, StringSplitOptions.None);
        }
    }
}
