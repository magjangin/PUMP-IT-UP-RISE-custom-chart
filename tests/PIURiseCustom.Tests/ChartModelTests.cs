using System;
using System.IO;
using System.Linq;
using Xunit;

namespace PIURiseCustom.Tests
{
    public class UcsParserTests
    {
        [Fact]
        public void MultiBlock_InheritsTimingAndAppliesOffsetToFirstBlockOnly()
        {
            const string ucs =
                ":Format=1\n:Mode=Single\n:BPM=120\n:Delay=0\n:Beat=4\n:Split=2\n" +
                "X....\n.....\n" +
                ":BPM=180\n:Split=4\n" +
                "....X\n";
            using var f = TempFile.WithText(".ucs", ucs);
            ParsedChart chart = ChartModel.Parse(f.Path, 5f);

            Assert.Equal(5, chart.LaneCount);
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(120f, chart.Blocks[0].Bpm);
            Assert.Equal(5f, chart.Blocks[0].DelayMs);
            Assert.Equal(2, chart.Blocks[0].Split);
            Assert.Equal(new[] { "X....", "....." }, chart.Blocks[0].Rows);
            Assert.Equal(180f, chart.Blocks[1].Bpm);
            Assert.Equal(0f, chart.Blocks[1].DelayMs);
            Assert.Equal(4, chart.Blocks[1].Beat); // 이전 블록에서 이어받음
            Assert.Equal(4, chart.Blocks[1].Split);
            Assert.Equal(3, chart.TotalRows);
            Assert.DoesNotContain(chart.Logs, l => l.Warn);
        }

        [Fact]
        public void DoubleMode_Uses10Lanes()
        {
            using var f = TempFile.WithText(".ucs", ":Mode=Double\n:BPM=150\nX........X\n");
            Assert.Equal(10, ChartModel.Parse(f.Path, 0f).LaneCount);
        }

        [Fact]
        public void BadTimingHeaderAndRowWidth_AreReported()
        {
            using var f = TempFile.WithText(".ucs", ":BPM=abc\nX...\n");
            ParsedChart chart = ChartModel.Parse(f.Path, 0f);
            Assert.Equal(120f, chart.Blocks[0].Bpm); // 기본값 유지
            var warns = chart.Logs.Where(l => l.Warn).Select(l => l.Text).ToList();
            Assert.Contains(warns, w => w.Contains("타이밍 헤더 1개"));
            Assert.Contains(warns, w => w.Contains("길이가 다른 행 1개"));
        }

        [Fact]
        public void TimingValues_AreClamped()
        {
            using var f = TempFile.WithText(".ucs", ":BPM=5000\n:Split=999\n:Beat=0\nX....\n");
            var blk = ChartModel.Parse(f.Path, 0f).Blocks[0];
            Assert.Equal(999f, blk.Bpm);
            Assert.Equal(128, blk.Split);
            Assert.Equal(1, blk.Beat);
        }

        [Fact]
        public void NoBlocks_Throws()
        {
            using var f = TempFile.WithText(".ucs", ":Format=1\n:Mode=Single\n");
            Assert.Throws<InvalidDataException>(() => ChartModel.Parse(f.Path, 0f));
        }

        [Fact]
        public void UnsupportedExtension_Throws()
        {
            using var f = TempFile.WithText(".sm", "x");
            Assert.Throws<NotSupportedException>(() => ChartModel.Parse(f.Path, 0f));
        }

        [Fact]
        public void CreateEmpty_ClampsAndFillsRows()
        {
            ParsedChart chart = ChartModel.CreateEmpty(7, float.NaN, 300f);
            Assert.Equal(5, chart.LaneCount); // 10이 아니면 5레인
            Assert.Single(chart.Blocks);
            Assert.Equal(120f, chart.Blocks[0].Bpm);
            Assert.Equal(1200, chart.TotalRows); // 300초 × 120BPM/60 × Split 2
            Assert.All(chart.Blocks[0].Rows, r => Assert.Equal(".....", r));
        }
    }

