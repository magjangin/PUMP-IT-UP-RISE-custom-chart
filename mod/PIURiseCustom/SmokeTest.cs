using System;
using System.Collections.Generic;
using System.IO;
using Il2Cpp;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PIURiseCustom
{
    /// <summary>
    /// 무인 실기 점검 (config.txt <c>SmokeTest=1</c>, 기본 꺼짐).
    ///
    /// 게임이 업데이트될 때마다 "빌드는 되는데 게임 안에서만 깨지는" 일이 반복돼, 사람 손 없이 한 바퀴를 돌려 본다.
    /// 타이틀 → 모드 선택(워밍업) → 선곡의 CUSTOM 탭 → 커스텀 곡 플레이 → 결과창 → 「다시 하기」 → 결과창 → 선곡 복귀.
    /// 화면을 넘길 때는 버튼이 부르는 게임 메서드를 그대로 부르므로 사람이 하는 것과 같은 길을 지난다.
    /// 끝나면 <c>[SmokeTest] PASS</c> 또는 <c>[SmokeTest] FAIL</c> 한 줄을 남긴다. 실행·설정 복원은 <c>tools/smoke.ps1</c>이 한다.
    ///
    /// 켜져 있는 동안: 자동 연주·기록 저장 차단을 강제하고(SaveCustomConfig), 게임 소리와 키보드·마우스 입력을 끄고, 창이 뒤에 있어도 돌게 한다.
    /// 서버로 아무것도 보내지 않도록 OfflineMode=1일 때만 동작한다.
    /// </summary>
    internal static class SmokeTest
    {
        private enum Step { Intro, Title, ModeSelect, Station, SongHold, StageStart, Playing, Result, Back, Done }

        private const float TickSeconds = 0.25f;
        private const float IntroTimeout = 240f;   // 오랜만에 켜면 HDD에서 첫 장면 2.7GB를 읽느라 1분 넘게 걸린다
        private const float ScreenTimeout = 60f;
        private const float UiSettleSeconds = 1.5f;
        private const float SongHoldSeconds = 4f;  // 사람이 곡을 고르고 시작을 누르기까지(미리듣기·미리보기 영상 로드)
        private const float FirstProbeSeconds = 12f, ReplayProbeSeconds = 6f;
        private const float JudgeWaitSeconds = 45f; // 첫 노트가 늦게 나오는 채보를 기다리는 한도
        private const float ResultHoldSeconds = 4f, ResultInputWaitSeconds = 30f;
        private const int MaxChannelTries = 3;

        internal static bool Enabled { get; private set; }

        private static Step _step;
        private static float _nextTick, _stepStart, _deadline, _startedAt;
        private static int _round, _channelTries;
        private static bool _stageStarted, _chartInjected, _bgmInjected, _resultShown;
        private static float _playingSince = -1f, _probeAt = -1f, _resultReadyAt = -1f;
        private static float _savedVolume = -1f;
        private static string _songId, _lastError;
        private static SmokeSample _sample;
        private static double _lastFrameAt;     // 플레이 중 직전 프레임 시각(0 = 아직 없음)
        private static FrameHitch _longestFrame, _firstMissFrame;
        private static readonly List<string> _notes = new();
        private static readonly List<InputDevice> _lockedDevices = new();

        /// <summary>설정을 읽은 뒤(부팅 때) 한 번 부른다.</summary>
        internal static void Init()
        {
            if (!SaveCustomConfig.SmokeTest)
                return;
            if (!SaveCustomConfig.OfflineMode || !SaveCustomConfig.CustomEnabled)
            {
                Mod.Log?.Warning("[SmokeTest] FAIL — OfflineMode=1, CustomEnabled=1일 때만 돌릴 수 있습니다(서버로 기록을 보내지 않기 위함)");
                return;
            }
            Enabled = true;
            // 첫 프레임 전에 창이 뒤로 가도 멈추지 않게 미리 켠다 (tools/smoke.ps1이 창을 뒤로 보낸다)
            try { Application.runInBackground = true; }
            catch (Exception ex) { Mod.Log?.Warning($"[SmokeTest] 뒤에서 돌기 설정 실패: {ex.Message}"); }
            Mod.Log?.Msg("[SmokeTest] 무인 점검을 시작합니다. 자동 연주·소리 끔·저장 차단으로 커스텀 곡을 두 번 플레이합니다(config.txt SmokeTest=1).");
            Go(Step.Intro, IntroTimeout);
            _startedAt = _stepStart;
        }

        // ===== 훅에서 알려 주는 사건 (꺼져 있으면 정적 bool 하나만 읽는다) =====
        internal static void OnChartInjected() { if (Enabled) _chartInjected = true; }
        internal static void OnMainBgmInjected() { if (Enabled) _bgmInjected = true; }
        internal static void OnStageStarted() { if (Enabled) _stageStarted = true; }
        internal static void OnResultShown() { if (Enabled) _resultShown = true; }

        internal static void OnUpdate()
        {
            if (!Enabled || _step == Step.Done)
                return;
            if (_step == Step.Playing)
                TrackFrame();
            float now = Time.realtimeSinceStartup;
            if (now < _nextTick)
                return;
            _nextTick = now + TickSeconds;
            try
            {
                KeepQuiet();
                Tick(now);
                _lastError = null;
            }
            catch (Exception ex)
            {
                // 화면이 바뀌는 순간의 일시적 예외일 수 있어 시간 초과까지 다시 시도하고, 계속되면 마지막 예외를 이유로 남긴다
                _lastError = $"{ex.GetType().Name}: {ex.Message}";
            }
            if (_step != Step.Done && now > _deadline)
                Fail($"'{StepName(_step)}' 단계에서 {_deadline - _stepStart:0}초를 넘겼습니다 ({DescribeScreen()}){(_lastError != null ? $" — 마지막 예외 {_lastError}" : "")}");
        }

        private static void Tick(float now)
        {
            float elapsed = now - _stepStart;
            switch (_step)
            {
                case Step.Intro:
                {
                    // 경고문·로고·오프닝은 IntroSkipper가 넘긴다(점검 중에는 SkipIntro 설정과 상관없이 켜짐)
                    if (UnityEngine.Object.FindObjectOfType<TitleMain>() != null) Go(Step.Title, ScreenTimeout);
                    return;
                }
                case Step.Title:
                {
                    // 타이틀은 점검 일정 확인 콜백이 온 뒤(_maintenanceCheck)에만 키 입력을 받는다
                    var title = UnityEngine.Object.FindObjectOfType<TitleMain>();
                    if (title == null || !title._maintenanceCheck)
                        return;
                    StateManager.Instance.SetState(new State_009_ModeSelect());
                    Go(Step.ModeSelect, ScreenTimeout);
                    return;
                }
                case Step.ModeSelect:
                {
                    var ui = UnityEngine.Object.FindObjectOfType<ModeSelectMainUI>();
                    if (ui == null || elapsed < UiSettleSeconds || ui._isMoving || ui._isTransitioning)
                        return;
                    if (ui._centerModeIndex != 0) { ui.OnSlotClickedByMouse(0); return; } // 0 = 워밍업
                    ui.OnConfirmPressed();
                    Go(Step.Station, ScreenTimeout);
                    return;
                }
                case Step.Station:
                {
                    var st = ReadyStation();
                    if (st == null || elapsed < UiSettleSeconds)
                        return;
                    if (st.CurChannel != CustomChannelPatches.CUSTOM_CHANNEL)
                    {
                        if (_channelTries > 0 && elapsed < UiSettleSeconds + _channelTries * 5f)
                            return;
                        if (++_channelTries > MaxChannelTries) { Fail($"CUSTOM 탭으로 옮겨지지 않았습니다(지금 채널 {st.CurChannel})"); return; }
                        st.OnChannelBoxClicked(CustomChannelPatches.CUSTOM_CHANNEL);
                        return;
                    }
                    if (!CustomPackManager.IsCatalogSongId(st.CurSongID))
                    {
                        var list = st._curlist;
                        if (list == null || list.Count == 0) { Fail("CUSTOM 탭에 곡이 없습니다"); return; }
                        st.OnSongBoxClicked(list[0].ContentID);
                        return;
                    }
                    _songId = st.CurSongID;
                    Go(Step.SongHold, ScreenTimeout);
                    return;
                }
                case Step.SongHold:
                {
                    if (elapsed < SongHoldSeconds)
                        return;
                    var st = ReadyStation();
                    if (st == null)
                        return;
                    if (!string.Equals(st.CurSongID, _songId, StringComparison.Ordinal)) { Fail($"고른 곡이 {_songId} → {st.CurSongID}로 바뀌었습니다"); return; }
                    NotePreview(st);
                    BeginRound(1);
                    st.DoConfirm();
                    return;
                }
                case Step.StageStart:
                {
                    var sc = StageController.Instance;
                    if (!_stageStarted || sc == null || !sc.GameStarted)
                        return;
                    _playingSince = now;
                    Go(Step.Playing, JudgeWaitSeconds + ScreenTimeout);
                    return;
                }
                case Step.Playing:
                    Probe(now);
                    return;
                case Step.Result:
                {
                    if (!_resultShown)
                        return;
                    if (_resultReadyAt < 0f)
                    {
                        // 결과 연출이 끝나면 게임이 입력 맵을 DanceGrade로 바꾼다(ResultUI.ActivateInput)
                        if (!ResultAcceptsInput() && elapsed < ResultInputWaitSeconds)
                            return;
                        _resultReadyAt = now;
                    }
                    if (now - _resultReadyAt < ResultHoldSeconds)
                        return;
                    var ui = UnityEngine.Object.FindObjectOfType<ResultUI>();
                    if (ui == null) { Fail("결과창이 사라졌습니다"); return; }
                    if (_round == 1)
                    {
                        BeginRound(2);
                        ui.DoReplay();
                    }
                    else
                    {
                        Go(Step.Back, ScreenTimeout);
                        ui.DoEscape();
                    }
                    return;
                }
                case Step.Back:
                {
                    var st = ReadyStation();
                    if (st == null || elapsed < UiSettleSeconds)
                        return;
                    if (!CustomPackManager.IsCatalogSongId(st.CurSongID)) { Fail($"선곡으로 돌아왔지만 커서가 커스텀 곡이 아닙니다({st.CurSongID})"); return; }
                    Pass(now);
                    return;
                }
            }
        }

        private static void BeginRound(int round)
        {
            _round = round;
            _stageStarted = _chartInjected = _bgmInjected = _resultShown = false;
            _playingSince = _probeAt = _resultReadyAt = -1f;
            _sample = null;
            _lastFrameAt = 0;
            _longestFrame = _firstMissFrame = default;
            Go(Step.StageStart, ScreenTimeout);
        }

        /// <summary>프레임이 길게 끊긴 때와 첫 BAD/MISS가 난 때를 적어 둔다. 둘이 겹치면 채보가 아니라 끊김 탓이다.</summary>
        private static void TrackFrame()
        {
            double at = HudMotion.Now();
            double ms = _lastFrameAt > 0 ? (at - _lastFrameAt) * 1000d : 0d;
            _lastFrameAt = at;
            bool firstMiss = _firstMissFrame.Ms <= 0 && Mod.JudgeCounts[3] + Mod.JudgeCounts[4] > 0;
            if (ms <= _longestFrame.Ms && !firstMiss)
                return;
            var frame = new FrameHitch(ms, AudioManager.Instance?.MusicPlayer?.GetPlaybackTimeSeconds() ?? -1);
            if (ms > _longestFrame.Ms) _longestFrame = frame;
            if (firstMiss) _firstMissFrame = frame;
        }

        /// <summary>곡이 시작되고 얼마 뒤 노트·음악·영상·판정을 재고, 이상이 없으면 곡 끝으로 넘긴다.</summary>
        private static void Probe(float now)
        {
            float played = now - _playingSince;
            var player = AudioManager.Instance?.MusicPlayer;
            if (player == null) { Fail("음악 재생기가 없습니다"); return; }

            if (_probeAt < 0f)
            {
                if (played < (_round == 1 ? FirstProbeSeconds : ReplayProbeSeconds))
                    return;
                if (Judged() == 0 && played < JudgeWaitSeconds)
                    return; // 첫 노트가 아직 안 나왔을 수 있다
                _probeAt = now;
                _sample = new SmokeSample { Round = _round, BgmBefore = player.GetPlaybackTimeSeconds() };
                return;
            }
            if (now - _probeAt < 1f)
                return;

            var s = _sample;
            s.BgmAfter = player.GetPlaybackTimeSeconds();
            s.ChartInjected = _chartInjected;
            s.BgmInjected = _bgmInjected;
            s.NoteCount = CustomChartParsers.LastNoteCount;
            var pack = CustomPackManager.ResolveBySongId(_songId);
            s.BgaExpected = pack != null && !string.IsNullOrEmpty(pack.BgaPath) && File.Exists(pack.BgaPath);
            var video = BGAPlayer.Instance?._BGAPlayer;
            if (video != null)
            {
                s.BgaUrlOk = s.BgaExpected && string.Equals(video.url, Util.ToFileUri(Path.GetFullPath(pack.BgaPath)), StringComparison.Ordinal);
                s.BgaPlaying = video.isPlaying;
            }
            s.Perfect = Mod.JudgeCounts[0]; s.Great = Mod.JudgeCounts[1]; s.Good = Mod.JudgeCounts[2];
            s.Bad = Mod.JudgeCounts[3]; s.Miss = Mod.JudgeCounts[4];
            s.Longest = _longestFrame; s.FirstMiss = _firstMissFrame;

            var problems = SmokeVerdict.Problems(s);
            string line = SmokeVerdict.Describe(s);
            if (problems.Count > 0) { Fail($"{string.Join(", ", problems)} | {line}"); return; }
            Mod.Log?.Msg($"[SmokeTest] 인게임 확인 — {line}");
            _notes.Add(line);

            // 남은 곡을 다 기다리지 않고 결과창으로 간다. MainStage.CheckGameOver가 곡 끝에서 하는 일(표시를 세우고 종료 처리 시작)을 그대로 한다.
            // 표시만 세우면 CheckGameOver가 "이미 끝난 곡"으로 보고 바로 돌아가 종료 처리가 영영 시작되지 않는다(실기 확인).
            _resultShown = false;
            var stage = MainStage.Instance;
            var sc = StageController.Instance;
            if (stage == null || sc == null) { Fail("곡 종료 시 MainStage 또는 StageController가 없습니다"); return; }
            sc.IsGameOver = true;
            stage.StartCoroutine(stage.ProcessGameOver());
            Go(Step.Result, ScreenTimeout + ResultInputWaitSeconds);
        }

        private static int Judged()
        {
            int sum = 0;
            foreach (int c in Mod.JudgeCounts) sum += c;
            return sum;
        }

        /// <summary>곡을 고르고 시작할 수 있는 상태의 선곡 화면. 아직이면 null.</summary>
        private static MainStation ReadyStation()
        {
            var st = UnityEngine.Object.FindObjectOfType<MainStation>();
            return st != null && st._isInitialized && st._isGameStartReady && !st._isAllKeyLock ? st : null;
        }

        private static bool ResultAcceptsInput()
        {
            try { return GameInputManager.Instance?.playerInput?.currentActionMap?.name == "DanceGrade"; }
            catch { return false; }
        }

        private static void NotePreview(MainStation st)
        {
            try
            {
                var video = st._contentViewer?.player;
                bool playing = video != null && video.isPlaying;
                double t = AudioManager.Instance?.MusicPlayer?.GetPlaybackTimeSeconds() ?? -1;
                string note = $"선곡 {_songId}: 미리보기 영상 {(playing ? "재생 중" : "없음")} · 미리듣기 {t:0.0}초";
                Mod.Log?.Msg($"[SmokeTest] {note}");
                _notes.Add(note);
            }
            catch (Exception ex) { Mod.Log?.Warning($"[SmokeTest] 선곡 미리보기 상태를 읽지 못했습니다: {ex.Message}"); }
        }

        // 게임이 옵션을 적용하며 음량을 되돌리므로 매 점검마다 다시 0으로 맞춘다. 재생 위치는 그대로 흐른다.
        private static void KeepQuiet()
        {
            if (!Application.runInBackground) Application.runInBackground = true;
            LockInput();
            var am = AudioManager.Instance;
            if (am == null) return;
            float v = am.GetMasterVolume();
            if (v <= 0f) return;
            _savedVolume = v;
            am.SetMasterVolume(0f);
        }

        // 뒤에서 도는 동안 사용자가 다른 창에서 친 글자나 클릭에 게임 화면이 넘어가지 않게, 점검이 끝날 때까지 입력 장치를 꺼 둔다.
        // 도중에 새로 잡히거나 다시 켜진 장치도 끄도록 매 점검마다 본다.
        private static void LockInput()
        {
            Lock(Keyboard.current); Lock(Mouse.current); Lock(Gamepad.current); Lock(Joystick.current);

            static void Lock(InputDevice device)
            {
                if (device == null || !device.enabled) return;
                InputSystem.DisableDevice(device);
                _lockedDevices.Add(device);
            }
        }

        /// <summary>점검이 끝나면 소리와 입력을 돌려준다(창을 열어 두고 이어서 만질 수 있게).</summary>
        private static void Release()
        {
            try { if (_savedVolume > 0f) AudioManager.Instance?.SetMasterVolume(_savedVolume); }
            catch { }
            foreach (var device in _lockedDevices)
            {
                try { InputSystem.EnableDevice(device); }
                catch { }
            }
            _lockedDevices.Clear();
        }

        private static void Go(Step next, float timeout)
        {
            _step = next;
            _stepStart = Time.realtimeSinceStartup;
            _deadline = _stepStart + timeout;
            if (next != Step.Intro && next != Step.Done)
                Mod.Log?.Msg($"[SmokeTest] → {StepName(next)}{(next == Step.StageStart ? $" ({_round}회차)" : "")}");
        }

        private static string StepName(Step s) => s switch
        {
            Step.Intro => "시작·오프닝",
            Step.Title => "타이틀",
            Step.ModeSelect => "모드 선택",
            Step.Station => "선곡 화면",
            Step.SongHold => "커스텀 곡 고르기",
            Step.StageStart => "플레이 시작",
            Step.Playing => "플레이 중",
            Step.Result => "결과창",
            Step.Back => "선곡 복귀",
            _ => "끝"
        };

        private static string DescribeScreen()
        {
            string state = "?";
            try { state = StateManager.Instance?.getCurrentType()?.Name ?? "없음"; } catch { }
            string station = "";
            try
            {
                var st = UnityEngine.Object.FindObjectOfType<MainStation>();
                if (st != null)
                    station = $", 선곡 init={st._isInitialized} ready={st._isGameStartReady} lock={st._isAllKeyLock} 채널={st.CurChannel} 곡={st.CurSongID}";
            }
            catch { }
            return $"게임 상태 {state}{station}, 스테이지 시작={_stageStarted}, 결과창={_resultShown}";
        }

        private static string DescribeHooks() => SafePatcher.FailedPatches.Count == 0
            ? $"훅 {SafePatcher.AppliedCount}개 정상"
            : $"훅 실패 {SafePatcher.FailedPatches.Count}개: {string.Join(", ", SafePatcher.FailedPatches)}";

        private static void Pass(float now)
        {
            Go(Step.Done, 0f);
            Release();
            // 훅이 빠진 채 한 바퀴를 돈 것은 합격이 아니다(통신 차단·저장 차단처럼 화면에 안 보이는 기능이 빠졌을 수 있다)
            string line = $"{string.Join(" | ", _notes)} | 결과창·다시 하기·선곡 복귀 정상 | {DescribeHooks()} | {now - _startedAt:0}초";
            if (SafePatcher.FailedPatches.Count > 0) Mod.Log?.Warning($"[SmokeTest] FAIL — {line}");
            else Mod.Log?.Msg($"[SmokeTest] PASS — {line}");
        }

        private static void Fail(string reason)
        {
            _step = Step.Done;
            Release();
            string done = _notes.Count > 0 ? $" | 여기까지 정상: {string.Join(" | ", _notes)}" : "";
            Mod.Log?.Warning($"[SmokeTest] FAIL — {reason}{done} | {DescribeHooks()}");
        }
    }
}
