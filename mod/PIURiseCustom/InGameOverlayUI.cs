using System;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppPIUMobileStepDLL;
using UnityEngine;
using UnityEngine.UI;

namespace PIURiseCustom
{
    /// <summary>
    /// 순수 uGUI(Canvas + Image) 기반 실시간 오버레이 (IL2CPP에서 스트립된 OnGUI 미사용):
    /// - 판정바 (EnableJudgmentBar, Vertical/Horizontal, Shape 0/1/2, RangeShape, Side)
    /// - 키뷰어 (EnableKeyViewer, Pressed/Normal/GatePressed 색상)
    /// - 서든/히든/페이드 진단선 (LaneCoverDebug)
    /// </summary>
    internal static partial class InGameOverlayUI
    {
        private const int MaxTicks = 24;

        private struct TickData
        {
            public Image Img;
            public Color BaseColor; // 생성/갱신 시 색을 기억 → 매 프레임 페이드에서 img.color getter(IL2CPP 호출)를 읽지 않는다
            public float Time;
            public float LastAlpha; // 고주사율 환경에서 알파 변화가 미미할 때 불필요한 Image.color 세터·UI 리빌드를 건너뛴다
            public bool Popping; // 방금 난 판정이라 밝고 길게 그려 둔 상태 (강조가 끝나면 원래 색·길이로 한 번 되돌린다)
            public bool Active; // SetActive 상태를 관리 쪽에 기억 → 매 프레임 틱마다 gameObject.activeSelf(IL2CPP 호출 2회)를 읽지 않는다
        }

        private static GameObject _canvasObj;
        private static Sprite _sprWhite;
        private static Sprite _sprCapsule;
        private static Sprite _sprDiamond;

        // 판정바 UI
        private static GameObject _judgeRoot;
        private static readonly TickData[] _ticks = new TickData[MaxTicks];
        private static int _tickHead = 0;

        // 최근 판정 평균 표시. 값이 눈에 띄게 바뀔 때만 다시 놓는다(IL2CPP 호출 절약)
        private static Image _trendMark, _trendEdge;   // 흰 표시는 어두운 테두리의 자식이라 함께 움직이고 함께 켜진다
        private static OffsetTrend _trend;
        private static SteadyGlow _glow;
        private static Image _glowImage;
        private static float _glowShown; // 마지막에 칠한 진하기 (0 = 꺼짐)
        private static float _trendLastAlong = float.NaN;
        private static float _trendLastAlpha;
        private static float _trendLastTightness = -1f;
        private static float _perfectWindowMs = 41.6f;
        private static float _greatWindowMs = 83.3f;
        private static float _goodWindowMs = 125f;
        private static float _maxWindowMs = 166.6f;
        private static bool _barVertical = true;
        private static float _barW = 22f;
        private static float _barH = 260f;

        // 키뷰어 UI
        private static GameObject _kvRoot;
        private static readonly Image[] _kvBoxes = new Image[5];
        private static readonly KeyGlow[] _kvGlow = new KeyGlow[5];
        // 레인별 마지막 밝기 단계 (-1 = 아직 칠하지 않음). 단계가 바뀔 때만 Image.color를 써서 매 프레임 interop 호출·UI 재빌드를 줄인다.
        private static readonly int[] _kvLastState = { -1, -1, -1, -1, -1 };
        // 스테이지 동안 키 테이블 4종 래퍼를 재사용(매 프레임 Il2CppStructArray 래퍼 4개 할당 + IL2CPP 필드 getter 4회 제거)
        private static IntPtr _cachedKeyGimPtr;
        private static bool _cachedKeyTablesValid;
        private static KeyTables _cachedKeyTables;

        // LaneCoverDebug UI
        private static GameObject _dbgRoot;
        private static RectTransform _dbgJudge;
        private static RectTransform _dbgSudden;
        private static RectTransform _dbgHidden;
        private static bool _dbgJudgeActive;
        private static bool _dbgSuddenActive;
        private static bool _dbgHiddenActive;
        private static float _dbgLastJudgeY = float.NaN;
        private static float _dbgLastSuddenY = float.NaN;
        private static float _dbgLastHiddenY = float.NaN;

        internal static bool IsInStage = false;
        private static bool _loggedError = false;

        public static void ResetForNewStage()
        {
            _tickHead = 0;
            _loggedError = false;
            IsInStage = true;
            DestroyCanvas();
        }

        public static void ClearStage()
        {
            IsInStage = false;
            DestroyCanvas();
        }

