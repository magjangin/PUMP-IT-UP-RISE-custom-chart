using System;
using System.Runtime.CompilerServices;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppPIUMobileStepDLL;
using UnityEngine;
using UnityEngine.UI;

namespace PIURiseCustom
{
    internal static partial class InGameOverlayUI
    {
        public static void UpdateOverlay()
        {
            if (!IsInStage)
                return;

            // 오버레이 기능이 전부 꺼져 있고 만든 캔버스도 없으면 매 프레임 MainStage/StageController 조회(IL2CPP 호출)조차 하지 않는다
            if (_canvasObj is null && !SaveCustomConfig.EnableJudgmentBar && !SaveCustomConfig.EnableKeyViewer && !SaveCustomConfig.LaneCoverDebug)
                return;

            // 일시정지 나가기 등으로 MainStage가 비활성/파괴된 경우 선곡창에 오버레이가 남지 않도록 즉시 정리
            var stage = MainStage.Instance;
            if (stage is null || stage == null || !stage.isActiveAndEnabled)
            {
                ClearStage();
                return;
            }

            // 로딩 커튼이 내려가고 실제 곡이 시작된 뒤에만 판정바/키뷰어 표시
            var sc = StageController.Instance;
            if (sc is null || sc == null || !sc.GameStarted)
                return;

            try
            {
                BuildCanvasIfNeeded();
                if (_canvasObj is null) return;

                // 판정바 틱 페이드 갱신
                if (_judgeRoot is not null)
                {
                    float now = Time.unscaledTime;
                    for (int i = 0; i < MaxTicks; i++)
                    {
                        if (!_ticks[i].Active) continue;
                        var img = _ticks[i].Img;
                        if (img == null)
                        {
                            _ticks[i].Active = false;
                            _ticks[i].Img = null;
                            continue;
                        }
                        float age = now - _ticks[i].Time;
                        if (age > 2.5f)
                        {
                            img.gameObject.SetActive(false);
                            _ticks[i].Active = false;
                        }
                        else
                        {
                            float a = Math.Clamp(1f - age / 2.5f, 0f, 1f);
                            float pop = HudMotion.Pop(age);
                            if (pop > 0f || _ticks[i].Popping)
                            {
                                PaintTick(img, _ticks[i].BaseColor, a, pop);
                                _ticks[i].LastAlpha = a;
                                _ticks[i].Popping = pop > 0f;
                            }
                            else if (MathF.Abs(a - _ticks[i].LastAlpha) > 0.004f)
                            {
                                Color c = _ticks[i].BaseColor;
                                c.a = a;
                                img.color = c;
                                _ticks[i].LastAlpha = a;
                            }
                        }
                    }
                }

                if (_judgeRoot is not null)
                {
                    UpdateGlow();
                    UpdateTrendMark();
                }

                // 키뷰어 갱신 (실제 인게임 입력 시스템 GameInputManager 기반)
                if (_kvRoot is not null)
                {
                    var gim = GameInputManager.Instance;
                    if (gim != null)
                    {
                        IntPtr gimPtr = gim.Pointer;
                        if (gimPtr != _cachedKeyGimPtr || !_cachedKeyTablesValid)
                        {
                            _cachedKeyGimPtr = gimPtr;
                            _cachedKeyTablesValid = true;
                            _cachedKeyTables = KeyTables.Fetch(gim);
                        }
                        var tables = _cachedKeyTables;
                        double keyNow = HudMotion.Now();
                        for (int i = 0; i < 5; i++)
                        {
                            var box = _kvBoxes[i];
                            if (box is null) continue;
                            int state = _kvGlow[i].Step(IsLanePressed(gim, tables, i), keyNow);
                            if (state == _kvLastState[i]) continue;
                            _kvLastState[i] = state;
                            // 누르면 바로 켜지고, 떼면 잠깐 남은 빛이 빠지며 평소 색으로
                            Color normal = SaveCustomConfig.KeyViewerNormalColor;
                            Color pressed = i == 2 ? SaveCustomConfig.KeyViewerGatePressedColor : SaveCustomConfig.KeyViewerPressedColor;
                            box.color = new Color
                            {
                                r = HudMotion.KeyMix(normal.r, pressed.r, state),
                                g = HudMotion.KeyMix(normal.g, pressed.g, state),
                                b = HudMotion.KeyMix(normal.b, pressed.b, state),
                                a = HudMotion.KeyMix(normal.a, pressed.a, state)
                            };
                        }
                    }
                }

                // LaneCoverDebug 진단선 갱신 (빨강=판정선, 하늘=서든/가림 경계, 연두=히든/페이드 끝)
                if (_dbgRoot is not null)
                {
                    float judgeGuiY = NoteVisualPatches.LastJudgeScreenY;
                    float laneH = NoteVisualPatches.LastLaneScreenHeight;
                    bool scrollUp = NoteVisualPatches.LastScrollUp;
                    int screenH = Screen.height;

                    if (judgeGuiY < 0f && screenH > 0)
                    {
                        var cam = Camera.main;
                        var pb = GameplayOptionPatches.ActivePlayBase;
                        if (cam != null && pb != null)
                        {
                            float judgeWorldY = pb.ARROW_Y;
                            Vector3 js = cam.WorldToScreenPoint(new Vector3(0f, judgeWorldY, 0f));
                            judgeGuiY = screenH - js.y;
                            scrollUp = judgeGuiY < screenH * 0.5f;
                            laneH = scrollUp
                                ? MathF.Max(200f, screenH - judgeGuiY)
                                : MathF.Max(200f, judgeGuiY);
                        }
                    }

                    if (judgeGuiY >= 0f && screenH > 0)
                    {
                        float UToCanvasY(float u)
                        {
                            float guiY = scrollUp ? (judgeGuiY + u * laneH) : (judgeGuiY - u * laneH);
                            return 540f - (guiY / screenH) * 1080f;
                        }

                        if (_dbgJudge is not null)
                        {
                            if (!_dbgJudgeActive) { _dbgJudge.gameObject.SetActive(true); _dbgJudgeActive = true; }
                            float jy = UToCanvasY(0f);
                            if (float.IsFinite(jy) && (float.IsNaN(_dbgLastJudgeY) || MathF.Abs(jy - _dbgLastJudgeY) > 0.25f))
                            {
                                _dbgJudge.anchoredPosition = new Vector2(0f, jy);
                                _dbgLastJudgeY = jy;
                            }
                        }

                        if (_dbgSudden is not null)
                        {
                            bool showSudden = SaveCustomConfig.Sudden > 0.01f || SaveCustomConfig.FadeIn;
                            if (showSudden != _dbgSuddenActive) { _dbgSudden.gameObject.SetActive(showSudden); _dbgSuddenActive = showSudden; }
                            if (showSudden)
                            {
                                float u = SaveCustomConfig.Sudden > 0.01f
                                    ? 1f - (SaveCustomConfig.Sudden / 100f)
                                    : (SaveCustomConfig.FadeInStart - SaveCustomConfig.FadeInLength) / 100f;
                                float sy = UToCanvasY(u);
                                if (float.IsFinite(sy) && (float.IsNaN(_dbgLastSuddenY) || MathF.Abs(sy - _dbgLastSuddenY) > 0.25f))
                                {
                                    _dbgSudden.anchoredPosition = new Vector2(0f, sy);
                                    _dbgLastSuddenY = sy;
                                }
                            }
                        }

                        if (_dbgHidden is not null)
                        {
                            bool showHidden = SaveCustomConfig.Hidden > 0.01f || SaveCustomConfig.FadeOut;
                            if (showHidden != _dbgHiddenActive) { _dbgHidden.gameObject.SetActive(showHidden); _dbgHiddenActive = showHidden; }
                            if (showHidden)
                            {
                                float u = SaveCustomConfig.Hidden > 0.01f
                                    ? SaveCustomConfig.Hidden / 100f
                                    : (SaveCustomConfig.FadeOutStart - SaveCustomConfig.FadeOutLength) / 100f;
                                float hy = UToCanvasY(u);
                                if (float.IsFinite(hy) && (float.IsNaN(_dbgLastHiddenY) || MathF.Abs(hy - _dbgLastHiddenY) > 0.25f))
                                {
                                    _dbgHidden.anchoredPosition = new Vector2(0f, hy);
                                    _dbgLastHiddenY = hy;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedError)
                {
                    _loggedError = true;
                    Mod.Log?.Warning($"[OverlayUI] uGUI 갱신 오류: {ex}");
                }
            }
        }

        /// <summary>
        /// 스테이지 동안 키 테이블 4종의 작은 고정 배열(5~6개)을 관리 배열로 복사해 재사용한다.
        /// 매 프레임 Il2CppStructArray 인덱서/Length 조회(IL2CPP 호출)를 0회로 줄인다.
        /// </summary>
        private struct KeyTables
        {
            public GameInputManager.BTN_MEMBER[] K5, K5Sub, K6, K6Sub;

            private static GameInputManager.BTN_MEMBER[] Copy(Il2CppStructArray<GameInputManager.BTN_MEMBER> src)
            {
                if (src is null) return null;
                int n = src.Length;
                var dst = new GameInputManager.BTN_MEMBER[n];
                for (int i = 0; i < n; i++)
                    dst[i] = src[i];
                return dst;
            }

            public static KeyTables Fetch(GameInputManager gim)
            {
                if (gim is null) return default;
                return new KeyTables
                {
                    K5 = Copy(gim.keyTbl5k),
                    K5Sub = Copy(gim.keyTbl5kSub),
                    K6 = Copy(gim.keyTbl6k),
                    K6Sub = Copy(gim.keyTbl6kSub)
                };
            }
        }

        // gim은 호출부(UpdateOverlay)가 Unity 비교(!= null)로 한 번 확인한 객체다. 여기서는 관리 비교(is null)만 해
        // 레인·키 테이블마다 Unity op_Equality(IL2CPP 호출)를 반복하지 않는다(프레임당 최대 35회 → 0회, v0.3.14).
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsBtnDown(GameInputManager gim, GameInputManager.BTN_MEMBER[] tbl, int idx)
        {
            if (gim is null || tbl is null || (uint)idx >= (uint)tbl.Length)
                return false;
            var st = gim.GetButtonState(tbl[idx]);
            return st == GameInputManager.INPUT_STATE.PRESS || st == GameInputManager.INPUT_STATE.HOLD;
        }

        private static bool IsLanePressed(GameInputManager gim, KeyTables t, int lane)
        {
            if (gim is null)
                return false;

            if (IsBtnDown(gim, t.K5, lane) || IsBtnDown(gim, t.K5Sub, lane))
                return true;

            // 6K 모드(중앙키 2개 포함 6버튼)도 함께 반영
            var k6 = t.K6;
            var k6s = t.K6Sub;
            if (k6 != null && k6.Length >= 6)
            {
                if (lane == 2)
                {
                    if (IsBtnDown(gim, k6, 2) || IsBtnDown(gim, k6, 3) || IsBtnDown(gim, k6s, 2) || IsBtnDown(gim, k6s, 3))
                        return true;
                }
                else
                {
                    int mapped = lane < 2 ? lane : lane + 1;
                    if (IsBtnDown(gim, k6, mapped) || IsBtnDown(gim, k6s, mapped))
                        return true;
                }
            }
            else if (IsBtnDown(gim, k6, lane) || IsBtnDown(gim, k6s, lane))
            {
                return true;
            }

            return false;
        }
    }
}
