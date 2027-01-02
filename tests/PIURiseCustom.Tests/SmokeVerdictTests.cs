using Xunit;

namespace PIURiseCustom.Tests
{
    /// <summary>무인 점검(SmokeTest)의 합격·불합격 판정. 깨진 단계를 합격으로 넘기지 않는지 본다.</summary>
    public class SmokeVerdictTests
    {
        private static SmokeSample Good() => new SmokeSample
        {
            Round = 1, ChartInjected = true, NoteCount = 120, BgmInjected = true,
            BgmBefore = 12.0, BgmAfter = 13.1, BgaExpected = true, BgaUrlOk = true, BgaPlaying = true, Perfect = 30, Great = 2, Good = 1
        };

        [Fact]
        public void EverythingRunning_HasNoProblems() => Assert.Empty(SmokeVerdict.Problems(Good()));

        [Fact]
        public void SongWithoutBga_IsNotAProblem()
        {
            var s = Good();
            s.BgaExpected = s.BgaUrlOk = s.BgaPlaying = false;
            Assert.Empty(SmokeVerdict.Problems(s));
        }

        [Fact]
        public void ReadsMissing_AreReportedNotIgnored()
        {
            Assert.Single(SmokeVerdict.Problems(null));
            // 아무것도 재지 못한 기본값은 항목마다 이유가 남아야 한다
            Assert.Equal(4, SmokeVerdict.Problems(new SmokeSample()).Count);
        }

        [Theory]
        [InlineData(12.0, 12.2)]  // 멈춘 음악
        [InlineData(-1.0, 5.0)]   // 처음 위치를 못 읽음
        [InlineData(30.0, 0.5)]   // 되감긴 음악
        [InlineData(double.NaN, 5.0)]
        public void MusicThatDoesNotAdvance_Fails(double before, double after)
        {
            var s = Good();
            s.BgmBefore = before; s.BgmAfter = after;
            Assert.Contains("음악이 흐르지 않음", SmokeVerdict.Problems(s));
        }

        [Fact]
        public void WrongOrStoppedBga_IsReportedOnce()
        {
            var s = Good();
            s.BgaUrlOk = s.BgaPlaying = false;
            Assert.Equal(new[] { "BGA가 곡 폴더 영상이 아님" }, SmokeVerdict.Problems(s));
            s.BgaUrlOk = true;
            Assert.Equal(new[] { "BGA가 멈춰 있음" }, SmokeVerdict.Problems(s));
        }

        [Fact]
        public void AutoPlayThatMisses_Fails()
        {
            var s = Good();
            s.Miss = 2; s.Bad = 1;
            Assert.Equal(new[] { "자동 연주인데 BAD/MISS 3개" }, SmokeVerdict.Problems(s));
        }

        [Fact]
        public void Hitches_AreDescribedButDoNotDecideTheVerdict()
        {
            var s = Good();
            Assert.DoesNotContain("프레임", SmokeVerdict.Describe(s));
            s.Longest = new FrameHitch(183.4, 1.26);
            Assert.Empty(SmokeVerdict.Problems(s));
            Assert.EndsWith("가장 긴 프레임 183ms(음악 1.3초)", SmokeVerdict.Describe(s));

            s.Bad = 1;
            s.FirstMiss = new FrameHitch(16.7, 4.0);
            Assert.Equal(new[] { "자동 연주인데 BAD/MISS 1개" }, SmokeVerdict.Problems(s));
            Assert.EndsWith("첫 BAD/MISS 때 프레임 17ms(음악 4.0초)", SmokeVerdict.Describe(s));
        }

        [Fact]
        public void NoJudgementAtAll_Fails()
        {
            var s = Good();
            s.Perfect = s.Great = s.Good = 0;
            Assert.Equal(new[] { "판정이 한 번도 나지 않음" }, SmokeVerdict.Problems(s));
        }

        [Fact]
        public void Describe_UsesDotDecimalsRegardlessOfCulture()
        {
            var old = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                // 게임과 같은 Invariant 모드에는 de-DE가 없으므로 쉼표 소수점 문화권을 만들어 쓴다.
                var comma = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                System.Globalization.CultureInfo.CurrentCulture = comma;
                Assert.Contains("12.0→13.1초", SmokeVerdict.Describe(Good()));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = old; }
        }

        [Fact]
        public void MissingChartBgmOrEmptyNotes_AreEachReported()
        {
            var s = Good();
            s.ChartInjected = false;
            Assert.Contains("채보 주입 안 됨", SmokeVerdict.Problems(s));

            s = Good();
            s.NoteCount = 0;
            Assert.Contains("채보에 노트가 없음", SmokeVerdict.Problems(s));

            s = Good();
            s.BgmInjected = false;
            Assert.Contains("커스텀 음원 주입 안 됨", SmokeVerdict.Problems(s));
        }
    }
}
