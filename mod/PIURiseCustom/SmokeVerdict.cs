using System.Collections.Generic;
using System.Globalization;

namespace PIURiseCustom
{
    /// <summary>무인 점검이 인게임에서 잰 값. 게임 객체를 담지 않는다(단위 테스트 대상).</summary>
    internal sealed class SmokeSample
    {
        public int Round;                   // 1 = 선곡에서 시작, 2 = 결과창 「다시 하기」로 시작
        public bool ChartInjected;          // Step.Load Postfix가 이번 스테이지에서 주입까지 끝냈는가
        public int NoteCount;               // 주입한 채보의 실제 노트 수(게임의 StepNoteCount는 레인 수라 쓰지 않는다)
        public bool BgmInjected;            // 본게임 음원을 커스텀 파일로 넘겼는가
        public double BgmBefore = -1, BgmAfter = -1; // 약 1초 간격으로 읽은 재생 위치(초)
        public bool BgaExpected;            // 곡 폴더에 BGA가 있는가
        public bool BgaUrlOk, BgaPlaying;
        public int Perfect, Great, Good, Bad, Miss;
        public int Judged => Perfect + Great + Good + Bad + Miss;
        // 놓친 노트가 모드 탓인지 PC가 잠깐 멈춘 탓인지 가리는 기록. 합격 여부에는 쓰지 않는다.
        public FrameHitch Longest;
        public FrameHitch FirstMiss;        // 첫 BAD/MISS가 난 프레임 (없으면 기본값)
    }

    /// <summary>한 프레임의 길이와 그때의 음악 위치.</summary>
    internal readonly struct FrameHitch
    {
        internal readonly double Ms, MusicSeconds;
        internal FrameHitch(double ms, double musicSeconds) { Ms = ms; MusicSeconds = musicSeconds; }
    }

    /// <summary>무인 점검의 합격·불합격 판정. 어떤 단계가 깨졌는지 한 줄로 읽히게 이유를 모은다.</summary>
    internal static class SmokeVerdict
    {
        internal const double MinBgmAdvanceSeconds = 0.5;

        internal static List<string> Problems(SmokeSample s)
        {
            var list = new List<string>();
            if (s == null)
            {
                list.Add("측정값 없음");
                return list;
            }
            if (!s.ChartInjected) list.Add("채보 주입 안 됨");
            if (s.NoteCount <= 0) list.Add("채보에 노트가 없음");
            if (!s.BgmInjected) list.Add("커스텀 음원 주입 안 됨");
            if (!(s.BgmBefore >= 0 && s.BgmAfter - s.BgmBefore >= MinBgmAdvanceSeconds)) list.Add("음악이 흐르지 않음");
            if (s.BgaExpected && !s.BgaUrlOk) list.Add("BGA가 곡 폴더 영상이 아님");
            else if (s.BgaExpected && !s.BgaPlaying) list.Add("BGA가 멈춰 있음");
            if (s.NoteCount > 0 && s.Judged == 0) list.Add("판정이 한 번도 나지 않음");
            // 자동 연주(PERFECT 주입)인데 놓친 노트가 있으면 채보 시각이나 자동 연주 훅이 어긋난 것이다
            if (s.Bad + s.Miss > 0) list.Add($"자동 연주인데 BAD/MISS {s.Bad + s.Miss}개");
            return list;
        }

        internal static string Describe(SmokeSample s)
        {
            if (s == null) return "측정값 없음";
            string bga = !s.BgaExpected ? "없음" : s.BgaUrlOk && s.BgaPlaying ? "재생 중" : "이상";
            string line = string.Format(CultureInfo.InvariantCulture,
                "{0}회차: 노트 {1}개 · 음악 {2:0.0}→{3:0.0}초 · BGA {4} · 판정 P{5}/G{6}/g{7}/B{8}/M{9}",
                s.Round, s.NoteCount, s.BgmBefore, s.BgmAfter, bga, s.Perfect, s.Great, s.Good, s.Bad, s.Miss);
            if (s.Longest.Ms > 0)
                line += string.Format(CultureInfo.InvariantCulture, " · 가장 긴 프레임 {0:0}ms(음악 {1:0.0}초)", s.Longest.Ms, s.Longest.MusicSeconds);
            if (s.FirstMiss.Ms > 0)
                line += string.Format(CultureInfo.InvariantCulture, " · 첫 BAD/MISS 때 프레임 {0:0}ms(음악 {1:0.0}초)", s.FirstMiss.Ms, s.FirstMiss.MusicSeconds);
            return line;
        }
    }
}
