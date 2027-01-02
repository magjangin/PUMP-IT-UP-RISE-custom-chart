using Il2Cpp;
using Il2CppData;
using UnityEngine;

namespace PIURiseCustom
{
    /// <summary>
    /// 패치 본문에서 공통으로 쓰는 방어 헬퍼.
    /// IL2CPP Harmony 패치에서 Prefix가 예외를 던지면 원본 메서드까지 통째로 건너뛰므로
    /// (트램펄린이 예외를 삼키고 기본값을 반환) 널 가능 경로는 전부 여기를 거친다.
    /// </summary>
    internal static partial class Util
    {
        public static string SongId(Song song)
        {
            try { return song?.ID; }
            catch { return null; }
        }

        public static string CurrentSongId()
        {
            try { return PlayerData.Instance?.Song?.ID; }
            catch { return null; }
        }

        public static bool IsCurrentSongCustom()
        {
            return CustomPackManager.IsCatalogSongId(CurrentSongId());
        }

        public static bool IsSpriteAlive(Sprite spr) => spr != null && spr.texture != null;

        public static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            try { UnityEngine.Object.Destroy(obj); } catch { }
        }

        /// <summary>자체 생성한 Sprite와 그 백킹 Texture2D를 함께 정리한다(공유 아틀라스 스프라이트에는 사용하지 말 것).</summary>
        public static void DestroySpriteAndTexture(Sprite spr)
        {
            if (spr == null) return;
            Texture2D tex = null;
            try { tex = spr.texture; } catch { }
            DestroySafe(spr);
            DestroySafe(tex);
        }
    }
}
