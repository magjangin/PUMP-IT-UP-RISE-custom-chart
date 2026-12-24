using System;
using Il2Cpp;
using UnityEngine;

namespace PIURiseCustom
{
    /// <summary>
    /// 부팅 뒤 타이틀까지의 경고문·로고 3장·오프닝 영상(약 40초)을 넘긴다 (config.txt <c>SkipIntro=1</c>, 기본 꺼짐).
    /// 게임이 클릭·키 입력에 부르는 <c>DemoLoopController.DemoLoopSkip</c>을 그대로 부르므로 한 장씩 넘어가는 순서는 원본과 같다.
    /// 타이틀에 한 번 닿으면 끝낸다 — 타이틀에서 오래 기다리면 다시 나오는 데모 영상까지 넘기지 않기 위함이다.
    /// 데이터 파일을 읽는 시간은 줄지 않는다(그쪽은 <c>tools/rewrite-slow-files.ps1</c>).
    /// </summary>
    internal static class IntroSkipper
    {
        private const float TickSeconds = 0.5f;
        private const float GiveUpSeconds = 300f; // 부팅이 아주 느린 HDD에서도 첫 장면은 2분 안에 뜬다

        private const int GoneTicksToFinish = 6;  // 3초

        private static float _nextTick;
        private static int _skips, _goneTicks;

        internal static bool Active { get; private set; }

        /// <summary>설정을 읽은 뒤(부팅 때) 한 번 부른다. 무인 점검 중이면 설정과 상관없이 넘긴다.</summary>
        internal static void Init() => Active = SaveCustomConfig.SkipIntro || SmokeTest.Enabled;

        internal static void OnUpdate()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextTick)
                return;
            _nextTick = now + TickSeconds;
            try
            {
                if (UnityEngine.Object.FindObjectOfType<TitleMain>() != null || now > GiveUpSeconds)
                {
                    Finish(now);
                    return;
                }
                var intro = UnityEngine.Object.FindObjectOfType<DemoLoopController>();
                if (intro == null)
                {
                    // 타이틀이 뜨자마자 키를 누르면 두 확인 사이에 타이틀이 지나가 버린다 → 오프닝이 사라진 채 잠시 지나면 끝난 것으로 본다
                    if (_skips > 0 && ++_goneTicks >= GoneTicksToFinish)
                        Finish(now);
                    return;
                }
                _goneTicks = 0;
                intro.DemoLoopSkip();
                _skips++;
            }
            catch (Exception ex)
            {
                // 못 넘겨도 원본대로 흘러갈 뿐이라, 한 번 알리고 그만둔다
                Active = false;
                Mod.Log?.Warning($"[SkipIntro] 로고·오프닝을 넘기지 못했습니다(클릭으로 넘길 수 있습니다): {ex.GetType().Name}: {ex.Message}");
            }
        }

        private static void Finish(float now)
        {
            Active = false;
            Mod.Log?.Msg($"[SkipIntro] 켠 지 {now:0}초 만에 오프닝을 마쳤습니다 (로고·오프닝 {_skips}번 넘김)");
        }
    }
}
