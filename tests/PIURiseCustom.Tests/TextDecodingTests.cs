using System;
using System.Text;
using Xunit;

namespace PIURiseCustom.Tests
{
    public class TextDecodingTests
    {
        static TextDecodingTests()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        // 맥에서 USB로 옮긴 곡 폴더: "._chart.bms"가 이름순 맨 앞이라 진짜 차트 대신 골라졌다(v0.8.5).
        [Theory]
        [InlineData(@"C:\hwa\song\._chart.bms", true)]
        [InlineData("._cover.png", true)]
        [InlineData(@"C:\hwa\song\chart._bms.bms", false)]
        [InlineData(@"C:\hwa\._song\chart.bms", false)]
        [InlineData(".chart.bms", false)]
        public void IsMacSidecarFile_MatchesOnlyFileNamePrefix(string path, bool expected) =>
            Assert.Equal(expected, Util.IsMacSidecarFile(path));

        [Fact]
        public void Utf8WithBom_StripsBom()
        {
            byte[] bytes = { 0xEF, 0xBB, 0xBF, (byte)'a', (byte)'b' };
            Assert.Equal("ab", Util.DecodeSmart(bytes));
        }

        [Fact]
        public void Utf8WithoutBom_Korean()
        {
            byte[] bytes = Encoding.UTF8.GetBytes("홀드 시작");
            Assert.Equal("홀드 시작", Util.DecodeSmart(bytes));
        }

        [Fact]
        public void Utf16LeWithBom()
        {
            byte[] body = Encoding.Unicode.GetBytes("제목");
            byte[] bytes = new byte[body.Length + 2];
            bytes[0] = 0xFF; bytes[1] = 0xFE;
            Array.Copy(body, 0, bytes, 2, body.Length);
            Assert.Equal("제목", Util.DecodeSmart(bytes));
        }

        [Fact]
        public void Cp949_FallsBackFromUtf8()
        {
            byte[] bytes = Encoding.GetEncoding(949).GetBytes("한국어 제목");
            Assert.Equal("한국어 제목", Util.DecodeSmart(bytes));
        }

        [Fact]
        public void ShiftJis_FallsBackAfterCp949()
        {
            // 半角カナ(0xB1 등 단독 바이트)는 CP949에서 불완전 2바이트로 U+FFFD가 되어 Shift-JIS로 넘어간다
            const string text = "ｱｲｳ 曲名";
            byte[] bytes = Encoding.GetEncoding(932).GetBytes(text);
            Assert.Equal(text, Util.DecodeSmart(bytes));
        }

        // 전에는 CP949로 "되기만 하면" 골라 Shift-JIS "あ"가 "궇"이 됐다.
        [Theory]
        [InlineData(932, "あ")]
        [InlineData(932, "どりーむもーど")]
        [InlineData(932, "#TITLE 桜の季節")]
        [InlineData(949, "봄날")]
        [InlineData(949, "ㅋㅋㅋ 노래")]
        [InlineData(949, "제목 : 하얀 그리움")]
        public void LegacyText_PicksTheLanguageThatLooksNatural(int codePage, string text)
            => Assert.Equal(text, Util.DecodeSmart(Encoding.GetEncoding(codePage).GetBytes(text)));

        [Theory]
        [InlineData("9", 9)]
        [InlineData("9+", 9)]
        [InlineData("Lv.12", 12)]
        [InlineData("１２", 12)]
        [InlineData("99999999999", 9999)]
        [InlineData("-5", 0)]
        [InlineData("-", 0)]
        [InlineData("0", 0)]
        [InlineData("", 0)]
        [InlineData(null, 0)]
        public void TryReadLevel_ReadsTheFirstNumber(string token, int expected)
        {
            Assert.Equal(expected > 0, Util.TryReadLevel(token, out int level));
            Assert.Equal(expected, level);
        }

