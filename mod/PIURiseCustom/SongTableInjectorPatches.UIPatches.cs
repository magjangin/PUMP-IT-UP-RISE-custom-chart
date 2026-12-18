using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Il2Cpp;
using Il2CppData;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace PIURiseCustom
{
    internal static partial class SongTableInjectorPatches
    {
        [HarmonyPatch(typeof(SongDataCell), nameof(SongDataCell.Init), typeof(string), typeof(byte), typeof(int))]
        internal static class SongDataCell_Init_Patch
        {
            private static void Postfix(SongDataCell __instance, string songID)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || __instance is null)
                        return;
                    var pack = CustomPackManager.ResolveBySongId(songID);
                    if (pack == null || string.IsNullOrEmpty(pack.JacketPath) || __instance._eyeCatch == null)
                        return;

                    var sprite = LoadOrGetJacket(pack.JacketPath);
                    SetSpriteIfChanged(__instance._eyeCatch, sprite);
                }
                catch { }
            }
        }

        // 선곡 화면 오른쪽 리스트 셀(MSListBox) 자켓 썸네일 직접 주입
        [HarmonyPatch(typeof(Il2CppAirFishLab.ScrollingList.MSListBox), nameof(Il2CppAirFishLab.ScrollingList.MSListBox.UpdateDisplayContent))]
        internal static class MSListBox_UpdateDisplayContent_Patch
        {
            private static void Postfix(Il2CppAirFishLab.ScrollingList.MSListBox __instance)
            {
                ApplyCustomJacketToBox(__instance);
            }
        }

        [HarmonyPatch(typeof(Il2CppAirFishLab.ScrollingList.MSListBox), nameof(Il2CppAirFishLab.ScrollingList.MSListBox.UpdateLevels))]
        internal static class MSListBox_UpdateLevels_Patch
        {
            private static void Postfix(Il2CppAirFishLab.ScrollingList.MSListBox __instance)
            {
                ApplyCustomJacketToBox(__instance);
            }
        }

        private static void ApplyCustomJacketToBox(Il2CppAirFishLab.ScrollingList.MSListBox box)
        {
            try
            {
                // 리스트 스크롤마다 박스 수 × 2번 불린다. 공식 곡은 관리 사전 조회로 먼저 거르고,
                // Unity 객체 비교(_eyecatchImage == null, IL2CPP 호출)는 커스텀 곡일 때만 한다(v0.3.14).
                if (ModConfig.CustomEnabled?.Value != true || box is null)
                    return;

                var content = box.Content;
                if (content is null)
                    return;

                var pack = CustomPackManager.ResolveBySongId(Util.SongId(content.Song));
                if (pack == null || string.IsNullOrEmpty(pack.JacketPath))
                    return;

                var img = box._eyecatchImage;
                if (img is null || img == null)
                    return;

                var sprite = LoadOrGetJacket(pack.JacketPath);
                SetSpriteIfChanged(img, sprite);
            }
            catch { }
        }

        // 커스텀 곡은 잠금 검사 무조건 통과
        [HarmonyPatch(typeof(MainStation), nameof(MainStation.CheckSongLock))]
        internal static class MainStation_CheckSongLock_Patch
        {
            private static bool Prefix(string songID, ref bool __result)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value == true && CustomPackManager.IsCatalogSongId(songID))
                    {
                        __result = false;
                        return false;
                    }
                }
                catch { }
                return true;
            }
        }

        // 곡 시작 진입: 커스텀 곡은 GAMESTART의 파일/Addressables 커튼 검사를 템플릿 공식 곡으로 통과시킨 뒤
        // Postfix에서 PlayerData.Instance.Song, SelectedLevel, Curtain을 즉시 커스텀 곡으로 복원한다.
        [HarmonyPatch(typeof(MainStation), nameof(MainStation.GAMESTART))]
        internal static class MainStation_GAMESTART_Patch
        {
            internal sealed class GameStartState
            {
                public string OrigSongId;
                public int OrigLevel;
            }

            private static void Prefix(ref string songID, ref string playType, ref int playLevel, ref Song.STEP currentStep, out GameStartState __state)
            {
                __state = null;
                // 관문 Prefix: 여기서 예외가 새면 원본 GAMESTART가 건너뛰어져 공식 곡까지 시작되지 않으므로 격리한다(v0.3.4)
                try
                {
                    PrefixCore(ref songID, ref playType, ref playLevel, ref currentStep, ref __state);
                }
                catch (Exception ex)
                {
                    __state = null;
                    Mod.Log?.Error($"[MainStation.GAMESTART] 전처리 오류(원본 그대로 진행): {ex}");
                }
            }

            private static void PrefixCore(ref string songID, ref string playType, ref int playLevel, ref Song.STEP currentStep, ref GameStartState __state)
            {
                Mod.Log?.Msg($"[MainStation.GAMESTART] songID={songID}, playType={playType}, lv={playLevel}, step={currentStep}");

                if (ModConfig.CustomEnabled?.Value == true && CustomPackManager.IsCatalogSongId(songID))
                {
                    if (string.IsNullOrEmpty(TemplateOfficialSongId))
                    {
                        Mod.Log?.Warning($"[MainStation.GAMESTART] 템플릿 공식 곡을 찾지 못해 커스텀 곡({songID}) 우회를 적용할 수 없습니다");
                        return;
                    }
                    int safeLevel = playLevel > 0 ? playLevel : 10;
                    __state = new GameStartState
                    {
                        OrigSongId = songID,
                        OrigLevel = safeLevel
                    };
                    LastCustomSelectedLevel = safeLevel;
                    songID = TemplateOfficialSongId;
                    playType = TemplateOfficialPlayType;
                    playLevel = TemplateOfficialLevel;
                    currentStep = Song.STEP.Single;
                    Mod.Log?.Msg($"[MainStation.GAMESTART] 커스텀 곡({__state.OrigSongId} Lv.{__state.OrigLevel}) → 템플릿({songID} {playType} Lv.{playLevel}) 경유 씬 전환");
                }
            }

            private static void Postfix(GameStartState __state)
            {
                if (__state == null)
                    return;

                try
                {
                    var db = PIUDataBase.Instance;
                    var pd = PlayerData.Instance;
                    if (db != null && pd != null && TryGetSongSafe(db.songTable, __state.OrigSongId, out var origSong))
                    {
                        pd.Song = origSong;
                        pd.SelectedLevel = __state.OrigLevel;

                        var pack = CustomPackManager.ResolveBySongId(__state.OrigSongId);
                        string loadingImg = pack?.LoadingThumbnailPath ?? pack?.JacketPath;
                        if (!string.IsNullOrEmpty(loadingImg))
                        {
                            var spr = LoadOrGetJacket(loadingImg);
                            if (spr != null)
                                pd.Curtain = spr;
                        }

                        Mod.Log?.Msg($"[MainStation.GAMESTART] 복원 완료 → {__state.OrigSongId} ({pd.Song.TitleEng}, Lv.{pd.SelectedLevel})");
                    }
                }
                catch (Exception ex)
                {
                    Mod.Log?.Error($"[MainStation.GAMESTART] 복원 실패: {ex}");
                }
            }
        }

        // 실제 인게임 로딩 커튼 UI(IngameSongInfoUI) 배경 이미지 및 난이도 표시 복원
        [HarmonyPatch(typeof(IngameSongInfoUI), nameof(IngameSongInfoUI.OnShow), typeof(Il2CppReferenceArray<Il2CppSystem.Object>))]
        internal static class IngameSongInfoUI_OnShow_Patch
        {
            // 키는 GetInstanceID()다(v0.3.30). 예전엔 IL2CPP 포인터를 키로 써서, 씬 전환으로 파괴된 제목 TMP의 주소를 새 TMP가 재사용하면
            // 마퀴 비활성화 스캔을 건너뛰고(새 객체의 스크롤 컴포넌트가 살아남음) 이전 객체의 글꼴 크기를 물려받을 수 있었다.
            // 인스턴스 ID는 한 실행 동안 재사용되지 않는다. 상한을 넘으면(곡을 아주 많이 플레이) 비우고 다시 채운다.
            private const int MaxTrackedTitles = 256;
            private static readonly Dictionary<int, float> _origTitleFontSize = new();
            private static readonly HashSet<int> _marqueeDisabledTmps = new();

            private static void Prefix()
            {
                // 관문 Prefix: 예외가 새면 원본 OnShow(로딩 커튼)까지 건너뛰므로 격리
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || !Util.IsCurrentSongCustom()) return;
                    var pd = PlayerData.Instance;
                    if (pd != null)
                        pd.SelectedLevel = LastCustomSelectedLevel;
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[IngameSongInfoUI] 난이도 복원 실패(원본 진행): {ex.Message}");
                }
            }

            private static void Postfix(IngameSongInfoUI __instance)
            {
                if (ModConfig.CustomEnabled?.Value != true || __instance == null)
                    return;

                CustomPack pack;
                try
                {
                    pack = CustomPackManager.ResolveBySongId(Util.CurrentSongId());
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[IngameSongInfoUI] 현재 곡 팩 조회 실패(원본 유지): {ex.Message}");
                    return;
                }
                if (pack == null)
                    return;

                try
                {
                    string loadingImg = pack.LoadingThumbnailPath ?? pack.JacketPath;
                    if (!string.IsNullOrEmpty(loadingImg) && __instance._bgImage != null)
                    {
                        var pd = PlayerData.Instance;
                        if (pd != null)
                        {
                            var sprite = LoadOrGetJacket(loadingImg);
                            if (sprite != null)
                            {
                                SetSpriteIfChanged(__instance._bgImage, sprite);
                                pd.Curtain = sprite;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[IngameSongInfoUI] 로딩 커튼 이미지 교체 실패(원본 이미지 유지): {ex.Message}");
                }

                // 긴 커스텀 곡 제목이 로딩 커튼에서 배지 위로 삐져나오며 스크롤되지 않도록 고정 + 자동 축소
                try
                {
                    var titleTmp = __instance._titleText;
                    if (titleTmp != null)
                    {
                        int tmpId = titleTmp.GetInstanceID();
                        if (_origTitleFontSize.Count >= MaxTrackedTitles && !_origTitleFontSize.ContainsKey(tmpId))
                        {
                            _origTitleFontSize.Clear();
                            _marqueeDisabledTmps.Clear();
                        }
                        if (!_origTitleFontSize.TryGetValue(tmpId, out float origSize))
                        {
                            origSize = titleTmp.fontSize > 24f ? titleTmp.fontSize : 60f;
                            _origTitleFontSize[tmpId] = origSize;
                        }

                        if (_marqueeDisabledTmps.Add(tmpId) && titleTmp.gameObject != null)
                        {
                            var behaviours = titleTmp.gameObject.GetComponents<MonoBehaviour>();
                            if (behaviours != null)
                            {
                                for (int i = 0; i < behaviours.Length; i++)
                                {
                                    var b = behaviours[i];
                                    if (b == null) continue;
                                    string tn = b.GetIl2CppType()?.Name ?? "";
                                    if (tn.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        tn.IndexOf("Marquee", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        tn.IndexOf("Flow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        tn.IndexOf("Slide", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        b.enabled = false;
                                    }
                                }
                            }
                        }

                        titleTmp.enableWordWrapping = false;
                        titleTmp.enableAutoSizing = true;
                        titleTmp.fontSizeMin = 24f;
                        titleTmp.fontSizeMax = origSize;
                        titleTmp.overflowMode = Il2CppTMPro.TextOverflowModes.Ellipsis;
                    }
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(IngameSongInfoUI), nameof(IngameSongInfoUI.SetNumberImages))]
        internal static class IngameSongInfoUI_SetNumberImages_Patch
        {
            private static void Prefix(ref int level)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value == true && Util.IsCurrentSongCustom())
                        level = LastCustomSelectedLevel;
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(IngameSongInfoUI), nameof(IngameSongInfoUI.SetLevelType))]
        internal static class IngameSongInfoUI_SetLevelType_Patch
        {
            private static void Prefix(ref int lv)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value == true && Util.IsCurrentSongCustom())
                        lv = LastCustomSelectedLevel;
                }
                catch { }
            }
        }

        // 결과 화면(DANCE GRADE) 상단 바 자켓 이미지 교체
        [HarmonyPatch(typeof(ResultDefaultGameInfo), nameof(ResultDefaultGameInfo.SetData))]
        internal static class ResultDefaultGameInfo_SetData_Patch
        {
            private static void Postfix(ResultDefaultGameInfo __instance, Song song)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || __instance is null || song is null)
                        return;

                    var pack = CustomPackManager.ResolveBySongId(Util.SongId(song));
                    if (pack == null || string.IsNullOrEmpty(pack.JacketPath))
                        return;

                    if (__instance == null || __instance._cover == null)
                        return;

                    var sprite = LoadOrGetJacket(pack.JacketPath);
                    SetSpriteIfChanged(__instance._cover, sprite);
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(IngameSongInfoUI), nameof(IngameSongInfoUI.SetInfoData))]
        internal static class IngameSongInfoUI_SetInfoData_Patch
        {
            private static void Postfix(IngameSongInfoUI __instance, Song currentSong)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || __instance is null || currentSong is null)
                        return;

                    var pack = CustomPackManager.ResolveBySongId(Util.SongId(currentSong));
                    string loadingImg = pack?.LoadingThumbnailPath ?? pack?.JacketPath;
                    if (string.IsNullOrEmpty(loadingImg))
                        return;

                    if (__instance == null || __instance._bgImage == null)
                        return;

                    var sprite = LoadOrGetJacket(loadingImg);
                    SetSpriteIfChanged(__instance._bgImage, sprite);
                }
                catch { }
            }
        }

        // 멀티 방 생성 창(F3): 원본 SetSongInit이 NullReferenceException으로 죽으면 호출한 MultiStageRoomListUI.DoCreateRoom이 중단되어
        // 창의 SetKeyAction(키 등록)이 실행되지 않고 ESC/ENTER가 먹통이 된다(2026-11-23 실기).
        // 진짜 원인은 오프라인에서 PlayerData.DLCEntrys가 null인 것(공식 곡으로도 재현) → Prefix 첫 줄의 EnsureOfflineDlcEntries가 해결한다.
        // 커스텀 곡 ID는 자켓 스프라이트 조회가 비는 등 원본에 넘기기 안전하지 않아, 다른 UI와 같은 방식으로 원본에는 공식 템플릿 곡 ID를 넘기고
        // Postfix에서 제목·자켓만 커스텀으로 덮어쓴다.
        [HarmonyPatch(typeof(MultiStageCreateRoomPopup), nameof(MultiStageCreateRoomPopup.SetSongInit))]
        internal static class MultiStageCreateRoomPopup_SetSongInit_Patch
        {
            private static void Prefix(ref string songId, out string __state)
            {
                __state = null;
                OfflineStubPatches.EnsureOfflineDlcEntries("CreateRoomPopup.SetSongInit"); // 진짜 원인: 오프라인에서 DLCEntrys가 null → 원본이 NRE
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || string.IsNullOrEmpty(TemplateOfficialSongId))
                        return;
                    if (CustomPackManager.ResolveBySongId(songId) == null)
                        return;

                    __state = songId;            // Postfix에서 커스텀 제목·자켓을 되돌려 놓기 위해 원래 ID를 기억
                    songId = TemplateOfficialSongId;
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CreateRoomPopup] 템플릿 곡 치환 실패: {ex.Message}");
                }
            }

            private static void Postfix(MultiStageCreateRoomPopup __instance, string __state)
            {
                if (__state == null || __instance == null)
                    return;

                try
                {
                    var pack = CustomPackManager.ResolveBySongId(__state);
                    if (pack == null)
                        return;

                    if (__instance._songName != null && !string.IsNullOrEmpty(pack.Title))
                        __instance._songName.text = pack.Title;

                    if (__instance._eyeCatch != null && !string.IsNullOrEmpty(pack.JacketPath))
                    {
                        var sprite = LoadOrGetJacket(pack.JacketPath);
                        SetSpriteIfChanged(__instance._eyeCatch, sprite);
                    }
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CreateRoomPopup] 커스텀 제목·자켓 복원 실패: {ex.Message}");
                }
            }
        }

        // 곡 로딩 화면(BGAPlayerLoader) 배경 이미지도 커스텀 로딩 썸네일(16:9 우선)로 교체
        [HarmonyPatch(typeof(BGAPlayerLoader), nameof(BGAPlayerLoader.SetInfoData))]
        internal static class BGAPlayerLoader_SetInfoData_Patch
        {
            private static void Postfix(BGAPlayerLoader __instance, Song currentSong)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true)
                        return;
                    var pack = CustomPackManager.ResolveBySongId(Util.SongId(currentSong));
                    string loadingImg = pack?.LoadingThumbnailPath ?? pack?.JacketPath;
                    if (string.IsNullOrEmpty(loadingImg) || __instance == null || __instance._bgImage == null)
                        return;

                    var sprite = LoadOrGetJacket(loadingImg);
                    SetSpriteIfChanged(__instance._bgImage, sprite);
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(SongListContent), nameof(SongListContent.GetEyecatchSprite))]
        internal static class SongListContent_GetEyecatchSprite_Patch
        {
            // 반환값이 있는 메서드의 Postfix가 예외를 던지면 IL2CPP 트램펄린이 기본값(null)을 돌려줘 공식 곡 자켓까지 사라진다 → 격리
            private static void Postfix(SongListContent __instance, ref Sprite __result)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || __instance == null)
                        return;

                    var pack = CustomPackManager.ResolveBySongId(Util.SongId(__instance.Song));
                    if (pack == null || string.IsNullOrEmpty(pack.JacketPath))
                        return;

                    var sprite = LoadOrGetJacket(pack.JacketPath);
                    if (sprite != null)
                        __result = sprite;
                }
                catch { }
            }
        }

        [HarmonyPatch(typeof(SongListContent), nameof(SongListContent.GetArcadeEyecatchSprite))]
        internal static class SongListContent_GetArcadeEyecatchSprite_Patch
        {
            // 반환값이 있는 메서드의 Postfix가 예외를 던지면 IL2CPP 트램펄린이 기본값(null)을 돌려줘 공식 곡 자켓까지 사라진다 → 격리
            private static void Postfix(SongListContent __instance, ref Sprite __result)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || __instance == null)
                        return;

                    var pack = CustomPackManager.ResolveBySongId(Util.SongId(__instance.Song));
                    if (pack == null || string.IsNullOrEmpty(pack.JacketPath))
                        return;

                    var sprite = LoadOrGetJacket(pack.JacketPath);
                    if (sprite != null)
                        __result = sprite;
                }
                catch { }
            }
        }
    }
}
