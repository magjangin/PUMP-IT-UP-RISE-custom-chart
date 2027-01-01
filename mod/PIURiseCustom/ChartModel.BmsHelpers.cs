using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;

namespace PIURiseCustom
{
    internal static partial class ChartModel
    {
        // 게임 블록에 적는 BPM 범위와 UCS 분할 상한
        private const double MinBlockBpm = 0.1, MaxBlockBpm = 999.0;
        private const int MaxBlockSplit = 128;

        /// <summary>시각을 셀 때 쓰는 BPM. 999를 넘어도 깎지 않는다(깎으면 그 구간이 길어져 뒤의 노트가 전부 밀린다).</summary>
        private static double TimingBpm(double bpm) => Math.Clamp(bpm, MinBlockBpm, MaxBlockBpm * MaxBlockSplit);

        /// <summary>999 이하로 만들려면 BPM을 몇으로 나눠야 하나.</summary>
        private static int TempoDivisor(double bpm) => bpm > MaxBlockBpm ? (int)Math.Min(Math.Ceiling(bpm / MaxBlockBpm), MaxBlockSplit) : 1;

        /// <summary>이 분할로는 999를 넘는 BPM을 시각 손실 없이 적을 수 없는가(구간별 분할로 넘겨야 하는가).</summary>
        private static bool ExceedsBlockTempo(double baseBpm, List<(int measure, double frac, double bpm)> bpmChanges, int split)
        {
            if (TempoDivisor(TimingBpm(baseBpm)) * split > MaxBlockSplit) return true;
            foreach (var b in bpmChanges)
                if (TempoDivisor(TimingBpm(b.bpm)) * split > MaxBlockSplit) return true;
            return false;
        }

