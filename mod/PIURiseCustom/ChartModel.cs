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

        /// <summary>실제로 쳐야 하는 노트 수(단노트 + 롱노트 머리). 행·레인 수와 달리 0이면 빈 채보다.</summary>
        public int NoteCount
        {
            get
            {
                if (Blocks == null) return 0;
                int n = 0;
                foreach (var b in Blocks)
                {
                    if (b?.Rows == null) continue;
                    foreach (string row in b.Rows)
                    {
                        if (row == null) continue;
                        int width = Math.Min(row.Length, LaneCount);
                        for (int i = 0; i < width; i++)
                            if (row[i] is 'X' or 'x' or 'M' or 'm') n++;
                    }
                }
                return n;
            }
        }

        internal void Msg(string text) => Logs.Add((false, text));
        internal void Warn(string text) => Logs.Add((true, text));
    }

    internal static partial class ChartModel
    {
        private const int MaxChartRows = 200000;

        public static ParsedChart Parse(string path, float extraOffsetMs)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("차트 파일 경로가 비어 있습니다.", nameof(path));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ReadOnlySpan<char> ext = Path.GetExtension(path.AsSpan());
            ParsedChart chart;
            if (ext.Equals(".ucs", StringComparison.OrdinalIgnoreCase))
                chart = ParseUcs(path, extraOffsetMs);
            else if (ext.Equals(".bms", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".bme", StringComparison.OrdinalIgnoreCase) ||
                     ext.Equals(".bml", StringComparison.OrdinalIgnoreCase))
                chart = ParseBms(path, extraOffsetMs);
            else
                throw new NotSupportedException($"지원하지 않는 차트 확장자: {ext.ToString()}");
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
                if (rawLine == null || rawLine.AsSpan().Trim().IsEmpty) continue;
                string line = rawLine.Trim();

                if (line[0] == ':')
                {
                    ApplyUcsHeader(line, ref laneCount, ref cur, ref readingHeaders, blocks, ref badHeaderValues, ref firstBadHeader);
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

            // 첫 블록에만 사용자 공통 오프셋(extraOffsetMs) 적용 (합산 결과도 상한 클램프)
            if (float.IsFinite(extraOffsetMs))
                blocks[0].DelayMs = Math.Clamp(blocks[0].DelayMs + extraOffsetMs, -999999f, 999999f);
            var chart = new ParsedChart { LaneCount = laneCount, Blocks = blocks };
            if (capped)
                chart.Warn($"[UCS Parser] '{Path.GetFileName(path)}' 행 수가 상한 {MaxChartRows}행을 초과해 이후 행을 생략했습니다");
            if (badHeaderValues > 0)
                chart.Warn($"[UCS Parser] '{Path.GetFileName(path)}' 숫자로 읽을 수 없는 타이밍 헤더 {badHeaderValues}개(첫 줄: '{firstBadHeader}') — 이전 블록 값을 그대로 씁니다(소수점은 '.', 예: :BPM=150.5)");
            if (badWidthRows > 0)
                chart.Warn($"[UCS Parser] '{Path.GetFileName(path)}' 레인 수({laneCount})와 길이가 다른 행 {badWidthRows}개 — 모자란 칸은 빈 칸, 넘치는 칸은 버립니다(:Mode= 헤더 확인)");
            return chart;
        }

        private static void ApplyUcsHeader(
            string line, ref int laneCount, ref ChartBlock cur, ref bool readingHeaders,
            List<ChartBlock> blocks, ref int badHeaderValues, ref string firstBadHeader)
        {
            int eq = line.IndexOf('=');
            if (eq < 0) return;
            ReadOnlySpan<char> key = line.AsSpan(1, eq - 1).Trim();
            ReadOnlySpan<char> val = line.AsSpan(eq + 1).Trim();

            if (key.Equals("Format", StringComparison.OrdinalIgnoreCase))
                return;

            if (key.Equals("Mode", StringComparison.OrdinalIgnoreCase))
            {
                // Double / D-Performance 등은 10레인, Single / S-Performance는 5레인
                laneCount = val.IndexOf('d') >= 0 || val.IndexOf('D') >= 0 ? 10 : 5;
                return;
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
                return;
            }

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
}
