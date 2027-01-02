using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace PIURiseCustom.Tests
{
    /// <summary>BMS 갈래(#RANDOM/#IF·#SWITCH)는 늘 같은 하나만 읽는다. 예전에는 모든 갈래의 노트가 겹쳐 들어갔다(v0.8.7).</summary>
    public class BmsBranchTests
    {
        [Fact]
        public void OnlyOneBranchIsRead_AndLogged()
        {
            using var f = TempFile.WithText(".bms", string.Join("\n",
                "#BPM 120",
                "#WAV01 note.wav",
                "#RANDOM 2",
                "#IF 1",
                "#00111:01",
                "#ENDIF",
                "#IF 2",
                "#00112:01",
                "#ENDIF",
                "#ENDRANDOM",
                "#SWITCH 2",
                "#CASE 2",
                "#00112:01",
                "#SKIP",
                "#CASE 1",
                "#00213:01",
                "#SKIP",
                "#DEF",
                "#00112:01",
                "#ENDSW"));
            using var plain = TempFile.WithText(".bms", "#BPM 120\n#WAV01 note.wav\n#00111:01\n#00213:01\n");
            ParsedChart chart = ChartModel.Parse(f.Path, 0f), expected = ChartModel.Parse(plain.Path, 0f);

            Assert.Equal(2, chart.NoteCount);
            Assert.Equal(expected.Blocks.SelectMany(b => b.Rows), chart.Blocks.SelectMany(b => b.Rows));
            Assert.Contains(chart.Logs, l => l.Warn && l.Text.Contains("#RANDOM/#IF"));
            Assert.DoesNotContain(expected.Logs, l => l.Text.Contains("#RANDOM/#IF"));
        }
    }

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
        public void NoteCount_CountsTapsAndLongHeadsInsideLanes()
        {
            // M=롱노트 머리, H=몸통, W=꼬리 — 롱노트 하나는 1개로 센다
            using var f = TempFile.WithText(".ucs", ":Mode=Single\n:BPM=120\nX...X\nM....\nH....\nW...X\n");
            Assert.Equal(4, ChartModel.Parse(f.Path, 0f).NoteCount);
            using var empty = TempFile.WithText(".ucs", ":Mode=Single\n:BPM=120\n.....\n.....\n");
            Assert.Equal(0, ChartModel.Parse(empty.Path, 0f).NoteCount);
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

        [Theory]
        [InlineData('\u3000')]
        [InlineData('\u00A0')]
        [InlineData('\t')]
        public void HeaderBlanks_OtherThanSpace_AreRead(char blank)
        {
            var chart = ParseBms($"#BPM{blank}160\n#WAV01{blank}kick.wav\n#00011:01010101\n");
            Assert.Equal(160f, chart.Blocks[0].Bpm);
            Assert.Equal(4, AllRows(chart).Count(r => r != "....."));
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
        public void HoldByWavName_ReadsStargazerNames()
        {
            // STARGAZER 차트의 표기(hold 시작 / hold 끝)
            var rows = AllRows(ParseBms("#BPM 120\n#WAV001 hold 시작.wav\n#WAV002 hold 끝.wav\n#00013:001000002000\n"));
            Assert.Equal("...M.", rows[0]);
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

        /// <summary>마디 0의 at/768 자리에 놓인 변속 한 줄</summary>
        private static string BpmLineAt768(int at)
        {
            var cells = new string[768];
            Array.Fill(cells, "00");
            cells[at] = "01";
            return "#00008:" + string.Concat(cells) + "\n";
        }

        [Theory]
        [InlineData(120, 240)] // 빨라짐
        [InlineData(240, 120)] // 느려짐
        public void BpmChangeOffTheRowGrid_DoesNotShiftLaterNotes(double from, double to)
        {
            // 385/768마디 = 박 2.0052: 어떤 분할의 행에도 맞지 않는다. 예전엔 행으로 반올림한 만큼 뒤 노트가 모두 밀렸다
            var chart = ParseBms($"#BPM {from}\n#BPM01 {to}\n#00011:01\n#00211:01\n" + BpmLineAt768(385));
            Assert.Equal(2, chart.Blocks.Count);
            Assert.True(chart.Blocks[1].DelayMs > 0f); // 음수 지연(블록 겹침)이 생기지 않는 쪽 행을 고른다

            double ms = 0, noteMs = -1;
            foreach (var b in chart.Blocks)
            {
                ms += b.DelayMs;
                double row = 60000.0 / b.Bpm / b.Split;
                int hit = b.Rows.FindLastIndex(r => r != ".....");
                if (hit >= 0) noteMs = ms + hit * row;
                ms += b.Rows.Count * row;
            }
            double changeBeat = 4 * 385 / 768.0;
            Assert.Equal(changeBeat * 60000 / from + (8 - changeBeat) * 60000 / to, noteMs, 2);
        }

        [Fact]
        public void BpmChangeOnTheRowGrid_AddsNoDelay()
        {
            var chart = ParseBms("#BPM 120\n#BPM01 174.3\n#00011:01\n#00108:000001\n#00311:01\n");
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(0f, chart.Blocks[1].DelayMs);
        }

        /// <summary>블록을 게임과 같은 방식(지연 + 행 × 행 길이)으로 읽은 노트 시각(ms)</summary>
        private static List<double> HitTimes(ParsedChart chart, int lane)
        {
            var times = new List<double>();
            double ms = 0;
            foreach (var b in chart.Blocks)
            {
                ms += b.DelayMs;
                Assert.InRange(b.Split, 1, 128);
                double row = 60000.0 / b.Bpm / b.Split;
                for (int r = 0; r < b.Rows.Count; r++)
                    if (b.Rows[r][lane] is 'X' or 'M' or 'W') times.Add(ms + r * row);
                ms += b.Rows.Count * row;
            }
            return times;
        }

        private static void AssertTimes(IEnumerable<double> expected, List<double> actual)
        {
            var want = expected.ToArray();
            Assert.Equal(want.Length, actual.Count);
            for (int i = 0; i < want.Length; i++)
                Assert.InRange(actual[i] - want[i], -0.1, 0.1);
        }

        private static string Repeat(string token, int count) => string.Concat(Enumerable.Repeat(token, count));

        [Fact]
        public void MixedTuplets_KeepExactTimes_WithPerSegmentSplit()
        {
            // 5연음 마디 뒤에 7연음 마디: 한 분할(최대 96)로는 둘 다 맞출 수 없어 예전엔 48행으로 반올림했다
            var chart = ParseBms("#BPM 120\n#00011:" + Repeat("01", 20) + "\n#00111:" + Repeat("01", 28) + "\n");
            AssertTimes(Enumerable.Range(0, 20).Select(i => i * 100.0).Concat(Enumerable.Range(0, 28).Select(i => 2000 + i * 500.0 / 7)), HitTimes(chart, 1));
            Assert.Equal(new[] { 5, 7 }, chart.Blocks.Select(b => b.Split).Where(s => s != 4).ToArray());
        }

        [Fact]
        public void OddMeasureLength_DoesNotMergeOrShiftNotes()
        {
            // 15/16 마디를 32칸으로 나누면 한 칸이 15/128박이라 예전엔 반올림으로 노트가 겹치거나 밀렸다
            var chart = ParseBms("#BPM 120\n#00002:0.9375\n#00011:" + Repeat("01", 32) + "\n#00111:0101\n");
            AssertTimes(Enumerable.Range(0, 32).Select(i => i * 1875.0 / 32).Concat(new[] { 1875.0, 2875.0 }), HitTimes(chart, 1));
        }

        [Fact]
        public void NoteRightAfterStop_WaitsForTheStop_EvenOffTheGrid()
        {
            // 정지는 마디의 1/7 자리, 노트는 그 자리와 바로 뒤(1/5 자리). 예전엔 행 반올림 때문에 정지가 앞뒤로 옮겨 다녔다
            var chart = ParseBms("#BPM 120\n#STOP01 96\n#00009:00010000000000\n#00011:00010000000000\n#00012:0001000000\n#00111:01\n");
            AssertTimes(new[] { 2000.0 / 7, 3000.0 }, HitTimes(chart, 1)); // 정지 자리의 노트는 멈추기 전에
            AssertTimes(new[] { 1400.0 }, HitTimes(chart, 2));
            Assert.All(chart.Blocks, b => Assert.True(b.DelayMs >= 0f)); // 블록이 겹치지 않는다
        }

        [Fact]
        public void SegmentSplit_IgnoresFloatNoise_WhenTheSmallestFittingSplitOverflows()
        {
            // 변속이 1/192박 자리에 있고 노트는 거기서 2·2.5·2.75·3박 뒤. 4분할은 마지막 행이 마디를 넘어 못 쓰는데,
            // 예전엔 소수점 잡음에 비교가 끊겨 2.5박을 못 놓는 15분할을 골라 노트가 10ms 일찍 나왔다(v0.4.11)
            string At(int slot) => Repeat("00", slot) + "01" + Repeat("00", 767 - slot);
            var chart = ParseBms("#BPM 100\n#BPM01 200\n#00011:01\n#00108:" + At(179) + "\n#00111:" + At(179 + 384) + "\n#00112:" + At(179 + 480) + "\n#00113:" + At(179 + 528) + "\n#00114:" + At(179 + 576) + "\n");
            double change = (4 + 179 / 192.0) * 600.0;
            AssertTimes(new[] { 0.0, change + 600 }, HitTimes(chart, 1));
            AssertTimes(new[] { change + 750 }, HitTimes(chart, 2));
            AssertTimes(new[] { change + 825 }, HitTimes(chart, 3));
            AssertTimes(new[] { change + 900 }, HitTimes(chart, 4));
        }

        [Fact]
        public void HoldAcrossSegments_FillsEveryRowBetweenHeadAndTail()
        {
            var chart = ParseBms("#BPM 120\n#WAV01 hold start.wav\n#WAV02 hold end.wav\n#WAV03 kick.wav\n#00011:" + Repeat("00", 19) + "01\n#00012:" + Repeat("03", 20) + "\n#00111:0002000000000000000000000000\n#00113:" + Repeat("03", 28) + "\n");
            string lane = string.Concat(AllRows(chart).Select(r => r[1])).Trim('.');
            Assert.Matches("^MH*W$", lane);
            AssertTimes(new[] { 1900.0, 2000 + 2000.0 / 14 }, HitTimes(chart, 1));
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

        [Theory]
        [InlineData(@"H:\hwa\a%41b\bga.mp4", "file:///H:/hwa/a%2541b/bga.mp4")]
        [InlineData(@"H:\hwa\곡 #1\100%?.mp4", "file:///H:/hwa/%EA%B3%A1%20%231/100%25%3F.mp4")]
        [InlineData(@"H:\hwa\a+b c%20#한글\bga.mp4", "file:///H:/hwa/a%2Bb%20c%2520%23%ED%95%9C%EA%B8%80/bga.mp4")]
        [InlineData(@"\\server\share\a%41b\bga.mp4", "file://server/share/a%2541b/bga.mp4")]
        [InlineData("", "")]
        public void ToFileUri_KeepsPercentSequencesInPath(string path, string expected)
            => Assert.Equal(expected, Util.ToFileUri(path));

        [Fact]
        public void BpmDisplayDirectives_DoNotSwitchExtBpmTokenLengthToThree()
        {
            // #BPMMAX/#BPMMIN/#BPMCMD/#BPMINFO는 표시·제어용 지시어라 3자리 #BPMxxx로 오인하면 2자리 08 줄(6의 배수 길이)이 깨진다
            var chart = ParseBms("#BPM 120\n#BPMMAX 240\n#BPMMIN 60\n#BPM01 180\n#00011:01\n#00108:000001\n#00211:01\n");
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(120f, chart.Blocks[0].Bpm);
            Assert.Equal(180f, chart.Blocks[1].Bpm);
        }

        [Fact]
        public void StopDirectives_AndInvalidExtValues_DoNotSwitchTokenLengthToThree()
        {
            var chart = ParseBms("#BPM 120\n#STOPMAX 192\n#STOPCMD 96\n#STOP001 NaN\n#STOP01 96\n#BPM001 NaN\n#BPM01 180\n#00011:01\n#00108:000001\n#00209:000001\n#00311:01\n");
            Assert.Equal(3, chart.Blocks.Count);
            Assert.Equal(180f, chart.Blocks[1].Bpm);
            Assert.True(chart.Blocks[2].DelayMs > 0f);
        }

        [Fact]
        public void ZeroSlotKeys_DoNotSwitchTokenLengthToThree()
        {
            // 예약 빈 슬롯(#WAV000/#BPM000/#STOP000)은 3자리 토큰 길이 전환을 유발하면 안 된다
            var chart = ParseBms("#BPM 120\n#WAV000 dummy.wav\n#BPM000 240\n#STOP000 192\n#BPM01 180\n#STOP01 96\n#00011:010001\n#00108:000001\n#00209:000001\n#00311:01\n");
            Assert.Equal(3, chart.Blocks.Count);
            Assert.Equal(180f, chart.Blocks[1].Bpm);
            Assert.True(chart.Blocks[2].DelayMs > 0f);
        }

        [Fact]
        public void BpmAbove999_KeepsExactTimes_AndBlockLimits()
        {
            // 블록 BPM은 999까지라, 넘는 만큼 분할을 늘려 행 길이를 그대로 둔다. 999로 깎기만 하면 뒤의 노트가 전부 늦어졌다
            var chart = ParseBms("#BPM 2000\n#BPM01 1500\n#BPM02 120\n#00011:0101\n#00108:01\n#00111:0101\n#00208:02\n#00211:0101\n");
            AssertTimes(new[] { 0.0, 60.0, 120.0, 200.0, 280.0, 1280.0 }, HitTimes(chart, 1));
            Assert.All(chart.Blocks, b => { Assert.InRange(b.Bpm, 0.1f, 999f); Assert.True(b.DelayMs >= 0f); });
        }

        [Fact]
        public void BpmAbove999_ConstantTempoChart_KeepsExactTimes()
        {
            var chart = ParseBms("#BPM 1200\n#00011:01010101\n#00311:01\n");
            AssertTimes(new[] { 0.0, 50.0, 100.0, 150.0, 600.0 }, HitTimes(chart, 1));
            Assert.Single(chart.Blocks);
        }

        [Fact]
        public void BpmFarAbove999_WithFineNotesAndStop_StaysWithinHalfMillisecond()
        {
            // 분할이 이미 촘촘하면 더 늘릴 수 없어(상한 128) 구간별 분할로 넘긴다. 정지 길이도 깎지 않은 BPM으로 센다
            var chart = ParseBms("#BPM 120\n#BPM01 5000\n#BPM02 120\n#STOP01 192\n#00011:" + Repeat("01", 24) + "\n#00108:01\n#00109:0001\n#00111:0101\n#00208:02\n#00211:01\n");
            var times = HitTimes(chart, 1);
            var want = Enumerable.Range(0, 24).Select(i => i * 2000.0 / 24).Concat(new[] { 2000.0, 2024.0, 2096.0 }).ToArray();
            Assert.Equal(want.Length, times.Count);
            for (int i = 0; i < want.Length; i++) Assert.InRange(times[i] - want[i], -0.5, 0.5);
        }

        [Fact]
        public void HugeMultipleStops_ClampInsteadOfOverflowingToZero()
        {
            // 같은 행에 매우 큰 STOP이 두 번 겹쳐도 Infinity로 넘쳐 0ms로 버려지지 않고 999999ms 상한으로 제한된다
            var chart = ParseBms("#BPM 120\n#STOP01 1e307\n#STOP02 1e307\n#00011:01\n#00109:01\n#00109:02\n#00211:01\n");
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(999999f, chart.Blocks[1].DelayMs);

            // 구간별 분할 경로에서도 여러 큰 STOP이 Infinity로 넘치지 않고 상한으로 제한된다
            var segChart = ParseBms("#BPM 120\n#STOP01 1e307\n#STOP02 1e307\n#00011:" + Repeat("01", 20) + "\n#00109:01\n#00109:02\n#00111:" + Repeat("01", 28) + "\n");
            Assert.All(segChart.Blocks, b => Assert.True(float.IsFinite(b.DelayMs)));
            Assert.Contains(segChart.Blocks, b => b.DelayMs > 999000f && b.DelayMs <= 999999f);

            // 저BPM(60)에서 단일 #STOP 1e307 곱셈이 +Infinity로 넘쳐도 0ms로 버려지지 않고 상한(999999ms)으로 클램프된다
            var lowBpmChart = ParseBms("#BPM 60\n#STOP01 1e307\n#00011:01\n#00109:01\n#00211:01\n");
            Assert.Equal(2, lowBpmChart.Blocks.Count);
            Assert.Equal(999999f, lowBpmChart.Blocks[1].DelayMs);

            var lowBpmSegChart = ParseBms("#BPM 60\n#STOP01 1e307\n#00011:" + Repeat("01", 20) + "\n#00109:01\n#00111:" + Repeat("01", 28) + "\n");
            Assert.All(lowBpmSegChart.Blocks, b => Assert.True(float.IsFinite(b.DelayMs)));
            Assert.Contains(lowBpmSegChart.Blocks, b => b.DelayMs > 999000f && b.DelayMs <= 999999f);
        }

        [Fact]
        public void HexBpmChannel_RejectsWhitespaceInsideToken()
        {
            // "F "는 NumberStyles.HexNumber가 trailing whitespace를 허용해 15 BPM으로 오인될 수 있다 → 엄격한 2자리 16진수만 허용해야 함
            var bad = ParseBms("#BPM 120\n#00011:01\n#00103:F 00\n#00211:01\n");
            Assert.Single(bad.Blocks);
            Assert.Equal(120f, bad.Blocks[0].Bpm);

            // 정상 2자리 16진수 0x96 (=150)은 기존대로 변속으로 반영된다
            var good = ParseBms("#BPM 120\n#00011:01\n#00103:9600\n#00211:01\n");
            Assert.Equal(2, good.Blocks.Count);
            Assert.Equal(150f, good.Blocks[1].Bpm);
        }

        [Fact]
        public void ParseUcs_MultiBlock_InheritsHeadersAndWarnsOnInvalidTimingOrWidth()
        {
            string ucs =
                ":Format=1\n" +
                ":Mode=Single\n" +
                ":BPM=150\n" +
                ":Beat=4\n" +
                ":Split=4\n" +
                "X....\n" +
                "...\n" +
                ":BPM=abc\n" +
                ":Delay=25\n" +
                ".X...\n";
            using var f = TempFile.WithText(".ucs", ucs);
            var chart = ChartModel.ParseUcs(f.Path, extraOffsetMs: 10f);

            Assert.Equal(5, chart.LaneCount);
            Assert.Equal(2, chart.Blocks.Count);
            Assert.Equal(10f, chart.Blocks[0].DelayMs);
            Assert.Equal(150f, chart.Blocks[1].Bpm);
            Assert.Equal(4, chart.Blocks[1].Beat);
            Assert.Equal(4, chart.Blocks[1].Split);
            Assert.Equal(25f, chart.Blocks[1].DelayMs);
            Assert.Contains(chart.Logs, l => l.Warn && l.Text.Contains("타이밍 헤더", StringComparison.Ordinal));
            Assert.Contains(chart.Logs, l => l.Warn && l.Text.Contains("길이가 다른 행", StringComparison.Ordinal));
        }

        [Fact]
        public void ParseUcs_DoubleMode_SetsTenLanes()
        {
            string ucs = ":Mode=Double\n:BPM=120\nX.........\n";
            using var f = TempFile.WithText(".ucs", ucs);
            var chart = ChartModel.ParseUcs(f.Path, 0f);
            Assert.Equal(10, chart.LaneCount);
            Assert.Equal(1, chart.NoteCount);
        }

        [Fact]
        public void Parse_UnsupportedExtension_ThrowsNotSupported()
        {
            using var f = TempFile.WithText(".xyz", "hello");
            Assert.Throws<NotSupportedException>(() => ChartModel.Parse(f.Path, 0f));
        }

        [Theory]
        [InlineData(".UCS", ":Mode=Single\n:BPM=120\nX....\n")]
        [InlineData(".BMS", "#BPM 120\n#00011:01\n")]
        [InlineData(".BME", "#BPM 120\n#00011:01\n")]
        [InlineData(".BML", "#BPM 120\n#00011:01\n")]
        public void Parse_AcceptsUppercaseExtensions(string ext, string body)
        {
            using var f = TempFile.WithText(ext, body);
            var chart = ChartModel.Parse(f.Path, 0f);
            Assert.Equal(5, chart.LaneCount);
            Assert.Equal(1, chart.NoteCount);
        }

        [Fact]
        public void ParseBms_FullWidthAndNbspHeaderBlanks_ParseBpmAndHolds()
        {
            string bms =
                "#BPM\u3000150\n" +
                "#WAV01\u00A0hold\u3000start.wav\n" +
                "#WAV02\u3000hold\u00A0end.wav\n" +
                "#00011:0102\n";
            using var f = TempFile.WithText(".bms", bms);
            var chart = ChartModel.ParseBms(f.Path, 0f);
            Assert.Equal(150f, chart.Blocks[0].Bpm);
            Assert.Equal(1, chart.NoteCount); // 롱노트 머리 1개
        }

        [Fact]
        public void ParseUcs_EmptyOrNonTimingHeaderOnly_ThrowsInvalidData()
        {
            using var f = TempFile.WithText(".ucs", ":Format=1\n:Mode=Single\n");
            Assert.Throws<System.IO.InvalidDataException>(() => ChartModel.ParseUcs(f.Path, 0f));
        }

        [Theory]
        [InlineData(5, float.NaN, 120f)]
        [InlineData(10, 9999f, 300f)]
        [InlineData(7, 1f, 60f)]
        public void CreateEmpty_SanitizesLanesAndBpm(int lanes, float bpm, float expectedBpm)
        {
            var chart = ChartModel.CreateEmpty(lanes, bpm, 10f);
            Assert.Equal(lanes == 10 ? 10 : 5, chart.LaneCount);
            Assert.Equal(expectedBpm, chart.Blocks[0].Bpm);
            Assert.Equal(0, chart.NoteCount);
        }

        [Fact]
        public void ParseUcs_BadTimingHeaderAndBadWidthRow_EmitWarnings()
        {
            string ucs = ":Format=1\n:Mode=Single\n:BPM=150,5\n:Delay=abc\nX..\nX....\n";
            using var f = TempFile.WithText(".ucs", ucs);
            var chart = ChartModel.ParseUcs(f.Path, 0f);
            Assert.Equal(2, chart.NoteCount);
            Assert.Contains(chart.Logs, l => l.Warn && l.Text.Contains("타이밍 헤더 2개"));
            Assert.Contains(chart.Logs, l => l.Warn && l.Text.Contains("길이가 다른 행 1개"));
        }

        [Fact]
        public void ParseBms_Channel03WithThreeDigitWav_StillUsesTwoDigitTokens()
        {
            string bms = "#BPM 120\n#WAV001 note.wav\n#00011:001\n#00103:780000\n#00111:001\n";
            using var f = TempFile.WithText(".bms", bms);
            var chart = ChartModel.ParseBms(f.Path, 0f);
            Assert.Equal(2, chart.NoteCount);
            Assert.All(chart.Blocks, b => Assert.True(b.Bpm >= 0.1f && b.Bpm <= 999f));
        }

        [Fact]
        public void ParseBms_ZeroOrMissingBpm_FallsBackSafely()
        {
            string bms = "#BPM 0\n#00011:01\n";
            using var f = TempFile.WithText(".bms", bms);
            var chart = ChartModel.ParseBms(f.Path, 0f);
            Assert.Equal(120f, chart.Blocks[0].Bpm);
            Assert.Equal(1, chart.NoteCount);
        }
    }
}
