using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Il2Cpp;
using MelonLoader.Utils;
using UnityEngine;

namespace PIURiseCustom
{
    /// <summary>
    /// SaveCustomKey/config.txt 기반 노트 비주얼/챌린지 패치:
    /// - NoteSway (노트 좌우 흔들림 + 판정선 근접 감쇠)
    /// - NoteSpeedChaos (레인별 또는 노트별 속도 배율 카오스)
    /// - Sudden / Hidden / LaneCoverSoftness
    /// - FadeIn / FadeOut
    /// - CustomNotes (게임 폴더 CustomNotes/ PNG로 노트 스프라이트 교체)
    /// </summary>
    internal static partial class NoteVisualPatches
    {
        // SpliteScript 인스턴스 ID별 원본 로컬 X/Y 위치 및 랜덤 시드 캐시
        // X/Y를 한 항목으로 묶어 프레임당 조회를 노트당 1회로 줄인다. Parent/Split을 같이 기억해 두었다가
        // 풀링으로 다른 라인·레인에 재사용된 노트면(값이 달라짐) 기준 위치를 다시 잡는다.
        private struct NoteBase
        {
            public float X, Y;
            public IntPtr Parent;
            public int Split;
        }
        private static readonly Dictionary<int, NoteBase> _noteBase = new();
        private static readonly Dictionary<int, float> _noteChaosMult = new();
        private static readonly float[] _laneChaosMult = new float[16];
        private static bool _laneChaosInitialized = false;

        // CustomNotes 스프라이트 캐시 (5키 기본 0..4: DL, UL, C, UR, DR)
        private static readonly Sprite[] _customLaneSprites = new Sprite[5];
        private static bool _customSpritesLoaded = false;
        private static bool _hasAnyCustomNoteSprite = false;

        // LaneCoverDebug 오버레이용 화면 좌표
        internal static float LastJudgeScreenY = -1f;
        internal static float LastLaneScreenHeight = 600f;
        internal static bool LastScrollUp = true; // PIU 기본은 아래→위 스크롤

        private static void ResetStageCaches()
        {
            _noteBase.Clear();
            _noteChaosMult.Clear();
            _noteBase.TrimExcess();
            _noteChaosMult.TrimExcess();
            _laneChaosInitialized = false;
            _frameCacheIndex = -1;
            LastJudgeScreenY = -1f;
        }

        public static void ResetForNewStage()
        {
            ResetStageCaches();

            if (SaveCustomConfig.CustomNotes)
            {
                ReloadCustomNotesIfFolderChanged();
                EnsureCustomNoteSpritesLoaded();
            }

            if (SaveCustomConfig.NoteSpeedChaos)
                InitLaneChaosMultipliers();
        }

        internal static void ClearStage()
        {
            ResetStageCaches();
            _frameCam = null;
            _frameScreenRead = false;
            _frameJudgeValid = false;
            _frameCurTimeValid = false;
            Array.Clear(_frameLaneJudgeValid, 0, _frameLaneJudgeValid.Length);
        }

        private static void InitLaneChaosMultipliers()
        {
            var rng = System.Random.Shared;
            float min = SaveCustomConfig.NoteSpeedChaosMin;
            float max = SaveCustomConfig.NoteSpeedChaosMax;
            for (int i = 0; i < _laneChaosMult.Length; i++)
                _laneChaosMult[i] = min + (float)rng.NextDouble() * (max - min);
            _laneChaosInitialized = true;
        }

        private static float GetChaosMultiplier(int noteSplit, int instanceId)
        {
            if (!_laneChaosInitialized)
                InitLaneChaosMultipliers();

            if (SaveCustomConfig.NoteSpeedChaosPerLane)
            {
                int lane = Math.Clamp(noteSplit, 0, _laneChaosMult.Length - 1);
                return _laneChaosMult[lane];
            }

            if (!_noteChaosMult.TryGetValue(instanceId, out float mult))
            {
                // 결정론적 해시로 노트별 배율 배정
                uint h = (uint)(instanceId * 2654435761u);
                float t = (h & 0xFFFF) / 65535f;
                mult = SaveCustomConfig.NoteSpeedChaosMin + (SaveCustomConfig.NoteSpeedChaosMax - SaveCustomConfig.NoteSpeedChaosMin) * t;
                _noteChaosMult[instanceId] = mult;
            }
            return mult;
        }