        [Theory]
        [InlineData("켬", true)]
        [InlineData("사용", true)]
        [InlineData("활성", true)]
        [InlineData("예", true)]
        [InlineData("开", true)]
        [InlineData("启用", true)]
        [InlineData("有効", true)]
        [InlineData("t", true)]
        [InlineData("끔", false)]
        [InlineData("사용안함", false)]
        [InlineData("사용 안 함", false)]
        [InlineData("미사용", false)]
        [InlineData("아니오", false)]
        [InlineData("关", false)]
        [InlineData("禁用", false)]
        [InlineData("無効", false)]
        [InlineData("f", false)]
        [InlineData("ON", true)]
        [InlineData(" 켜기 ", true)]
        [InlineData("끄기", false)]
        public void TryParseSwitch_AcceptsWordsTheOtherModsAccept(string raw, bool expected)
        {
            Assert.True(Util.TryParseSwitch(raw, out bool on));
            Assert.Equal(expected, on);
        }

        [Theory]
        [InlineData("2")]
        [InlineData("켜 기")]
        [InlineData("")]
        [InlineData(null)]
        public void TryParseSwitch_RejectsUnknownWords(string raw) => Assert.False(Util.TryParseSwitch(raw, out _));

        [Fact]
        public void EmptyInput_IsEmptyString()
        {
            Assert.Equal(string.Empty, Util.DecodeSmart((byte[])null));
            Assert.Equal(string.Empty, Util.DecodeSmart(Array.Empty<byte>()));
        }

        [Fact]
        public void TryDecodeUtf8Strict_RejectsInvalidSequence()
        {
            Assert.False(Util.TryDecodeUtf8Strict(new byte[] { 0xC0, 0xAF }, out _)); // 과잉 표현 '/'
            Assert.True(Util.TryDecodeUtf8Strict(Encoding.UTF8.GetBytes("ok"), out string s));
            Assert.Equal("ok", s);
        }

        [Fact]
        public void SplitLines_HandlesMixedNewlines()
        {
            Assert.Equal(new[] { "a", "b", "c", "" }, Util.SplitLines("a\r\nb\nc\r"));
            Assert.Empty(Util.SplitLines(null));
        }

        [Fact]
        public void ReadFirstLinesSmart_StopsAtLastNewlineInsideByteBudget()
        {
            // 예산(16바이트) 안의 마지막 개행 뒤 조각은 잘린 줄이므로 버린다
            using var f = TempFile.WithText(".txt", "#TITLE A\n#ARTIST BBBBBBBBBBBBBBBB\n#BPM 150\n");
            string[] lines = Util.ReadFirstLinesSmart(f.Path, maxLines: 200, maxBytes: 16);
            Assert.Equal(new[] { "#TITLE A" }, lines);
        }

        [Fact]
        public void ReadFirstLinesSmart_DoesNotSplitUtf8CharacterWithoutNewline()
        {
            // 개행이 없으면 UTF-8 경계에서 자른다: "가"(3바이트) 2개 = 6바이트, 예산 4바이트 → "가" 하나만
            using var f = TempFile.WithText(".txt", "가가가가");
            string[] lines = Util.ReadFirstLinesSmart(f.Path, maxLines: 10, maxBytes: 4);
            Assert.Equal(new[] { "가" }, lines);
        }

        [Fact]
        public void ReadFirstLinesSmart_RespectsMaxLines()
        {
            using var f = TempFile.WithText(".txt", "1\n2\n3\n4\n");
            Assert.Equal(new[] { "1", "2" }, Util.ReadFirstLinesSmart(f.Path, maxLines: 2));
        }

        [Fact]
        public void ReadAllBytesShared_EmptyFile()
        {
            using var f = TempFile.WithBytes(".bin", Array.Empty<byte>());
            Assert.Empty(Util.ReadAllBytesShared(f.Path));
        }

        [Fact]
        public void Utf32LeWithBom()
        {
            byte[] body = Encoding.UTF32.GetBytes("제목");
            byte[] bytes = new byte[body.Length + 4];
            bytes[0] = 0xFF; bytes[1] = 0xFE; bytes[2] = 0x00; bytes[3] = 0x00;
            Array.Copy(body, 0, bytes, 4, body.Length);
            Assert.Equal("제목", Util.DecodeSmart(bytes));
        }