        private static void DestroyCanvas()
        {
            try
            {
                if (_canvasObj != null)
                    UnityEngine.Object.Destroy(_canvasObj);
            }
            catch { }
            _canvasObj = null;
            _judgeRoot = null;
            _kvRoot = null;
            _dbgRoot = null;
            _dbgJudge = null;
            _dbgSudden = null;
            _dbgHidden = null;
            _dbgJudgeActive = false;
            _dbgSuddenActive = false;
            _dbgHiddenActive = false;
            _dbgLastJudgeY = float.NaN;
            _dbgLastSuddenY = float.NaN;
            _dbgLastHiddenY = float.NaN;
            for (int i = 0; i < MaxTicks; i++) _ticks[i] = default;
            _trendMark = null;
            _trendEdge = null;
            _trend.Reset();
            _glow.Reset();
            _glowImage = null;
            _glowShown = 0f;
            _trendLastAlong = float.NaN;
            _trendLastAlpha = 0f;
            _trendLastTightness = -1f;
            for (int i = 0; i < _kvBoxes.Length; i++) _kvBoxes[i] = null;
            for (int i = 0; i < _kvLastState.Length; i++) _kvLastState[i] = -1;
            for (int i = 0; i < _kvGlow.Length; i++) _kvGlow[i].Reset();
            _cachedKeyGimPtr = IntPtr.Zero;
            _cachedKeyTablesValid = false;
            _cachedKeyTables = default;
            _lastTimingPtr = IntPtr.Zero;
        }

        // 판정 창(JudgeTiming)은 곡 동안 같은 객체다. 예전엔 판정마다 Perfect·Interval 필드를 IL2CPP로 2~3번 읽었다 →
        // 래퍼의 네이티브 포인터(관리 필드, IL2CPP 호출 없음)가 바뀔 때만 다시 읽는다(v0.3.34). 스테이지마다 초기화.
        private static IntPtr _lastTimingPtr;

        public static void RecordJudgment(float deltaMs, int grade, JudgeTiming timing)
        {
            if (!float.IsFinite(deltaMs))
                return;
            try
            {
                if (_judgeRoot is null) return; // 판정마다 불리는 경로: 관리 비교

                if (timing is not null)
                {
                    IntPtr tp = timing.Pointer;
                    if (tp != _lastTimingPtr)
                    {
                        _lastTimingPtr = tp;
                        float perfect = timing.Perfect;
                        if (perfect > 1f)
                        {
                            _perfectWindowMs = perfect;
                            float interval = timing.Interval;
                            float iv = interval > 1f ? interval : 41.6f;
                            _greatWindowMs = _perfectWindowMs + iv;
                            _goodWindowMs = _greatWindowMs + iv;
                            _maxWindowMs = _goodWindowMs + iv;
                        }
                    }
                }

                float maxMs = MathF.Max(120f, _maxWindowMs);
                float norm = Math.Clamp(deltaMs / maxMs, -1f, 1f);
                double hitAt = HudMotion.Now();
                _trend.Add(deltaMs, hitAt);
                _glow.Add(grade == 0, hitAt);

                int slot = _tickHead;
                _tickHead = (_tickHead + 1) % MaxTicks;
                var t = _ticks[slot];
                if (t.Img != null)
                {
                    Color col = grade switch
                    {
                        0 => new Color(0.3f, 0.95f, 1f, 0.95f),
                        1 => new Color(0.35f, 1f, 0.45f, 0.95f),
                        2 => new Color(1f, 0.9f, 0.25f, 0.95f),
                        _ => new Color(1f, 0.35f, 0.25f, 0.95f)
                    };
                    // 첫 프레임부터 밝고 길게 보인다. 위치(오차)는 강조와 관계없이 그대로다.
                    PaintTick(t.Img, col, col.a, 1f);
                    var rt = t.Img.rectTransform;
                    if (_barVertical)
                        rt.anchoredPosition = new Vector2(0f, -norm * (_barH * 0.48f));
                    else
                        rt.anchoredPosition = new Vector2(norm * (_barW * 0.48f), 0f);
                    if (!t.Active)
                        t.Img.gameObject.SetActive(true);
                    _ticks[slot].BaseColor = col;
                    _ticks[slot].Time = Time.unscaledTime;
                    _ticks[slot].LastAlpha = col.a;
                    _ticks[slot].Popping = true;
                    _ticks[slot].Active = true;
                }
            }
            catch { }
        }

