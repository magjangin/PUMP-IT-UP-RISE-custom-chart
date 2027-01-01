using System;
using System.Collections.Generic;

namespace PIURiseCustom
{
    // 차트 전체를 한 분할(Split)로 표현할 수 없을 때 쓰는 구간별 행 배치(v0.4.10).
    // 변박(채널 02)과 잘게 쪼갠 칸이 섞이거나 5·7연음이 있으면 맞는 분할이 없는데, 예전엔 1박 48행으로 반올림했다.
    // 그러면 가까운 노트가 한 행에 겹쳐 사라지고, STOP 바로 뒤의 노트가 STOP과 같은 행으로 반올림돼 정지 시간만큼 일찍 나왔다.
    internal static partial class ChartModel
    {
        private const double BeatEpsilon = 1e-7;
        /// <summary>구간 경계의 종류. 같은 박이면 이 순서로 처리한다.</summary>
        private const int MarkMeasure = 0, MarkTempo = 1, MarkStop = 2;
        private const int MinSegmentSplit = 4, MaxSegmentSplit = MaxBlockSplit;

        /// <summary>마디·변속·STOP 사이의 한 구간. 시각은 STOP을 넣고 오프셋은 뺀 값(ms)이다.</summary>
        private sealed class RowSegment
        {
            public double StartBeat, StartMs, Bpm;
            public int Split, FirstRow, RowCount;
            /// <summary>같은 박의 노트를 앞 구간(STOP 직전 한 행)이 이미 가져갔다.</summary>
            public bool AfterStop;
        }

        private static List<RowSegment> BuildSegments(
            List<BmsNote> sortedNotes,
            List<(int measure, double frac, double bpm)> bpmChanges,
            List<(int measure, double frac, int order, double stopVal)> stopChanges,
            double[] measureStartBeat,
            double baseBpm)
        {
            var marks = CollectMarks(bpmChanges, stopChanges, measureStartBeat);
            var segments = new List<RowSegment>(marks.Count);
            double endBeat = measureStartBeat[measureStartBeat.Length - 1] + 4.0; // 곡 끝 여유 4박
            double ms = 0.0, bpm = TimingBpm(baseBpm);
            int note = 0, row = 0, i = 0;
            while (i < marks.Count && row < MaxChartRows)
            {
                double beat = marks[i].Beat;
                double stopMs = ConsumeMarksAt(beat, marks, ref i, ref bpm);
                double length = (i < marks.Count ? marks[i].Beat : endBeat) - beat;

                int from = note;
                while (note < sortedNotes.Count && sortedNotes[note].Beat < beat + length - BeatEpsilon)
                    note++;

                // STOP 자리의 노트는 멈추기 전에 친다: 한 행짜리 구간에 따로 놓고, 그 뒤 구간이 STOP만큼 늦게 시작한다
                bool afterStop = false;
                if (stopMs > 0.0)
                {
                    int next = from;
                    while (next < note && sortedNotes[next].Beat - beat < BeatEpsilon)
                        next++;
                    if (next > from)
                    {
                        segments.Add(new RowSegment { StartBeat = beat, StartMs = ms, Bpm = bpm, Split = MaxSegmentSplit / TempoDivisor(bpm), FirstRow = row, RowCount = 1 });
                        row++;
                        from = next;
                        afterStop = true;
                    }
                    ms += stopMs;
                }

                int split = ChooseSegmentSplit(sortedNotes, from, note, beat, length, MaxSegmentSplit / TempoDivisor(bpm), out int rows);
                segments.Add(new RowSegment { StartBeat = beat, StartMs = ms, Bpm = bpm, Split = split, FirstRow = row, RowCount = rows, AfterStop = afterStop });
                row = Math.Min(MaxChartRows, row + rows);
                ms += length * 60000.0 / bpm;
            }
            return segments;
        }

        /// <summary>구간 경계를 박 순서로 모은다. 같은 박이면 변속을 먼저 적용하고 그 BPM으로 STOP 길이를 센다.</summary>
        private static List<(double Beat, int Kind, int Order, double Value)> CollectMarks(
            List<(int measure, double frac, double bpm)> bpmChanges,
            List<(int measure, double frac, int order, double stopVal)> stopChanges,
            double[] measureStartBeat)
        {
            var marks = new List<(double Beat, int Kind, int Order, double Value)>(measureStartBeat.Length + bpmChanges.Count + stopChanges.Count);
            for (int m = 0; m < measureStartBeat.Length; m++)
                marks.Add((measureStartBeat[m], MarkMeasure, m, 0.0));
            foreach (var b in bpmChanges)
                if ((uint)b.measure + 1u < (uint)measureStartBeat.Length)
                    marks.Add((BeatOf(b.measure, b.frac, measureStartBeat), MarkTempo, marks.Count, b.bpm));
            foreach (var st in stopChanges)
                if ((uint)st.measure + 1u < (uint)measureStartBeat.Length)
                    marks.Add((BeatOf(st.measure, st.frac, measureStartBeat), MarkStop, st.order, st.stopVal));
            marks.Sort((a, b) =>
            {
                int cmp = a.Beat.CompareTo(b.Beat);
                if (cmp != 0) return cmp;
                cmp = a.Kind.CompareTo(b.Kind);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });
            return marks;
        }

