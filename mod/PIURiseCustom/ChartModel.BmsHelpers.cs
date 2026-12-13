using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PIURiseCustom
{
    internal static partial class ChartModel
    {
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