        /// <summary>정확한 판정이 이어지면 기준선 뒤가 은은하게 밝아진다. 눈에 띄게 달라질 때만 다시 칠한다(IL2CPP 호출 절약).</summary>
        private static void UpdateGlow()
        {
            if (_glowImage is null) return;
            float alpha = _glow.Step(HudMotion.Now());
            if (alpha == _glowShown || (alpha > 0f && _glowShown > 0f && MathF.Abs(alpha - _glowShown) <= 0.004f)) return;
            if (alpha > 0f)
                _glowImage.color = new Color { r = HudMotion.Whiten(0.3f, 0.5f), g = HudMotion.Whiten(0.95f, 0.5f), b = 1f, a = alpha };
            if (alpha > 0f != _glowShown > 0f)
                _glowImage.gameObject.SetActive(alpha > 0f);
            _glowShown = alpha;
        }

        /// <summary>최근 판정 평균 표시를 막대 가장자리에서 부드럽게 옮긴다.</summary>
        private static void UpdateTrendMark()
        {
            if (_trendMark is null || _trendEdge is null) return;
            float alpha = _trend.Step(HudMotion.Now(), out float ms);
            if (alpha <= 0f)
            {
                if (_trendLastAlpha > 0f)
                {
                    _trendLastAlpha = 0f;
                    _trendEdge.gameObject.SetActive(false);
                }
                return;
            }
            float along = Math.Clamp(ms / MathF.Max(120f, _maxWindowMs), -1f, 1f) * (_barVertical ? _barH : _barW) * 0.48f;
            if (float.IsNaN(_trendLastAlong) || MathF.Abs(along - _trendLastAlong) > 0.25f)
            {
                _trendLastAlong = along;
                // 배경이 막대보다 4px씩 넓으므로 그 바깥에 둔다
                float across = 4f + OffsetTrend.MarkGap + OffsetTrend.MarkLength * 0.5f;
                _trendEdge.rectTransform.anchoredPosition = _barVertical
                    ? new Vector2(_barW * 0.5f + across, -along)
                    : new Vector2(along, -_barH * 0.5f - across);
            }
            if (_trendLastAlpha <= 0f)
                _trendEdge.gameObject.SetActive(true);
            float tight = _trend.Tightness;
            if (alpha != _trendLastAlpha || MathF.Abs(tight - _trendLastTightness) > 0.02f)
            {
                _trendLastAlpha = alpha;
                _trendLastTightness = tight;
                _trendMark.color = new Color(1f, 1f, 1f, alpha * (0.6f + 0.35f * tight));
                _trendEdge.color = new Color(0f, 0f, 0f, alpha * (0.45f + 0.25f * tight));
            }
        }

        /// <summary>틱의 색(흰빛 pop만큼)과 길이. 매 프레임 경로라 생성자(IL2CPP 호출) 대신 필드로 채운다.</summary>
        private static void PaintTick(Image img, Color baseColor, float alpha, float pop)
        {
            img.color = new Color
            {
                r = HudMotion.Whiten(baseColor.r, pop),
                g = HudMotion.Whiten(baseColor.g, pop),
                b = HudMotion.Whiten(baseColor.b, pop),
                a = alpha
            };
            float extend = HudMotion.PopLength * 2f * pop;
            img.rectTransform.sizeDelta = _barVertical
                ? new Vector2 { x = _barW - 2f + extend, y = 3f }
                : new Vector2 { x = 3f, y = _barH - 2f + extend };
        }

        private static bool IsSpriteAlive(Sprite s) => s != null && s.texture != null;

        private static void DestroyOrphanSprite(ref Sprite s)
        {
            if (s != null)
            {
                try { UnityEngine.Object.Destroy(s); } catch { }
            }
            s = null;
        }

        private static readonly Color32[] White2x2Pixels =
        {
            new(255, 255, 255, 255), new(255, 255, 255, 255),
            new(255, 255, 255, 255), new(255, 255, 255, 255)
        };

        private static void EnsureSprites()
        {
            if (!IsSpriteAlive(_sprWhite))
            {
                DestroyOrphanSprite(ref _sprWhite);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    tex.SetPixels32(White2x2Pixels);
                    tex.Apply();
                    tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    _sprWhite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }
                catch
                {
                    UnityEngine.Object.Destroy(tex);
                    throw;
                }
                _sprWhite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            if (!IsSpriteAlive(_sprCapsule))
            {
                DestroyOrphanSprite(ref _sprCapsule);
                _sprCapsule = CreateMaskSprite(64, (dx, dy) => (0.5f - MathF.Sqrt(dx * dx + dy * dy)) * 24f);
            }
            if (!IsSpriteAlive(_sprDiamond))
            {
                DestroyOrphanSprite(ref _sprDiamond);
                _sprDiamond = CreateMaskSprite(64, (dx, dy) => (0.5f - (MathF.Abs(dx) + MathF.Abs(dy))) * 24f);
            }
        }

