using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PIURiseCustom
{
    internal static partial class ChartModel
    {
        private const byte NoteTap = 0;
        private const byte NoteHoldStart = 1;
        private const byte NoteHoldEnd = 2;

        // BMS 노트 하나. beat는 (마디 시작 박 + 마디 안 위치 × 마디 길이)로, 정렬·분할 선택·행 계산에 같은 값을 재사용한다.
        // Order는 파일 내 출현 순서로, 같은 박에 여러 노트가 올 때 안정 정렬(Stable Sort)을 보장한다(v0.3.16).
        // Kind만 기록해 데이터 라인에서 노트마다 Substring 문자열 할당을 하지 않는다(v0.3.22).
        private struct BmsNote
        {
            public int Measure;
            public int Lane;
            public double Frac;
            public byte Kind;
            public double Beat;
            public int Order;
        }

        /// <summary>
        /// BMS(.bms/.bme/.bml)를 펌프 잇 업 5키(Single) 행 블록으로 변환한다.
        /// 틱(박) 기반 시간 계산(time = beat * 60000 / bpm, 1마디 = 4박 기준) 사용.
        /// </summary>
        public static ParsedChart ParseBms(string path, float extraOffsetMs)
        {
            // UTF-8 → CP949(EUC-KR) → Shift-JIS 자동 판별 (데이터 라인은 ASCII라 인코딩과 무관, 헤더 문자열만 영향)
            string fileName = Path.GetFileName(path);
            // #RANDOM/#IF 갈래를 풀지 않으면 모든 갈래의 노트가 겹쳐 들어간다(v0.8.7)
            string[] lines = BmsControlFlow.Apply(Util.ReadAllLinesSmart(path), out var branches);
            string branchNote = branches.Describe();

            var header = ReadBmsHeader(lines);
            double baseBpm = header.BaseBpm;
            // 롱노트는 키음 이름(#WAVxx 홀드 시작/끝) 방식만 쓴다. 표준 BMS 롱노트(LNTYPE 1의 5x 채널, #LNOBJ)는
            // 사용자가 쓰지 않아 지원하지 않는다(v0.3.5에 들어갔다가 v0.3.7에서 제거). 5x 채널은 무시되고 #LNOBJ 끝 표식은 단타로 읽힌다.
            var measureLen = new Dictionary<int, double>();
            var rawNotes = new List<BmsNote>();
            var bpmChanges = new List<(int measure, double frac, int rank, int order, double bpm)>();
            var stopChanges = new List<(int measure, double frac, int order, double stopVal)>();
            int maxMeasure = 0;

            string[] holdStartKeys = ToKeyArray(header.HoldStartWavIds);
            string[] holdEndKeys = ToKeyArray(header.HoldEndWavIds);
            var extBpmEntries = ToBpmArray(header.ExtBpm);
            var extStopEntries = ToBpmArray(header.ExtStop);

            int ignoredMask = 0;
            foreach (string dataLine in header.DataLines)
                ParseBmsDataLine(dataLine, ref maxMeasure, ref ignoredMask, measureLen, extBpmEntries, extStopEntries, holdStartKeys, holdEndKeys,
                    header.WavKeyLen, header.ExtBpmKeyLen, header.ExtStopKeyLen, bpmChanges, stopChanges, rawNotes);
            ReportIgnoredChannels(fileName, ignoredMask, out string ignoredWarn);

            if (rawNotes.Count == 0)
            {
                var empty = CreateEmpty(5, (float)baseBpm, 300f);
                empty.Msg($"[BMS Parser] '{fileName}' -> 비어있는 BMS (BPM={baseBpm}), 빈 Step_t 생성");
                if (ignoredWarn != null) empty.Warn(ignoredWarn);
                if (branchNote != null) empty.Warn($"[BMS Parser] '{fileName}' {branchNote}");
                return empty;
            }

            const int laneCount = 5;

            double[] measureStartBeat = BuildMeasureStartBeats(measureLen, maxMeasure);
            ResolveBeatsAndSort(rawNotes, measureStartBeat);

            // 실제 BPM 변화 여부 판별: 기본 BPM과 동일한 값만 반복되면 비변속 곡으로 취급해 단일 블록(기존 공식) 유지
            var effectiveBpmChanges = FilterEffectiveBpmChanges(baseBpm, bpmChanges);
            bool hasVariableBpmOrStop = effectiveBpmChanges.Count > 0 || stopChanges.Count > 0;

            // 1박당 분할 수(split): 노트·(변속곡일 때) 유효 변속/STOP 위치를 정확히 표현하는 가장 작은 값을 고른다.
            // 예전엔 16 고정이라 (1) 셋잇단(12·24분 등)이 반올림으로 어긋나고 (2) 8비트 위주 차트도 행이 2배로 늘어
            // 행×레인마다 Il2Cpp Note 객체를 만드는 BuildStep이 불필요하게 무거웠다.
            var chart = new ParsedChart { LaneCount = laneCount };
            if (ignoredWarn != null) chart.Warn(ignoredWarn);
            if (branchNote != null) chart.Warn($"[BMS Parser] '{fileName}' {branchNote}");
            int split = ChooseBeatSplit(rawNotes, effectiveBpmChanges, stopChanges, measureStartBeat);
            if (split > 0 && ExceedsBlockTempo(baseBpm, effectiveBpmChanges, split))
                split = 0;
            double totalBeats = measureStartBeat[maxMeasure + 1];
            List<RowSegment> segments = null;
            double totalRowsD;
            if (split > 0)
            {
                totalRowsD = Math.Ceiling(totalBeats * split) + split * 4;
            }
            else
            {
                segments = BuildSegments(rawNotes, effectiveBpmChanges, stopChanges, measureStartBeat, baseBpm);
                totalRowsD = 0.0;
                foreach (var seg in segments) totalRowsD += seg.RowCount;
                chart.Msg($"[BMS Parser] '{fileName}' 한 분할로 표현할 수 없어 구간마다 분할을 따로 고름 (변박·5·7연음·BPM 999 초과 등, 구간 {segments.Count}개)");
            }
            int totalRows = ClampRowCount(totalRowsD, out bool rowsClamped);
            if (rowsClamped)
                chart.Warn($"[BMS Parser] '{fileName}' 행 수({totalRowsD:0})가 비정상적으로 커 상한 {MaxChartRows}행으로 제한");

            using var grid = new BmsGrid(totalRows, laneCount);
            var (orphanHolds, droppedNotes) = PlaceNotes(grid, rawNotes, segments, split);
            if (orphanHolds > 0)
                chart.Warn($"[BMS Parser] '{fileName}' 홀드 끝 키음이 없는 롱노트 시작 {orphanHolds}개 → 단타로 배치");
            if (droppedNotes > 0)
                chart.Warn($"[BMS Parser] '{fileName}' 행 상한({MaxChartRows}행) 밖에 놓인 노트 {droppedNotes}개를 생략했습니다");

            float safeOffsetMs = float.IsFinite(extraOffsetMs) ? extraOffsetMs : 0f;
            var blocks = new List<ChartBlock>();
            if (segments != null)
            {
                AddSegmentBlocks(blocks, segments, totalRows, safeOffsetMs, grid.RowText);
            }
            else if (!hasVariableBpmOrStop)
            {
                // 비변속·비STOP 곡: 기존 단일 블록 고정 BPM 공식 직행
                var (singleBpm, singleSplit) = BlockTempo(TimingBpm(baseBpm), split);
                blocks.Add(grid.ToBlock(singleBpm, singleSplit, safeOffsetMs, 0, totalRows));
            }
            else
            {
                AddTempoBlocks(blocks, grid, effectiveBpmChanges, stopChanges, measureStartBeat, baseBpm, split, safeOffsetMs);
            }

            chart.Blocks = blocks;
            chart.Msg($"[BMS Parser] '{fileName}' -> {laneCount}키, BPM={baseBpm}, Split={(split > 0 ? split.ToString(CultureInfo.InvariantCulture) : "구간별")}, 블록 {blocks.Count}개, 총 {totalRows}행 변환 완료");
            return chart;
        }

        /// <summary>마디마다 시작 박을 누적한다(1마디 = 4박 × 마디 길이 배율). 마지막 칸은 곡 전체 박 수다.</summary>
        private static double[] BuildMeasureStartBeats(Dictionary<int, double> measureLen, int maxMeasure)
        {
            var starts = new double[maxMeasure + 2];
            for (int m = 0; m <= maxMeasure; m++)
            {
                double len = measureLen.TryGetValue(m, out double ratio) ? ratio : 1.0;
                starts[m + 1] = starts[m] + 4.0 * len;
            }
            return starts;
        }

        /// <summary>
        /// 노트마다 박 위치를 한 번만 계산해 두고(예전엔 정렬 비교·분할 선택·행 배치에서 매번 다시 계산했다) 박 순서로 정렬한다.
        /// 같은 박의 노트는 파일에 나온 순서(Order)를 지킨다(v0.3.16).
        /// </summary>
        private static void ResolveBeatsAndSort(List<BmsNote> notes, double[] measureStartBeat)
        {
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                n.Beat = measureStartBeat[n.Measure] + n.Frac * (measureStartBeat[n.Measure + 1] - measureStartBeat[n.Measure]);
                notes[i] = n;
            }
            notes.Sort(static (a, b) =>
            {
                int cmp = a.Beat.CompareTo(b.Beat);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });
        }

        /// <summary>행 수를 1 ~ <see cref="MaxChartRows"/> 안의 정수로 맞춘다. 무한대·NaN이거나 상한을 넘으면 clamped가 true다.</summary>
        private static int ClampRowCount(double rows, out bool clamped)
        {
            clamped = !double.IsFinite(rows) || rows > MaxChartRows;
            return clamped ? MaxChartRows : Math.Max(1, (int)rows);
        }
    }
}