    public class BmsParserTests
    {
        private static ParsedChart ParseBms(string text, float offset = 0f)
        {
            using var f = TempFile.WithText(".bms", text);
            return ChartModel.Parse(f.Path, offset);
        }

        private static string[] AllRows(ParsedChart chart) => chart.Blocks.SelectMany(b => b.Rows).ToArray();

        [Fact]
        public void QuarterNotes_PickSplit4_AndMapChannel11ToLane1()
        {
            var chart = ParseBms("#BPM 150\n#WAV01 kick.wav\n#00011:01010101\n");
            Assert.Single(chart.Blocks);
            var blk = chart.Blocks[0];
            Assert.Equal(150f, blk.Bpm);
            Assert.Equal(4, blk.Split);
            string[] rows = AllRows(chart);
            Assert.Equal(32, rows.Length); // 1마디(4박) × 4 + 여유 4박 × 4
            foreach (int r in new[] { 0, 4, 8, 12 })
                Assert.Equal(".X...", rows[r]);
            Assert.Equal(4, rows.Count(r => r != "....."));
        }

        [Fact]
        public void LaneMapping_16_11_12_13_14()
        {
            var rows = AllRows(ParseBms("#BPM 120\n#00016:01\n#00011:01\n#00012:01\n#00013:01\n#00014:01\n"));
            Assert.Equal("XXXXX", rows[0]);
        }

        [Fact]
        public void Triplets_PickSplit12()
        {
            var chart = ParseBms("#BPM 120\n#00012:010101\n");
            Assert.Equal(12, chart.Blocks[0].Split);
        }

        [Fact]
        public void HoldByWavName_PlacesHeadBodyTail()
        {
            var rows = AllRows(ParseBms("#BPM 120\n#WAV01 hold start.wav\n#WAV02 hold_end.wav\n#00013:01000200\n"));
            Assert.Equal("...M.", rows[0]);
            for (int r = 1; r < 8; r++)
                Assert.Equal("...H.", rows[r]);
            Assert.Equal("...W.", rows[8]);
        }

        [Fact]
        public void HoldByWavName_ThreeDigitKeysAndHeaderAfterData()
        {
            // 헤더가 데이터 뒤에 와도(v0.3.13) 3자리 #WAV 토큰 길이·홀드 이름을 먼저 읽는다
            var rows = AllRows(ParseBms("#00014:001000002000\n#BPM 120\n#WAV001 홀드 시작.wav\n#WAV002 홀드 끝.wav\n"));
            Assert.Equal("....M", rows[0]);
            Assert.Equal("....W", rows[8]);
        }

        [Fact]
        public void OrphanHoldStart_BecomesTapWithWarning()
        {
            var chart = ParseBms("#BPM 120\n#WAV01 holdstart.wav\n#00011:01\n");
            Assert.Equal(".X...", AllRows(chart)[0]);
            Assert.Contains(chart.Logs, l => l.Warn && l.Text.Contains("롱노트 시작 1개"));
        }

        [Fact]
        public void RedundantBpmChange_StaysSingleBlock()
        {
            // #00003:96 = 150 = 기본 BPM과 같으므로 변속이 아니다
            var chart = ParseBms("#BPM 150\n#00003:96\n#00011:01\n");
            Assert.Single(chart.Blocks);
        }

        [Fact]
        public void HexBpmChange_SplitsBlocks()
        {
            var chart = ParseBms("#BPM 150\n#00011:01\n#00203:C8\n");
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(150f, chart.Blocks[0].Bpm);
            Assert.Equal(32, chart.Blocks[0].Rows.Count); // 2마디 × 4박 × Split 4
            Assert.Equal(200f, chart.Blocks[1].Bpm);
            Assert.Equal(32, chart.Blocks[1].Rows.Count);
        }