        /// <summary>
        /// 흰색 알파 마스크 스프라이트를 만든다. 픽셀 계산은 관리 배열에서 끝내고 SetPixels32 한 번으로 올린다
        /// (예전: 64×64 픽셀마다 Mathf 3회 + SetPixel 1회 = 모양당 약 1.6만 번의 IL2CPP 호출이 첫 곡 시작 때 몰렸다, v0.3.4).
        /// alpha(dx, dy)의 dx·dy는 중심 기준 -0.5..0.5, 반환값은 0..1로 잘린다.
        /// </summary>
        private static Sprite CreateMaskSprite(int size, Func<float, float, float> alpha)
        {
            if (size <= 0)
                throw new ArgumentOutOfRangeException(nameof(size));
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float a = Math.Clamp(alpha(dx, dy), 0f, 1f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f + 0.5f));
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Sprite sp;
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply();
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            catch
            {
                UnityEngine.Object.Destroy(tex);
                throw;
            }
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite GetShapeSprite(int shape) => shape switch
        {
            1 => _sprCapsule,
            2 => _sprDiamond,
            _ => _sprWhite
        };

        private static Image CreateImage(string name, Transform parent, Vector2 size, Vector2 pos, Color col, int shape = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = GetShapeSprite(shape);
            img.color = col;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return img;
        }