        /// <summary>
        /// 블록에 적을 BPM과 분할. 행 하나의 길이는 60000/(BPM×분할)이라, 999를 넘는 BPM은 BPM을 k로 나누고 분할을 k배 하면 시각이 그대로다.
        /// 분할이 상한(128)에 걸려 다 못 나누면 남는 차이는 다음 블록의 DelayMs가 메운다.
        /// </summary>
        private static (float Bpm, int Split) BlockTempo(double bpm, int split)
        {
            int k = Math.Min(TempoDivisor(bpm), Math.Max(1, MaxBlockSplit / split));
            return ((float)Math.Clamp(bpm / k, MinBlockBpm, MaxBlockBpm), split * k);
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
            // "hold 시작"은 STARGAZER 차트의 표기다. 차트를 옮겨 와도 롱노트로 읽는다(커스텀 모드 네 곳이 같은 이름을 받는다).
            if (norm.IndexOf("홀드시작", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("hold시작", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("holdstart", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("longstart", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("lnstart", StringComparison.OrdinalIgnoreCase) >= 0)
                return NoteHoldStart;
            if (norm.IndexOf("홀드끝", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("hold끝", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("holdend", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("longend", StringComparison.OrdinalIgnoreCase) >= 0 ||
                norm.IndexOf("lnend", StringComparison.OrdinalIgnoreCase) >= 0)
                return NoteHoldEnd;
            return NoteTap;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsValidBmsSlotKey(string key)
        {
            if (key.Length != 2 && key.Length != 3)
                return false;
            if (IsZeroToken(key.AsSpan()))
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

        /// <summary>BMS 본문(#mmmcc:…)에서 모은 값. 정렬·시각 계산 전의 날것이다.</summary>
        private sealed class BmsBody
        {
            private readonly KeyValuePair<string, double>[] _extBpm, _extStop;
            private readonly string[] _holdStartKeys, _holdEndKeys;
            private readonly int _wavKeyLen, _extBpmKeyLen, _extStopKeyLen;

            public readonly Dictionary<int, double> MeasureLen = new();
            public readonly List<BmsNote> Notes = new();
            public readonly List<(int measure, double frac, int rank, int order, double bpm)> BpmChanges = new();
            public readonly List<(int measure, double frac, int order, double stopVal)> StopChanges = new();
            public int MaxMeasure;
            public int IgnoredMask;

            public BmsBody(BmsHeader header)
            {
                _extBpm = ToBpmArray(header.ExtBpm);
                _extStop = ToBpmArray(header.ExtStop);
                _holdStartKeys = ToKeyArray(header.HoldStartWavIds);
                _holdEndKeys = ToKeyArray(header.HoldEndWavIds);
                _wavKeyLen = header.WavKeyLen;
                _extBpmKeyLen = header.ExtBpmKeyLen;
                _extStopKeyLen = header.ExtStopKeyLen;
                foreach (string dataLine in header.DataLines)
                    AddLine(dataLine);
            }

            private void AddLine(string line)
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
                        MeasureLen[measure] = Math.Clamp(ratio, 0.001, 64.0);
                    return;
                }

                char timing = c0 == '0' && c1 is '3' or '8' or '9' ? c1 : '\0';
                int lane = MapBmsChannelToPiuLane(c0, c1);
                if (timing == '\0' && lane < 0)
                {
                    // 쓰지 않는 채널은 토큰을 자르지도, MaxMeasure를 늘리지도 않는다. 단 차트 의미가 있는 채널은 진단용으로 표시한다(v0.3.28)
                    IgnoredMask |= IgnoredChannelFlag(c0, c1);
                    return;
                }

                if (measure > MaxMeasure) MaxMeasure = measure;

                int tokLen = TokenLength(timing, data.Length);
                int count = data.Length / tokLen;
                for (int i = 0; i < count; i++)
                {
                    ReadOnlySpan<char> tok = data.Slice(i * tokLen, tokLen);
                    if (!IsZeroToken(tok)) // 빈 칸("00")은 건너뛴다
                        AddToken(timing, lane, measure, (double)i / count, tok);
                }
            }

            /// <summary>
            /// 토큰 길이: 03(16진 BPM)은 항상 2자리, 08은 #BPMxx 자릿수, 09는 #STOPxx 자릿수, 나머지는 #WAVxx 자릿수.
            /// 예전엔 3자리 #WAV 차트에서 03 채널 "780000"을 "780"/"000"으로 잘라 BPM 1920으로 읽었다.
            /// </summary>
            private int TokenLength(char timing, int dataLength)
            {
                int keyLen = timing switch
                {
                    '3' => 2,
                    '8' => _extBpmKeyLen,
                    '9' => _extStopKeyLen,
                    _ => _wavKeyLen,
                };
                return keyLen == 3 && dataLength % 3 == 0 ? 3 : 2;
            }

            private void AddToken(char timing, int lane, int measure, double frac, ReadOnlySpan<char> tok)
            {
                switch (timing)
                {
                    case '3':
                        if (TryParseHexByteStrict(tok, out int hexBpm) && hexBpm > 0)
                            BpmChanges.Add((measure, frac, 0, BpmChanges.Count, hexBpm));
                        break;
                    case '8':
                        if (TryGetSpan(_extBpm, tok, out double extBpm))
                            BpmChanges.Add((measure, frac, 1, BpmChanges.Count, extBpm));
                        break;
                    case '9':
                        if (TryGetSpan(_extStop, tok, out double stopVal) && stopVal > 0)
                            StopChanges.Add((measure, frac, StopChanges.Count, stopVal));
                        else
                            IgnoredMask |= IgnoredStop;
                        break;
                    default:
                        byte kind = NoteTap;
                        if (ContainsSpan(_holdStartKeys, tok)) kind = NoteHoldStart;
                        else if (ContainsSpan(_holdEndKeys, tok)) kind = NoteHoldEnd;
                        Notes.Add(new BmsNote { Measure = measure, Lane = lane, Frac = frac, Kind = kind, Order = Notes.Count });
                        break;
                }
            }
        }

        private static int IgnoredChannelFlag(char c0, char c1)
        {
            if (c1 < '1' || c1 > '9') return 0;
            return c0 switch
            {
                '2' => IgnoredP2,
                '5' or '6' => IgnoredLnChannel,
                '1' when c1 >= '5' && c1 != '6' => IgnoredExtraLane,
                _ => 0,
            };
        }

        /// <summary>
        /// 변속 이벤트를 마디·박자·채널 우선순위(03 &lt; 08)·파일 순으로 정렬하고,
        /// 실제로 BPM이 바뀌는 이벤트만 남긴다. 결과가 비어 있으면 비변속(고정 BPM) 곡이다.
        /// </summary>
        private static List<(int measure, double frac, double bpm)> FilterEffectiveBpmChanges(
            double baseBpm,
            List<(int measure, double frac, int rank, int order, double bpm)> rawBpmChanges)
        {
            var result = new List<(int measure, double frac, double bpm)>();
            if (rawBpmChanges == null || rawBpmChanges.Count == 0)
                return result;

            rawBpmChanges.Sort((a, b) =>
            {
                int cmp = a.measure.CompareTo(b.measure);
                if (cmp != 0) return cmp;
                cmp = a.frac.CompareTo(b.frac);
                if (cmp != 0) return cmp;
                cmp = a.rank.CompareTo(b.rank);
                return cmp != 0 ? cmp : a.order.CompareTo(b.order);
            });

            var collapsed = new List<(int measure, double frac, double bpm)>(rawBpmChanges.Count);
            foreach (var bc in rawBpmChanges)
            {
                if (collapsed.Count > 0 && collapsed[^1].measure == bc.measure && Math.Abs(collapsed[^1].frac - bc.frac) < 1e-9)
                    collapsed[^1] = (bc.measure, bc.frac, bc.bpm);
                else
                    collapsed.Add((bc.measure, bc.frac, bc.bpm));
            }

            double curBpm = baseBpm;
            foreach (var bc in collapsed)
            {
                if (Math.Abs(bc.bpm - curBpm) > 1e-6)
                {
                    result.Add(bc);
                    curBpm = bc.bpm;
                }
            }
            return result;
        }

        private const int IgnoredStop = 1, IgnoredP2 = 2, IgnoredLnChannel = 4, IgnoredExtraLane = 8;

        // 무시한 채널 중 플레이 결과가 달라지는 것만 한 줄로 알린다(STOP은 이후 노트 타이밍이 밀림, 2P/LN/추가 레인은 노트 누락).
        private static void ReportIgnoredChannels(string fileName, int mask, out string warn)
        {
            warn = null;
            if (mask == 0) return;
            var parts = new List<string>(4);
            if ((mask & IgnoredStop) != 0) parts.Add("미정의 STOP(09) 토큰(정의 누락으로 정지 생략)");
            if ((mask & IgnoredP2) != 0) parts.Add("2P 레인(2x)");
            if ((mask & IgnoredLnChannel) != 0) parts.Add("표준 롱노트 채널(5x/6x, 키음 이름 방식만 지원)");
            if ((mask & IgnoredExtraLane) != 0) parts.Add("5키 밖 레인(15/17~19)");
            warn = $"[BMS Parser] '{fileName}' 지원하지 않는 채널을 무시했습니다: {string.Join(", ", parts)}";
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            return -1;
        }

        // NumberStyles.HexNumber는 선행/후행 공백을 허용하므로 2자리 16진수(채널 03)를 엄격히 파싱한다.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryParseHexByteStrict(ReadOnlySpan<char> tok, out int value)
        {
            if (tok.Length == 2)
            {
                int hi = HexVal(tok[0]);
                int lo = HexVal(tok[1]);
                if (hi >= 0 && lo >= 0)
                {
                    value = (hi << 4) | lo;
                    return true;
                }
            }
            value = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsZeroToken(ReadOnlySpan<char> tok)
        {
            for (int k = 0; k < tok.Length; k++)
                if (tok[k] != '0') return false;
            return true;
        }

        // STOP 길이(ms): 유한한 양수 #STOP 값이라도 저BPM(예: BPM 60, 1e307)에서는 곱셈이 +Infinity로 넘쳐
        // IsFinite 검사만으로 0ms로 버려질 수 있다 → 양의 무한대는 상한(999999ms)으로 클램프한다.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double ClampStopMs(double stopVal, double bpm)
        {
            if (double.IsNaN(stopVal) || stopVal <= 0.0 || double.IsNaN(bpm) || bpm <= 0.0)
                return 0.0;
            double delayMs = (stopVal / 192.0) * (240000.0 / bpm);
            if (double.IsNaN(delayMs) || delayMs <= 0.0)
                return 0.0;
            return double.IsPositiveInfinity(delayMs) ? 999999.0 : Math.Min(delayMs, 999999.0);
        }

        // 1박당 분할 후보 (4분 기준 4=16분, 12=셋잇단 16분, 48=192분 해상도 …). nBeatSplit은 byte, UCS Split 상한 128.
        private static readonly int[] SplitCandidates = { 4, 8, 12, 16, 24, 32, 48, 64, 96 };

        /// <summary>
        /// 노트·STOP·변속이 모두 행에 맞는 가장 작은 분할. 변속만 안 맞으면 블록 지연으로 메우므로(v0.4.6) 48 이상에서 다시 찾는다.
        /// 노트나 STOP이 맞는 분할이 없으면 0(구간마다 따로 고름, <see cref="BuildSegments"/>).
        /// </summary>
        private static int ChooseBeatSplit(
            List<BmsNote> notes,
            List<(int measure, double frac, double bpm)> bpmChanges,
            List<(int measure, double frac, int order, double stopVal)> stopChanges,
            double[] measureStartBeat)
        {
            // 직전 후보에서 어긋난 노트 인덱스(witness)를 다음 후보에서 먼저 검사해 5·7연음 차트의 반복 순회를 줄인다
            int witnessNote = 0;
            int notesOnly = 0;
            foreach (int s in SplitCandidates)
            {
                if (!FitsRow(notes[witnessNote].Beat, s))
                    continue;

                bool exact = true;
                for (int i = 0; i < notes.Count; i++)
                {
                    if (FitsRow(notes[i].Beat, s)) continue;
                    witnessNote = i;
                    exact = false;
                    break;
                }
                foreach (var st in stopChanges)
                {
                    if (!exact) break;
                    if ((uint)st.measure + 1u < (uint)measureStartBeat.Length)
                        exact = FitsRow(BeatOf(st.measure, st.frac, measureStartBeat), s);
                }
                if (!exact) continue;

                foreach (var b in bpmChanges)
                {
                    if (!exact) break;
                    if ((uint)b.measure + 1u < (uint)measureStartBeat.Length)
                        exact = FitsRow(BeatOf(b.measure, b.frac, measureStartBeat), s);
                }
                if (exact) return s;
                if (notesOnly == 0 && s >= 48) notesOnly = s;
            }
            return notesOnly;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool FitsRow(double beat, int split)
        {
            double v = beat * split;
            return Math.Abs(v - Math.Round(v)) <= 1e-4;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
