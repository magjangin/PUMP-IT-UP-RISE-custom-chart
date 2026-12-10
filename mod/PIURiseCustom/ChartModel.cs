using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PIURiseCustom
{
    /// <summary>
    /// 차트 파일(.ucs/.bms/.bme/.bml)을 행 문자열 블록으로 바꾸는 순수 관리 코드 단계 (v0.3.10).
    /// Il2Cpp 객체를 전혀 만들지 않으므로 백그라운드 스레드에서 미리 돌리고 결과를 캐시할 수 있다
    /// (Il2Cpp Step_t 구성은 메인 스레드의 CustomChartParsers.BuildStep이 맡는다).
    /// 로그도 여기서 직접 찍지 않고 Logs에 모아 두었다가 메인 스레드에서 한 번 출력한다(백그라운드 스레드 로깅 회피).
    /// </summary>
    internal sealed class ChartBlock
    {
        public float Bpm = 120f;
        public float DelayMs = 0f;
        public int Beat = 4;
        public int Split = 2;
        public readonly List<string> Rows = new();
    }

    internal sealed class ParsedChart
    {
        public int LaneCount;
        public List<ChartBlock> Blocks;
        public double ParseMs;
        public readonly List<(bool Warn, string Text)> Logs = new();

        public int TotalRows
        {
            get
            {
                if (Blocks == null) return 0;
                int n = 0;
                foreach (var b in Blocks)
                {
                    if (b?.Rows != null) n += b.Rows.Count;
                }
                return n;
            }
        }

        internal void Msg(string text) => Logs.Add((false, text));
        internal void Warn(string text) => Logs.Add((true, text));
    }

    internal static class ChartModel
    {
        private const int MaxChartRows = 200000;

        public static ParsedChart Parse(string path, float extraOffsetMs)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("차트 파일 경로가 비어 있습니다.", nameof(path));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string ext = Path.GetExtension(path)?.ToLowerInvariant();
            ParsedChart chart;
            if (ext == ".ucs")
                chart = ParseUcs(path, extraOffsetMs);
            else if (ext == ".bms" || ext == ".bme" || ext == ".bml")
                chart = ParseBms(path, extraOffsetMs);
            else
                throw new NotSupportedException($"지원하지 않는 차트 확장자: {ext}");
            chart.ParseMs = sw.Elapsed.TotalMilliseconds;
            return chart;
        }

        /// <summary>
        /// 차트 파일이 없는 뼈대 테스트 폴더용 빈 차트 (노트 0개, BGM/BGA 테스트용).
        /// </summary>
        public static ParsedChart CreateEmpty(int laneCount = 5, float bpm = 120f, float durationSeconds = 300f)
        {
            const int split = 2;
            int safeLanes = laneCount == 10 ? 10 : 5;
            float clampedBpm = float.IsFinite(bpm) ? Math.Clamp(bpm, 60f, 300f) : 120f;
            float safeDuration = float.IsFinite(durationSeconds) ? Math.Clamp(durationSeconds, 1f, 36000f) : 300f;
            int totalRows = Math.Max(16, (int)Math.Ceiling((safeDuration / 60f) * clampedBpm * split));
            string emptyRow = new string('.', safeLanes);

            var blk = new ChartBlock
            {
                Bpm = clampedBpm,
                DelayMs = 0f,
                Beat = 4,
                Split = split
            };
            blk.Rows.Capacity = totalRows;
            for (int i = 0; i < totalRows; i++)
                blk.Rows.Add(emptyRow);

            return new ParsedChart { LaneCount = safeLanes, Blocks = new List<ChartBlock> { blk } };
        }

        /// <summary>
        /// 표준 펌프 잇 업 UCS 파서 (단일/멀티블록 변속 지원).
        /// </summary>
        public static ParsedChart ParseUcs(string path, float extraOffsetMs)
        {
            string[] lines = Util.ReadAllLinesSmart(path);
            int laneCount = 5;
            var blocks = new List<ChartBlock>();
            ChartBlock cur = null;
            bool readingHeaders = true;
            int totalRows = 0;
            bool capped = false;
            // 레인 수와 길이가 다른 행(손상·Mode 헤더 누락 등). BuildStep은 모자라면 빈 칸으로 채우고 넘치면 자르므로 동작은 같고,
            // 원인 진단을 위해 개수만 알린다(v0.3.28). :Mode=가 행 뒤에 와도 마지막 laneCount 기준이 아니라 읽던 시점 기준으로 센다.
            int badWidthRows = 0;
            // 숫자로 읽을 수 없는 :BPM=/:Delay=/:Beat=/:Split= 값. 예전엔 조용히 무시돼 이전 블록 값으로 이어져 싱크가 어긋나도 원인을 알 수 없었다(v0.3.36).
            int badHeaderValues = 0;
            string firstBadHeader = null;

            foreach (string rawLine in lines)
            {
                if (rawLine == null) continue;
                string line = rawLine.Trim();
                if (line.Length == 0)
                    continue;

                if (line[0] == ':')
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    ReadOnlySpan<char> key = line.AsSpan(1, eq - 1).Trim();
                    ReadOnlySpan<char> val = line.AsSpan(eq + 1).Trim();

                    if (key.Equals("Format", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (key.Equals("Mode", StringComparison.OrdinalIgnoreCase))
                    {
                        // Double / D-Performance 등은 10레인, Single / S-Performance는 5레인
                        laneCount = val.IndexOf('d') >= 0 || val.IndexOf('D') >= 0 ? 10 : 5;
                        continue;
                    }

                    if (!readingHeaders || cur == null)
                    {
                        cur = new ChartBlock();
                        if (blocks.Count > 0)
                        {
                            var prev = blocks[blocks.Count - 1];
                            cur.Bpm = prev.Bpm;
                            cur.Beat = prev.Beat;
                            cur.Split = prev.Split;
                        }
                        blocks.Add(cur);
                        readingHeaders = true;
                    }

                    bool isTimingKey = key.Equals("BPM", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("Delay", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("Beat", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("Split", StringComparison.OrdinalIgnoreCase);
                    if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float fval) || !float.IsFinite(fval))
                    {
                        if (isTimingKey)
                        {
                            badHeaderValues++;
                            firstBadHeader ??= line;
                        }
                    }
                    else
                    {
                        if (key.Equals("BPM", StringComparison.OrdinalIgnoreCase))
                            cur.Bpm = Math.Clamp(fval, 0.1f, 999f);
                        else if (key.Equals("Delay", StringComparison.OrdinalIgnoreCase))
                            cur.DelayMs = Math.Clamp(fval, -999999f, 999999f);
                        else if (key.Equals("Beat", StringComparison.OrdinalIgnoreCase))
                            cur.Beat = (int)Math.Clamp(fval, 1f, 64f);
                        else if (key.Equals("Split", StringComparison.OrdinalIgnoreCase))
                            cur.Split = (int)Math.Clamp(fval, 1f, 128f);
                    }
                }
                else
                {
                    if (totalRows >= MaxChartRows)
                    {
                        capped = true;
                        break;
                    }
                    if (cur == null)
                    {
                        cur = new ChartBlock();
                        blocks.Add(cur);
                    }
                    readingHeaders = false;
                    if (line.Length != laneCount)
                        badWidthRows++;
                    cur.Rows.Add(line);
                    totalRows++;
                }
            }

            if (blocks.Count == 0)
                throw new InvalidDataException("UCS 파일에 블록 데이터가 없습니다.");

            // 첫 블록에만 사용자 공통 오프셋(extraOffsetMs) 적용
            if (float.IsFinite(extraOffsetMs))
                blocks[0].DelayMs += extraOffsetMs;
            var chart = new ParsedChart { LaneCount = laneCount, Blocks = blocks };
            if (capped)
                chart.Warn($"[UCS Parser] '{Path.GetFileName(path)}' 행 수가 상한 {MaxChartRows}행을 초과해 이후 행을 생략했습니다");
            if (badHeaderValues > 0)
                chart.Warn($"[UCS Parser] '{Path.GetFileName(path)}' 숫자로 읽을 수 없는 타이밍 헤더 {badHeaderValues}개(첫 줄: '{firstBadHeader}') — 이전 블록 값을 그대로 씁니다(소수점은 '.', 예: :BPM=150.5)");
            if (badWidthRows > 0)
                chart.Warn($"[UCS Parser] '{Path.GetFileName(path)}' 레인 수({laneCount})와 길이가 다른 행 {badWidthRows}개 — 모자란 칸은 빈 칸, 넘치는 칸은 버립니다(:Mode= 헤더 확인)");
            return chart;
        }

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

        private static string[] ToKeyArray(HashSet<string> set)
        {
            if (set.Count == 0) return Array.Empty<string>();
            var arr = new string[set.Count];
            set.CopyTo(arr);
            return arr;
        }

        private static KeyValuePair<string, double>[] ToBpmArray(Dictionary<string, double> dict)
        {
            if (dict.Count == 0) return Array.Empty<KeyValuePair<string, double>>();
            var arr = new KeyValuePair<string, double>[dict.Count];
            int i = 0;
            foreach (var kv in dict) arr[i++] = kv;
            return arr;
        }

        private static bool ContainsSpan(string[] keys, ReadOnlySpan<char> token)
        {
            for (int i = 0; i < keys.Length; i++)
                if (token.Equals(keys[i].AsSpan(), StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static bool TryGetSpan(KeyValuePair<string, double>[] entries, ReadOnlySpan<char> token, out double val)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (token.Equals(entries[i].Key.AsSpan(), StringComparison.OrdinalIgnoreCase))
                {
                    val = entries[i].Value;
                    return true;
                }
            }
            val = 0;
            return false;
        }

        private static byte ClassifyHoldWav(ReadOnlySpan<char> wavName)
        {
            if (wavName.IsEmpty) return NoteTap;
            Span<char> buf = wavName.Length <= 256 ? stackalloc char[wavName.Length] : new char[wavName.Length];
            int n = 0;
            for (int i = 0; i < wavName.Length; i++)
            {
                char ch = wavName[i];
                if (ch != ' ' && ch != '_' && ch != '-')
                    buf[n++] = ch;
            }
            ReadOnlySpan<char> norm = buf.Slice(0, n);
            if (norm.IndexOf("홀드시작", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("holdstart", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("longstart", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("lnstart", StringComparison.OrdinalIgnoreCase) >= 0)
                return NoteHoldStart;
            if (norm.IndexOf("홀드끝", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("holdend", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("longend", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("lnend", StringComparison.OrdinalIgnoreCase) >= 0)
                return NoteHoldEnd;
            return NoteTap;
        }

        private static bool IsValidBmsSlotKey(string key)
        {
            if (key.Length != 2 && key.Length != 3)
                return false;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool isAlnum = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
                if (!isAlnum)
                    return false;
            }
            return true;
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

        private static void ParseBmsDataLine(
            string line, ref int maxMeasure, ref int ignoredMask, Dictionary<int, double> measureLen,
            KeyValuePair<string, double>[] extBpmEntries, string[] holdStartKeys, string[] holdEndKeys,
            int wavKeyLen, int extBpmKeyLen, List<(int measure, double frac, double bpm)> bpmChanges, List<BmsNote> rawNotes)
        {
            if (!int.TryParse(line.AsSpan(1, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int measure) || measure < 0 || measure > 999)
                return;

            char c0 = char.ToUpperInvariant(line[4]);
            char c1 = char.ToUpperInvariant(line[5]);
            ReadOnlySpan<char> data = line.AsSpan(7).Trim();
            if (data.Length == 0)
                return;

            // 마디 길이 배율 (채널 02)
            if (c0 == '0' && c1 == '2')
            {
                if (double.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out double ratio) && double.IsFinite(ratio) && ratio > 0)
                    measureLen[measure] = Math.Clamp(ratio, 0.001, 64.0);
                return;
            }

            bool isHexBpm = c0 == '0' && c1 == '3';
            bool isExtBpm = c0 == '0' && c1 == '8';
            int lane = MapBmsChannelToPiuLane(c0, c1);
            if (!isHexBpm && !isExtBpm && lane < 0)
            {
                // 쓰지 않는 채널은 토큰을 자르지도, maxMeasure를 늘리지도 않는다. 단 차트 의미가 있는 채널은 진단용으로 표시한다(v0.3.28)
                if (c0 == '0' && c1 == '9') ignoredMask |= IgnoredStop;
                else if (c0 == '2' && c1 >= '1' && c1 <= '9') ignoredMask |= IgnoredP2;
                else if ((c0 == '5' || c0 == '6') && c1 >= '1' && c1 <= '9') ignoredMask |= IgnoredLnChannel;
                else if (c0 == '1' && c1 >= '5' && c1 <= '9' && c1 != '6') ignoredMask |= IgnoredExtraLane;
                return;
            }

            if (measure > maxMeasure) maxMeasure = measure;

            // 토큰 길이: 03(16진 BPM)은 항상 2자리, 08은 #BPMxx 자릿수, 나머지는 #WAVxx 자릿수.
            // 예전엔 3자리 #WAV 차트에서 03 채널 "780000"을 "780"/"000"으로 잘라 BPM 1920으로 읽었다.
            int tokLen;
            if (isHexBpm) tokLen = 2;
            else if (isExtBpm) tokLen = (extBpmKeyLen == 3 && data.Length % 3 == 0) ? 3 : 2;
            else tokLen = (wavKeyLen == 3 && data.Length % 3 == 0) ? 3 : 2;
            int count = data.Length / tokLen;
            if (count <= 0) return;

            for (int i = 0; i < count; i++)
            {
                int at = i * tokLen;
                ReadOnlySpan<char> tok = data.Slice(at, tokLen);
                if (IsZeroToken(tok))
                    continue; // 빈 칸("00")은 건너뛴다

                double frac = (double)i / count;
                if (isHexBpm)
                {
                    if (int.TryParse(tok, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hexBpm) && hexBpm > 0)
                        bpmChanges.Add((measure, frac, hexBpm));
                }
                else if (isExtBpm)
                {
                    if (TryGetSpan(extBpmEntries, tok, out double eb))
                        bpmChanges.Add((measure, frac, eb));
                }
                else
                {
                    byte kind = NoteTap;
                    if (ContainsSpan(holdStartKeys, tok)) kind = NoteHoldStart;
                    else if (ContainsSpan(holdEndKeys, tok)) kind = NoteHoldEnd;
                    rawNotes.Add(new BmsNote { Measure = measure, Lane = lane, Frac = frac, Kind = kind, Order = rawNotes.Count });
                }
            }
        }

        private const int IgnoredStop = 1, IgnoredP2 = 2, IgnoredLnChannel = 4, IgnoredExtraLane = 8;

        // 무시한 채널 중 플레이 결과가 달라지는 것만 한 줄로 알린다(STOP은 이후 노트 타이밍이 밀림, 2P/LN/추가 레인은 노트 누락).
        private static void ReportIgnoredChannels(string fileName, int mask, out string warn)
        {
            warn = null;
            if (mask == 0) return;
            var parts = new List<string>(4);
            if ((mask & IgnoredStop) != 0) parts.Add("STOP(09, 이후 노트 타이밍이 어긋날 수 있음)");
            if ((mask & IgnoredP2) != 0) parts.Add("2P 레인(2x)");
            if ((mask & IgnoredLnChannel) != 0) parts.Add("표준 롱노트 채널(5x/6x, 키음 이름 방식만 지원)");
            if ((mask & IgnoredExtraLane) != 0) parts.Add("5키 밖 레인(15/17~19)");
            warn = $"[BMS Parser] '{fileName}' 지원하지 않는 채널을 무시했습니다: {string.Join(", ", parts)}";
        }

        private static bool IsZeroToken(ReadOnlySpan<char> tok)
        {
            for (int k = 0; k < tok.Length; k++)
                if (tok[k] != '0') return false;
            return true;
        }

        // 1박당 분할 후보 (4분 기준 4=16분, 12=셋잇단 16분, 48=192분 해상도 …). nBeatSplit은 byte, UCS Split 상한 128.
        private static readonly int[] SplitCandidates = { 4, 8, 12, 16, 24, 32, 48, 64, 96 };
        private const int FallbackSplit = 48;

        private static int ChooseBeatSplit(
            ParsedChart chart,
            List<BmsNote> notes,
            List<(int measure, double frac, double bpm)> bpmChanges,
            double[] measureStartBeat)
        {
            double[] bpmBeats = bpmChanges.Count == 0 ? Array.Empty<double>() : new double[bpmChanges.Count];
            for (int i = 0; i < bpmChanges.Count; i++)
            {
                var b = bpmChanges[i];
                bpmBeats[i] = measureStartBeat[b.measure] + b.frac * (measureStartBeat[b.measure + 1] - measureStartBeat[b.measure]);
            }

            foreach (int s in SplitCandidates)
            {
                bool exact = true;
                for (int i = 0; i < notes.Count; i++)
                {
                    double v = notes[i].Beat * s;
                    if (Math.Abs(v - Math.Round(v)) > 1e-4)
                    {
                        exact = false;
                        break;
                    }
                }
                if (exact)
                {
                    for (int i = 0; i < bpmBeats.Length; i++)
                    {
                        double v = bpmBeats[i] * s;
                        if (Math.Abs(v - Math.Round(v)) > 1e-4)
                        {
                            exact = false;
                            break;
                        }
                    }
                }
                if (exact)
                    return s;
            }

            chart.Msg($"[BMS Parser] 정확히 맞는 분할이 없어 Split={FallbackSplit}로 반올림 배치 (5·7연음 등)");
            return FallbackSplit;
        }

        private static int MapBmsChannelToPiuLane(char c0, char c1)
        {
            // 5키 전용 (에디터 좌→우 5레인: 16, 11, 12, 13, 14 -> 펌프 0~4: ↙ ↖ ◎ ↗ ↘)
            if (c0 != '1') return -1;
            switch (c1)
            {
                case '6': return 0;
                case '1': return 1;
                case '2': return 2;
                case '3': return 3;
                case '4': return 4;
                default: return -1;
            }
        }
    }
}