        private static void BuildCanvasIfNeeded()
        {
            // _canvasObj는 우리가 만들고 우리가 null로 비운다(씬 전환·스테이지 종료 때 ClearStage). 매 프레임 Unity 비교 대신 관리 비교.
            if (_canvasObj is not null) return;
            if (!SaveCustomConfig.EnableJudgmentBar && !SaveCustomConfig.EnableKeyViewer && !SaveCustomConfig.LaneCoverDebug)
                return;

            EnsureSprites();

            try
            {
            _canvasObj = new GameObject("PIURiseCustom_OverlayCanvas");
            var canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            var scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            // 1. 판정바 생성
            if (SaveCustomConfig.EnableJudgmentBar)
            {
                _barVertical = SaveCustomConfig.JudgmentBarVertical;
                _barW = _barVertical ? 24f : 320f;
                _barH = _barVertical ? 320f : 24f;
                int barShape = SaveCustomConfig.JudgmentBarShape;
                int rangeShape = SaveCustomConfig.JudgmentBarRangeShape < 0 ? barShape : SaveCustomConfig.JudgmentBarRangeShape;
                string side = (SaveCustomConfig.JudgmentBarSide ?? "Center").Trim().ToLowerInvariant();

                _judgeRoot = new GameObject("JudgmentBar");
                _judgeRoot.transform.SetParent(_canvasObj.transform, false);
                var jrt = _judgeRoot.AddComponent<RectTransform>();
                jrt.sizeDelta = new Vector2(_barW, _barH);

                if (_barVertical)
                {
                    float x = side == "right" ? 880f : -880f;
                    jrt.anchoredPosition = new Vector2(x, 0f);
                }
                else
                {
                    float x = side == "left" ? -720f : (side == "right" ? 720f : 0f);
                    jrt.anchoredPosition = new Vector2(x, -260f);
                }

                // 배경
                CreateImage("BG", _judgeRoot.transform, new Vector2(_barW + 8f, _barH + 8f), Vector2.zero, new Color(0.05f, 0.05f, 0.08f, 0.72f), barShape);

                // 구간 밴드
                float maxMs = MathF.Max(120f, _maxWindowMs);
                CreateBand("Bad", 1f, new Color(1f, 0.35f, 0.2f, 0.28f), rangeShape);
                CreateBand("Good", _goodWindowMs / maxMs, new Color(1f, 0.85f, 0.2f, 0.35f), rangeShape);
                CreateBand("Great", _greatWindowMs / maxMs, new Color(0.25f, 0.95f, 0.45f, 0.42f), rangeShape);
                CreateBand("Perfect", _perfectWindowMs / maxMs, new Color(0.2f, 0.85f, 1f, 0.55f), rangeShape);

                // 정확한 판정이 이어질 때 기준선 뒤에 깔리는 빛
                _glowImage = CreateImage("Glow", _judgeRoot.transform, _barVertical ? new Vector2(_barW, SteadyGlow.Width) : new Vector2(SteadyGlow.Width, _barH), Vector2.zero, Color.clear);
                _glowImage.gameObject.SetActive(false);

                // 중앙선 (흰색 기준선 1개만 유지)
                Vector2 centerSize = _barVertical ? new Vector2(_barW + 4f, 2f) : new Vector2(2f, _barH + 4f);
                CreateImage("Center", _judgeRoot.transform, centerSize, Vector2.zero, Color.white);

                // 최근 판정 평균 표시(막대 바깥쪽 가장자리)
                var trendSize = _barVertical ? new Vector2(OffsetTrend.MarkLength, OffsetTrend.MarkWidth) : new Vector2(OffsetTrend.MarkWidth, OffsetTrend.MarkLength);
                _trendEdge = CreateImage("TrendEdge", _judgeRoot.transform, new Vector2(trendSize.x + 2f * OffsetTrend.MarkEdge, trendSize.y + 2f * OffsetTrend.MarkEdge), Vector2.zero, Color.black);
                _trendMark = CreateImage("Trend", _trendEdge.transform, trendSize, Vector2.zero, Color.white);
                _trendEdge.gameObject.SetActive(false);

                // 틱 풀
                Vector2 tickSize = _barVertical ? new Vector2(_barW - 2f, 3f) : new Vector2(3f, _barH - 2f);
                for (int i = 0; i < MaxTicks; i++)
                {
                    var img = CreateImage($"Tick_{i}", _judgeRoot.transform, tickSize, Vector2.zero, Color.clear);
                    img.gameObject.SetActive(false);
                    _ticks[i] = new TickData { Img = img, Time = -10f, Active = false };
                }
            }

            // 2. 키뷰어 생성 (우측 하단 5키)
            if (SaveCustomConfig.EnableKeyViewer)
            {
                _kvRoot = new GameObject("KeyViewer");
                _kvRoot.transform.SetParent(_canvasObj.transform, false);
                var krt = _kvRoot.AddComponent<RectTransform>();
                krt.anchorMin = new Vector2(1f, 0f);
                krt.anchorMax = new Vector2(1f, 0f);
                krt.pivot = new Vector2(1f, 0f);
                krt.anchoredPosition = new Vector2(-36f, 36f);
                krt.sizeDelta = new Vector2(300f, 64f);

                const float boxW = 52f;
                const float boxH = 56f;
                const float gap = 8f;
                for (int i = 0; i < 5; i++)
                {
                    float x = -((4 - i) * (boxW + gap)) - boxW * 0.5f;
                    var border = CreateImage($"KeyBorder_{i}", _kvRoot.transform, new Vector2(boxW + 4f, boxH + 4f), new Vector2(x, boxH * 0.5f), new Color(1f, 1f, 1f, 0.4f));
                    border.rectTransform.anchorMin = new Vector2(1f, 0f);
                    border.rectTransform.anchorMax = new Vector2(1f, 0f);

                    var box = CreateImage($"Key_{i}", border.transform, new Vector2(boxW, boxH), Vector2.zero, SaveCustomConfig.KeyViewerNormalColor);
                    _kvBoxes[i] = box;
                }
            }

            // 3. LaneCoverDebug 선
            if (SaveCustomConfig.LaneCoverDebug)
            {
                _dbgRoot = new GameObject("LaneCoverDebug");
                _dbgRoot.transform.SetParent(_canvasObj.transform, false);
                _dbgJudge = CreateImage("DbgJudge", _dbgRoot.transform, new Vector2(1920f, 3f), Vector2.zero, Color.red).rectTransform;
                _dbgSudden = CreateImage("DbgSudden", _dbgRoot.transform, new Vector2(1920f, 3f), Vector2.zero, Color.cyan).rectTransform;
                _dbgHidden = CreateImage("DbgHidden", _dbgRoot.transform, new Vector2(1920f, 3f), Vector2.zero, Color.green).rectTransform;
            }
            }
            catch
            {
                DestroyCanvas();
                throw;
            }
        }

        private static void CreateBand(string name, float ratio, Color col, int shape)
        {
            ratio = Math.Clamp(ratio, 0f, 1f);
            Vector2 sz = _barVertical ? new Vector2(_barW, _barH * ratio) : new Vector2(_barW * ratio, _barH);
            CreateImage(name, _judgeRoot.transform, sz, Vector2.zero, col, shape);
        }
    }
}