        private static string CustomNotesDir
        {
            get
            {
                string root = MelonEnvironment.GameRootDirectory;
                return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "CustomNotes");
            }
        }
        private static DateTime _customNotesDirStamp = DateTime.MinValue;

        // CustomNotes/ 폴더에 PNG를 넣거나 빼면(폴더 수정 시각이 바뀜) 다음 곡 시작 때 다시 읽는다(v0.3.33).
        // 예전엔 한 번 읽으면(빈 폴더였어도) 게임을 다시 켤 때까지 그대로였다. 같은 이름 파일을 덮어쓰는 것은 폴더 시각이 안 바뀔 수 있다.
        private static bool HasDeadLaneSprite()
        {
            for (int i = 0; i < _customLaneSprites.Length; i++)
            {
                var s = _customLaneSprites[i];
                if (s is not null && (s == null || s.texture == null))
                    return true;
            }
            return false;
        }

        private static void ReloadCustomNotesIfFolderChanged()
        {
            if (!_customSpritesLoaded)
                return;
            bool anyDead = HasDeadLaneSprite();
            if (!anyDead)
            {
                string dir = CustomNotesDir;
                if (string.IsNullOrEmpty(dir))
                    return;
                DateTime stamp;
                try { stamp = Directory.Exists(dir) ? Directory.GetLastWriteTimeUtc(dir) : DateTime.MinValue; }
                catch { return; }
                if (stamp == _customNotesDirStamp)
                    return;
            }

            DestroyCustomLaneSprites();
            _customSpritesLoaded = false;
            _hasAnyCustomNoteSprite = false;
            Mod.Log?.Msg(anyDead
                ? "[CustomNotes] 캐시된 노트 스킨 텍스처가 회수되어 다시 읽습니다"
                : "[CustomNotes] CustomNotes 폴더가 바뀌어 노트 스킨을 다시 읽습니다");
        }

        private static void DestroyCustomLaneSprites()
        {
            for (int i = 0; i < _customLaneSprites.Length; i++)
            {
                var old = _customLaneSprites[i];
                _customLaneSprites[i] = null;
                Util.DestroySpriteAndTexture(old);
            }
        }

        // 5키 레인별 파일명 후보 (PIU 명칭 + Sixtar Gate Blue/Red/Yellow 호환)
        private static readonly string[][] CustomLaneFileCandidates =
        {
            new[] { "0.png", "DL.png", "DownLeft.png", "Blue.png" },
            new[] { "1.png", "UL.png", "UpLeft.png", "Red.png" },
            new[] { "2.png", "C.png", "Center.png", "Yellow.png", "Gate.png" },
            new[] { "3.png", "UR.png", "UpRight.png", "Red.png" },
            new[] { "4.png", "DR.png", "DownRight.png", "Blue.png" },
        };

        private static void EnsureCustomNoteSpritesLoaded()
        {
            if (_customSpritesLoaded)
                return;
            _customSpritesLoaded = true;

            string dir = CustomNotesDir;
            if (string.IsNullOrEmpty(dir))
                return;
            if (!Directory.Exists(dir))
            {
                try { Directory.CreateDirectory(dir); } catch { }
                try { _customNotesDirStamp = Directory.GetLastWriteTimeUtc(dir); } catch { }
                return;
            }
            try { _customNotesDirStamp = Directory.GetLastWriteTimeUtc(dir); } catch { }

            int loaded = 0;
            for (int i = 0; i < _customLaneSprites.Length; i++)
            {
                foreach (string name in CustomLaneFileCandidates[i])
                {
                    string path = Path.Combine(dir, name);
                    if (!File.Exists(path)) continue;
                    var sp = LoadSpriteFromPng(path);
                    if (sp != null)
                    {
                        _customLaneSprites[i] = sp;
                        loaded++;
                        break;
                    }
                }
            }

            _hasAnyCustomNoteSprite = loaded > 0;
            if (loaded > 0)
                Mod.Log?.Msg($"[CustomNotes] {dir} 에서 {loaded}개 레인 노트 스킨 로드 완료");
        }