        [Fact]
        public void ExtendedBpm_Channel08()
        {
            var chart = ParseBms("#BPM 120\n#BPM01 180.5\n#00011:01\n#00108:01\n");
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(180.5f, chart.Blocks[1].Bpm);
        }

        [Fact]
        public void Stop_AddsDelayToNextRowBlock()
        {
            // STOP 192 = 4/4 한 마디 = 240000/150 ms = 1600ms, 마디 1 시작(박 4 → 행 16) 다음 행부터 지연
            var chart = ParseBms("#BPM 150\n#STOP01 192\n#00011:01\n#00109:01\n", offset: 10f);
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(10f, chart.Blocks[0].DelayMs);
            Assert.Equal(17, chart.Blocks[0].Rows.Count);
            Assert.Equal(1600f, chart.Blocks[1].DelayMs, 3);
            Assert.Equal(150f, chart.Blocks[1].Bpm);
        }

        [Fact]
        public void UndefinedStop_AndP2Channel_AreReported()
        {
            var chart = ParseBms("#BPM 150\n#00011:01\n#00109:05\n#00121:01\n");
            Assert.Single(chart.Blocks);
            var warn = Assert.Single(chart.Logs, l => l.Warn).Text;
            Assert.Contains("STOP", warn);
            Assert.Contains("2P", warn);
        }

        [Fact]
        public void MeasureLength_Channel02_ShiftsLaterMeasures()
        {
            // 마디 0 길이 0.5(2박) → 마디 1 첫 노트는 박 2 = 행 8
            var rows = AllRows(ParseBms("#BPM 120\n#00002:0.5\n#00011:01\n#00111:01\n"));
            Assert.Equal(".X...", rows[0]);
            Assert.Equal(".X...", rows[8]);
            Assert.Equal(".....", rows[16]);
        }

        [Fact]
        public void NoNotes_ReturnsEmptyChartAtBaseBpm()
        {
            var chart = ParseBms("#BPM 140\n#TITLE empty\n");
            Assert.Single(chart.Blocks);
            Assert.Equal(140f, chart.Blocks[0].Bpm);
            Assert.All(chart.Blocks[0].Rows, r => Assert.Equal(".....", r));
        }

        [Fact]
        public void MixedThreeDigitExtBpmAndHexBpm_UseRespectiveTokenLengths()
        {
            // #WAV/#BPM/#STOP이 3자리여도 채널 03(16진 BPM)은 항상 2자리 토큰으로 해석되어야 한다
            var chart = ParseBms("#BPM 120\n#WAV001 a.wav\n#BPM001 180\n#STOP001 96\n#00011:001\n#00103:96\n#00208:001\n#00309:001\n");
            Assert.Equal(4, chart.Blocks.Count);
            Assert.Equal(120f, chart.Blocks[0].Bpm);
            Assert.Equal(150f, chart.Blocks[1].Bpm); // 0x96 = 150
            Assert.Equal(180f, chart.Blocks[2].Bpm);
            Assert.Equal(180f, chart.Blocks[3].Bpm);
            Assert.True(chart.Blocks[3].DelayMs > 0f);
        }

        [Fact]
        public void TabSeparatedHeaders_AreAccepted()
        {
            var rows = AllRows(ParseBms("#BPM\t120\n#WAV01\tholdstart.wav\n#WAV02\tholdend.wav\n#00011:0102\n"));
            Assert.Equal(".M...", rows[0]);
            Assert.Equal(".W...", rows[8]);
        }

        [Fact]
        public void HoldWavRedefinition_UsesLastDefinition()
        {
            // #WAV01을 홀드 시작으로 정의했다가 일반 키음으로 재정의하면 단타로 배치되어야 한다
            var rows = AllRows(ParseBms("#BPM 120\n#WAV01 holdstart.wav\n#WAV01 kick.wav\n#00011:01\n"));
            Assert.Equal(".X...", rows[0]);
        }
    }
}
