using System.Text;
using Xunit;

namespace PIURiseCustom.Tests
{
    public class TextNormalizerTests
    {
        [Fact]
        public void RunsInTheSameModeAsTheGame() =>
            Assert.Equal("\u1100\u1161", "\u1100\u1161".Normalize(System.Text.NormalizationForm.FormC));

        [Theory]
        [InlineData("\u1112\u1169\u11AF\u1103\u1173 \u1109\u1175\u110C\u1161\u11A8", "홀드 시작")]
        [InlineData("\u110C\u1166\u1106\u1169\u11A8", "제목")]
        [InlineData("か\u3099ハ\u309A", "がパ")]
        [InlineData("Cafe\u0301", "Café")]
        [InlineData("이미 합쳐진 글 abc", "이미 합쳐진 글 abc")]
        [InlineData("", "")]
        public void Compose_JoinsMacStyleText(string text, string expected) =>
            Assert.Equal(expected, TextNormalizer.Compose(text));

        [Theory]
        [InlineData("１．５", "1.5")]
        [InlineData("1,5", "1.5")]
        [InlineData("１，５", "1.5")]
        [InlineData("－３", "-3")]
        [InlineData("\u22123", "-3")]
        [InlineData("1,000.5", "1,000.5")]
        [InlineData("1,2,3", "1,2,3")]
        [InlineData("　30　", "30")]
        public void ToNumberText_ReadsFullWidthAndCommaDecimal(string text, string expected) =>
            Assert.Equal(expected, TextNormalizer.ToNumberText(text));

        [Theory]
        [InlineData("１", true)]
        [InlineData("ｏｆｆ", false)]
        public void Switch_ReadsFullWidth(string text, bool expected)
        {
            Assert.True(Util.TryParseSwitch(text, out bool on));
            Assert.Equal(expected, on);
        }

        [Fact]
        public void DecodeSmart_JoinsMacStyleHangul() =>
            Assert.Equal("제목", Util.DecodeSmart(Encoding.UTF8.GetBytes("\u110C\u1166\u1106\u1169\u11A8")));

        [Theory]
        [InlineData(null, null)]
        [InlineData("\u1100", "\u1100")]
        [InlineData("\u0301", "\u0301")]
        [InlineData("う\u3099ウ\u3099", "ゔヴ")]
        [InlineData("ゝ\u3099", "ゞ")]
        [InlineData("は\u3099は\u309A", "ばぱ")]
        public void Compose_HandlesBoundaryAndKanaVoicedMarks(string input, string expected) =>
            Assert.Equal(expected, TextNormalizer.Compose(input));

        [Theory]
        [InlineData(null, null)]
        [InlineData("", "")]
        [InlineData("ａｂｃ\u3000１２３", "abc 123")]
        [InlineData("plain", "plain")]
        public void ToHalfWidth_ConvertsFullWidthAndPreservesPlain(string input, string expected) =>
            Assert.Equal(expected, TextNormalizer.ToHalfWidth(input));

        [Fact]
        public void ToNumberText_ConvertsFullWidthMinusAndCommaDecimal() =>
            Assert.Equal("-12.5", TextNormalizer.ToNumberText("－１２，５"));
    }
}
