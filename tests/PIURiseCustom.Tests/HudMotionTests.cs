using Xunit;

namespace PIURiseCustom.Tests
{
    /// <summary>판정바·키뷰어의 짧은 반응 계산.</summary>
    public class HudMotionTests
    {
        [Fact]
        public void Pop_StartsFullAndEndsAtZero()
        {
            Assert.Equal(1f, HudMotion.Pop(0f));
            Assert.Equal(0f, HudMotion.Pop(HudMotion.PopSeconds));
            Assert.Equal(0f, HudMotion.Pop(5f));
            Assert.Equal(0f, HudMotion.Pop(-0.01f));
            Assert.Equal(0f, HudMotion.Pop(float.NaN));
            float last = 2f;
            for (int i = 0; i <= 24; i++)
            {
                float now = HudMotion.Pop(HudMotion.PopSeconds * i / 24f);
                Assert.True(now <= last && now >= 0f && now <= 1f);
                last = now;
            }
        }

        /// <summary>강조 중에도 색은 0~1 안에 있고 등급 색이 완전히 사라지지 않는다.</summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(0.35f)]
        [InlineData(1f)]
        public void Whiten_StaysInRangeAndKeepsSomeOfTheGradeColor(float component)
        {
            Assert.Equal(component, HudMotion.Whiten(component, 0f), 5);
            float full = HudMotion.Whiten(component, 1f);
            Assert.InRange(full, component, 1f);
            if (component < 1f)
                Assert.True(full < 1f);
        }

        /// <summary>누른 프레임에 바로 탭 강조 단계, TapSeconds 후 홀드 단계, 뗀 프레임에 바로 어두워지고 ReleaseSeconds 안에 0. 다시 누르면 즉시 탭 강조.</summary>
        [Fact]
        public void KeyGlow_PressIsInstant_ReleaseDropsAtOnceThenFades()
        {
            var glow = new KeyGlow();
            Assert.Equal(0, glow.Step(false, 10d));
            Assert.Equal(HudMotion.TapSteps, glow.Step(true, 10.01d));
            Assert.Equal(HudMotion.KeySteps, glow.Step(true, 10.01d + HudMotion.TapSeconds));
            Assert.Equal(HudMotion.KeySteps, glow.Step(true, 12d));
            Assert.Equal(HudMotion.ReleaseStep, glow.Step(false, 12.01d));
            Assert.True(HudMotion.ReleaseStep < HudMotion.KeySteps);
            int middle = glow.Step(false, 12.01d + HudMotion.ReleaseSeconds / 2);
            Assert.InRange(middle, 1, HudMotion.ReleaseStep - 1);
            Assert.Equal(HudMotion.TapSteps, glow.Step(true, 12.08d));
            Assert.Equal(HudMotion.ReleaseStep, glow.Step(false, 12.09d));
            Assert.Equal(0, glow.Step(false, 12.09d + HudMotion.ReleaseSeconds));
            Assert.Equal(0, glow.Step(false, 12.10d));
        }

        [Fact]
        public void StepWhileHeld_DecaysFromTapStepsToKeyStepsAndHandlesInvalidAge()
        {
            Assert.Equal(HudMotion.TapSteps, HudMotion.StepWhileHeld(0d));
            Assert.InRange(HudMotion.StepWhileHeld(HudMotion.TapSeconds / 2d), HudMotion.KeySteps, HudMotion.TapSteps);
            Assert.Equal(HudMotion.KeySteps, HudMotion.StepWhileHeld(HudMotion.TapSeconds));
            Assert.Equal(HudMotion.KeySteps, HudMotion.StepWhileHeld(1d));
            Assert.Equal(HudMotion.KeySteps, HudMotion.StepWhileHeld(-0.01d));
            Assert.Equal(HudMotion.KeySteps, HudMotion.StepWhileHeld(double.NaN));
        }

        /// <summary>한 번 뗄 때 색을 다시 칠하는 횟수는 단계 수를 넘지 않는다(IL2CPP 호출 상한).</summary>
        [Fact]
        public void KeyGlow_RepaintsAtMostOncePerStep()
        {
            var glow = new KeyGlow();
            glow.Step(true, 0d);
            glow.Step(true, HudMotion.TapSeconds);
            int last = HudMotion.KeySteps, repaints = 0;
            for (int i = 1; i <= 1000; i++)
            {
                int step = glow.Step(false, HudMotion.TapSeconds + i / 1000d);
                Assert.True(step <= last);
                if (step != last)
                    repaints++;
                last = step;
            }
            Assert.Equal(0, last);
            Assert.InRange(repaints, 1, HudMotion.ReleaseStep + 1);
        }

        [Fact]
        public void KeyMix_EndsAreExact()
        {
            Assert.Equal(0.2f, HudMotion.KeyMix(0.2f, 0.9f, 0));
            Assert.Equal(0.9f, HudMotion.KeyMix(0.2f, 0.9f, HudMotion.KeySteps));
            Assert.InRange(HudMotion.KeyMix(0.2f, 0.9f, HudMotion.ReleaseStep), 0.2f, 0.9f);
            float tapAccent = HudMotion.KeyMix(0.2f, 0.6f, HudMotion.TapSteps);
            Assert.InRange(tapAccent, 0.6f, 1f);
            Assert.Equal(tapAccent, HudMotion.KeyMix(0.2f, 0.6f, HudMotion.TapSteps + 5), 5);
        }

