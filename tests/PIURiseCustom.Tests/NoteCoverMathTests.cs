using Xunit;

namespace PIURiseCustom.Tests
{
    public class NoteCoverMathTests
    {
        private static float Alpha(float u, float sudden = 0f, float hidden = 0f, bool fadeIn = false, bool fadeOut = false, float softU = 0f) =>
            NoteCoverMath.ComputeAlpha(u, softU, sudden, hidden, fadeIn, 100f, 20f, fadeOut, 20f, 20f);

        private static float Held(float headU, float tailU, float sudden = 0f, float hidden = 0f, bool fadeIn = false, bool fadeOut = false) =>
            NoteCoverMath.ComputeHeldAlpha(headU, tailU, 0f, sudden, hidden, fadeIn, 100f, 20f, fadeOut, 20f, 20f);

        [Theory]
        [InlineData(0.9f, 30f, 0f, 0f)]  // 서든 30: 위쪽 30%는 안 보임
        [InlineData(0.5f, 30f, 30f, 1f)]
        [InlineData(0.1f, 0f, 30f, 0f)]  // 히든 30: 판정선쪽 30%는 안 보임
        [InlineData(0.1f, 30f, 0f, 1f)]
        public void Cover_HidesOnlyItsOwnSide(float u, float sudden, float hidden, float expected) =>
            Assert.Equal(expected, Alpha(u, sudden, hidden), 3);

        [Fact]
        public void Cover_SoftEdge_IsHalfAtTheBoundary()
        {
            Assert.Equal(0.5f, Alpha(0.7f, sudden: 30f, softU: 0.1f), 3);
            Assert.Equal(0.5f, Alpha(0.3f, hidden: 30f, softU: 0.1f), 3);
        }

        [Fact]
        public void Fade_InterpolatesAcrossItsLength()
        {
            Assert.Equal(0.5f, Alpha(0.9f, fadeIn: true), 3);
            Assert.Equal(1f, Alpha(0.5f, fadeIn: true), 3);
            Assert.Equal(0.5f, Alpha(0.1f, fadeOut: true), 3);
        }

        [Fact]
        public void HeldLongNote_IsVisible_EvenIfTailIsStillBeyondTheScreen()
        {
            // 예전에는 꼬리 하나로 재서, 꼬리가 들어올 때까지 누르고 있는 롱노트가 통째로 안 보였다.
            Assert.Equal(0f, Alpha(2.5f, sudden: 30f), 3);
            Assert.Equal(1f, Held(0f, 2.5f, sudden: 30f), 3);
            Assert.Equal(0f, Alpha(2.5f, fadeIn: true), 3);
            Assert.Equal(1f, Held(0f, 2.5f, fadeIn: true), 3);
        }

        [Fact]
        public void HeldLongNote_HiddenAndFadeOut_FollowTheTail()
        {
            Assert.Equal(1f, Held(0f, 0.8f, hidden: 30f), 3);
            Assert.Equal(0f, Held(0f, 0.2f, hidden: 30f), 3);
            Assert.Equal(1f, Held(0f, 0.8f, fadeOut: true), 3);
            Assert.Equal(0.5f, Held(0f, 0.1f, fadeOut: true), 3);
        }

        [Fact]
        public void HeldLongNote_CombinedSuddenAndHidden_TakesMinimumOfHeadAndTail()
        {
            // 머리는 판정선(0)으로 서든 통과(1.0), 꼬리가 히든 구간 밖(0.8)이면 1.0, 안(0.2)이면 0.0
            Assert.Equal(1f, Held(0f, 0.8f, sudden: 30f, hidden: 30f), 3);
            Assert.Equal(0f, Held(0f, 0.2f, sudden: 30f, hidden: 30f), 3);
        }

        [Fact]
        public void Cover_Disabled_AlwaysReturnsOne()
        {
            Assert.Equal(1f, Alpha(0f), 3);
            Assert.Equal(1f, Alpha(0.5f), 3);
            Assert.Equal(1f, Alpha(1f), 3);
        }

        [Fact]
        public void Fade_ZeroLength_DoesNotDivideByZero()
        {
            float aIn = NoteCoverMath.ComputeAlpha(0.5f, 0f, 0f, 0f, true, 60f, 0f, false, 0f, 0f);
            float aOut = NoteCoverMath.ComputeAlpha(0.5f, 0f, 0f, 0f, false, 0f, 0f, true, 40f, 0f);
            Assert.InRange(aIn, 0f, 1f);
            Assert.InRange(aOut, 0f, 1f);
        }

        [Fact]
        public void HeldLongNote_FadeInAndFadeOut_UsesMinimum()
        {
            Assert.Equal(0.5f, Held(0f, 0.1f, fadeIn: true, fadeOut: true), 3);
            Assert.Equal(1f, Held(0f, 0.5f, fadeIn: true, fadeOut: true), 3);
        }
    }
}