        [Fact]
        public void Utf32BeWithBom()
        {
            var utf32Be = new UTF32Encoding(bigEndian: true, byteOrderMark: false);
            byte[] body = utf32Be.GetBytes("曲名");
            byte[] bytes = new byte[body.Length + 4];
            bytes[0] = 0x00; bytes[1] = 0x00; bytes[2] = 0xFE; bytes[3] = 0xFF;
            Array.Copy(body, 0, bytes, 4, body.Length);
            Assert.Equal("曲名", Util.DecodeSmart(bytes));
        }

        [Fact]
        public void ReadFirstLinesSmart_AlignsUtf32LeToFourByteBoundary()
        {
            // BOM(4) + "가나다"(12) = 16바이트. maxBytes=14로 중간에 잘라도 12바이트(BOM + "가나")로 정렬해 깨지지 않는다.
            byte[] body = Encoding.UTF32.GetBytes("가나다");
            byte[] bytes = new byte[body.Length + 4];
            bytes[0] = 0xFF; bytes[1] = 0xFE; bytes[2] = 0x00; bytes[3] = 0x00;
            Array.Copy(body, 0, bytes, 4, body.Length);
            using var f = TempFile.WithBytes(".txt", bytes);
            string[] lines = Util.ReadFirstLinesSmart(f.Path, maxLines: 10, maxBytes: 14);
            Assert.Equal(new[] { "가나" }, lines);
        }

        // v0.8.3은 이 읽기가 게임 안에서만 예외로 멈춰 설정이 모두 기본값이 됐다. 그때 이 코드는 시험이 닿지 않는 파일에 있었다.
        [Theory]
        [InlineData("AutoPlay=1", "AutoPlay", "1")]
        [InlineData("AutoPlay : 1", "AutoPlay", "1")]
        [InlineData("AutoPlay＝켜짐", "AutoPlay", "켜짐")]
        [InlineData("AutoPlay：on", "AutoPlay", "on")]
        [InlineData("Sudden=30 # 메모", "Sudden", "30")]
        [InlineData("KeyViewerPressedColor=#26BFD9D9 // 색", "KeyViewerPressedColor", "#26BFD9D9")]
        public void ParseKeyValueLines_ReadsKeyAndValue(string line, string key, string value)
        {
            var map = new System.Collections.Generic.Dictionary<string, string>();
            Util.ParseKeyValueLines(new[] { "# 주석", "", "// 주석", "[섹션]", null, line }, map);
            Assert.Equal(value, Assert.Single(map, p => p.Key == key).Value);
        }

        [Fact]
        public void ReadFirstLinesSmart_AlignsUtf32BeToFourByteBoundary()
        {
            var utf32Be = new UTF32Encoding(bigEndian: true, byteOrderMark: false);
            byte[] body = utf32Be.GetBytes("가나다");
            byte[] bytes = new byte[body.Length + 4];
            bytes[0] = 0x00; bytes[1] = 0x00; bytes[2] = 0xFE; bytes[3] = 0xFF;
            Array.Copy(body, 0, bytes, 4, body.Length);
            using var f = TempFile.WithBytes(".txt", bytes);
            string[] lines = Util.ReadFirstLinesSmart(f.Path, maxLines: 10, maxBytes: 14);
            Assert.Equal(new[] { "가나" }, lines);
        }

