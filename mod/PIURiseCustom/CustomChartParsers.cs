using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppPIUMobileStepDLL;

namespace PIURiseCustom
{
    /// <summary>
    /// UCS(.ucs) 및 BMS(.bms/.bme/.bml) 차트를 PUMP IT UP RISE의 Il2Cpp Step_t 구조로 만든다.
    /// 게임 내장 StepLoader.LoadUserStep의 멀티블록(변속) 버그를 회피하고 모든 변속/롱노트를 지원한다.
    ///
    /// v0.3.10: 두 단계로 나눴다.
    ///  1) 파일 → 행 블록(ChartModel, 순수 관리 코드): 선곡 화면에서 곡에 커서가 가면 백그라운드에서 미리 돌리고(Prefetch)
    ///     결과를 (경로·크기·수정 시각·오프셋) 키로 캐시한다. 곡을 다시 하거나 재시작해도 파일이 그대로면 다시 파싱하지 않는다.
    ///  2) 행 블록 → Il2Cpp Step_t(BuildStep): Il2Cpp 객체 생성이라 메인 스레드에서만, 매번 새로 만든다
    ///     (게임이 판정 중 노트 객체를 다룰 수 있어 이전 판의 객체를 재사용하지 않는다).
    /// </summary>
    internal static class CustomChartParsers
    {
        // StepLoader.LoadUserStep (RVA 0x7A4FF0) 의사코드에서 확인된 mAttr 바이트 값
        private const byte ATTR_EMPTY = 0x00; // '.'
        private const byte ATTR_TAP = 0x43;   // 'X'
        private const byte ATTR_HOLD_HEAD = 0x57; // 'M'
        private const byte ATTR_HOLD_BODY = 0x5B; // 'H'
        private const byte ATTR_HOLD_TAIL = 0x5F; // 'W'
        private const byte DEFAULT_VISUAL_EFFECT = 0x03;

        // Note의 dw(@0x10, uint)는 mAttr(+0) · mVisualEffect(+1) · mBank_Param(+2..3)을 겹쳐 쓴 공용체다.
        // 세 필드를 따로 쓰면 interop 필드 접근이 노트마다 3번 일어나므로 dw 한 번으로 같은 바이트를 쓴다(리틀엔디언).
        private static uint PackNote(byte attr) => attr | ((uint)DEFAULT_VISUAL_EFFECT << 8);
        private static readonly uint DW_EMPTY = PackNote(ATTR_EMPTY);
        private static readonly uint DW_TAP = PackNote(ATTR_TAP);
        private static readonly uint DW_HOLD_HEAD = PackNote(ATTR_HOLD_HEAD);
        private static readonly uint DW_HOLD_BODY = PackNote(ATTR_HOLD_BODY);
        private static readonly uint DW_HOLD_TAIL = PackNote(ATTR_HOLD_TAIL);

        /// <summary>마지막으로 만든 채보의 노트 수. 무인 점검이 "빈 채보가 들어갔는지" 볼 때 쓴다.</summary>
        internal static int LastNoteCount { get; private set; }

        // ===== 파싱 결과 캐시 =====
        private const int MaxCachedCharts = 8;
        private static readonly object _cacheLock = new();
        private static readonly Dictionary<string, Task<ParsedChart>> _cache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> _cacheOrder = new(MaxCachedCharts + 1);

        private static void EvictOldestIfFull()
        {
            if (_cache.Count < MaxCachedCharts)
                return;

            // 진행 중인 프리페치·현재 곡을 살리기 위해 완료된 가장 오래된 항목 1건을 우선 제거한다
            int evictIdx = -1;
            for (int i = 0; i < _cacheOrder.Count; i++)
            {
                if (_cache.TryGetValue(_cacheOrder[i], out var t) && t.IsCompleted)
                {
                    evictIdx = i;
                    break;
                }
            }
            if (evictIdx < 0 && _cacheOrder.Count > 0)
                evictIdx = 0;

            if (evictIdx >= 0)
            {
                string oldKey = _cacheOrder[evictIdx];
                _cacheOrder.RemoveAt(evictIdx);
                _cache.Remove(oldKey);
            }
            else
            {
                _cache.Clear();
                _cacheOrder.Clear();
            }
        }

