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
    }
}
