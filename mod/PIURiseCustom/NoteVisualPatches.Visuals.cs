using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2Cpp;
using MelonLoader.Utils;
using UnityEngine;

namespace PIURiseCustom
{
    internal static partial class NoteVisualPatches
    {
        // 매 프레임 한 번만 읽으면 되는 Unity 값(Time.time, Camera.main, Screen.height) + 판정선 화면·월드 Y 캐시.
        // 노트마다 다시 읽으면 노트 수만큼 IL2CPP 호출이 난다.
        private static int _frameCacheIndex = -1;
        private static float _frameTime;
        private static bool _frameScreenRead;
        private static Camera _frameCam;
        private static int _frameScreenH;
        private static bool _frameJudgeValid;
        private static float _frameJudgeWorldY;
        private static float _frameJudgeGuiY;
        private static bool _frameScrollUp;
        private static float _frameLaneH;
        private static bool _frameCurTimeValid;
        private static float _frameCurTimeMs;
        private static readonly bool[] _frameLaneJudgeValid = new bool[16];
        private static readonly float[] _frameLaneJudgeY = new float[16];

        private static void RefreshFrameCache()
        {
            int frame = Mod.FrameIndex;
            if (frame == _frameCacheIndex)
                return;
            _frameCacheIndex = frame;
            _frameTime = Time.time;
            _frameScreenRead = false;
            _frameCam = null;
            _frameJudgeValid = false;
            _frameCurTimeValid = false;
            Array.Clear(_frameLaneJudgeValid, 0, _frameLaneJudgeValid.Length);
        }