        private static Sprite LoadSpriteFromPng(string path)
        {
            Texture2D tex = null;
            Sprite sp = null;
            try
            {
                byte[] bytes = Util.ReadAllBytesShared(path);
                if (bytes == null || bytes.Length == 0)
                    return null;
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false) || tex.width <= 0 || tex.height <= 0)
                {
                    Util.DestroySafe(tex);
                    return null;
                }
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                if (sp == null)
                {
                    Util.DestroySafe(tex);
                    Mod.Log?.Warning($"[CustomNotes] Sprite.Create가 null을 반환했습니다 ({Path.GetFileName(path)})");
                    return null;
                }
                sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return sp;
            }
            catch (Exception ex)
            {
                Util.DestroySafe(sp);
                Util.DestroySafe(tex);
                Mod.Log?.Warning($"[CustomNotes] 스킨 이미지 로드 실패 ({Path.GetFileName(path)}): {ex.Message}");
                return null;
            }
        }

        private static void ApplyCustomNoteSprite(SpliteScript note, int noteSplit)
        {
            // 호출부(Init Postfix의 __instance, ApplyVisuals)가 이미 null이 아닌 노트를 넘긴다 → 관리 비교만(v0.3.15, 노트마다·프레임마다 경로)
            if (!SaveCustomConfig.CustomNotes || note is null)
                return;

            EnsureCustomNoteSpritesLoaded();
            int lane = noteSplit % 5;
            if (lane < 0) lane += 5;
            var customSp = _customLaneSprites[lane]; // 우리가 만든 캐시(DontUnloadUnusedAsset) → 관리 비교
            if (customSp is null)
                return;

            // SpliteScript.drawAnim()의 Animator가 스프라이트를 매 프레임 덮어쓰지 않도록 비활성화
            var anim = note._anim;
            if (anim is not null && anim.enabled)
                anim.enabled = false;

            // 스프라이트 비교는 Unity op_Inequality(IL2CPP 호출) 대신 네이티브 포인터 비교
            var sp = note._sp;
            if (sp is not null)
            {
                var cur = sp.sprite;
                if (cur is null || cur.Pointer != customSp.Pointer)
                    sp.sprite = customSp;
            }
        }

        // CustomNotes: 노트 초기화 시 스프라이트 교체
        [HarmonyPatch(typeof(SpliteScript), nameof(SpliteScript.Init))]
        internal static class SpliteScript_Init_CustomNotes_Patch
        {
            private static void Postfix(SpliteScript __instance)
            {
                // 노트가 생길 때마다 불리는 상시 훅이다. CustomNotes가 꺼져 있거나 로드된 스킨 PNG가 0개면 IL2CPP 호출 없이 즉시 반환
                if (!SaveCustomConfig.CustomNotes || (_customSpritesLoaded && !_hasAnyCustomNoteSprite))
                    return;
                try
                {
                    if (__instance != null)
                        ApplyCustomNoteSprite(__instance, __instance.Split);
                }
                catch (Exception ex) { HookFault.Report("SpliteScript_Init_CustomNotes", ex); }
            }
        }

        // NoteSway / NoteSpeedChaos / Sudden / Hidden / FadeIn / FadeOut / CustomNotes (일반 노트·롱노트)
        // ★ 매 프레임 × 화면의 모든 노트마다 불리는 경로라, 비주얼 기능이 하나도 켜져 있지 않으면 훅 자체를 걸지 않는다(v0.3.3).
        //   IL2CPP Harmony 훅은 본문이 바로 return해도 호출마다 트램펄린·인자 마샬링 비용이 든다.
        //   → [HarmonyPatch] 속성 없이 LateUpdateHooks.Sync가 MainStage.Start(config 핫리로드 직후)마다 붙이거나 뗀다.
        internal static class LateUpdateHooks
        {
            private static void ShortPostfix(SpliteScript __instance) => ApplyVisuals(__instance, null);
            private static void LongPostfix(LongSpliteScript __instance) => ApplyVisuals(__instance, __instance);

            private static bool _attached;
            private static bool _resolveFailed;
            private static MethodInfo _shortTarget, _longTarget, _shortPatch, _longPatch;

            internal static bool AnyFeatureEnabled()
            {
                return SaveCustomConfig.NoteSway
                    || SaveCustomConfig.NoteSpeedChaos
                    || SaveCustomConfig.Sudden > 0.01f || SaveCustomConfig.Hidden > 0.01f
                    || SaveCustomConfig.FadeIn || SaveCustomConfig.FadeOut
                    || (SaveCustomConfig.CustomNotes && _hasAnyCustomNoteSprite)
                    || SaveCustomConfig.LaneCoverDebug;
            }

            internal static void Sync(HarmonyLib.Harmony harmony)
            {
                if (harmony == null || _resolveFailed)
                    return;

                bool want = AnyFeatureEnabled();
                if (want == _attached)
                    return;

                try
                {
                    if (_shortTarget == null)
                    {
                        // LongSpliteScript는 LateUpdate를 오버라이드하므로 각자 선언한 인자 없는 메서드를 정확히 집는다
                        _shortTarget = AccessTools.DeclaredMethod(typeof(SpliteScript), "LateUpdate", Type.EmptyTypes)
                            ?? AccessTools.DeclaredMethod(typeof(SpliteScript), "LateUpdate");
                        _longTarget = AccessTools.DeclaredMethod(typeof(LongSpliteScript), "LateUpdate", Type.EmptyTypes)
                            ?? AccessTools.DeclaredMethod(typeof(LongSpliteScript), "LateUpdate");
                        _shortPatch = AccessTools.Method(typeof(LateUpdateHooks), nameof(ShortPostfix));
                        _longPatch = AccessTools.Method(typeof(LateUpdateHooks), nameof(LongPostfix));
                        if (_shortTarget == null)
                        {
                            _resolveFailed = true;
                            Mod.Log?.Warning("[NoteVisual] SpliteScript.LateUpdate를 찾지 못해 노트 비주얼 기능(흔들림·카오스·서든/히든·페이드·커스텀 노트 갱신)을 끕니다 — 게임 업데이트 확인 필요");
                            return;
                        }
                        if (_longTarget == null)
                            Mod.Log?.Warning("[NoteVisual] LongSpliteScript.LateUpdate를 찾지 못해 롱노트에는 비주얼 기능이 적용되지 않습니다");
                    }

                    if (want)
                    {
                        harmony.Patch(_shortTarget, postfix: new HarmonyMethod(_shortPatch));
                        if (_longTarget != null)
                            harmony.Patch(_longTarget, postfix: new HarmonyMethod(_longPatch));
                        _attached = true;
                        Mod.Log?.Msg("[NoteVisual] 노트 비주얼 기능이 켜져 있어 LateUpdate 훅을 붙였습니다");
                    }
                    else
                    {
                        UnpatchTargets(harmony, swallowErrors: false);
                        _attached = false;
                        Mod.Log?.Msg("[NoteVisual] 노트 비주얼 기능이 모두 꺼져 LateUpdate 훅을 뗐습니다");
                    }
                }
                catch (Exception ex)
                {
                    // 붙이다 실패하면 반복 시도로 로그가 쌓이지 않게 이번 실행에서는 포기한다(나머지 기능은 영향 없음)
                    _resolveFailed = true;
                    // 일반 노트만 붙고 롱노트에서 실패한 경우처럼 반쯤 붙은 상태로 남으면, 기능을 꺼도 다시는 떼지 못하므로 붙은 쪽을 되돌린다
                    if (want)
                    {
                        UnpatchTargets(harmony, swallowErrors: true);
                        _attached = false;
                    }
                    Mod.Log?.Warning($"[NoteVisual] LateUpdate 훅 {(want ? "부착" : "해제")} 실패 — 노트 비주얼 기능 비활성: {ex.GetType().Name}: {ex.Message}");
                }
            }

            private static void UnpatchTargets(HarmonyLib.Harmony harmony, bool swallowErrors)
            {
                UnpatchOne(harmony, _shortTarget, _shortPatch, swallowErrors);
                if (_longTarget != null)
                    UnpatchOne(harmony, _longTarget, _longPatch, swallowErrors);
            }

            private static void UnpatchOne(HarmonyLib.Harmony harmony, MethodInfo target, MethodInfo patch, bool swallowErrors)
            {
                if (target == null || patch == null) return;
                if (!swallowErrors)
                {
                    harmony.Unpatch(target, patch);
                    return;
                }
                try { harmony.Unpatch(target, patch); }
                catch { }
            }
        }
    }
}
