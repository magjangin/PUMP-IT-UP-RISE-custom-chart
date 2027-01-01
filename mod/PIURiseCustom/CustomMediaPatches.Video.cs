using System;
using System.IO;
using System.Threading.Tasks;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppPIUMobileStepDLL;
using UnityEngine.Video;

namespace PIURiseCustom
{
    internal static partial class CustomMediaPatches
    {
        // VideoPlayer URL·음소거 설정 및 1회성 준비/오류 이벤트 연결 공용 헬퍼
        private static void AttachVideoHandlers(VideoHandlers target, VideoPlayer vp, Action<VideoPlayer, string> onErrorBody, Action<VideoPlayer> onPreparedBody)
        {
            bool handled = false;
            target.Detach();
            var onError = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<VideoPlayer.ErrorEventHandler>(
                new Action<VideoPlayer, string>((s, msg) =>
                {
                    if (handled) return;
                    handled = true;
                    onErrorBody(s, msg);
                }));
            var onPrepared = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<VideoPlayer.EventHandler>(
                new Action<VideoPlayer>(s =>
                {
                    if (handled) return;
                    handled = true;
                    onPreparedBody(s);
                }));
            target.Player = vp;
            vp.add_errorReceived(onError);
            target.Error = onError;
            vp.add_prepareCompleted(onPrepared);
            target.Prepared = onPrepared;
        }

        // 플레이 중 BGA의 반복 여부는 게임 프리팹 값을 그대로 둔다. 미리보기만 반복을 켠다.
        private static void ConfigureVideoUrl(VideoPlayer vp, string fileUrl, bool forceLoop)
        {
            vp.source = VideoSource.Url;
            vp.url = fileUrl;
            if (forceLoop)
                vp.isLooping = true;
            // MP4 자체 오디오 트랙을 꺼서 FMOD BGM(music.ogg)과 소리가 겹치지 않도록 차단
            vp.audioOutputMode = VideoAudioOutputMode.None;
        }

        // 3a. 커스텀 BGA가 있을 때 공통 BGA(NeedCommonBGA)로 덮어쓰이지 않도록 차단
        [HarmonyPatch(typeof(BGAPlayer), nameof(BGAPlayer.NeedCommonBgaChecker))]
        internal static class BGAPlayer_NeedCommonBgaChecker_Patch
        {
            private static bool Prefix(BGAPlayer __instance, string name)
            {
                if (ModConfig.CustomEnabled?.Value != true || __instance == null)
                    return true;

                try
                {
                    var pack = CustomPackManager.Resolve(name);
                    if (pack == null || string.IsNullOrEmpty(pack.BgaPath) || !File.Exists(pack.BgaPath))
                        return true;

                    __instance.NeedCommonBGA = false;
                    return false;
                }
                catch (Exception ex)
                {
                    HookFault.Report("BGAPlayer_NeedCommonBgaChecker", ex);
                    return true;
                }
            }
        }