        // 노트마다·프레임마다 2~N번 불린다. 렌더러는 살아 있는 노트의 자식이라 파괴 감지(Unity == null, IL2CPP 호출) 대신
        // 관리 비교만 한다(v0.3.15). 파괴된 렌더러면 color 접근이 예외를 내고 ApplyVisuals의 try가 그 노트만 건너뛴다.
        private static void SetSpriteAlphaIfChanged(SpriteRenderer sr, float alpha)
        {
            if (sr is null || !float.IsFinite(alpha)) return;
            Color c = sr.color;
            if (MathF.Abs(c.a - alpha) <= 0.002f) return;
            c.a = alpha;
            sr.color = c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static void ApplyVisuals(SpliteScript note, LongSpliteScript longNote)
        {
            if (note is null)
                return;

            bool needSway = SaveCustomConfig.NoteSway;
            // longNote는 일반 노트일 때 우리가 넘기는 관리 null이다 → Unity 비교(IL2CPP 호출) 대신 관리 비교(노트마다·프레임마다 불리는 경로)
            bool needChaos = SaveCustomConfig.NoteSpeedChaos && longNote is null;
            float suddenPct = SaveCustomConfig.Sudden;
            float hiddenPct = SaveCustomConfig.Hidden;
            bool needCover = suddenPct > 0.01f || hiddenPct > 0.01f;
            bool needFade = SaveCustomConfig.FadeIn || SaveCustomConfig.FadeOut;
            bool needCustom = SaveCustomConfig.CustomNotes;
            bool needDebug = SaveCustomConfig.LaneCoverDebug;

            if (!needSway && !needChaos && !needCover && !needFade && !needCustom && !needDebug)
                return;

            try
            {
                int noteSplit = note.Split;
                if (needCustom)
                    ApplyCustomNoteSprite(note, noteSplit);

                if (!needSway && !needChaos && !needCover && !needFade && !needDebug)
                    return;

                var playBase = note._playBase ?? GameplayOptionPatches.ActivePlayBase;
                RefreshFrameCache();
                var tr = note.transform;
                if (tr is null)
                    return;
                var parentLine = note.pParentLine;
                int id = note.GetInstanceID();

                // 원본 로컬 X/Y 기록 (프레임 누적 폭주 방지용)
                Vector3 lp = tr.localPosition;
                // Unity 객체 null 비교(op_Inequality)는 IL2CPP 호출이라 노트당 한 번만 한다
                bool hasParent = parentLine != null;
                bool hasPlayBase = playBase != null;
                IntPtr parentPtr = hasParent ? parentLine.Pointer : IntPtr.Zero;
                if (!_noteBase.TryGetValue(id, out NoteBase nb) || nb.Parent != parentPtr || nb.Split != noteSplit)
                {
                    nb = new NoteBase { X = lp.x, Y = lp.y, Parent = parentPtr, Split = noteSplit };
                    _noteBase[id] = nb;
                }
                float origX = nb.X;
                float origY = nb.Y;

                // 판정선 월드 Y 추정 (레인별 프레임당 1회 캐시: ArrowMaker 또는 PlayBase.ARROW_Y)
                float judgeWorldY = 0f;
                if (needChaos || needCover || needFade || SaveCustomConfig.LaneCoverDebug)
                {
                    int laneIdx = noteSplit;
                    if ((uint)laneIdx < (uint)_frameLaneJudgeValid.Length && _frameLaneJudgeValid[laneIdx])
                    {
                        judgeWorldY = _frameLaneJudgeY[laneIdx];
                    }
                    else
                    {
                        judgeWorldY = hasPlayBase ? playBase.ARROW_Y : 0f;
                        if (hasParent)
                        {
                            var targetArrow = parentLine.TargetArrow;
                            if (targetArrow != null)
                                judgeWorldY = targetArrow.transform.position.y;
                        }
                        if ((uint)laneIdx < (uint)_frameLaneJudgeValid.Length)
                        {
                            _frameLaneJudgeValid[laneIdx] = true;
                            _frameLaneJudgeY[laneIdx] = judgeWorldY;
                        }
                    }
                }

                // 1. NoteSway (좌우 흔들림, 판정 무관)
                if (needSway)
                {
                    float ampWorld = SaveCustomConfig.NoteSwayAmplitude / 100f; // PPU = 100
                    if (ampWorld > 0.0001f)
                    {
                        float phase = (id * 0.37f) + (noteSplit * 0.9f);
                        float wave = MathF.Sin(_frameTime * SaveCustomConfig.NoteSwaySpeed * MathF.PI * 2f + phase);

                        float damp = 1f;
                        if (SaveCustomConfig.NoteSwayDamping && hasParent && hasPlayBase)
                        {
                            if (!_frameCurTimeValid)
                            {
                                var player = playBase._player;
                                if (player != null)
                                {
                                    _frameCurTimeMs = player.msCurTime;
                                    _frameCurTimeValid = true;
                                }
                            }
                            if (_frameCurTimeValid)
                            {
                                float remainSec = (parentLine._judgeTime - _frameCurTimeMs) / 1000f;
                                float dampTime = SaveCustomConfig.NoteSwayDampingTime;
                                if (dampTime > 0.001f && remainSec < dampTime)
                                    damp = Clamp01(remainSec / dampTime);
                            }
                        }

                        lp.x = origX + wave * ampWorld * damp;
                        if (!needChaos)
                            tr.localPosition = lp;
                    }
                }

                // 2. NoteSpeedChaos (매 프레임 origY로 먼저 복원 후 배율 적용 → 누적 폭주 방지)
                bool hasWorldPos = false;
                Vector3 wp = default;
                if (needChaos)
                {
                    lp.y = origY;
                    tr.localPosition = lp;

                    float mult = GetChaosMultiplier(noteSplit, id);
                    wp = tr.position;
                    float dy = wp.y - judgeWorldY;
                    wp.y = judgeWorldY + dy * mult;
                    tr.position = wp;
                    hasWorldPos = true;
                }

                // 3. Sudden / Hidden / FadeIn / FadeOut 알파 계산
                if (needCover || needFade || SaveCustomConfig.LaneCoverDebug)
                {
                    if (!_frameScreenRead)
                    {
                        _frameScreenRead = true;
                        var mainCam = Camera.main;
                        _frameCam = mainCam != null ? mainCam : null;
                        _frameScreenH = Screen.height;
                    }
                    var cam = _frameCam;
                    if (cam is not null)
                    {
                        if (!hasWorldPos)
                            wp = tr.position;
                        Vector3 noteScreen = cam.WorldToScreenPoint(wp);
                        int screenH = _frameScreenH;

                        // 판정선 화면 좌표는 같은 프레임·같은 judgeWorldY면 한 번만 투영(노트당 WorldToScreenPoint 2회 → 1회)
                        float judgeGuiY;
                        bool scrollUp;
                        float laneHeightPx;
                        if (_frameJudgeValid && MathF.Abs(judgeWorldY - _frameJudgeWorldY) <= 0.001f)
                        {
                            judgeGuiY = _frameJudgeGuiY;
                            scrollUp = _frameScrollUp;
                            laneHeightPx = _frameLaneH;
                        }
                        else
                        {
                            Vector3 judgeWp = wp;
                            judgeWp.y = judgeWorldY;
                            Vector3 judgeScreen = cam.WorldToScreenPoint(judgeWp);
                            judgeGuiY = screenH - judgeScreen.y;
                            scrollUp = judgeGuiY < screenH * 0.5f;
                            laneHeightPx = scrollUp
                                ? MathF.Max(200f, screenH - judgeGuiY)
                                : MathF.Max(200f, judgeGuiY);
                            _frameJudgeValid = true;
                            _frameJudgeWorldY = judgeWorldY;
                            _frameJudgeGuiY = judgeGuiY;
                            _frameScrollUp = scrollUp;
                            _frameLaneH = laneHeightPx;
                        }

                        // GUI 좌표계(상단=0, 하단=screenH)로 변환
                        float noteGuiY = screenH - noteScreen.y;

                        LastJudgeScreenY = judgeGuiY;
                        LastLaneScreenHeight = laneHeightPx;
                        LastScrollUp = scrollUp;

                        // u: 판정선 = 0.0, 노트가 나오는 화면 끝 = 1.0
                        float distPx = scrollUp ? (noteGuiY - judgeGuiY) : (judgeGuiY - noteGuiY);
                        float u = distPx / laneHeightPx;

                        float alpha = 1f;
                        float softU = SaveCustomConfig.LaneCoverSoftness / laneHeightPx;

                        // Sudden (스폰쪽 가림: u > 1 - Sudden/100)
                        if (suddenPct > 0.01f)
                        {
                            float suddenEdge = 1f - (suddenPct / 100f);
                            float aSudden = softU <= 0.0001f
                                ? (u > suddenEdge ? 0f : 1f)
                                : 1f - Clamp01((u - (suddenEdge - softU * 0.5f)) / softU);
                            alpha = MathF.Min(alpha, aSudden);
                        }

                        // Hidden (판정선쪽 가림: u < Hidden/100)
                        if (hiddenPct > 0.01f)
                        {
                            float hiddenEdge = hiddenPct / 100f;
                            float aHidden = softU <= 0.0001f
                                ? (u < hiddenEdge ? 0f : 1f)
                                : Clamp01((u - (hiddenEdge - softU * 0.5f)) / softU);
                            alpha = MathF.Min(alpha, aHidden);
                        }

                        // FadeIn (u가 FadeInStart%에서 FadeInStart-FadeInLength%로 내려올 때 0→1)
                        if (SaveCustomConfig.FadeIn)
                        {
                            float startU = SaveCustomConfig.FadeInStart / 100f;
                            float endU = (SaveCustomConfig.FadeInStart - SaveCustomConfig.FadeInLength) / 100f;
                            float aFi = Clamp01((startU - u) / MathF.Max(0.001f, startU - endU));
                            alpha = MathF.Min(alpha, aFi);
                        }

                        // FadeOut (u가 FadeOutStart%에서 FadeOutStart-FadeOutLength%로 내려올 때 1→0)
                        if (SaveCustomConfig.FadeOut)
                        {
                            float startU = SaveCustomConfig.FadeOutStart / 100f;
                            float endU = (SaveCustomConfig.FadeOutStart - SaveCustomConfig.FadeOutLength) / 100f;
                            float aFo = Clamp01((u - endU) / MathF.Max(0.001f, startU - endU));
                            alpha = MathF.Min(alpha, aFo);
                        }

                        if (needCover || needFade)
                        {
                            SetSpriteAlphaIfChanged(note._sp, alpha);
                            SetSpriteAlphaIfChanged(note._additive, alpha);
                            if (longNote is not null && longNote._renderers != null)
                            {
                                var rends = longNote._renderers;
                                for (int i = 0; i < rends.Length; i++)
                                    SetSpriteAlphaIfChanged(rends[i], alpha);
                            }
                        }
                    }
                }
            }
            catch { }
        }
    }
}