        /// <summary>같은 박에 놓인 경계를 모두 지나며 BPM을 바꾸고, 그 자리에서 멈추는 시간(ms)을 더해 돌려준다.</summary>
        private static double ConsumeMarksAt(double beat, List<(double Beat, int Kind, int Order, double Value)> marks, ref int i, ref double bpm)
        {
            double stopMs = 0.0;
            for (; i < marks.Count && marks[i].Beat - beat < BeatEpsilon; i++)
            {
                if (marks[i].Kind == MarkTempo)
                {
                    bpm = TimingBpm(marks[i].Value);
                }
                else if (marks[i].Kind == MarkStop)
                {
                    double add = ClampStopMs(marks[i].Value, bpm);
                    if (add > 0.0)
                        stopMs = Math.Min(stopMs + add, 999999.0);
                }
            }
            return stopMs;
        }

        private static double BeatOf(int measure, double frac, double[] measureStartBeat)
            => measureStartBeat[measure] + frac * (measureStartBeat[measure + 1] - measureStartBeat[measure]);

        /// <summary>구간 안의 노트가 모두 행에 맞고 마지막 행이 구간을 넘지 않는(= 다음 블록과 겹치지 않는) 가장 작은 분할.</summary>
        private static int ChooseSegmentSplit(List<BmsNote> notes, int from, int to, double start, double length, int maxSplit, out int rows)
        {
            int bestSplit = maxSplit; // BPM이 999를 넘으면 나눌 여유를 남긴다. 그런 구간은 한 박이 60ms도 안 돼 분할이 성겨도 어긋남이 1ms 안쪽이다
            double bestError = double.MaxValue;
            for (int split = Math.Min(MinSegmentSplit, maxSplit); split <= maxSplit; split++)
            {
                double error = 0.0;
                for (int i = from; i < to; i++)
                {
                    double v = (notes[i].Beat - start) * split;
                    error = Math.Max(error, Math.Abs(v - Math.Round(v)) / split);
                    if (error > bestError + 1e-9) break; // 여유 없이 비교하면 소수점 잡음에 첫 노트에서 끊겨 맞지 않는 분할을 돌려준다(v0.4.11)
                }
                double needed = to > from ? Math.Round((notes[to - 1].Beat - start) * split) + 1.0 : 0.0;
                if (error * split <= 1e-4 && needed <= length * split + 1e-4)
                {
                    rows = RowsIn(length * split);
                    return split;
                }
                // 끝까지 맞는 분할이 없으면 가장 덜 어긋나는 것(같으면 촘촘한 것)
                if (error <= bestError + 1e-9)
                {
                    bestError = Math.Min(error, bestError);
                    bestSplit = split;
                }
            }
            int last = to > from ? RowsIn(Math.Round((notes[to - 1].Beat - start) * bestSplit) + 1.0) : 0;
            rows = Math.Max(last, RowsIn(length * bestSplit));
            return bestSplit;
        }

        private static int RowsIn(double rows)
            => !double.IsFinite(rows) || rows >= MaxChartRows ? MaxChartRows : Math.Max(0, (int)Math.Floor(rows + 1e-4));

        /// <summary>노트가 놓일 행. 구간 배치에서는 STOP 자리의 노트를 STOP 앞 구간에서 찾는다.</summary>
        private static double SegmentRow(List<RowSegment> segments, double beat)
        {
            int lo = 0, hi = segments.Count - 1, found = 0;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (segments[mid].StartBeat <= beat + BeatEpsilon) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            if (found > 0 && segments[found].AfterStop && beat - segments[found].StartBeat < BeatEpsilon)
                found--;
            var seg = segments[found];
            return seg.FirstRow + Math.Round((beat - seg.StartBeat) * seg.Split);
        }

        /// <summary>구간을 게임 블록으로 옮긴다. BPM·분할이 같고 시각이 이어지면 앞 블록에 붙인다.</summary>
        private static void AddSegmentBlocks(List<ChartBlock> blocks, List<RowSegment> segments, int totalRows, double offsetMs, Func<int, string> rowText)
        {
            ChartBlock block = null;
            double modelMs = 0.0; // 지금까지 만든 행이 끝나는 시각(ms, 오프셋 제외)
            foreach (var seg in segments)
            {
                int rows = Math.Min(seg.RowCount, totalRows - seg.FirstRow);
                if (rows <= 0) continue;
                var (bpm, split) = BlockTempo(seg.Bpm, seg.Split);
                double gap = seg.StartMs - modelMs;
                if (block == null || block.Bpm != bpm || block.Split != split || Math.Abs(gap) >= 0.05)
                {
                    double delay = block == null ? gap + offsetMs : gap;
                    block = new ChartBlock
                    {
                        Bpm = bpm,
                        DelayMs = double.IsFinite(delay) ? (float)Math.Clamp(delay, -999999.0, 999999.0) : 0f,
                        Beat = 4,
                        Split = split
                    };
                    blocks.Add(block);
                    modelMs = seg.StartMs;
                }
                for (int r = seg.FirstRow; r < seg.FirstRow + rows; r++)
                    block.Rows.Add(rowText(r));
                modelMs += rows * 60000.0 / ((double)block.Bpm * block.Split);
            }
        }
    }
}