        // 3b. 커스텀 BGA 주입: BGAPlayer.Load(string name)
        //     디스크의 평문 MP4/WebM을 file:// URL로 직접 스트리밍해 대용량(90MB+) BGA도 메모리 복사/프리징 없이 즉시 재생한다.
        [HarmonyPatch(typeof(BGAPlayer), nameof(BGAPlayer.Load))]
        internal static class BGAPlayer_Load_Patch
        {
            private static bool Prefix(BGAPlayer __instance, string name)
            {
                if (ModConfig.CustomEnabled?.Value != true || __instance == null)
                    return true;

                try
                {
                    var pack = CustomPackManager.Resolve(name);
                    if (pack == null || string.IsNullOrEmpty(pack.BgaPath) || !File.Exists(pack.BgaPath))
                        return true;

                    var vp = __instance._BGAPlayer;
                    if (vp == null)
                    {
                        Mod.Log?.Warning("[CustomBGA] _BGAPlayer가 null → 원본으로 폴백");
                        return true;
                    }

                    string fileUrl = FileUrl(pack.BgaPath);
                    if (string.IsNullOrEmpty(fileUrl))
                        return true;
                    __instance.NeedCommonBGA = false;
                    var prepareWatch = System.Diagnostics.Stopwatch.StartNew();
                    ConfigureVideoUrl(vp, fileUrl, forceLoop: false);
                    Mod.Log?.Msg($"[CustomBGA] '{pack.Title}' 직접 스트리밍 주입 (영상 음소거): {fileUrl}");

                    AttachVideoHandlers(
                        _bgaHandlers,
                        vp,
                        (s, msg) =>
                        {
                            Mod.Log?.Warning($"[CustomBGA] VideoPlayer 오류: {msg}");
                            // 네이티브 이벤트에서 불리는 관리 델리게이트라 예외가 새면 Il2CppInterop이 삼키거나 스택만 찍는다 → 직접 남긴다
                            try
                            {
                                if (__instance != null)
                                    __instance.OnVideoError(s, msg);
                            }
                            catch (Exception ex) { Mod.Log?.Warning($"[CustomBGA] OnVideoError 처리 중 예외: {ex.Message}"); }
                        },
                        s =>
                        {
                            Mod.Log?.Msg($"[CustomBGA] VideoPlayer 준비 완료 ({prepareWatch.Elapsed.TotalMilliseconds:0}ms)");
                            try
                            {
                                if (__instance != null)
                                    __instance.OnBGAPrepared(s);
                            }
                            catch (Exception ex) { Mod.Log?.Warning($"[CustomBGA] OnBGAPrepared 처리 중 예외: {ex.Message}"); }
                        });
                    vp.Prepare();
                    return false;
                }
                catch (Exception ex)
                {
                    _bgaHandlers.Detach();
                    Mod.Log?.Error($"[CustomBGA] 로드 실패 → 원본 BGA로 폴백: {ex}");
                    return true;
                }
            }
        }

        // 4a. GlobalFunc.DoesAssetExists("<songId>/previewVideo"):
        //     커스텀 곡은 Addressables에 없으므로 true를 반환해 선곡 화면 프리뷰 재생 경로를 열어준다.
        [HarmonyPatch(typeof(GlobalFunc), nameof(GlobalFunc.DoesAssetExists))]
        internal static class GlobalFunc_DoesAssetExists_Patch
        {
            private static bool Prefix(string __0, ref bool __result)
            {
                if (ModConfig.CustomEnabled?.Value != true || string.IsNullOrEmpty(__0))
                    return true;

                try
                {
                    const string previewVideoSuffix = "/previewVideo";
                    if (__0.EndsWith(previewVideoSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        string songId = __0.Substring(0, __0.Length - previewVideoSuffix.Length);
                        var pack = CustomPackManager.ResolveBySongId(songId);
                        if (pack != null && (!string.IsNullOrEmpty(pack.BgaPath) || !string.IsNullOrEmpty(pack.BgmPath)))
                        {
                            __result = true;
                            return false;
                        }
                    }
                }
                catch (Exception ex) { HookFault.Report("GlobalFunc_DoesAssetExists", ex); }
                return true;
            }
        }

        // 4b. 선곡 화면 프리뷰 BGA 주입: EyeCatchUI.PreparePreviewVideo(string index)
        [HarmonyPatch(typeof(EyeCatchUI), nameof(EyeCatchUI.PreparePreviewVideo))]
        internal static class EyeCatchUI_PreparePreviewVideo_Patch
        {
            private static bool Prefix(EyeCatchUI __instance, string index)
            {
                if (ModConfig.CustomEnabled?.Value != true || __instance == null)
                    return true;

                try
                {
                    var pack = CustomPackManager.Resolve(index);
                    if (pack == null)
                    {
                        _previewHandlers.Detach();
                        return true;
                    }

                    // UpdateSong보다 PreparePreviewVideo가 먼저 호출되는 경로에서도 오디오·차트 백그라운드 선읽기를 즉시 시작한다
                    PrefetchPack(pack);

                    if (string.IsNullOrEmpty(pack.BgaPath) || !File.Exists(pack.BgaPath))
                    {
                        _previewHandlers.Detach();
                        if (__instance.player != null)
                        {
                            try { __instance.player.Stop(); } catch { }
                        }
                        // BGA는 없고 BGM만 있는 커스텀 곡은 비디오 로드 완료 플래그만 true로 두어 WaitForMediaAndPlay가 음악을 바로 재생하게 함
                        __instance._isVideoLoaded = true;
                        return false;
                    }

                    var vp = __instance.player;
                    if (vp == null)
                    {
                        Mod.Log?.Warning("[PreviewBGA] EyeCatchUI.player가 null → 원본으로 폴백");
                        return true;
                    }

                    string fileUrl = FileUrl(pack.BgaPath);
                    if (string.IsNullOrEmpty(fileUrl))
                    {
                        __instance._isVideoLoaded = true;
                        return false;
                    }

                    // 같은 영상이 이미 준비된 상태로 남아 있으면(같은 곡으로 다시 돌아옴 등) Stop → Prepare로 디코더를 다시 열지 않는다
                    if (ReusePreparedPreview(__instance, vp, pack, fileUrl))
                        return false;

                    StartPreviewPrepare(__instance, vp, pack, fileUrl);
                    return false;
                }
                catch (Exception ex)
                {
                    _previewHandlers.Detach();
                    Mod.Log?.Warning($"[PreviewBGA] 로드 실패: {ex.Message}");
                    return true;
                }
            }

