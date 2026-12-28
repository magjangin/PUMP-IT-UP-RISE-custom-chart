using System;
using System.Buffers;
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

            double baseBpm = 120.0;
            var extBpm = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var extStop = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var measureLen = new Dictionary<int, double>();
            var holdStartWavIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var holdEndWavIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // 롱노트는 키음 이름(#WAVxx 홀드 시작/끝) 방식만 쓴다. 표준 BMS 롱노트(LNTYPE 1의 5x 채널, #LNOBJ)는
            // 사용자가 쓰지 않아 지원하지 않는다(v0.3.5에 들어갔다가 v0.3.7에서 제거). 5x 채널은 무시되고 #LNOBJ 끝 표식은 단타로 읽힌다.
            var rawNotes = new List<BmsNote>();
            var bpmChanges = new List<(int measure, double frac, int rank, int order, double bpm)>();
            var stopChanges = new List<(int measure, double frac, int order, double stopVal)>();
            int maxMeasure = 0;
            int wavKeyLen = 2; // 2자리(#WAV01) 기본, 3자리(#WAV001) 감지 시 자동 전환
            int extBpmKeyLen = 2; // #BPM01 / #BPM001 (채널 08 토큰 길이). #WAV 자릿수와 따로 본다
            int extStopKeyLen = 2; // #STOP01 / #STOP001 (채널 09 토큰 길이)
            // 데이터 라인은 헤더를 다 읽은 뒤 처리한다(v0.3.13). 예전엔 한 번에 읽어서, 헤더가 데이터 뒤에 오거나 섞인 파일에서
            // #WAV/#BPM 자릿수(토큰 길이)·확장 BPM 값·홀드 키음 이름을 아직 모르는 채로 앞쪽 데이터를 잘랐다.
            // 헤더가 앞에 모인 보통 파일은 처리 순서가 같아 결과도 같다.
            var dataLines = new List<string>();

            foreach (string rawLine in lines)
            {
                if (rawLine == null) continue;
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] != '#')
                    continue;
                // 탭으로 구분한 헤더(#BPM\t140, #WAV01\t홀드 시작.wav)도 공백과 똑같이 읽는다
                if (line.IndexOf('\t') >= 0)
                    line = line.Replace('\t', ' ');

                // 데이터 라인(#MMMCC:DATA)이 대부분이므로 먼저 판별한다. 헤더(#BPM/#WAV …)는 7번째 글자가 ':'일 수 없다
                // (#BPMxx / #WAVxx 키는 6~7번째 자리에 공백이 오고, #BPM 140은 5번째가 공백).
                if (line.Length > 6 && line[6] == ':' && line.IndexOf(':') == 6)
                {
                    dataLines.Add(line);
                    continue;
                }

                // 헤더: #BPM 140
                if (line.StartsWith("#BPM ", StringComparison.OrdinalIgnoreCase))
                {
                    if (double.TryParse(line.AsSpan(5).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double b) &&
                        double.IsFinite(b) && b > 0)
                        baseBpm = b;
                    continue;
                }

                // 확장 BPM: #BPM01 180.5 또는 #BPM001 180.5
                if (line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase) && line.Length > 6)
                {
                    int sp = line.IndexOf(' ');
                    if (sp == 6 || sp == 7)
                    {
                        string key = line.Substring(4, sp - 4).Trim();
                        if (!IsValidBmsSlotKey(key) ||
                            key.Equals("MAX", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("MIN", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("CMD", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("INFO", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (double.TryParse(line.AsSpan(sp + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double b) &&
                            double.IsFinite(b) && b > 0)
                        {
                            if (key.Length == 3) extBpmKeyLen = 3;
                            extBpm[key] = b;
                        }
                        continue;
                    }
                }

                // STOP 정의: #STOP01 96 또는 #STOP001 96
                if (line.StartsWith("#STOP", StringComparison.OrdinalIgnoreCase) && line.Length > 7)
                {
                    int sp = line.IndexOf(' ');
                    if (sp == 7 || sp == 8)
                    {
                        string key = line.Substring(5, sp - 5).Trim();
                        if (!IsValidBmsSlotKey(key) ||
                            key.Equals("MAX", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("MIN", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("CMD", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("VOL", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("PAN", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("INFO", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (double.TryParse(line.AsSpan(sp + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double sv) &&
                            double.IsFinite(sv) && sv > 0)
                        {
                            if (key.Length == 3) extStopKeyLen = 3;
                            extStop[key] = sv;
                        }
                        continue;
                    }
                }

                // 키음 정의: #WAV06 / #WAV006 홀드 시작.wav, #WAV07 / #WAV007 홀드 끝.wav (2자리/3자리 모두 지원)
                // #WAVCMD / #WAVVOL / #WAVPAN 등 지시어는 걸러 유효한 2~3자리 영숫자 슬롯 키만 wavKeyLen을 바꾼다.
                if (line.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase) && line.Length > 6)
                {
                    int sp = line.IndexOf(' ');
                    if (sp == 6 || sp == 7)
                    {
                        string key = line.Substring(4, sp - 4).Trim();
                        if (!IsValidBmsSlotKey(key) ||
                            key.Equals("CMD", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("VOL", StringComparison.OrdinalIgnoreCase) ||
                            key.Equals("PAN", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (key.Length == 3) wavKeyLen = 3;
                        // 같은 #WAVxx가 재정의되면 마지막 정의만 반영한다
                        holdStartWavIds.Remove(key);
                        holdEndWavIds.Remove(key);
                        byte holdKind = ClassifyHoldWav(line.AsSpan(sp + 1).Trim());
                        if (holdKind == NoteHoldStart)
                            holdStartWavIds.Add(key);
                        else if (holdKind == NoteHoldEnd)
                            holdEndWavIds.Add(key);
                        continue;
                    }
                }
            }

            string[] holdStartKeys = ToKeyArray(holdStartWavIds);
            string[] holdEndKeys = ToKeyArray(holdEndWavIds);
            var extBpmEntries = ToBpmArray(extBpm);
            var extStopEntries = ToBpmArray(extStop);

            int ignoredMask = 0;
            foreach (string dataLine in dataLines)
                ParseBmsDataLine(dataLine, ref maxMeasure, ref ignoredMask, measureLen, extBpmEntries, extStopEntries, holdStartKeys, holdEndKeys, wavKeyLen, extBpmKeyLen, extStopKeyLen, bpmChanges, stopChanges, rawNotes);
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

            // 마디별 누적 박(beat, 1마디 = 4.0 * ratio 박) 계산
            double[] measureStartBeat = new double[maxMeasure + 2];
            for (int m = 0; m <= maxMeasure; m++)
            {
                double len = measureLen.TryGetValue(m, out double r) ? r : 1.0;
                measureStartBeat[m + 1] = measureStartBeat[m] + 4.0 * len;
            }

            // 노트마다 박 위치를 한 번만 계산해 둔다(예전엔 정렬 비교·분할 선택·행 배치에서 매번 다시 계산했다)
            for (int i = 0; i < rawNotes.Count; i++)
            {
                var n = rawNotes[i];
                n.Beat = measureStartBeat[n.Measure] + n.Frac * (measureStartBeat[n.Measure + 1] - measureStartBeat[n.Measure]);
                rawNotes[i] = n;
            }

            // 박 순서로 처리 (같은 박의 노트 순서는 파일 출현 순서 Order를 보존해 안정 정렬 보장, v0.3.16)
            rawNotes.Sort((a, b) =>
            {
                int cmp = a.Beat.CompareTo(b.Beat);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });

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
            int totalRows = (!double.IsFinite(totalRowsD) || totalRowsD > MaxChartRows)
                ? MaxChartRows
                : Math.Max(1, (int)totalRowsD);
            if (!double.IsFinite(totalRowsD) || totalRowsD > MaxChartRows)
                chart.Warn($"[BMS Parser] '{fileName}' 행 수({totalRowsD:0})가 비정상적으로 커 상한 {MaxChartRows}행으로 제한");

            // 그리드: 행마다 레인 수만큼의 char 배열 (대형 BMS의 LOH 할당·Gen2 GC를 피하기 위해 ArrayPool 사용)
            int gridLen = totalRows * laneCount;
            char[] grid = ArrayPool<char>.Shared.Rent(gridLen);
            try
            {
            Array.Fill(grid, '.', 0, gridLen);

            // 롱노트 페어링용: 키음 이름(홀드 시작/끝)
            var lnOpenRow = new int[laneCount];
            Array.Fill(lnOpenRow, -1);
            int orphanHolds = 0;

            void PlaceHold(int ln, int s, int e)
            {
                if (ln < 0 || ln >= laneCount || s < 0 || s >= totalRows || e < 0 || e >= totalRows)
                    return;
                if (e <= s)
                {
                    if (grid[s * laneCount + ln] == '.')
                        grid[s * laneCount + ln] = 'X';
                    return;
                }
                if (grid[s * laneCount + ln] != 'W')
                    grid[s * laneCount + ln] = 'M';
                for (int r = s + 1; r < e; r++)
                    grid[r * laneCount + ln] = 'H';
                grid[e * laneCount + ln] = 'W';
            }

            // 짝이 없는 홀드 시작은 예전엔 노트가 통째로 사라졌다 → 단타로 남긴다
            void CloseOrphan(int[] open, int ln)
            {
                if (open[ln] < 0) return;
                if (grid[open[ln] * laneCount + ln] == '.') grid[open[ln] * laneCount + ln] = 'X';
                open[ln] = -1;
                orphanHolds++;
            }

            int droppedNotes = 0;
            foreach (var n in rawNotes)
            {
                double rowD = segments == null ? Math.Round(n.Beat * split) : SegmentRow(segments, n.Beat);
                if (!double.IsFinite(rowD) || rowD < 0 || rowD >= totalRows)
                {
                    droppedNotes++;
                    continue;
                }
                int row = (int)rowD;
                int cell = row * laneCount + n.Lane;

                if (n.Kind == NoteHoldStart)
                {
                    CloseOrphan(lnOpenRow, n.Lane); // 끝 없이 다시 시작하면 앞의 시작은 단타
                    lnOpenRow[n.Lane] = row;
                }
                else if (n.Kind == NoteHoldEnd)
                {
                    if (lnOpenRow[n.Lane] >= 0)
                    {
                        PlaceHold(n.Lane, lnOpenRow[n.Lane], row);
                        lnOpenRow[n.Lane] = -1;
                    }
                    else if (grid[cell] == '.')
                    {
                        grid[cell] = 'X';
                    }
                }
                else
                {
                    if (grid[cell] == '.')
                        grid[cell] = 'X';
                }
            }

            for (int c = 0; c < laneCount; c++)
                CloseOrphan(lnOpenRow, c);
            if (orphanHolds > 0)
                chart.Warn($"[BMS Parser] '{fileName}' 홀드 끝 키음이 없는 롱노트 시작 {orphanHolds}개 → 단타로 배치");
            if (droppedNotes > 0)
                chart.Warn($"[BMS Parser] '{fileName}' 행 상한({MaxChartRows}행) 밖에 놓인 노트 {droppedNotes}개를 생략했습니다");

            // 빈 행은 문자열 하나를 같이 쓴다(차트 대부분이 빈 행이라 문자열 할당이 크게 준다)
            string emptyRow = new string('.', laneCount);
            float safeOffsetMs = float.IsFinite(extraOffsetMs) ? extraOffsetMs : 0f;
            var blocks = new List<ChartBlock>();

            if (segments != null)
            {
                AddSegmentBlocks(blocks, segments, totalRows, safeOffsetMs, r =>
                {
                    int off = r * laneCount;
                    for (int c = 0; c < laneCount; c++)
                        if (grid[off + c] != '.') return new string(grid, off, laneCount);
                    return emptyRow;
                });
            }
            else if (!hasVariableBpmOrStop)
            {
                // 비변속·비STOP 곡: 기존 단일 블록 고정 BPM 공식 직행
                var (singleBpm, singleSplit) = BlockTempo(TimingBpm(baseBpm), split);
                var single = new ChartBlock
                {
                    Bpm = singleBpm,
                    DelayMs = safeOffsetMs,
                    Beat = 4,
                    Split = singleSplit
                };
                single.Rows.Capacity = totalRows;
                for (int r = 0; r < totalRows; r++)
                {
                    int off = r * laneCount;
                    bool empty = true;
                    for (int c = 0; c < laneCount; c++)
                    {
                        if (grid[off + c] != '.') { empty = false; break; }
                    }
                    single.Rows.Add(empty ? emptyRow : new string(grid, off, laneCount));
                }
                blocks.Add(single);
            }
            else
            {
                // 변속곡/STOP 감지 시: 유효 BPM 변경·STOP 지점을 행(row) 기준으로 정렬해 유연하게 블록 분할
                var bpmEvents = new SortedDictionary<int, double>();
                bpmEvents[0] = baseBpm;
                // 행이 바뀐 자리의 실제 시각(ms, STOP 제외). 변속이 행에 딱 맞지 않으면(마디의 1/768 등) 행으로 반올림한 만큼 뒤가 통째로 밀리므로 아래에서 메운다(v0.4.6)
                var exactRowMs = new Dictionary<int, double> { [0] = 0.0 };
                double startBpm = TimingBpm(baseBpm);
                var bpmByBeat = new List<KeyValuePair<double, double>> { new(0.0, startBpm) };
                double exactMs = 0.0, exactBeat = 0.0, exactBpm = startBpm;
                int prevBpmRow = 0;
                foreach (var bc in effectiveBpmChanges)
                {
                    if ((uint)bc.measure + 1u >= (uint)measureStartBeat.Length)
                        continue;
                    double mBeats = measureStartBeat[bc.measure + 1] - measureStartBeat[bc.measure];
                    double beatPos = measureStartBeat[bc.measure] + bc.frac * mBeats;
                    double changedBpm = TimingBpm(bc.bpm);
                    double rowExact = beatPos * split;
                    double rowD = Math.Round(rowExact);
                    // 딱 맞지 않으면 메울 시간이 음수가 되지 않는 쪽 행을 고른다(빨라지면 앞 행, 느려지면 뒤 행)
                    if (Math.Abs(rowExact - rowD) > 1e-4)
                        rowD = changedBpm > exactBpm ? Math.Floor(rowExact) : Math.Ceiling(rowExact);
                    if (!double.IsFinite(rowD) || rowD < 0 || rowD >= totalRows)
                        continue;
                    int bpmRow = Math.Max((int)rowD, prevBpmRow);
                    prevBpmRow = bpmRow;
                    bpmEvents[bpmRow] = changedBpm;

                    exactMs += (beatPos - exactBeat) * 60000.0 / exactBpm;
                    exactBeat = beatPos;
                    exactBpm = changedBpm;
                    exactRowMs[bpmRow] = exactMs + ((double)bpmRow / split - beatPos) * 60000.0 / changedBpm;
                    bpmByBeat.Add(new(beatPos, changedBpm));
                }

                // STOP(09): 정지 위치의 노트는 정지 전에 처리하고, 다음 행(row + 1) 블록에 DelayMs를 누적한다.
                // bpmByBeat와 stopChanges 모두 박 오름차순이므로 투포인터로 O(S + B)에 현재 BPM을 찾는다.
                var stopDelaysByRow = new SortedDictionary<int, double>();
                if (stopChanges.Count > 0)
                {
                    stopChanges.Sort((a, b) =>
                    {
                        int cmp = a.measure.CompareTo(b.measure);
                        if (cmp != 0) return cmp;
                        cmp = a.frac.CompareTo(b.frac);
                        return cmp != 0 ? cmp : a.order.CompareTo(b.order);
                    });
                    int bpmIdx = 0;
                    double bpmAtStop = baseBpm;
                    foreach (var st in stopChanges)
                    {
                        if ((uint)st.measure + 1u >= (uint)measureStartBeat.Length)
                            continue;
                        double mBeats = measureStartBeat[st.measure + 1] - measureStartBeat[st.measure];
                        double beatPos = measureStartBeat[st.measure] + st.frac * mBeats;
                        double rowD = Math.Round(beatPos * split);
                        if (!double.IsFinite(rowD) || rowD < 0 || rowD + 1 >= totalRows)
                            continue;
                        int stopRow = (int)rowD;
                        while (bpmIdx < bpmByBeat.Count && bpmByBeat[bpmIdx].Key <= beatPos + 1e-9)
                        {
                            bpmAtStop = bpmByBeat[bpmIdx].Value;
                            bpmIdx++;
                        }
                        double delayMs = ClampStopMs(st.stopVal, TimingBpm(bpmAtStop));
                        if (delayMs <= 0.0)
                            continue;
                        int targetRow = stopRow + 1;
                        stopDelaysByRow[targetRow] = stopDelaysByRow.TryGetValue(targetRow, out double prevDelay)
                            ? Math.Min(prevDelay + delayMs, 999999.0)
                            : delayMs;
                    }
                }

                var splitRows = new SortedSet<int>(bpmEvents.Keys);
                foreach (int stopTargetRow in stopDelaysByRow.Keys)
                    splitRows.Add(stopTargetRow);

                var blockStarts = new List<int>(splitRows);
                double runningBpm = baseBpm;
                double modelMs = 0.0; // 지금까지 만든 블록이 끝나는 시각(ms, STOP·오프셋 제외)
                for (int bi = 0; bi < blockStarts.Count; bi++)
                {
                    int startRow = blockStarts[bi];
                    int endRow = (bi + 1 < blockStarts.Count) ? blockStarts[bi + 1] : totalRows;
                    if (endRow <= startRow) continue;

                    if (bpmEvents.TryGetValue(startRow, out double nextBpm))
                        runningBpm = nextBpm;
                    double blockDelay = bi == 0 ? safeOffsetMs : 0.0;
                    if (stopDelaysByRow.TryGetValue(startRow, out double stopMs))
                        blockDelay += stopMs;
                    if (exactRowMs.TryGetValue(startRow, out double wantMs) && Math.Abs(wantMs - modelMs) >= 0.05)
                    {
                        blockDelay += wantMs - modelMs;
                        modelMs = wantMs;
                    }
                    if (!double.IsFinite(blockDelay))
                        blockDelay = 0.0;
                    else
                        blockDelay = Math.Clamp(blockDelay, -999999.0, 999999.0);

                    var (blockBpm, blockSplit) = BlockTempo(TimingBpm(runningBpm), split);
                    var blk = new ChartBlock
                    {
                        Bpm = blockBpm,
                        DelayMs = (float)blockDelay,
                        Beat = 4,
                        Split = blockSplit
                    };
                    blk.Rows.Capacity = endRow - startRow;
                    modelMs += (endRow - startRow) * 60000.0 / ((double)blk.Bpm * blk.Split);

                    for (int r = startRow; r < endRow; r++)
                    {
                        int off = r * laneCount;
                        bool empty = true;
                        for (int c = 0; c < laneCount; c++)
                        {
                            if (grid[off + c] != '.') { empty = false; break; }
                        }
                        blk.Rows.Add(empty ? emptyRow : new string(grid, off, laneCount));
                    }

                    blocks.Add(blk);
                }
            }

            chart.Blocks = blocks;
            chart.Msg($"[BMS Parser] '{fileName}' -> {laneCount}키, BPM={baseBpm}, Split={(split > 0 ? split.ToString(CultureInfo.InvariantCulture) : "구간별")}, 블록 {blocks.Count}개, 총 {totalRows}행 변환 완료");
            return chart;
            }
            finally
            {
                ArrayPool<char>.Shared.Return(grid);
            }
        }
    }
}
