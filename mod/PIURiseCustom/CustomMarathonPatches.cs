using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PIURiseCustom
{
    /// <summary>
    /// SaveCustomKey/config.txt 기반 커스텀 곡 마라톤 (CustomMarathon, CustomMarathonAutoNext).
    /// - 커스텀 곡을 시작하면 마라톤 세션이 시작되고, 결과창에서 Enter(또는 자동 타이머)로 아직 안 친 랜덤 커스텀 곡을 바로 시작한다.
    /// - 결과창에서 Esc를 누르면 마라톤을 종료하고 선곡 화면으로 돌아간다.
    /// </summary>
    internal static class CustomMarathonPatches
    {
        private static readonly HashSet<string> _playedIds = new(StringComparer.OrdinalIgnoreCase);

        private static ResultUI _activeResultUI;
        private static float _resultShownTime = -1f;
        private static bool _transitionTriggered = false;

        // uGUI 마라톤 배너 (IL2CPP에서 스트립된 OnGUI 미사용)
        private static GameObject _bannerCanvasObj;
        private static TextMeshProUGUI _bannerTmp;
        private static TMP_FontAsset _cachedBannerFont;
        private static int _lastBannerPlayed = -1;
        private static int _lastBannerTotal = -1;
        private static int _lastBannerTenths = -2;
        // 배너 생성이 한 번 실패하면(UI API 변경 등) 반쯤 만든 객체를 지우고 이번 실행 동안 배너만 끈다. 키 입력·자동 진행은 계속 동작(v0.3.36)
        private static bool _bannerDisabled;

        public static void OnCustomSongStarted(string songId)
        {
            // 곡이 시작됐으면 직전 결과창 전환은 끝난 것이다. 예전엔 마라톤 전환 뒤 일시정지→나가기로 결과창을 거치지 않으면
            // 이 값이 true로 남아, 이후 모든 결과창(공식 곡 포함)에서 Esc(DoEscape)가 막혔다.
            _transitionTriggered = false;
            _activeResultUI = null;
            _resultShownTime = -1f;

            if (!SaveCustomConfig.CustomMarathon || string.IsNullOrEmpty(songId))
            {
                _playedIds.Clear();
                return;
            }

            if (!CustomPackManager.IsCatalogSongId(songId))
            {
                _playedIds.Clear();
                return;
            }

            _playedIds.Add(songId);
            Mod.Log?.Msg($"[Marathon] 진행 중: {_playedIds.Count} / {CustomPackManager.CatalogSongs.Count} ({songId})");
        }

        private static bool HasRemainingCustomSongs()
        {
            var songs = CustomPackManager.CatalogSongs;
            if (songs == null || songs.Count == 0 || _playedIds.Count >= songs.Count)
                return false;
            foreach (var p in songs)
            {
                if (p != null && !string.IsNullOrEmpty(p.SongId) && !_playedIds.Contains(p.SongId))
                    return true;
            }
            return false;
        }

        private static CustomPack PickNextRandomSong()
        {
            var songs = CustomPackManager.CatalogSongs;
            if (songs == null || songs.Count == 0)
                return null;
            CustomPack chosen = null;
            int seen = 0;
            foreach (var p in songs)
            {
                if (p != null && !string.IsNullOrEmpty(p.SongId) && !_playedIds.Contains(p.SongId) && System.Random.Shared.Next(++seen) == 0)
                    chosen = p;
            }
            return chosen;
        }

        public static void OnUpdate()
        {
            // 결과창 참조는 우리가 null로 비우므로 관리 비교(is null)를 먼저 해 평소엔 IL2CPP 호출(Unity == null)을 하지 않는다.
            // 마라톤 결과창이 떠 있을 때만 파괴 여부를 Unity 비교로 확인한다.
            if (!SaveCustomConfig.CustomMarathon)
            {
                if (_playedIds.Count > 0)
                    _playedIds.Clear();
                if (_bannerCanvasObj is not null)
                    DestroyBanner();
                return;
            }
            if (_activeResultUI is null || _transitionTriggered)
            {
                if (_bannerCanvasObj is not null)
                    DestroyBanner();
                return;
            }
            if (_activeResultUI == null)
            {
                // Unity 객체가 소멸됐다면 참조를 비워 다음 프레임부터 op_Equality(IL2CPP 호출)를 반복하지 않는다
                _activeResultUI = null;
                _resultShownTime = -1f;
                if (_bannerCanvasObj is not null)
                    DestroyBanner();
                return;
            }

            UpdateBannerUI();

            if (MarathonKeys.EscapePressed())
            {
                Mod.Log?.Msg("[Marathon] Esc 입력 — 마라톤 종료");
                _playedIds.Clear();
                _activeResultUI = null;
                _resultShownTime = -1f;
                DestroyBanner();
                return;
            }

            bool triggerNext = MarathonKeys.EnterPressed();
            float autoNext = SaveCustomConfig.CustomMarathonAutoNext;
            if (!triggerNext && float.IsFinite(autoNext) && autoNext > 0f && _resultShownTime > 0f)
            {
                if (Time.unscaledTime - _resultShownTime >= autoNext)
                    triggerNext = true;
            }

            if (triggerNext)
                StartNextMarathonSong();
        }

        /// <summary>
        /// 결과창 Enter/Esc 읽기 (v0.3.15). 게임 입력은 Unity InputSystem(GameInputManager)이라, 플레이어 설정이 "Input System 전용"이면
        /// 구식 UnityEngine.Input은 호출할 때마다 InvalidOperationException을 던진다(예전엔 Mod.OnUpdate의 WarnOnce에 걸려 마라톤이 통째로 멈춤).
        /// 그래서 InputSystem의 Keyboard.current를 먼저 쓰고, 그게 안 되면(키보드 없음·API 변경) 구식 Input으로 내려간다.
        /// 둘 다 실패하면 경고 1회 후 키 입력만 끄고 자동 진행 타이머(CustomMarathonAutoNext)는 계속 동작한다.
        /// </summary>
        private static class MarathonKeys
        {
            private static bool _inputSystemFailed, _legacyFailed;

            internal static bool EscapePressed() => Read(escape: true);
            internal static bool EnterPressed() => Read(escape: false);

            private static bool Read(bool escape)
            {
                if (!_inputSystemFailed)
                {
                    try
                    {
                        var kb = UnityEngine.InputSystem.Keyboard.current;
                        if (kb is not null)
                            return escape
                                ? kb.escapeKey.wasPressedThisFrame
                                : kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                    }
                    catch (Exception ex)
                    {
                        _inputSystemFailed = true;
                        Mod.Log?.Warning($"[Marathon] InputSystem 키보드 읽기 실패 → 구식 Input으로 전환: {ex.GetType().Name}: {ex.Message}");
                    }
                }

                if (_legacyFailed)
                    return false;
                try
                {
                    return escape
                        ? Input.GetKeyDown(KeyCode.Escape)
                        : Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                }
                catch (Exception ex)
                {
                    _legacyFailed = true;
                    Mod.Log?.Warning($"[Marathon] 키 입력을 읽을 수 없어 Enter/Esc를 끕니다(자동 진행 타이머는 동작): {ex.GetType().Name}: {ex.Message}");
                    return false;
                }
            }
        }

        private static void StartNextMarathonSong()
        {
            var next = PickNextRandomSong();
            if (next == null)
            {
                Mod.Log?.Msg("[Marathon] 모든 커스텀 곡 완주 완료!");
                _playedIds.Clear();
                _activeResultUI = null;
                _resultShownTime = -1f;
                DestroyBanner();
                return;
            }

            try
            {
                var db = PIUDataBase.Instance;
                var pd = PlayerData.Instance;
                if (db == null || pd == null || !SongTableInjectorPatches.TryGetSongSafe(db.songTable, next.SongId, out var song))
                {
                    // 예전엔 그냥 돌아가서, 자동 진행 타이머가 켜져 있으면 이 실패를 매 프레임 조용히 다시 시도했다(v0.3.11)
                    Mod.Log?.Warning($"[Marathon] 다음 곡 {next.SongId}({next.Title})을 곡 표에서 찾지 못해 마라톤을 멈춥니다");
                    _playedIds.Clear();
                    _activeResultUI = null;
                    _resultShownTime = -1f;
                    DestroyBanner();
                    return;
                }

                _transitionTriggered = true;
                pd.Song = song;
                int lv = PickMarathonLevel(pd, next);
                pd.SelectedLevel = lv;
                SongTableInjectorPatches.LastCustomSelectedLevel = lv;

                DestroyBanner();
                Mod.Log?.Msg($"[Marathon] 다음 곡 자동 진입: {next.Title} ({next.SongId}, Lv.{lv})");
                _activeResultUI.DoReplay();
                _activeResultUI = null;
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[Marathon] 다음 곡 전환 실패: {ex.Message}");
                _playedIds.Clear();
                _transitionTriggered = false;
                _activeResultUI = null;
                _resultShownTime = -1f;
                DestroyBanner();
            }
        }

        private static int PickMarathonLevel(PlayerData pd, CustomPack next)
        {
            bool preferDouble = false;
            try
            {
                preferDouble = (int)pd.EInputType != 0;
            }
            catch { }

            if (preferDouble && next.DoubleLevel > 0)
                return next.DoubleLevel;
            if (next.SingleLevel > 0)
                return next.SingleLevel;
            if (next.DoubleLevel > 0)
                return next.DoubleLevel;
            return 10;
        }

        private static void DestroyBanner()
        {
            if (_bannerCanvasObj != null)
            {
                try { UnityEngine.Object.Destroy(_bannerCanvasObj); } catch { }
            }
            _bannerCanvasObj = null;
            _bannerTmp = null;
            _lastBannerPlayed = -1;
            _lastBannerTotal = -1;
            _lastBannerTenths = -2;
        }

        private static void UpdateBannerUI()
        {
            if (_bannerDisabled)
                return;
            if (!HasRemainingCustomSongs())
            {
                DestroyBanner();
                return;
            }

            try
            {
                if (_bannerCanvasObj == null)
                {
                    _bannerCanvasObj = new GameObject("PIURiseCustom_MarathonBanner");
                    var canvas = _bannerCanvasObj.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 10000;

                    var scaler = _bannerCanvasObj.AddComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);

                    var bgObj = new GameObject("BG");
                    bgObj.transform.SetParent(_bannerCanvasObj.transform, false);
                    var bgImg = bgObj.AddComponent<Image>();
                    bgImg.color = new Color(0.06f, 0.08f, 0.14f, 0.88f);
                    bgImg.raycastTarget = false;
                    var bgRt = bgImg.rectTransform;
                    bgRt.anchorMin = new Vector2(0.5f, 1f);
                    bgRt.anchorMax = new Vector2(0.5f, 1f);
                    bgRt.pivot = new Vector2(0.5f, 1f);
                    bgRt.anchoredPosition = new Vector2(0f, -20f);
                    bgRt.sizeDelta = new Vector2(680f, 44f);

                    var txtObj = new GameObject("Label");
                    txtObj.transform.SetParent(bgObj.transform, false);
                    _bannerTmp = txtObj.AddComponent<TextMeshProUGUI>();
                    _bannerTmp.alignment = TextAlignmentOptions.Center;
                    _bannerTmp.fontSize = 22f;
                    _bannerTmp.color = Color.white;
                    _bannerTmp.raycastTarget = false;
                    if (_cachedBannerFont != null)
                    {
                        _bannerTmp.font = _cachedBannerFont;
                    }
                    else
                    {
                        // 씬 전체 순회(FindObjectOfType)는 최초 1회만 수행하고 폰트를 캐시한다(v0.3.17)
                        var existingTmp = UnityEngine.Object.FindObjectOfType<TextMeshProUGUI>();
                        if (existingTmp != null && existingTmp.font != null)
                        {
                            _cachedBannerFont = existingTmp.font;
                            _bannerTmp.font = _cachedBannerFont;
                        }
                    }
                    var txtRt = _bannerTmp.rectTransform;
                    txtRt.anchorMin = Vector2.zero;
                    txtRt.anchorMax = Vector2.one;
                    txtRt.offsetMin = Vector2.zero;
                    txtRt.offsetMax = Vector2.zero;
                }

                if (_bannerTmp != null)
                {
                    int played = _playedIds.Count;
                    int total = CustomPackManager.CatalogSongs.Count;
                    int tenths = -1;
                    float autoNext = SaveCustomConfig.CustomMarathonAutoNext;
                    if (float.IsFinite(autoNext) && autoNext > 0f && _resultShownTime > 0f)
                    {
                        float rem = Math.Clamp(autoNext - (Time.unscaledTime - _resultShownTime), 0f, 9999f);
                        tenths = (int)MathF.Round(rem * 10f);
                    }

                    // 0.1초 해상도(tenths) 또는 진행 수가 바뀐 프레임에만 문자열을 새로 만들어 TMP에 대입
                    if (played != _lastBannerPlayed || total != _lastBannerTotal || tenths != _lastBannerTenths)
                    {
                        _lastBannerPlayed = played;
                        _lastBannerTotal = total;
                        _lastBannerTenths = tenths;
                        string timerStr = tenths >= 0 ? $" ({tenths / 10}.{tenths % 10}s)" : "";
                        _bannerTmp.text = $"MARATHON {played}/{total} | Enter: Next{timerStr} | Esc: Stop";
                    }
                }
            }
            catch (Exception ex)
            {
                // 예전엔 조용히 삼켜, 생성 도중 실패하면 반쯤 만든 캔버스가 남고 매 프레임 같은 예외를 되풀이할 수 있었다
                _bannerDisabled = true;
                DestroyBanner();
                Mod.Log?.Warning($"[Marathon] 진행 배너를 만들 수 없어 배너만 끕니다(Enter/Esc·자동 진행은 동작): {ex.GetType().Name}: {ex.Message}");
            }
        }

        [HarmonyPatch(typeof(ResultUI), "DoEscape")]
        internal static class ResultUI_DoEscape_Marathon_Patch
        {
            // 관문 Prefix: 정적 bool만 읽어 예외가 날 수 없지만, 불변 규칙대로 결과를 명시한다(전환 중 Esc만 막음)
            private static bool Prefix() => !_transitionTriggered;
        }

        [HarmonyPatch(typeof(ResultUI), nameof(ResultUI.OnShow), typeof(Il2CppReferenceArray<Il2CppSystem.Object>))]
        internal static class ResultUI_OnShow_Marathon_Patch
        {
            private static void Postfix(ResultUI __instance)
            {
                try
                {
                    SmokeTest.OnResultShown();
                    InGameOverlayUI.IsInStage = false;
                    _transitionTriggered = false; // 새 결과창이 떴으면 이전 전환은 끝났다(공식 곡 결과창에서도 ESC가 막히지 않게)
                    if (__instance == null || !SaveCustomConfig.CustomMarathon || !Util.IsCurrentSongCustom())
                    {
                        _playedIds.Clear();
                        _activeResultUI = null;
                        _resultShownTime = -1f;
                        return;
                    }

                    _activeResultUI = __instance;
                    _resultShownTime = Time.unscaledTime;
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(ResultUI), nameof(ResultUI.OnHide))]
        internal static class ResultUI_OnHide_Marathon_Patch
        {
            private static void Postfix()
            {
                try
                {
                    if (!_transitionTriggered)
                        _playedIds.Clear();
                    _activeResultUI = null;
                    _resultShownTime = -1f;
                    DestroyBanner();
                }
                catch { }
            }
        }
    }
}
