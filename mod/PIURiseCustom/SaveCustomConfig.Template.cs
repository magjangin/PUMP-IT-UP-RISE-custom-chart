namespace PIURiseCustom
{
    internal static partial class SaveCustomConfig
    {
        /// <summary>config.txt가 없을 때 만드는 기본 파일. 새 키는 여기에 더하면 옛 파일에도 자동으로 붙는다.</summary>
        private const string DefaultTemplate =
@"# PIURiseCustom 모드 설정 파일 (SaveCustomKey/config.txt)
# Sixtar Gate: STARTRAIL / DEFLATE 통합 규격과 호환됩니다.
# 저장하면 다음 곡(플레이 씬에 들어갈 때)부터 적용됩니다. 게임을 다시 켤 필요는 없습니다.
# 켜기/끄기 값: 1/0, true/false, 켜짐/꺼짐, on/off 모두 됩니다. # 또는 // 로 시작하는 줄은 주석입니다.

# ===== [기본 / 오프라인] =====
OfflineMode=1
CustomEnabled=1
CustomChartOffsetMs=0
# 오프라인 모드에서 공식 DLC 곡을 전부 소유한 것으로 처리 (0=끔: DLC 없음으로 처리, 1=켬). 게임을 다시 켜야 적용
UnlockAllDlc=0
# 게임을 켤 때 나오는 경고문·로고·오프닝 영상(약 40초)을 자동으로 넘김 (0=끔, 1=켬). 게임을 다시 켜야 적용
SkipIntro=0

# ===== [플레이] =====
AutoPlay=0
AllPerfect=0
BlockSave=1
MaxScore=1000000

# ===== [판정바] =====
EnableJudgmentBar=1
JudgmentBarVertical=1
JudgmentBarShape=0
JudgmentBarRangeShape=-1
JudgmentBarSide=Center

# ===== [키뷰어] =====
EnableKeyViewer=1
KeyViewerPressedColor=#26BFD9D9
KeyViewerNormalColor=#141414A6
KeyViewerGatePressedColor=#FF4081E6

# ===== [노트 흔들림] =====
NoteSway=0
NoteSwayAmplitude=20
NoteSwaySpeed=0.8
NoteSwayDamping=1
NoteSwayDampingTime=0.4

# ===== [노트 속도 카오스] =====
NoteSpeedChaos=0
NoteSpeedChaosMin=0.6
NoteSpeedChaosMax=1.8
NoteSpeedChaosPerLane=1

# ===== [커스텀 노트 스킨] =====
CustomNotes=0

# ===== [서든 / 히든] =====
Sudden=0
Hidden=0
LaneCoverSoftness=24

# ===== [페이드 인 / 페이드 아웃] =====
FadeIn=0
FadeInStart=100
FadeInLength=20
FadeOut=0
FadeOutStart=20
FadeOutLength=20

# ===== [커스텀 곡 마라톤] =====
CustomMarathon=0
CustomMarathonAutoNext=0

# ===== [진단] =====
LaneCoverDebug=0
# 무인 점검: 1로 두고 게임을 켜면 커스텀 곡을 자동으로 두 번 플레이해 보고 로그에 [SmokeTest] PASS/FAIL을 남김(소리 끔). 평소엔 0
SmokeTest=0
";
    }
}