        private static string CacheKey(string path, float extraOffsetMs)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("차트 파일 경로가 비어 있습니다.", nameof(path));
            if (!float.IsFinite(extraOffsetMs))
                extraOffsetMs = 0f;
            var fi = new FileInfo(path);
            return string.Concat(fi.FullName, "|", fi.Length.ToString(CultureInfo.InvariantCulture), "|",
                fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture), "|",
                extraOffsetMs.ToString("R", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 캐시에 있으면 그 작업을, 없으면 새 파싱 작업을 돌려준다. background=true면 스레드 풀에서, 아니면 이 자리에서 돌린다.
        /// TaskStatus.Created 상태의 미시작 Task를 _cache에 넣지 않아(Task.Run / TaskCompletionSource) 동시 조회 데드락을 방지한다.
        /// </summary>
        private static Task<ParsedChart> GetOrStartParse(string path, float extraOffsetMs, bool background, out bool reused)
        {
            if (!float.IsFinite(extraOffsetMs))
                extraOffsetMs = 0f;
            string key = CacheKey(path, extraOffsetMs);
            Task<ParsedChart> task;
            TaskCompletionSource<ParsedChart> syncTcs = null;
            lock (_cacheLock)
            {
                if (_cache.TryGetValue(key, out task))
                {
                    if (!task.IsFaulted && !task.IsCanceled)
                    {
                        // LRU 갱신: 재플레이 중인 현재 곡이 FIFO 순번으로 먼저 밀리지 않게 뒤로 보낸다
                        _cacheOrder.Remove(key);
                        _cacheOrder.Add(key);
                        reused = true;
                        return task;
                    }
                    _cache.Remove(key); // 실패한 파싱 작업은 즉시 캐시에서 비워 재시도 허용(v0.3.17)
                    _cacheOrder.Remove(key);
                }
                EvictOldestIfFull();

                if (background)
                {
                    Task<ParsedChart> bgTask = null;
                    bgTask = Task.Run(() =>
                    {
                        try
                        {
                            return ChartModel.Parse(path, extraOffsetMs);
                        }
                        catch
                        {
                            lock (_cacheLock)
                            {
                                if (_cache.TryGetValue(key, out var cur) && ReferenceEquals(cur, bgTask))
                                {
                                    _cache.Remove(key);
                                    _cacheOrder.Remove(key);
                                }
                            }
                            throw;
                        }
                    });
                    // 프리페치 호출자가 반환 Task를 버려도 깨진 차트 예외가 UnobservedTaskException으로 GC에 남지 않게 관찰 처리(LoadFromFile 대기자는 그대로 예외 수신)
                    bgTask.ContinueWith(static t => _ = t.Exception,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                    task = bgTask;
                }
                else
                {
                    syncTcs = new TaskCompletionSource<ParsedChart>(TaskCreationOptions.RunContinuationsAsynchronously);
                    task = syncTcs.Task;
                }
                _cache[key] = task;
                _cacheOrder.Add(key);
            }

            reused = false;
            if (syncTcs != null)
            {
                try
                {
                    syncTcs.SetResult(ChartModel.Parse(path, extraOffsetMs));
                }
                catch (Exception ex)
                {
                    lock (_cacheLock)
                    {
                        if (_cache.TryGetValue(key, out var cur) && ReferenceEquals(cur, task))
                        {
                            _cache.Remove(key);
                            _cacheOrder.Remove(key);
                        }
                    }
                    syncTcs.SetException(ex);
                }
            }
            return task;
        }

        /// <summary>
        /// 선곡 화면에서 커서가 곡에 올라갔을 때 부른다. 본게임 로딩 때는 캐시된 결과만 Il2Cpp로 옮기면 된다.
        /// 실패는 조용히 무시한다(본 로딩에서 다시 시도하며, 그때 오류를 로그로 남긴다).
        /// </summary>
        public static void Prefetch(string path, float extraOffsetMs)
        {
            if (string.IsNullOrEmpty(path))
                return;
            try { GetOrStartParse(path, extraOffsetMs, background: true, out _); }
            catch { }
        }

        public static Step_t LoadFromFile(string path, float extraOffsetMs)
        {
            var total = Stopwatch.StartNew();
            var task = GetOrStartParse(path, extraOffsetMs, background: false, out bool reused);
            bool wasRunning = reused && !task.IsCompleted;
            ParsedChart chart = task.GetAwaiter().GetResult(); // 파싱 예외는 원래 예외 그대로 호출자에게 간다
            double waitMs = total.Elapsed.TotalMilliseconds;

            // 백그라운드에서 모아 둔 파서 로그는 처음 쓸 때 한 번만 메인 스레드에서 출력한다
            lock (chart.Logs)
            {
                foreach (var (warn, text) in chart.Logs)
                {
                    if (warn) Mod.Log?.Warning(text);
                    else Mod.Log?.Msg(text);
                }
                chart.Logs.Clear();
            }

            var build = Stopwatch.StartNew();
            Step_t step = BuildStep(chart, out int noteObjects);
            double buildMs = build.Elapsed.TotalMilliseconds;
            LastNoteCount = chart.NoteCount;

            string source = !reused ? $"즉시 파싱 {chart.ParseMs:0.0}ms"
                : wasRunning ? $"미리 읽던 파싱 대기 {waitMs:0.0}ms"
                : $"캐시 사용(파싱 {chart.ParseMs:0.0}ms는 이미 끝남)";
            Mod.Log?.Msg($"[ChartPerf] '{Path.GetFileName(path)}' {source}, Il2Cpp 구성 {buildMs:0.0}ms (노트 {LastNoteCount}개, 행 {chart.TotalRows}, 노트 객체 {noteObjects}), 합계 {total.Elapsed.TotalMilliseconds:0.0}ms");
            return step;
        }

        /// <summary>
        /// 차트 파일이 없는 뼈대 테스트 폴더용 빈 Step_t 생성 (노트 0개, BGM/BGA 테스트용).
        /// </summary>
        public static Step_t CreateEmptyStep(int laneCount = 5, float bpm = 120f, float durationSeconds = 300f)
        {
            laneCount = Math.Max(1, laneCount);
            if (!float.IsFinite(bpm) || bpm <= 0f) bpm = 120f;
            if (!float.IsFinite(durationSeconds) || durationSeconds <= 0f) durationSeconds = 300f;
            LastNoteCount = 0;
            return BuildStep(ChartModel.CreateEmpty(laneCount, bpm, durationSeconds), out _);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint PackedFor(char ch)
        {
            switch (ch)
            {
                case 'X': case 'x': return DW_TAP;
                case 'M': case 'm': return DW_HOLD_HEAD;
                case 'H': case 'h': return DW_HOLD_BODY;
                case 'W': case 'w': return DW_HOLD_TAIL;
                default: return DW_EMPTY;
            }
        }

        private static Step_t BuildStep(ParsedChart chart, out int noteObjects)
        {
            if (chart == null)
                throw new ArgumentNullException(nameof(chart));

            int laneCount = Math.Max(1, chart.LaneCount);
            var blocks = chart.Blocks ?? new List<ChartBlock>();
            noteObjects = 0;

            var step = new Step_t
            {
                nNoteOffset = 0,
                nNote = laneCount,
                bDirect = 0,
                nBlock = blocks.Count
            };

            var ilBlocks = new Il2CppReferenceArray<Block>(blocks.Count);
            string emptyRowPattern = new string('.', laneCount);
            float curTimeMs = 0f;

            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var b = blocks[bi];
                // ChartModel이 Split≥1·BPM 유한값으로 고정하지만, 파서가 바뀌어도 0 나누기·NaN 시각이 게임으로 넘어가지 않게 한 번 더 막는다(v0.3.36)
                int split = Math.Max(1, b?.Split ?? 1);
                float bpm = b != null && float.IsFinite(b.Bpm) && b.Bpm > 0f ? b.Bpm : 120f;
                float delayMs = b != null && float.IsFinite(b.DelayMs) ? b.DelayMs : 0f;
                float msPerLine = 60000f / Math.Max(0.001f, split * bpm);
                float startMs = curTimeMs + delayMs;
                if (!float.IsFinite(startMs)) startMs = curTimeMs;
                float msGap = delayMs / Math.Max(0.001f, split * msPerLine);
                if (!float.IsFinite(msGap)) msGap = 0f;
                var rows = b?.Rows;
                int rowCount = rows?.Count ?? 0;

                var div = new Div
                {
                    msStart = startMs,
                    _BPM = msPerLine, // StepLoader.LoadUserStep 규약: +0x14 필드에 msPerLine 저장
                    BeatPerLine = 1f / split,
                    _msGap = msGap,
                    Speed = 1f,
                    nBeatSplit = (byte)Math.Clamp(split, 1, 255),
                    nBeatPerMeasure = (byte)Math.Clamp(b?.Beat ?? 4, 1, 255),
                    bmFlags = 0,
                    nLine = rowCount
                };

                var lineList = new Il2CppSystem.Collections.Generic.List<Il2CppReferenceArray<Note>>(rowCount);

                for (int ri = 0; ri < rowCount; ri++)
                {
                    string rowStr = rows[ri];
                    int rowLen = rowStr?.Length ?? 0;
                    var noteArr = new Il2CppReferenceArray<Note>(laneCount);
                    if (rowLen == 0 || (rowLen == laneCount && string.Equals(rowStr, emptyRowPattern, StringComparison.Ordinal)))
                    {
                        for (int c = 0; c < laneCount; c++)
                        {
                            var note = new Note();
                            note.dw = DW_EMPTY;
                            noteArr[c] = note;
                        }
                    }
                    else
                    {
                        for (int c = 0; c < laneCount; c++)
                        {
                            // mExtra(+0x14)는 새 객체에서 이미 0이다. dw 한 번으로 mAttr·mVisualEffect·mBank_Param을 쓴다.
                            var note = new Note();
                            note.dw = PackedFor(c < rowLen ? rowStr[c] : '.');
                            noteArr[c] = note;
                        }
                    }
                    noteObjects += laneCount;
                    lineList.Add(noteArr);
                }

                div.pLine = lineList;

                var block = new Block
                {
                    DivSel = 0,
                    nDiv = 1
                };
                var divArr = new Il2CppReferenceArray<Div>(1);
                divArr[0] = div;
                block.pDiv = divArr;

                ilBlocks[bi] = block;
                float nextTimeMs = startMs + (rowCount * msPerLine);
                curTimeMs = float.IsFinite(nextTimeMs) ? nextTimeMs : curTimeMs;
            }

            step.pBlock = ilBlocks;
            return step;
        }
    }
}
