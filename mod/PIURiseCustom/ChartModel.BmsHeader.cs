using System;
using System.Collections.Generic;
using System.Globalization;

namespace PIURiseCustom
{
    internal static partial class ChartModel
    {
        // 슬롯 정의와 앞 글자가 같지만 슬롯이 아닌 지시어(#BPMMAX, #STOPVOL, #WAVCMD …)
        private static readonly string[] BpmDirectives = { "MAX", "MIN", "CMD" };
        private static readonly string[] StopDirectives = { "MAX", "MIN", "CMD", "VOL", "PAN" };
        private static readonly string[] WavDirectives = { "CMD", "VOL", "PAN" };

        private static readonly char[] OtherBlanks = { '\t', '\u3000', '\u00A0' };

        private sealed class BmsHeader
        {
            public double BaseBpm = 120.0;
            public readonly Dictionary<string, double> ExtBpm = new(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, double> ExtStop = new(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> HoldStartWavIds = new(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> HoldEndWavIds = new(StringComparer.OrdinalIgnoreCase);
            public int WavKeyLen = 2; // 2자리(#WAV01) 기본, 3자리(#WAV001) 감지 시 자동 전환
            public int ExtBpmKeyLen = 2; // #BPM01 / #BPM001 (채널 08 토큰 길이). #WAV 자릿수와 따로 본다
            public int ExtStopKeyLen = 2; // #STOP01 / #STOP001 (채널 09 토큰 길이)

            // 데이터 라인은 헤더를 다 읽은 뒤 처리한다(v0.3.13). 예전엔 한 번에 읽어서, 헤더가 데이터 뒤에 오거나 섞인 파일에서
            // #WAV/#BPM 자릿수(토큰 길이)·확장 BPM 값·홀드 키음 이름을 아직 모르는 채로 앞쪽 데이터를 잘랐다.
            // 헤더가 앞에 모인 보통 파일은 처리 순서가 같아 결과도 같다.
            public readonly List<string> DataLines = new();
        }

        private static BmsHeader ReadBmsHeader(string[] lines)
        {
            var header = new BmsHeader();
            foreach (string rawLine in lines)
            {
                if (rawLine == null) continue;
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] != '#')
                    continue;
                // 탭·전각 공백으로 구분한 헤더(#BPM\t140, #WAV01\t홀드 시작.wav)도 공백과 똑같이 읽는다
                if (line.IndexOfAny(OtherBlanks) >= 0)
                    line = string.Join(" ", line.Split(OtherBlanks));

                // 데이터 라인(#MMMCC:DATA)이 대부분이므로 먼저 판별한다. 헤더(#BPM/#WAV …)는 7번째 글자가 ':'일 수 없다
                // (#BPMxx / #WAVxx 키는 6~7번째 자리에 공백이 오고, #BPM 140은 5번째가 공백).
                if (line.Length > 6 && line[6] == ':' && line.IndexOf(':') == 6)
                    header.DataLines.Add(line);
                else
                    ReadHeaderLine(header, line);
            }
            return header;
        }

        private static void ReadHeaderLine(BmsHeader header, string line)
        {
            // 헤더: #BPM 140
            if (line.StartsWith("#BPM ", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParsePositive(line.AsSpan(5), out double bpm))
                    header.BaseBpm = bpm;
            }
            // 확장 BPM: #BPM01 180.5 또는 #BPM001 180.5
            else if (TryReadSlot(line, "#BPM", BpmDirectives, out string key, out var value))
            {
                if (!TryParsePositive(value, out double bpm)) return;
                if (key.Length == 3) header.ExtBpmKeyLen = 3;
                header.ExtBpm[key] = bpm;
            }
            // STOP 정의: #STOP01 96 또는 #STOP001 96
            else if (TryReadSlot(line, "#STOP", StopDirectives, out key, out value))
            {
                if (!TryParsePositive(value, out double stop)) return;
                if (key.Length == 3) header.ExtStopKeyLen = 3;
                header.ExtStop[key] = stop;
            }
            // 키음 정의: #WAV06 / #WAV006 홀드 시작.wav, #WAV07 / #WAV007 홀드 끝.wav (2자리/3자리 모두 지원)
            else if (TryReadSlot(line, "#WAV", WavDirectives, out key, out value))
            {
                if (key.Length == 3) header.WavKeyLen = 3;
                // 같은 #WAVxx가 재정의되면 마지막 정의만 반영한다
                header.HoldStartWavIds.Remove(key);
                header.HoldEndWavIds.Remove(key);
                byte holdKind = ClassifyHoldWav(value);
                if (holdKind == NoteHoldStart)
                    header.HoldStartWavIds.Add(key);
                else if (holdKind == NoteHoldEnd)
                    header.HoldEndWavIds.Add(key);
            }
        }

        /// <summary>"#접두어 + 2~3자리 영숫자 슬롯 + 공백 + 값" 한 줄. 이름이 같은 자리에 오는 지시어(#WAVCMD 등)는 슬롯이 아니다.</summary>
        private static bool TryReadSlot(string line, string prefix, string[] directives, out string key, out ReadOnlySpan<char> value)
        {
            key = null;
            value = default;
            if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || line.Length <= prefix.Length + 2)
                return false;
            int space = line.IndexOf(' ');
            if (space != prefix.Length + 2 && space != prefix.Length + 3)
                return false;
            string slot = line.Substring(prefix.Length, space - prefix.Length);
            if (!IsValidBmsSlotKey(slot))
                return false;
            foreach (string directive in directives)
                if (slot.Equals(directive, StringComparison.OrdinalIgnoreCase))
                    return false;
            key = slot;
            value = line.AsSpan(space + 1).Trim();
            return true;
        }

        private static bool TryParsePositive(ReadOnlySpan<char> text, out double value) =>
            double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value) && value > 0;
    }
}
