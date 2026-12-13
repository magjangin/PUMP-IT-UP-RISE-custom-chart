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
            string[] lines = Util.ReadAllLinesSmart(path);
            string fileName = Path.GetFileName(path);

            double baseBpm = 120.0;
            var extBpm = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var measureLen = new Dictionary<int, double>();
            var holdStartWavIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var holdEndWavIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // 롱노트는 키음 이름(#WAVxx 홀드 시작/끝) 방식만 쓴다. 표준 BMS 롱노트(LNTYPE 1의 5x 채널, #LNOBJ)는
            // 사용자가 쓰지 않아 지원하지 않는다(v0.3.5에 들어갔다가 v0.3.7에서 제거). 5x 채널은 무시되고 #LNOBJ 끝 표식은 단타로 읽힌다.
            var rawNotes = new List<BmsNote>();
            var bpmChanges = new List<(int measure, double frac, double bpm)>();
            int maxMeasure = 0;
            int wavKeyLen = 2; // 2자리(#WAV01) 기본, 3자리(#WAV001) 감지 시 자동 전환
            int extBpmKeyLen = 2; // #BPM01 / #BPM001 (채널 08 토큰 길이). #WAV 자릿수와 따로 본다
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
                        if (!IsValidBmsSlotKey(key))
                            continue;
                        if (key.Length == 3) extBpmKeyLen = 3;
                        if (double.TryParse(line.AsSpan(sp + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double b) &&
                            double.IsFinite(b) && b > 0)
                            extBpm[key] = b;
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

            int ignoredMask = 0;
            foreach (string dataLine in dataLines)
                ParseBmsDataLine(dataLine, ref maxMeasure, ref ignoredMask, measureLen, extBpmEntries, holdStartKeys, holdEndKeys, wavKeyLen, extBpmKeyLen, bpmChanges, rawNotes);
            ReportIgnoredChannels(fileName, ignoredMask, out string ignoredWarn);

            if (rawNotes.Count == 0)
            {
                var empty = CreateEmpty(5, (float)baseBpm, 300f);
                empty.Msg($"[BMS Parser] '{fileName}' -> 비어있는 BMS (BPM={baseBpm}), 빈 Step_t 생성");
                if (ignoredWarn != null) empty.Warn(ignoredWarn);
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

            // 1박당 분할 수(split): 노트·변속 위치를 정확히 표현하는 가장 작은 값을 고른다.
            // 예전엔 16 고정이라 (1) 셋잇단(12·24분 등)이 반올림으로 어긋나고 (2) 8비트 위주 차트도 행이 2배로 늘어
            // 행×레인마다 Il2Cpp Note 객체를 만드는 BuildStep이 불필요하게 무거웠다.
            var chart = new ParsedChart { LaneCount = laneCount };
            if (ignoredWarn != null) chart.Warn(ignoredWarn);
            int split = ChooseBeatSplit(chart, rawNotes, bpmChanges, measureStartBeat);
            double totalBeats = measureStartBeat[maxMeasure + 1];
            double totalRowsD = Math.Ceiling(totalBeats * split) + split * 4;
            int totalRows = (!double.IsFinite(totalRowsD) || totalRowsD > MaxChartRows)
                ? MaxChartRows
                : Math.Max(1, (int)totalRowsD);
            if (!double.IsFinite(totalRowsD) || totalRowsD > MaxChartRows)
                chart.Warn($"[BMS Parser] '{fileName}' 행 수({totalRowsD:0})가 비정상적으로 커 상한 {MaxChartRows}행으로 제한");

            // 그리드: 행마다 레인 수만큼의 char 배열 (마지막에 그대로 행 문자열로 만든다)
            char[] grid = new char[totalRows * laneCount];
            Array.Fill(grid, '.');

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

            // 박 순서로 처리 (같은 박의 노트 순서는 파일 출현 순서 Order를 보존해 안정 정렬 보장, v0.3.16)
            rawNotes.Sort((a, b) =>
            {
                int cmp = a.Beat.CompareTo(b.Beat);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });

            int droppedNotes = 0;
            foreach (var n in rawNotes)
            {
                double rowD = Math.Round(n.Beat * split);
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

            // BPM 변경 지점을 행(row) 기준으로 정렬하여 블록 분할
            var bpmEvents = new SortedDictionary<int, double>();
            bpmEvents[0] = baseBpm;
            foreach (var bc in bpmChanges)
            {
                double mBeats = measureStartBeat[bc.measure + 1] - measureStartBeat[bc.measure];
                double beatPos = measureStartBeat[bc.measure] + bc.frac * mBeats;
                double rowD = Math.Round(beatPos * split);
                if (!double.IsFinite(rowD) || rowD < 0 || rowD >= totalRows)
                    continue;
                bpmEvents[(int)rowD] = bc.bpm;
            }

            var blockStarts = new List<int>(bpmEvents.Keys);
            var blocks = new List<ChartBlock>();
            // 빈 행은 문자열 하나를 같이 쓴다(차트 대부분이 빈 행이라 문자열 할당이 크게 준다)
            string emptyRow = new string('.', laneCount);
            float safeOffsetMs = float.IsFinite(extraOffsetMs) ? extraOffsetMs : 0f;

            for (int bi = 0; bi < blockStarts.Count; bi++)
            {
                int startRow = blockStarts[bi];
                int endRow = (bi + 1 < blockStarts.Count) ? blockStarts[bi + 1] : totalRows;
                if (endRow <= startRow) continue;

                var blk = new ChartBlock
                {
                    Bpm = (float)Math.Clamp(bpmEvents[startRow], 0.1, 999.0),
                    DelayMs = bi == 0 ? safeOffsetMs : 0f,
                    Beat = 4,
                    Split = split
                };
                blk.Rows.Capacity = endRow - startRow;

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

            chart.Blocks = blocks;
            chart.Msg($"[BMS Parser] '{fileName}' -> {laneCount}키, BPM={baseBpm}, Split={split}, 블록 {blocks.Count}개, 총 {totalRows}행 변환 완료");
            return chart;
        }
    }
}