        /// <summary>평균 표시: 판정이 몇 개 쌓인 뒤 평균 자리에서 나타나고, 지나치지 않고 따라가며, 판정이 끊기면 사라진다.</summary>
        [Fact]
        public void OffsetTrend_FollowsTheMeanWithoutOvershoot_ThenFades()
        {
            var trend = new OffsetTrend();
            Assert.Equal(0f, trend.Step(10d, out _));
            for (int i = 0; i < OffsetTrend.MinHits; i++)
            {
                Assert.Equal(0f, trend.Step(10d, out _));
                trend.Add(20f, 10d);
            }
            Assert.Equal(1f, trend.Step(10d, out float at));
            Assert.Equal(20f, at, 3);

            trend.Add(float.NaN, 10d);
            trend.Add(float.PositiveInfinity, 10d);
            for (int i = 0; i < 200; i++) trend.Add(-30f, 10d);
            float last = at;
            for (int i = 1; i <= 120; i++)
            {
                Assert.Equal(1f, trend.Step(10d + i / 120d, out at));
                Assert.InRange(at, -30.001f, last);
                last = at;
            }
            Assert.InRange(at, -30.001f, -29f);

            float middle = trend.Step(10d + OffsetTrend.HoldSeconds + OffsetTrend.FadeSeconds / 2, out _);
            Assert.InRange(middle, 0.45f, 0.55f);
            Assert.Equal(0f, trend.Step(10d + OffsetTrend.HoldSeconds + OffsetTrend.FadeSeconds, out _));
        }

        /// <summary>30프레임이든 240프레임이든 같은 시각에는 같은 자리에 있다.</summary>
        [Fact]
        public void OffsetTrend_MovesAtTheSamePaceForAnyFrameRate()
        {
            float Run(int fps)
            {
                var trend = new OffsetTrend();
                for (int i = 0; i < 8; i++) trend.Add(0f, 5d);
                trend.Step(5d, out float at);
                for (int i = 0; i < 100; i++) trend.Add(40f, 5d);
                for (int i = 1; i <= fps / 5; i++) trend.Step(5d + i / (double)fps, out at);
                return at;
            }
            Assert.Equal(Run(240), Run(30), 2);
        }

        /// <summary>정확한 판정이 이어질 때만 서서히 밝아지고, 빗나가면 줄며, 판정이 끊기면 사라진다.</summary>
        [Fact]
        public void SteadyGlow_BrightensOnlyWhileJudgmentsStayExact()
        {
            var glow = new SteadyGlow();
            Assert.Equal(0f, glow.Step(10d));
            double now = 10d;
            float last = 0f;
            for (int i = 0; i < 40; i++)
            {
                now += 0.1d;
                glow.Add(true, now);
                float alpha = glow.Step(now);
                if (i < 5) Assert.Equal(0f, alpha); // 몇 개 맞은 것만으로는 켜지지 않는다
                Assert.InRange(alpha, last, SteadyGlow.MaxAlpha);
                Assert.True(alpha - last < 0.05f, "번쩍이면 안 된다");
                last = alpha;
            }
            Assert.InRange(last, SteadyGlow.MaxAlpha * 0.95f, SteadyGlow.MaxAlpha);

            glow.Add(false, now);
            float after = glow.Step(now + 0.3d);
            Assert.InRange(after, 0f, last * 0.4f);

            Assert.Equal(0f, glow.Step(now + OffsetTrend.HoldSeconds + OffsetTrend.FadeSeconds));
            glow.Add(true, now + 60d);
            Assert.Equal(0f, glow.Step(now + 60d)); // 쉬었다 다시 칠 때 갑자기 켜지지 않는다
        }

        [Fact]
        public void OffsetTrend_TightnessReflectsSpread_AndResetClearsAll()
        {
            var trend = new OffsetTrend();
            Assert.Equal(0f, trend.Tightness);
            for (int i = 0; i < OffsetTrend.MinHits; i++)
                trend.Add(15f, 10d);
            Assert.True(trend.Tightness > 0.99f);

            var spread = new OffsetTrend();
            for (int i = 0; i < 40; i++)
                spread.Add(i % 2 == 0 ? 40f : -40f, 10d);
            Assert.InRange(spread.Tightness, 0f, 0.2f);

            spread.Reset();
            Assert.Equal(0f, spread.Tightness);
            Assert.Equal(0f, spread.Step(10d, out _));

            var glow = new SteadyGlow();
            for (int i = 0; i < 30; i++) { glow.Add(true, 10d + i * 0.1d); glow.Step(10d + i * 0.1d); }
            Assert.True(glow.Step(13d) > 0f);
            glow.Reset();
            Assert.Equal(0f, glow.Step(13d));

            var key = new KeyGlow();
            key.Step(true, 10d);
            key.Reset();
            Assert.Equal(0, key.Step(false, 10.01d));
            Assert.Equal(HudMotion.TapSteps, key.Step(true, 10.02d));
        }

        [Fact]
        public void ClockRegression_StaysFiniteAndInRange()
        {
            var key = new KeyGlow();
            Assert.Equal(HudMotion.TapSteps, key.Step(true, 20d));
            int held = key.Step(true, 10d);
            Assert.InRange(held, 0, HudMotion.TapSteps);
            int rel = key.Step(false, 5d);
            Assert.InRange(rel, 0, HudMotion.ReleaseStep);

            var trend = new OffsetTrend();
            for (int i = 0; i < OffsetTrend.MinHits; i++)
                trend.Add(10f, 20d);
            float alpha = trend.Step(10d, out float at);
            Assert.InRange(alpha, 0f, 1f);
            Assert.True(float.IsFinite(at));

            var glow = new SteadyGlow();
            for (int i = 0; i < 15; i++)
                glow.Add(true, 20d + i * 0.1d);
            float gAlpha = glow.Step(5d);
            Assert.InRange(gAlpha, 0f, SteadyGlow.MaxAlpha);
        }
    }
}
