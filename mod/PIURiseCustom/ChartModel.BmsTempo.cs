using System;
using System.Collections.Generic;

namespace PIURiseCustom
{
    internal static partial class ChartModel
    {
        /// <summary>변속·STOP이 걸리는 행과 그 행에서 지켜야 할 시각.</summary>
        private sealed class TempoRows
        {
            public readonly SortedDictionary<int, double> BpmByRow = new();

            // 행이 바뀐 자리의 실제 시각(ms, STOP 제외). 변속이 행에 딱 맞지 않으면(마디의 1/768 등) 행으로 반올림한 만큼 뒤가 통째로 밀리므로 블록 지연으로 메운다(v0.4.6)
            public readonly Dictionary<int, double> ExactRowMs = new() { [0] = 0.0 };

            // 반올림하지 않은 박 위치별 BPM. STOP 길이를 셀 때 쓴다.
            public readonly List<KeyValuePair<double, double>> BpmByBeat = new();

            public SortedDictionary<int, double> StopDelayByRow = new();
        }

        /// <summary>변속곡/STOP 곡: 유효 BPM 변경·STOP 지점을 행(row) 기준으로 정렬해 블록을 나눈다.</summary>
        private static void AddTempoBlocks(
            List<ChartBlock> blocks, BmsGrid grid,
            List<(int measure, double frac, double bpm)> bpmChanges,
            List<(int measure, double frac, int order, double stopVal)> stopChanges,
            double[] measureStartBeat, double baseBpm, int split, float offsetMs)
        {
            var tempo = MapBpmChangesToRows(bpmChanges, measureStartBeat, baseBpm, split, grid.Rows);
            tempo.StopDelayByRow = MapStopsToRows(stopChanges, tempo.BpmByBeat, measureStartBeat, baseBpm, split, grid.Rows);

            var splitRows = new SortedSet<int>(tempo.BpmByRow.Keys);
            splitRows.UnionWith(tempo.StopDelayByRow.Keys);
            var blockStarts = new List<int>(splitRows);

            double runningBpm = baseBpm;
            double modelMs = 0.0; // 지금까지 만든 블록이 끝나는 시각(ms, STOP·오프셋 제외)
            for (int bi = 0; bi < blockStarts.Count; bi++)
            {
                int startRow = blockStarts[bi];
                int endRow = (bi + 1 < blockStarts.Count) ? blockStarts[bi + 1] : grid.Rows;
                if (endRow <= startRow) continue;

                if (tempo.BpmByRow.TryGetValue(startRow, out double nextBpm))
                    runningBpm = nextBpm;
                double delay = bi == 0 ? offsetMs : 0.0;
                if (tempo.StopDelayByRow.TryGetValue(startRow, out double stopMs))
                    delay += stopMs;
                if (tempo.ExactRowMs.TryGetValue(startRow, out double wantMs) && Math.Abs(wantMs - modelMs) >= 0.05)
                {
                    delay += wantMs - modelMs;
                    modelMs = wantMs;
                }
                delay = double.IsFinite(delay) ? Math.Clamp(delay, -999999.0, 999999.0) : 0.0;

                var (blockBpm, blockSplit) = BlockTempo(TimingBpm(runningBpm), split);
                blocks.Add(grid.ToBlock(blockBpm, blockSplit, (float)delay, startRow, endRow));
                modelMs += (endRow - startRow) * 60000.0 / ((double)blockBpm * blockSplit);
            }
        }

        private static TempoRows MapBpmChangesToRows(
            List<(int measure, double frac, double bpm)> bpmChanges, double[] measureStartBeat, double baseBpm, int split, int totalRows)
        {
            var tempo = new TempoRows();
            double exactMs = 0.0, exactBeat = 0.0, exactBpm = TimingBpm(baseBpm);
            tempo.BpmByRow[0] = baseBpm;
            tempo.BpmByBeat.Add(new(0.0, exactBpm));
            int prevRow = 0;
            foreach (var change in bpmChanges)
            {
                if ((uint)change.measure + 1u >= (uint)measureStartBeat.Length)
                    continue;
                double beat = BeatOf(change.measure, change.frac, measureStartBeat);
                double bpm = TimingBpm(change.bpm);
                double rowExact = beat * split;
                double rowD = Math.Round(rowExact);
                // 딱 맞지 않으면 메울 시간이 음수가 되지 않는 쪽 행을 고른다(빨라지면 앞 행, 느려지면 뒤 행)
                if (Math.Abs(rowExact - rowD) > 1e-4)
                    rowD = bpm > exactBpm ? Math.Floor(rowExact) : Math.Ceiling(rowExact);
                if (!double.IsFinite(rowD) || rowD < 0 || rowD >= totalRows)
                    continue;
                int row = Math.Max((int)rowD, prevRow);
                prevRow = row;
                tempo.BpmByRow[row] = bpm;

                exactMs += (beat - exactBeat) * 60000.0 / exactBpm;
                exactBeat = beat;
                exactBpm = bpm;
                tempo.ExactRowMs[row] = exactMs + ((double)row / split - beat) * 60000.0 / bpm;
                tempo.BpmByBeat.Add(new(beat, bpm));
            }
            return tempo;
        }

        /// <summary>
        /// STOP(09): 정지 위치의 노트는 정지 전에 처리하고, 다음 행(row + 1) 블록에 지연을 누적한다.
        /// bpmByBeat와 정렬한 stopChanges 모두 박 오름차순이므로 투포인터로 O(S + B)에 현재 BPM을 찾는다.
        /// </summary>
        private static SortedDictionary<int, double> MapStopsToRows(
            List<(int measure, double frac, int order, double stopVal)> stopChanges,
            List<KeyValuePair<double, double>> bpmByBeat, double[] measureStartBeat, double baseBpm, int split, int totalRows)
        {
            var delayByRow = new SortedDictionary<int, double>();
            stopChanges.Sort((a, b) =>
            {
                int cmp = a.measure.CompareTo(b.measure);
                if (cmp != 0) return cmp;
                cmp = a.frac.CompareTo(b.frac);
                return cmp != 0 ? cmp : a.order.CompareTo(b.order);
            });
            int bpmIdx = 0;
            double bpmAtStop = baseBpm;
            foreach (var stop in stopChanges)
            {
                if ((uint)stop.measure + 1u >= (uint)measureStartBeat.Length)
                    continue;
                double beat = BeatOf(stop.measure, stop.frac, measureStartBeat);
                double rowD = Math.Round(beat * split);
                if (!double.IsFinite(rowD) || rowD < 0 || rowD + 1 >= totalRows)
                    continue;
                while (bpmIdx < bpmByBeat.Count && bpmByBeat[bpmIdx].Key <= beat + 1e-9)
                    bpmAtStop = bpmByBeat[bpmIdx++].Value;
                double delayMs = ClampStopMs(stop.stopVal, TimingBpm(bpmAtStop));
                if (delayMs <= 0.0)
                    continue;
                int row = (int)rowD + 1;
                delayByRow[row] = delayByRow.TryGetValue(row, out double prev) ? Math.Min(prev + delayMs, 999999.0) : delayMs;
            }
            return delayByRow;
        }
    }
}
