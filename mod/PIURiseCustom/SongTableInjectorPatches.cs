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
    /// <summary>
    /// hwa/ 하위 폴더의 커스텀 곡들을 PIUDataBase.songTable에 독립 곡(ID 990001...)으로 등록하고,
    /// 선곡 화면 자켓(EyecatchSprite)을 폴더의 cover.png / Thumbnail.png 등으로 교체한다.
    /// </summary>
    internal static partial class SongTableInjectorPatches
    {
        // 커스텀 곡(990001…)을 GAMESTART·PlayBase.LoadStep·방 생성 창에 넘길 때 원본 DataAssets/Addressables 검사 통과용으로 쓰는 공식 템플릿 곡 정보
        // (songTable 주입 때 처음 만난 공식 곡으로 정해진다. 공식 곡이 하나도 없으면 null → 커스텀 곡 시작 불가)
        internal static string TemplateOfficialSongId;
        internal static int TemplateOfficialLevel = 1;
        internal static string TemplateOfficialPlayType = "Single";
        private static bool _templateFromMainTable;

        // 마지막으로 선택한 커스텀 곡의 원래 난이도 (로딩 화면/인게임 UI 표시 복원용)
        internal static int LastCustomSelectedLevel = 10;

        private static void InjectIntoTable(Il2CppSystem.Collections.Generic.Dictionary<string, Song> table, string tableName, bool isMainTable)
        {
            if (ModConfig.CustomEnabled?.Value != true || table == null)
                return;

            var songs = CustomPackManager.CatalogSongs;
            if (songs.Count == 0)
                return;

            // 공식 곡 중 하나를 찾아 Channel/Generation 기본값 및 템플릿 ID 확보.
            // 템플릿 ID는 GAMESTART·LoadStep이 쓰므로 songTable 곡이 우선이다(v0.3.11). 아케이드 표가 먼저 캐시되면 거기서 임시로 정하되,
            // 뒤이어 songTable을 주입할 때 songTable 곡으로 다시 정한다(아케이드 전용 곡이 템플릿으로 남지 않게).
            bool mayPickTemplateId = TemplateOfficialSongId == null || (isMainTable && !_templateFromMainTable);
            Song template = null;
            string bestTemplateId = null;
            int bestTemplateLevel = 1;
            int bestScore = -1;

            foreach (var kv in table)
            {
                if (CustomPackManager.IsCatalogSongId(kv.Key) || kv.Value == null)
                    continue;

                var candidate = kv.Value;
                if (template == null)
                    template = candidate;

                if (!mayPickTemplateId)
                    break;

                bool unlocked = false;
                bool hasSingle = false;
                int firstSingleLv = 1;
                try
                {
                    unlocked = candidate.LockValue == 0;
                    var levels = candidate.Levels;
                    var sList = (levels != null && levels.ContainsKey(Song.STEP.Single)) ? levels[Song.STEP.Single] : null;
                    if (sList != null && sList.Count > 0)
                    {
                        hasSingle = true;
                        firstSingleLv = sList[0];
                    }
                }
                catch { }

                int score = (unlocked ? 2 : 0) + (hasSingle ? 1 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTemplateId = kv.Key;
                    bestTemplateLevel = firstSingleLv;
                    if (score == 3)
                    {
                        template = candidate;
                        break;
                    }
                }
            }

            if (mayPickTemplateId && bestTemplateId != null)
            {
                TemplateOfficialSongId = bestTemplateId;
                _templateFromMainTable = isMainTable;
                TemplateOfficialLevel = bestTemplateLevel;
                TemplateOfficialPlayType = "Single";
            }

            int defaultChannel = template != null ? template.Channel : 1;
            int defaultGen = template != null ? template.Generation : 0;
            int defaultLenType = template != null ? template.LengthType : 0;
            string defaultImgPath = template != null ? template.IcathImgPath : "";

            int injected = 0;
            int collided = 0;
            foreach (var pack in songs)
            {
                try
                {
                    // 업데이트 내성(풀코스 2회차): 게임이 나중에 같은 번호(99xxxx)의 공식 곡을 추가하면 예전엔 table[ID] = 커스텀 곡으로
                    // 그 공식 곡을 조용히 덮어써 목록에서 사라지게 했다. 이미 있는 항목이 이 모드가 넣은 곡(같은 ID·제목·아티스트)이 아니면
                    // 공식 곡으로 보고 건너뛴다 — 커스텀 곡 번호는 SaveCustomKey/song_ids.txt에서 바꿀 수 있다.
                    if (IsForeignSongAt(table, pack))
                    {
                        collided++;
                        Mod.Log?.Error($"[SongInjector] {tableName}: 커스텀 곡 ID {pack.SongId} ({pack.Title})가 게임의 기존 곡 ID와 겹쳐 등록하지 않았습니다 " +
                                       "— SaveCustomKey/song_ids.txt에서 이 곡의 번호를 쓰지 않은 큰 번호로 바꾼 뒤 게임을 다시 켜세요");
                        continue;
                    }

                    var levelsDict = new Il2CppSystem.Collections.Generic.Dictionary<Song.STEP, Il2CppSystem.Collections.Generic.List<int>>();
                    var hiddensDict = new Il2CppSystem.Collections.Generic.Dictionary<Song.STEP, Il2CppSystem.Collections.Generic.List<int>>();

                    int sLv = pack.SingleLevel > 0 ? pack.SingleLevel : 10;
                    int dLv = pack.DoubleLevel > 0 ? pack.DoubleLevel : sLv;

                    int singleCap = (pack.SingleLevels != null && pack.SingleLevels.Count > 0) ? pack.SingleLevels.Count : 1;
                    var singleList = new Il2CppSystem.Collections.Generic.List<int>(singleCap);
                    if (pack.SingleLevels != null && pack.SingleLevels.Count > 0)
                    {
                        for (int i = 0; i < pack.SingleLevels.Count; i++)
                            singleList.Add(pack.SingleLevels[i]);
                    }
                    else
                    {
                        singleList.Add(sLv);
                    }
                    levelsDict[Song.STEP.Single] = singleList;

                    var srcDouble = (pack.DoubleLevels != null && pack.DoubleLevels.Count > 0)
                        ? pack.DoubleLevels
                        : (pack.SingleLevels != null && pack.SingleLevels.Count > 0 ? pack.SingleLevels : null);

                    int doubleCap = (srcDouble != null && srcDouble.Count > 0) ? srcDouble.Count : 1;
                    var halfDoubleList = new Il2CppSystem.Collections.Generic.List<int>(doubleCap);
                    var doubleList = new Il2CppSystem.Collections.Generic.List<int>(doubleCap);
                    if (srcDouble != null && srcDouble.Count > 0)
                    {
                        for (int i = 0; i < srcDouble.Count; i++)
                        {
                            halfDoubleList.Add(srcDouble[i]);
                            doubleList.Add(srcDouble[i]);
                        }
                    }
                    else
                    {
                        halfDoubleList.Add(dLv);
                        doubleList.Add(dLv);
                    }
                    levelsDict[Song.STEP.HalfDouble] = halfDoubleList;
                    levelsDict[Song.STEP.Double] = doubleList;

                    hiddensDict[Song.STEP.Single] = new Il2CppSystem.Collections.Generic.List<int>();
                    hiddensDict[Song.STEP.Double] = new Il2CppSystem.Collections.Generic.List<int>();
                    hiddensDict[Song.STEP.HalfDouble] = new Il2CppSystem.Collections.Generic.List<int>();

                    var customSong = new Song
                    {
                        ParentID = pack.SongId,
                        ID = pack.SongId,
                        Bpm = string.IsNullOrEmpty(pack.BpmText) ? "120" : pack.BpmText,
                        TitleEng = pack.Title,
                        TitleKor = pack.Title,
                        ArtistEng = pack.Artist,
                        ArtistKor = pack.Artist,
                        Channel = defaultChannel,
                        LockValue = 0,
                        LengthType = defaultLenType,
                        Generation = defaultGen,
                        IcathImgPath = defaultImgPath,
                        Levels = levelsDict,
                        Hiddens = hiddensDict
                    };

                    table[pack.SongId] = customSong;
                    injected++;
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[SongInjector] {pack.SongId} ({pack.Title}) 등록 실패: {ex.Message}");
                }
            }

            Mod.Log?.Msg($"[SongInjector] {tableName}에 hwa 커스텀 곡 {injected}/{songs.Count}개 등록 완료 (템플릿={TemplateOfficialSongId} {TemplateOfficialPlayType} Lv.{TemplateOfficialLevel})" +
                         (collided > 0 ? $", 기존 곡 ID와 겹쳐 건너뜀 {collided}개" : ""));
        }

        /// <summary>
        /// Il2CppSystem.Collections.Generic.Dictionary&lt;string, Song&gt;.TryGetValue는 Song(비블리터블 값 형식)을 out 인자로 넘길 때
        /// Il2CppInterop이 8바이트 IntPtr 슬롯에 구조체 전체를 덮어써 coreclr.dll 0xc0000005 크래시를 유발할 수 있다.
        /// ContainsKey + 인덱서(get_Item, 힙 박싱 반환)로 안전하게 조회한다.
        /// </summary>
        internal static bool TryGetSongSafe(Il2CppSystem.Collections.Generic.Dictionary<string, Song> table, string songId, out Song song)
        {
            song = null;
            if (table == null || string.IsNullOrEmpty(songId) || !table.ContainsKey(songId))
                return false;
            song = table[songId];
            return song != null;
        }

        /// <summary>
        /// table에 pack.SongId 항목이 이미 있고 그것이 이 모드가 넣은 곡이 아니면 true. 같은 실행에서 표가 다시 캐시될 때는
        /// 직전에 우리가 넣은 곡(ID·ParentID·제목·아티스트가 팩과 같음)이 들어 있으므로 덮어써도 된다. 읽기 실패는 "충돌 아님"으로 본다(예전 동작 유지).
        /// </summary>
        private static bool IsForeignSongAt(Il2CppSystem.Collections.Generic.Dictionary<string, Song> table, CustomPack pack)
        {
            try
            {
                if (!TryGetSongSafe(table, pack.SongId, out var existing))
                    return false;
                return !(string.Equals(existing.ParentID, pack.SongId, StringComparison.Ordinal) &&
                         string.Equals(existing.TitleEng, pack.Title, StringComparison.Ordinal) &&
                         string.Equals(existing.ArtistEng, pack.Artist, StringComparison.Ordinal));
            }
            catch
            {
                return false;
            }
        }

        [HarmonyPatch(typeof(Mk2SongLoader), nameof(Mk2SongLoader.CacheSongTable))]
        internal static class Mk2SongLoader_CacheSongTable_Patch
        {
            private static void Prefix()
            {
                // Prefix 예외는 원본 CacheSongTable까지 건너뛰게 만들어 공식 곡 목록이 비므로 반드시 격리
                try
                {
                    var db = PIUDataBase.Instance;
                    if (db != null)
                        InjectIntoTable(db.songTable, "songTable", isMainTable: true);
                }
                catch (Exception ex)
                {
                    Mod.Log?.Error($"[SongInjector] songTable 주입 실패(공식 곡은 정상 유지): {ex}");
                }
            }

            private static void Postfix(Mk2SongLoader __instance)
            {
                if (__instance == null) return;
                try
                {
                    int total = __instance._contents != null ? __instance._contents.Count : -1;
                    var allList = (__instance._channelCache != null &&
                                   __instance._channelCache.ContainsKey(Il2CppPIUUtil.CommonEnums.Channel.ALLTUNES))
                        ? __instance._channelCache[Il2CppPIUUtil.CommonEnums.Channel.ALLTUNES]
                        : null;
                    int allTunes = allList != null ? allList.Count : -1;
                    Mod.Log?.Msg($"[SongInjector] CacheSongTable 완료: _contents={total}, ALLTUNES={allTunes}");
                    // 첫 커스텀 곡의 오디오·차트를 미리 백그라운드 선읽기해 첫 선곡 프리뷰 진입 시 메인 스레드 디스크 읽기 렉 제거
                    if (ModConfig.CustomEnabled?.Value == true && CustomPackManager.CatalogSongs.Count > 0)
                        CustomMediaPatches.PrefetchPack(CustomPackManager.CatalogSongs[0]);
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[SongInjector] CacheSongTable 진단 로그 오류: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(Mk2SongLoader), nameof(Mk2SongLoader.CacheArcadeSongTable))]
        internal static class Mk2SongLoader_CacheArcadeSongTable_Patch
        {
            private static void Prefix()
            {
                try
                {
                    var db = PIUDataBase.Instance;
                    if (db != null)
                        InjectIntoTable(db.acSongTable, "acSongTable", isMainTable: false);
                }
                catch (Exception ex)
                {
                    Mod.Log?.Error($"[SongInjector] acSongTable 주입 실패(공식 곡은 정상 유지): {ex}");
                }
            }
        }
    }
}