            private static bool ReusePreparedPreview(EyeCatchUI instance, VideoPlayer vp, CustomPack pack, string fileUrl)
            {
                if (vp.source != VideoSource.Url || !vp.isPrepared || !string.Equals(vp.url, fileUrl, StringComparison.Ordinal))
                    return false;
                _previewHandlers.Detach();
                vp.isLooping = true;
                vp.audioOutputMode = VideoAudioOutputMode.None;
                instance._isVideoLoaded = true;
                if (!vp.isPlaying) vp.Play();
                Mod.Log?.Msg($"[PreviewBGA] '{pack.Title}' 이미 준비된 프리뷰 영상 재사용 (Prepare 생략)");
                return true;
            }

            private static void StartPreviewPrepare(EyeCatchUI instance, VideoPlayer vp, CustomPack pack, string fileUrl)
            {
                var prepareWatch = System.Diagnostics.Stopwatch.StartNew();
                vp.Stop();
                ConfigureVideoUrl(vp, fileUrl, forceLoop: true);
                instance._isVideoLoaded = false;

                AttachVideoHandlers(
                    _previewHandlers,
                    vp,
                    (_, msg) =>
                    {
                        Mod.Log?.Warning($"[PreviewBGA] VideoPlayer 오류 → 음악만 재생 진행: {msg}");
                        try
                        {
                            if (instance != null)
                                instance._isVideoLoaded = true;
                        }
                        catch (Exception ex) { Mod.Log?.Warning($"[PreviewBGA] 오류 콜백 처리 중 예외: {ex.Message}"); }
                    },
                    s =>
                    {
                        Mod.Log?.Msg($"[PreviewBGA] 프리뷰 영상 준비 완료 ({prepareWatch.Elapsed.TotalMilliseconds:0}ms)");
                        try
                        {
                            if (instance != null)
                                instance._isVideoLoaded = true;
                            if (s != null)
                                s.Play();
                        }
                        catch (Exception ex) { Mod.Log?.Warning($"[PreviewBGA] 준비 콜백 처리 중 예외: {ex.Message}"); }
                    });

                vp.Prepare();
                Mod.Log?.Msg($"[PreviewBGA] '{pack.Title}' 선곡 프리뷰 BGA 주입: {Path.GetFileName(pack.BgaPath)}");
            }
        }

        // 5. 선곡 화면 왼쪽 프리뷰 영역 자켓 이미지 주입: EyeCatchUI.UpdateSong(SongListContent content)
        [HarmonyPatch(typeof(EyeCatchUI), nameof(EyeCatchUI.UpdateSong))]
        internal static class EyeCatchUI_UpdateSong_Patch
        {
            private static void Postfix(EyeCatchUI __instance, SongListContent content)
            {
                try
                {
                    if (ModConfig.CustomEnabled?.Value != true || content is null)
                        return;

                    var pack = CustomPackManager.ResolveBySongId(Util.SongId(content.Song));
                    if (pack == null || __instance == null)
                        return;

                    // 커서가 커스텀 곡에 올라온 순간 오디오·차트를 백그라운드에서 미리 읽기 시작한다
                    PrefetchPack(pack);

                    if (string.IsNullOrEmpty(pack.JacketPath))
                        return;

                    var sprite = SongTableInjectorPatches.LoadOrGetJacket(pack.JacketPath);
                    SongTableInjectorPatches.SetSpriteIfChanged(__instance.eyeCatchImage, sprite);
                }
                catch (Exception ex) { HookFault.Report("EyeCatchUI_UpdateSong", ex); }
            }
        }
    }
}
