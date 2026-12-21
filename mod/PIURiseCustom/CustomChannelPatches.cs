using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppPIUUtil;
using UnityEngine;

namespace PIURiseCustom
{
    /// <summary>
    /// 식스타게이트 스타일의 독립 'CUSTOM' 채널 탭을 선곡 화면에 추가한다.
    /// - 상단 채널 탭: ALL TUNES | CUSTOM | LEGACY | FIESTA ...
    /// - CUSTOM 채널 선택 시 hwa/ 하위 폴더의 커스텀 곡들만 모아서 표시한다.
    /// </summary>
    internal static class CustomChannelPatches
    {
        // CUSTOM 탭의 채널 값. 게임 enum에 없는 값을 쓴다(기본 99). 업데이트로 게임이 99번 채널을 새로 정의하면 그 채널과 섞이므로
        // 부팅 때 interop enum(게임 메타데이터에서 생성)을 보고 정의되지 않은 값을 99부터 위로 찾는다(v0.3.32, 업데이트 내성).
        private const int PreferredCustomChannelValue = 99;
        public static readonly CommonEnums.Channel CUSTOM_CHANNEL = PickFreeChannelValue();

        private static CommonEnums.Channel PickFreeChannelValue()
        {
            try
            {
                for (int v = PreferredCustomChannelValue; v < PreferredCustomChannelValue + 1000; v++)
                {
                    if (!Enum.IsDefined(typeof(CommonEnums.Channel), v))
                    {
                        if (v != PreferredCustomChannelValue)
                            Mod.Log?.Warning($"[CustomChannel] 게임이 채널 값 {PreferredCustomChannelValue}을(를) 정의하고 있어 CUSTOM 탭에 {v}을(를) 씁니다(게임 업데이트 감지, docs/hooks.md 점검)");
                        return (CommonEnums.Channel)v;
                    }
                }
            }
            catch { }
            return (CommonEnums.Channel)PreferredCustomChannelValue;
        }

        private static Sprite _customLabelSelected;
        private static Sprite _customLabelUnselected;

        private static readonly string[][] CustomWordGlyphs =
        {
            new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" }, // C
            new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" }, // U
            new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" }, // S
            new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }, // T
            new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" }, // O
            new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" }  // M
        };

        private static bool IsSpriteAlive(Sprite spr) => spr != null && spr.texture != null;

        private static Sprite GetCustomChannelSprite(bool selected)
        {
            Sprite cached = selected ? _customLabelSelected : _customLabelUnselected;
            if (IsSpriteAlive(cached)) return cached;
            if (cached != null)
                UnityEngine.Object.Destroy(cached);

            // 5x7 비트맵 폰트로 "CUSTOM" 텍스트 텍스처 생성 (256x64, 투명 배경)
            const int w = 256;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];

            Color32 fg = selected
                ? new Color32(255, 255, 255, 255)
                : new Color32(210, 225, 245, 235);
            Color32 shadow = new Color32(0, 0, 0, 160);

            string[][] word = CustomWordGlyphs;

            int scale = 5;
            int charW = 5 * scale;
            int gap = 8;
            int totalW = word.Length * charW + (word.Length - 1) * gap;
            int startX = (w - totalW) / 2;
            int startY = (h - 7 * scale) / 2;