        [Fact]
        public void WriteAllTextAtomic_CreatesAndOverwritesWithoutLeavingTempFiles()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "piurise-atomic-" + Guid.NewGuid().ToString("N"));
            string target = System.IO.Path.Combine(dir, "config.txt");
            try
            {
                Util.WriteAllTextAtomic(target, "OfflineMode=1\n", Util.Utf8NoBom);
                Assert.Equal("OfflineMode=1\n", System.IO.File.ReadAllText(target, Encoding.UTF8));

                Util.WriteAllTextAtomic(target, "OfflineMode=0\nAutoPlay=1\n", Util.Utf8NoBom);
                Assert.Equal("OfflineMode=0\nAutoPlay=1\n", System.IO.File.ReadAllText(target, Encoding.UTF8));
                Assert.Single(System.IO.Directory.GetFiles(dir));
            }
            finally
            {
                try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, recursive: true); } catch { }
            }
        }

        [Fact]
        public void WriteAllTextAtomic_AndReadAllBytesShared_ThrowOnEmptyPath()
        {
            Assert.Throws<ArgumentException>(() => Util.WriteAllTextAtomic("", "x"));
            Assert.Throws<ArgumentException>(() => Util.WriteAllTextAtomic(null, "x"));
            Assert.Throws<ArgumentException>(() => Util.ReadAllBytesShared(""));
            Assert.Throws<ArgumentException>(() => Util.ReadAllBytesShared(null));
        }

        [Theory]
        [InlineData(new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x41 }, true, true, false)]
        [InlineData(new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x41 }, true, true, false)]
        [InlineData(new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, true, false, true)]
        [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x41 }, true, false, true)]
        [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, false, false, false)]
        [InlineData(new byte[] { 0x41, 0x42, 0x43 }, false, false, false)]
        [InlineData(new byte[] { 0xFF }, false, false, false)]
        [InlineData(new byte[0], false, false, false)]
        public void MultiByteBomHelpers_ClassifyWithoutOverlap(byte[] bytes, bool multi, bool utf32, bool utf16)
        {
            Assert.Equal(multi, Util.IsMultiByteBom(bytes));
            Assert.Equal(utf32, Util.IsUtf32Bom(bytes));
            Assert.Equal(utf16, Util.IsUtf16Bom(bytes));
        }

        [Theory]
        [InlineData("", false)]
        [InlineData(null, false)]
        [InlineData(@"H:\hwa\._MyAlbum", true)]
        [InlineData(@"H:\hwa\MyAlbum", false)]
        public void IsMacSidecarFile_HandlesEmptyNullAndDirectories(string path, bool expected)
            => Assert.Equal(expected, Util.IsMacSidecarFile(path));

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReadFirstLinesSmart_AlignsUtf16ToTwoByteBoundary(bool bigEndian)
        {
            Encoding enc = bigEndian ? Encoding.BigEndianUnicode : Encoding.Unicode;
            byte[] bom = bigEndian ? new byte[] { 0xFE, 0xFF } : new byte[] { 0xFF, 0xFE };
            byte[] body = enc.GetBytes("가나다");
            byte[] bytes = new byte[bom.Length + body.Length];
            Array.Copy(bom, 0, bytes, 0, bom.Length);
            Array.Copy(body, 0, bytes, bom.Length, body.Length);
            using var f = TempFile.WithBytes(".txt", bytes);
            // BOM(2) + "가나"(4) + half of "다"(1) = 7바이트 → 6바이트(BOM + "가나")로 정렬
            Assert.Equal(new[] { "가나" }, Util.ReadFirstLinesSmart(f.Path, maxLines: 10, maxBytes: 7));
        }

        [Fact]
        public void ReadFirstLinesSmart_ReturnsEmptyForNonPositiveLimitsOrEmptyPath()
        {
            using var f = TempFile.WithText(".txt", "hello\n");
            Assert.Empty(Util.ReadFirstLinesSmart(f.Path, maxLines: 0));
            Assert.Empty(Util.ReadFirstLinesSmart(f.Path, maxBytes: 0));
            Assert.Empty(Util.ReadFirstLinesSmart(""));
            Assert.Empty(Util.ReadFirstLinesSmart(null));
        }

        [Fact]
        public void ParseKeyValueLines_DuplicateKeyUsesLastValue_AndPreservesHexColor()
        {
            var map = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Util.ParseKeyValueLines(new[]
            {
                "KeyViewerPressedColor=#112233",
                "KeyViewerPressedColor=#AABBCCDD # override",
            }, map);
            Assert.Equal("#AABBCCDD", map["KeyViewerPressedColor"]);
        }

        [Theory]
        [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, true)]
        [InlineData(new byte[] { 0xEF, 0xBB, 0xBF }, true)]
        [InlineData(new byte[] { 0xEF, 0xBB }, false)]
        [InlineData(new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, false)]
        [InlineData(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }, false)]
        [InlineData(new byte[0], false)]
        public void IsUtf8Bom_ClassifiesStrictly(byte[] bytes, bool expected)
            => Assert.Equal(expected, Util.IsUtf8Bom(bytes));

        [Fact]
        public void ReadFirstLinesSmart_HandlesStandaloneCrNewlines()
        {
            using var f = TempFile.WithText(".txt", "#TITLE A\r#ARTIST BBBBBBBBBBBBBBBB\r#BPM 150\r");
            string[] lines = Util.ReadFirstLinesSmart(f.Path, maxLines: 200, maxBytes: 16);
            Assert.Equal(new[] { "#TITLE A" }, lines);
        }

        [Fact]
        public void ReadAllBytesShared_ReadsFileOpenedWithReadWriteShare()
        {
            using var f = TempFile.WithBytes(".txt", Encoding.UTF8.GetBytes("shared-ok"));
            using var lockStream = new System.IO.FileStream(
                f.Path,
                System.IO.FileMode.Open,
                System.IO.FileAccess.ReadWrite,
                System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
            Assert.Equal("shared-ok", Encoding.UTF8.GetString(Util.ReadAllBytesShared(f.Path)));
        }

        [Theory]
        [InlineData(@"H:\hwa\a%41b\video 1.mp4", "file:///H:/hwa/a%2541b/video%201.mp4")]
        [InlineData(@"\\srv\share\a b.mp4", "file://srv/share/a%20b.mp4")]
        [InlineData("/songs/my chart/bg.mp4", "file:///songs/my%20chart/bg.mp4")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void ToFileUri_HandlesWindowsUncLinuxAndPercentPaths(string input, string expected)
            => Assert.Equal(expected, Util.ToFileUri(input));

        [Theory]
        [InlineData("#TITLE\u3000테스트 곡", "#TITLE 테스트 곡")]
        [InlineData("#BPM\u00A0150", "#BPM 150")]
        [InlineData("#ARTIST\t작곡가", "#ARTIST 작곡가")]
        [InlineData("#TITLE 일반 공백", "#TITLE 일반 공백")]
        [InlineData("", "")]
        public void NormalizeHeaderBlanks_ReplacesTabFullWidthAndNbsp(string input, string expected)
        {
            string normalized = Util.NormalizeHeaderBlanks(input);
            Assert.Equal(expected, normalized);
            Assert.Equal(expected, Util.NormalizeHeaderBlanks(input.AsSpan()).ToString());
            if (input == expected)
                Assert.Same(input, normalized);
        }

        [Theory]
        [InlineData("Lv.9", true, 9)]
        [InlineData("12+", true, 12)]
        [InlineData("９", true, 9)]
        [InlineData("-5", false, 0)]
        [InlineData("0", false, 0)]
        [InlineData("", false, 0)]
        [InlineData(null, false, 0)]
        public void TryReadLevel_HandlesPrefixSuffixFullWidthAndInvalid(string token, bool ok, int expected)
        {
            Assert.Equal(ok, Util.TryReadLevel(token, out int level));
            Assert.Equal(expected, level);
        }

        [Theory]
        [InlineData("켜짐", true, true)]
        [InlineData("启用", true, true)]
        [InlineData("オフ", true, false)]
        [InlineData("사용 안 함", true, false)]
        [InlineData("maybe", false, false)]
        public void TryParseSwitch_HandlesMultilingualAndInvalidWords(string word, bool ok, bool expectedOn)
        {
            Assert.Equal(ok, Util.TryParseSwitch(word, out bool on));
            if (ok) Assert.Equal(expectedOn, on);
        }

        [Fact]
        public void DecodeSmart_ComposesMacNfdKoreanFromUtf8()
        {
            // NFD "봄" = ㅂ(1107) + ㅗ(1169) + ㅁ(11B7)
            byte[] utf8Nfd = Encoding.UTF8.GetBytes("\u1107\u1169\u11B7");
            Assert.Equal("봄", Util.DecodeSmart(utf8Nfd));
        }

        [Fact]
        public void NormalizeHeaderBlanks_LongLineUsesPooledBufferAndReplacesAllKinds()
        {
            string title = new string('A', 300);
            string input = $"#TITLE\t\u3000{title}\u00A0\tend";
            string expected = $"#TITLE  {title}  end";
            Assert.Equal(expected, Util.NormalizeHeaderBlanks(input));
            Assert.Equal(expected, Util.NormalizeHeaderBlanks(input.AsSpan()).ToString());
        }

        [Fact]
        public void NormalizeHeaderBlanks_NullReturnsNull()
        {
            Assert.Null(Util.NormalizeHeaderBlanks((string)null));
        }
    }
}
