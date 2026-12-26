using System;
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
        // ===== 텍스트 인코딩 자동 판별 =====
        // UTF-8(BOM 유무) → 실패 시 CP949(EUC-KR) → Shift-JIS → Latin1 순으로 시도.
        // 한국어 info.txt·BMS 헤더가 EUC-KR로 저장돼도 제목/아티스트가 깨지지 않게 한다.
        internal static readonly UTF8Encoding Utf8NoBom = new(false, false);
        private static readonly UTF32Encoding Utf32BeNoBom = new(bigEndian: true, byteOrderMark: false);
        private static readonly string[] LineSeparators = { "\r\n", "\n", "\r" };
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
                    bool isUtf32 = read >= 4 &&
                        ((buf[0] == 0xFF && buf[1] == 0xFE && buf[2] == 0x00 && buf[3] == 0x00) ||
                         (buf[0] == 0x00 && buf[1] == 0x00 && buf[2] == 0xFE && buf[3] == 0xFF));
                    bool isUtf16 = !isUtf32 && read >= 2 &&
                        ((buf[0] == 0xFF && buf[1] == 0xFE) || (buf[0] == 0xFE && buf[1] == 0xFF));
                    if (isUtf32)
                    {
                        sliceLen = read & ~3;
                    }
                    else if (isUtf16)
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

        public static string DecodeSmart(ReadOnlySpan<byte> bytes)
        {
            if (bytes.IsEmpty)
                return string.Empty;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes.Slice(3));
            // UTF-32 LE BOM(FF FE 00 00)은 UTF-16 LE BOM(FF FE)과 앞 2바이트가 같으므로 반드시 먼저 검사한다
            if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
                return Encoding.UTF32.GetString(bytes.Slice(4));
            if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
                return Utf32BeNoBom.GetString(bytes.Slice(4));
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes.Slice(2));
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes.Slice(2));

            if (TryDecodeUtf8Strict(bytes, out string utf8)) return utf8;

            if (TryDecodeCodePage(bytes, _cp949, out string s949)) return s949;
            if (TryDecodeCodePage(bytes, _cp932, out string s932)) return s932;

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
