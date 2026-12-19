using System;

namespace PIURiseCustom
{
    /// <summary>
    /// 서든 / 히든 / 페이드 인 / 페이드 아웃 투명도 계산 (Unity·Il2Cpp 참조 없음 → 단위 테스트에 링크된다).
    /// u: 판정선 = 0, 노트가 나오는 화면 끝 = 1. softU: 경계 흐림 폭을 레인 높이로 나눈 값. 나머지는 config.txt의 % 값 그대로.
    /// </summary>
    internal static class NoteCoverMath
    {
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        internal static float ComputeAlpha(
            float u, float softU,
            float suddenPct, float hiddenPct,
            bool fadeIn, float fadeInStart, float fadeInLength,
            bool fadeOut, float fadeOutStart, float fadeOutLength)
        {
            float alpha = 1f;

            // Sudden (스폰쪽 가림: u > 1 - Sudden/100)
            if (suddenPct > 0.01f)
            {
                float edge = 1f - (suddenPct / 100f);
                alpha = MathF.Min(alpha, softU <= 0.0001f
                    ? (u > edge ? 0f : 1f)
                    : 1f - Clamp01((u - (edge - softU * 0.5f)) / softU));
            }

            // Hidden (판정선쪽 가림: u < Hidden/100)
            if (hiddenPct > 0.01f)
            {
                float edge = hiddenPct / 100f;
                alpha = MathF.Min(alpha, softU <= 0.0001f
                    ? (u < edge ? 0f : 1f)
                    : Clamp01((u - (edge - softU * 0.5f)) / softU));
            }

            // FadeIn (u가 FadeInStart%에서 FadeInStart-FadeInLength%로 내려올 때 0→1)
            if (fadeIn)
            {
                float startU = fadeInStart / 100f;
                float endU = (fadeInStart - fadeInLength) / 100f;
                alpha = MathF.Min(alpha, Clamp01((startU - u) / MathF.Max(0.001f, startU - endU)));
            }

            // FadeOut (u가 FadeOutStart%에서 FadeOutStart-FadeOutLength%로 내려올 때 1→0)
            if (fadeOut)
            {
                float startU = fadeOutStart / 100f;
                float endU = (fadeOutStart - fadeOutLength) / 100f;
                alpha = MathF.Min(alpha, Clamp01((u - endU) / MathF.Max(0.001f, startU - endU)));
            }

            return alpha;
        }

        /// <summary>
        /// 머리가 판정선에 닿은 롱노트의 투명도. 누르는 동안 머리는 판정선에 붙어 있고 꼬리만 다가오므로, 나타나는 효과(서든·페이드 인)는
        /// 머리로, 사라지는 효과(히든·페이드 아웃)는 꼬리로 재고 더 옅은 쪽을 쓴다. 한쪽으로만 재면 누르는 내내 안 보이는 경우가 생긴다.
        /// </summary>
        internal static float ComputeHeldAlpha(
            float headU, float tailU, float softU,
            float suddenPct, float hiddenPct,
            bool fadeIn, float fadeInStart, float fadeInLength,
            bool fadeOut, float fadeOutStart, float fadeOutLength)
        {
            float entering = ComputeAlpha(headU, softU, suddenPct, 0f, fadeIn, fadeInStart, fadeInLength, false, 0f, 0f);
            float leaving = ComputeAlpha(tailU, softU, 0f, hiddenPct, false, 0f, 0f, fadeOut, fadeOutStart, fadeOutLength);
            return MathF.Min(entering, leaving);
        }
    }
}