            for (int gi = 0; gi < word.Length; gi++)
            {
                int ox = startX + gi * (charW + gap);
                string[] g = word[gi];
                for (int row = 0; row < 7; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        if (g[row][col] != '1') continue;
                        // 약간의 이탤릭 기울기(PIU 채널 탭 스타일)
                        int skew = (6 - row) / 2;
                        int px = ox + col * scale + skew;
                        int py = h - 1 - (startY + row * scale);

                        for (int dy = 0; dy < scale; dy++)
                        {
                            for (int dx = 0; dx < scale; dx++)
                            {
                                int x = px + dx;
                                int y = py - dy;
                                // 그림자 (이미 그려진 전경 픽셀은 덮어쓰지 않음)
                                int sx = x + 2;
                                int sy = y - 2;
                                if (sx >= 0 && sx < w && sy >= 0 && sy < h && pixels[sy * w + sx].a == 0)
                                    pixels[sy * w + sx] = shadow;
                                if (x >= 0 && x < w && y >= 0 && y < h)
                                    pixels[y * w + x] = fg;
                            }
                        }
                    }
                }
            }

            Sprite spr = null;
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                spr = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                spr.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            catch
            {
                if (spr != null) { try { UnityEngine.Object.Destroy(spr); } catch { } }
                UnityEngine.Object.Destroy(tex);
                throw;
            }

            if (selected) _customLabelSelected = spr;
            else _customLabelUnselected = spr;
            return spr;
        }

        private static Il2CppSystem.Collections.Generic.List<SongListContent> BuildCustomContentList(Mk2SongLoader loader)
        {
            var result = new Il2CppSystem.Collections.Generic.List<SongListContent>(CustomPackManager.CatalogSongs.Count);
            if (loader == null || loader._contents == null)
                return result;

            for (int i = 0; i < loader._contents.Count; i++)
            {
                var item = loader._contents[i];
                if (item != null && CustomPackManager.IsCatalogSongId(Util.SongId(item.Song)))
                    result.Add(item);
            }
            return result;
        }

        // 1. CacheAllChannels 이후 _channelCache[CUSTOM_CHANNEL] 채우기
        [HarmonyPatch(typeof(Mk2SongLoader), nameof(Mk2SongLoader.CacheAllChannels))]
        internal static class Mk2SongLoader_CacheAllChannels_Patch
        {
            private static void Postfix(Mk2SongLoader __instance)
            {
                if (ModConfig.CustomEnabled?.Value != true || __instance == null || __instance._channelCache == null)
                    return;

                try
                {
                    var list = BuildCustomContentList(__instance);
                    __instance._channelCache[CUSTOM_CHANNEL] = list;
                    Mod.Log?.Msg($"[CustomChannel] CUSTOM 채널 캐시 등록 완료: {list.Count}곡");
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CustomChannel] CUSTOM 채널 캐시 등록 실패: {ex.Message}");
                }
            }
        }

        // 2. IsEmpty(CUSTOM_CHANNEL)
        [HarmonyPatch(typeof(Mk2SongLoader), nameof(Mk2SongLoader.IsEmpty))]
        internal static class Mk2SongLoader_IsEmpty_Patch
        {
            private static bool Prefix(CommonEnums.Channel channel, ref bool __result)
            {
                if (channel != CUSTOM_CHANNEL)
                    return true;

                try
                {
                    __result = ModConfig.CustomEnabled?.Value != true || CustomPackManager.CatalogSongs.Count == 0;
                    return false;
                }
                catch
                {
                    __result = true;
                    return false;
                }
            }
        }

        // 3. GetChannelSongList(CUSTOM_CHANNEL)
        [HarmonyPatch(typeof(Mk2SongLoader), nameof(Mk2SongLoader.GetChannelSongList))]
        internal static class Mk2SongLoader_GetChannelSongList_Patch
        {
            private static bool Prefix(Mk2SongLoader __instance, CommonEnums.Channel channel, ref Il2CppSystem.Collections.Generic.List<SongListContent> __result)
            {
                if (channel != CUSTOM_CHANNEL)
                    return true;

                try
                {
                    if (__instance != null && __instance._channelCache != null && __instance._channelCache.ContainsKey(CUSTOM_CHANNEL))
                    {
                        var cached = __instance._channelCache[CUSTOM_CHANNEL];
                        if (cached != null)
                        {
                            __result = cached;
                            return false;
                        }
                    }
                    __result = BuildCustomContentList(__instance);
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CustomChannel] CUSTOM 목록 조회 실패 → 빈 목록: {ex.Message}");
                    __result = new Il2CppSystem.Collections.Generic.List<SongListContent>();
                }

                return false;
            }
        }

        // 4. 채널 탭 UI에 CUSTOM 채널 삽입 (ALLTUNES 바로 다음 위치)
        [HarmonyPatch(typeof(NewChannelListUI), nameof(NewChannelListUI.InitializeListForBoxes))]
        internal static class NewChannelListUI_InitializeListForBoxes_Patch
        {
            private static void Prefix(NewChannelListUI __instance)
            {
                if (ModConfig.CustomEnabled?.Value != true || CustomPackManager.CatalogSongs.Count == 0)
                    return;

                try
                {
                    var list = __instance?.channelList;
                    if (list == null)
                        return;

                    bool exists = false;
                    int allTunesIdx = -1;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] == CUSTOM_CHANNEL) exists = true;
                        if (list[i] == CommonEnums.Channel.ALLTUNES) allTunesIdx = i;
                    }

                    if (!exists)
                    {
                        int insertAt = allTunesIdx >= 0 ? allTunesIdx + 1 : 0;
                        list.Insert(insertAt, CUSTOM_CHANNEL);
                        Mod.Log?.Msg($"[CustomChannel] NewChannelListUI.channelList[{insertAt}]에 CUSTOM 탭 추가 완료");
                    }
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CustomChannel] CUSTOM 탭 추가 실패(기존 채널은 정상): {ex.Message}");
                }
            }
        }

        // 5. 채널 박스 스프라이트: CUSTOM_CHANNEL이면 자체 생성한 "CUSTOM" 스프라이트 적용
        [HarmonyPatch(typeof(NewChannelListBox), nameof(NewChannelListBox.UpdateChannelSprite))]
        internal static class NewChannelListBox_UpdateChannelSprite_Patch
        {
            private static bool Prefix(NewChannelListBox __instance, CommonEnums.Channel channel)
            {
                if (channel != CUSTOM_CHANNEL)
                    return true;
                if (__instance == null)
                    return false;

                try
                {
                    if (__instance.textImage != null)
                    {
                        SongTableInjectorPatches.SetSpriteIfChanged(__instance.textImage, GetCustomChannelSprite(true), resetColor: false);
                        __instance.textImage.preserveAspect = true;
                    }
                    if (__instance.unTextImage != null)
                    {
                        SongTableInjectorPatches.SetSpriteIfChanged(__instance.unTextImage, GetCustomChannelSprite(false), resetColor: false);
                        __instance.unTextImage.preserveAspect = true;
                    }
                    if (__instance.bgImage != null && __instance._normalSpr != null)
                    {
                        SongTableInjectorPatches.SetSpriteIfChanged(__instance.bgImage, __instance._normalSpr, resetColor: false);
                    }
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CustomChannel] UpdateChannelSprite 오류: {ex.Message}");
                }

                return false;
            }
        }

        // 6. 선택된 채널 애니메이션 전환 시에도 CUSTOM 라벨 스프라이트 유지
        [HarmonyPatch(typeof(NewChannelListUI), nameof(NewChannelListUI.StartSelectedChannelAni))]
        internal static class NewChannelListUI_StartSelectedChannelAni_Patch
        {
            private static void Postfix(NewChannelListUI __instance, CommonEnums.Channel channel)
            {
                if (channel != CUSTOM_CHANNEL || __instance == null)
                    return;

                try
                {
                    var spr = GetCustomChannelSprite(true);
                    var imgB = __instance._channelTextImageB;
                    if (imgB != null)
                    {
                        SongTableInjectorPatches.SetSpriteIfChanged(imgB, spr, resetColor: false);
                        imgB.preserveAspect = true;
                    }
                    var imgC = __instance._channelTextImageC;
                    if (imgC != null)
                    {
                        SongTableInjectorPatches.SetSpriteIfChanged(imgC, spr, resetColor: false);
                        imgC.preserveAspect = true;
                    }
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[CustomChannel] StartSelectedChannelAni 오류: {ex.Message}");
                }
            }
        }
    }
}
