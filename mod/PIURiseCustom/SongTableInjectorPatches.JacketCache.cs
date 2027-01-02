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
        private static readonly Dictionary<string, Sprite> _jacketCache = new(StringComparer.OrdinalIgnoreCase);
        // 디코딩에 실패한 이미지 경로. 선곡 리스트 스크롤마다(UpdateDisplayContent) 깨진 파일을 다시 읽어 프레임이 끊기는 것을 막는다.
        private static readonly HashSet<string> _jacketFailed = new(StringComparer.OrdinalIgnoreCase);

        // ===== 자켓·로딩 썸네일 백그라운드 디코딩 (v0.3.12) =====
        // ImageConversion.LoadImage는 메인 스레드에서 PNG를 동기로 푼다(실곡 1024x1024 자켓 약 30ms, 1888x1056 로딩 썸네일 약 60ms —
        // 같은 파일을 관리 디코더로 푼 시간). 선곡 리스트가 처음 그려질 때·곡 시작 때 그만큼 프레임이 멈췄다.
        // PNG는 PngDecoder로 스레드 풀에서 RGBA까지 풀어 두고, 메인 스레드는 LoadRawTextureData(복사)+Apply만 한다.
        // 디코딩 결과는 한 번 쓰면 버린다(이후는 _jacketCache의 Sprite). PNG가 아니거나 디코더가 거부하면 예전 LoadImage 경로.
        // 모든 진입점(Prefetch*/LoadOrGetJacket)의 백그라운드 태스크 및 스레드 풀 완료 경합을 방어하기 위해 _decodeLock을 둔다(v0.3.19).
        private const long JacketPrefetchBudgetBytes = 96L * 1024 * 1024; // 아직 안 쓴 디코딩 결과(RGBA)의 합 상한
        private static readonly object _decodeLock = new();
        private static readonly Dictionary<string, (System.Threading.Tasks.Task<DecodedImage> Task, long Bytes)> _decodePending =
            new(StringComparer.OrdinalIgnoreCase);
        private static long _decodePendingBytes;
        private static string _hoverPrefetchPath; // 커서 진입으로 미리 푼 로딩 썸네일(곡을 안 고르고 넘어가면 버린다)

        /// <summary>부팅 때: 목록에 나올 커스텀 곡 자켓을 백그라운드에서 미리 푼다(메인 스레드 전용 호출).</summary>
        internal static void PrefetchCatalogJackets()
        {
            var songs = CustomPackManager.CatalogSongs;
            if (ModConfig.CustomEnabled?.Value != true || ModConfig.BackgroundImageDecode?.Value != true || songs == null || songs.Count == 0)
                return;
            int started = 0;
            foreach (var p in songs)
                if (p != null && PrefetchImage(p.JacketPath)) started++;
            if (started > 0)
                Mod.Log?.Msg($"[CustomJacket] 자켓 {started}개 백그라운드 디코딩 시작 (대기 중 RGBA {_decodePendingBytes / 1024} KB, 상한 {JacketPrefetchBudgetBytes / (1024 * 1024)} MB)");
        }

        /// <summary>선곡 커서가 곡에 올라갔을 때: 곡 시작 때 쓸 로딩 썸네일을 미리 푼다. 직전 곡의 안 쓴 결과는 버린다.</summary>
        internal static void PrefetchHoverImage(string path)
        {
            if (ModConfig.BackgroundImageDecode?.Value != true || string.IsNullOrEmpty(path))
                return;
            string prevHover;
            lock (_decodeLock)
                prevHover = _hoverPrefetchPath;
            if (!string.IsNullOrEmpty(prevHover) && !string.Equals(prevHover, path, StringComparison.OrdinalIgnoreCase))
                TakePending(prevHover); // 버린다(작업이 끝나면 결과는 GC가 거둔다)
            if (PrefetchImage(path))
            {
                lock (_decodeLock)
                    _hoverPrefetchPath = path;
            }
        }

        private static bool PrefetchImage(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    return false;
                lock (_decodeLock)
                {
                    if (IsKnownImage(path)) return false;
                }
                if (!CustomPackManager.TryReadImageDimensions(path, out int w, out int h) || w <= 0 || h <= 0)
                    return false;
                long bytes = (long)w * h * 4;
                lock (_decodeLock)
                {
                    if (IsKnownImage(path)) return false;
                    if (_decodePendingBytes + bytes > JacketPrefetchBudgetBytes)
                        return false; // 상한을 넘는 것은 쓸 때 예전 방식으로 푼다

                    System.Threading.Tasks.Task<DecodedImage> task = null;
                    task = System.Threading.Tasks.Task.Run(() =>
                    {
                        var decoded = TryDecodeFile(path);
                        if (decoded == null)
                        {
                            // task는 아래에서 이 잠금을 쥔 채 정해지므로, 읽는 것도 잠금 안에서 한다
                            lock (_decodeLock)
                                DropFailedPending(path, task);
                        }
                        return decoded;
                    });
                    // 소비 전 실패(예: 잠금 예외)가 GC 시점에 UnobservedTaskException으로 남지 않게 관찰 처리
                    task.ContinueWith(static t => _ = t.Exception,
                        System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted | System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously);
                    _decodePending[path] = (task, bytes);
                    _decodePendingBytes += bytes;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>이미 풀었거나, 푸는 중이거나, 못 푸는 그림인가. _decodeLock을 쥐고 부른다.</summary>
        private static bool IsKnownImage(string path) =>
            _decodePending.ContainsKey(path) || _jacketFailed.Contains(path) || _jacketCache.ContainsKey(path);

        private static DecodedImage TryDecodeFile(string path)
        {
            try { return PngDecoder.TryDecode(Util.ReadAllBytesShared(path)); } // 편집기가 열어 둔 파일도 읽는다(v0.3.30)
            catch { return null; } // 못 푼 그림은 쓸 때 예전 방식으로 다시 풀어 보고, 그때 이유를 남긴다
        }

        /// <summary>실패한 프리페치 항목이 96MB RGBA 예산을 계속 점유하지 않도록 즉시 반환한다. _decodeLock을 쥐고 부른다.</summary>
        private static void DropFailedPending(string path, System.Threading.Tasks.Task<DecodedImage> task)
        {
            if (!_decodePending.TryGetValue(path, out var cur) || !ReferenceEquals(cur.Task, task)) return;
            _decodePending.Remove(path);
            _decodePendingBytes = Math.Max(0, _decodePendingBytes - cur.Bytes);
            if (string.Equals(_hoverPrefetchPath, path, StringComparison.OrdinalIgnoreCase))
                _hoverPrefetchPath = null;
        }

        private static System.Threading.Tasks.Task<DecodedImage> TakePending(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            lock (_decodeLock)
            {
                if (!_decodePending.TryGetValue(path, out var e))
                    return null;
                _decodePending.Remove(path);
                _decodePendingBytes -= e.Bytes;
                if (_decodePendingBytes < 0) _decodePendingBytes = 0;
                if (string.Equals(_hoverPrefetchPath, path, StringComparison.OrdinalIgnoreCase))
                    _hoverPrefetchPath = null;
                return e.Task;
            }
        }

        private static Texture2D TextureFromDecoded(DecodedImage img)
        {
            if (img == null || img.Rgba == null || img.Width <= 0 || img.Height <= 0 ||
                img.Rgba.LongLength < (long)img.Width * img.Height * 4)
                throw new InvalidDataException("디코딩된 RGBA 이미지 버퍼 크기가 올바르지 않습니다.");

            var tex = new Texture2D(img.Width, img.Height, TextureFormat.RGBA32, false);
            try
            {
                var handle = System.Runtime.InteropServices.GCHandle.Alloc(img.Rgba, System.Runtime.InteropServices.GCHandleType.Pinned);
                try
                {
                    // Unity가 즉시 자기 버퍼로 복사하므로 고정은 이 호출 동안만 필요하다(Il2Cpp 배열을 따로 만들지 않는다)
                    tex.LoadRawTextureData(handle.AddrOfPinnedObject(), img.Rgba.Length);
                }
                finally
                {
                    handle.Free();
                }
                tex.Apply(false, false); // LoadImage(…, markNonReadable: false)와 같게 읽기 가능 상태 유지
                return tex;
            }
            catch
            {
                Util.DestroySafe(tex);
                throw;
            }
        }

        internal static Sprite LoadOrGetJacket(string jacketPath)
        {
            if (string.IsNullOrEmpty(jacketPath))
                return null;

            // 캐시를 디스크 확인(File.Exists)보다 먼저 본다 — 이 함수는 리스트 셀 갱신마다 불린다
            if (TryGetCachedJacket(jacketPath, out var cachedSprite))
                return cachedSprite;

            if (!File.Exists(jacketPath))
                return null;

            Texture2D tex = TryLoadPrefetchedTexture(jacketPath, out string how);
            try
            {
                if (tex is null)
                {
                    tex = LoadTextureWithUnity(jacketPath, out how);
                    if (tex is null)
                        return null;
                }
                return CreateCachedSprite(jacketPath, tex, how);
            }
            catch (Exception ex)
            {
                Util.DestroySafe(tex);
                lock (_decodeLock) _jacketFailed.Add(jacketPath);
                Mod.Log?.Warning($"[CustomJacket] 로드 실패 ({jacketPath}): {ex.Message}");
                return null;
            }
        }

        private static bool TryGetCachedJacket(string jacketPath, out Sprite sprite)
        {
            sprite = null;
            lock (_decodeLock)
            {
                if (_jacketCache.TryGetValue(jacketPath, out var cached))
                {
                    if (cached is not null && cached != null && cached.texture != null)
                    {
                        sprite = cached;
                        return true;
                    }
                    if (cached is not null && cached != null)
                        Util.DestroySafe(cached);
                    _jacketCache.Remove(jacketPath);
                }
                if (_jacketFailed.Contains(jacketPath))
                    return true;
            }
            return false;
        }

        private static Texture2D TryLoadPrefetchedTexture(string jacketPath, out string how)
        {
            how = null;
            var pending = TakePending(jacketPath);
            if (pending == null)
                return null;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                bool wasDone = pending.IsCompleted;
                var img = pending.GetAwaiter().GetResult();
                if (img == null)
                    return null;
                double waitMs = sw.Elapsed.TotalMilliseconds;
                var tex = TextureFromDecoded(img);
                double uploadMs = Math.Max(0.0, sw.Elapsed.TotalMilliseconds - waitMs);
                how = wasDone ? $"미리 디코딩됨, 업로드 {uploadMs:0.0}ms"
                              : $"미리 디코딩 대기 {waitMs:0.0}ms + 업로드 {uploadMs:0.0}ms";
                return tex;
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[CustomJacket] 미리 디코딩 결과 사용 실패 → 기존 방식으로 다시 읽음 ({Path.GetFileName(jacketPath)}): {ex.Message}");
                return null;
            }
        }

        private static Texture2D LoadTextureWithUnity(string jacketPath, out string how)
        {
            how = null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] bytes = Util.ReadAllBytesShared(jacketPath);
            if (bytes == null || bytes.Length == 0)
            {
                lock (_decodeLock) _jacketFailed.Add(jacketPath);
                Mod.Log?.Warning($"[CustomJacket] 빈 이미지 파일 ({jacketPath}) — 재시작 전까지 다시 시도하지 않음");
                return null;
            }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok;
            try
            {
                ok = ImageConversion.LoadImage(tex, new Il2CppStructArray<byte>(bytes), false);
                if (!ok || tex.width <= 0 || tex.height <= 0)
                {
                    Util.DestroySafe(tex);
                    lock (_decodeLock) _jacketFailed.Add(jacketPath);
                    Mod.Log?.Warning($"[CustomJacket] ImageConversion.LoadImage 실패 ({jacketPath}, {bytes.Length} bytes) — 재시작 전까지 다시 시도하지 않음");
                    return null;
                }
            }
            catch
            {
                Util.DestroySafe(tex);
                throw;
            }
            how = $"메인 스레드 디코딩 {sw.Elapsed.TotalMilliseconds:0.0}ms";
            return tex;
        }

        private static Sprite CreateCachedSprite(string jacketPath, Texture2D tex, string how)
        {
            Sprite sprite = null;
            try
            {
                sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                if (sprite == null)
                    throw new InvalidOperationException("Sprite.Create가 null을 반환했습니다.");

                sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                Mod.Log?.Msg($"[CustomJacket] 자켓 로드 성공: {Path.GetFileName(jacketPath)} ({tex.width}x{tex.height}) — {how}");
                lock (_decodeLock) _jacketCache[jacketPath] = sprite;
                return sprite;
            }
            catch
            {
                Util.DestroySafe(sprite);
                throw;
            }
        }

        /// <summary>
        /// Image.sprite에 새 스프라이트를 대입하되, 이미 동일한 스프라이트가 적용되어 있으면
        /// 네이티브 프로퍼티 세터 호출과 내부 UI 리빌드를 건너뛴다(v0.3.17).
        /// </summary>
        // resetColor=false: 채널 탭 라벨처럼 게임이 정한 색(틴트)을 유지해야 하는 이미지용(v0.3.32, CustomChannelPatches 중복 도우미 통합)
        internal static void SetSpriteIfChanged(UnityEngine.UI.Image img, Sprite sprite, bool resetColor = true)
        {
            if (img is null || sprite is null || img == null || sprite == null) return;
            var cur = img.sprite;
            if (cur == null || cur.Pointer != sprite.Pointer)
            {
                img.sprite = sprite;
                if (resetColor)
                    img.color = Color.white;
            }
        }
    }
}
