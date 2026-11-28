using System;
using NUnit.Framework;
using Frogs.Core;

namespace Frogs.Core.Tests
{
    /// <summary>
    /// The pile card's two easings (docs/specs/ui/shared-components.md § Pile
    /// card, The motion) are written as CSS <c>cubic-bezier(x1, y1, x2, y2)</c>
    /// curves: x is time, y is progress, and the curve runs from (0, 0) to
    /// (1, 1). These tests pin that meaning, so the card picked up in Unity
    /// moves the way the agreed prototype's did.
    /// </summary>
    public sealed class CubicBezierEasingTests
    {
        // PileCardLiftEasing and PileCardRevealEasing, by value.
        static readonly CubicBezierEasing Lift = new CubicBezierEasing(0.34f, 1.4f, 0.64f, 1f);
        static readonly CubicBezierEasing Reveal = new CubicBezierEasing(0.3f, 0.7f, 0.25f, 1f);

        const float Tolerance = 0.0005f;

        [Test]
        public void TheCurve_StartsAtNoProgress_AndEndsAtFullProgress()
        {
            foreach (var easing in new[] { Lift, Reveal })
            {
                Assert.That(easing.Ease(0f), Is.EqualTo(0f));
                Assert.That(easing.Ease(1f), Is.EqualTo(1f));
            }
        }

        [Test]
        public void TimeOutsideTheMotion_IsHeldAtItsEnds()
        {
            Assert.That(Reveal.Ease(-0.5f), Is.EqualTo(0f));
            Assert.That(Reveal.Ease(1.5f), Is.EqualTo(1f));
            Assert.That(Reveal.Ease(float.NaN), Is.EqualTo(0f));
        }

        [Test]
        public void AStraightCurve_IsLinear()
        {
            var linear = new CubicBezierEasing(1f / 3f, 1f / 3f, 2f / 3f, 2f / 3f);

            foreach (var time in new[] { 0.1f, 0.25f, 0.5f, 0.75f, 0.9f })
            {
                Assert.That(linear.Ease(time), Is.EqualTo(time).Within(Tolerance));
            }
        }

        [Test]
        public void CssEase_MatchesTheBrowsersValues()
        {
            // CSS `ease` is cubic-bezier(0.25, 0.1, 0.25, 1); at half time a
            // browser has it about 80.2 % of the way.
            var ease = new CubicBezierEasing(0.25f, 0.1f, 0.25f, 1f);

            Assert.That(ease.Ease(0.5f), Is.EqualTo(0.8024f).Within(0.001f));
        }

        [Test]
        public void TheLiftEasing_Overshoots_AsIfPickedUp_AndSettlesBack()
        {
            // "A small overshoot, as if picked up": y1 = 1.4 carries progress
            // past 1 before the end, and it comes back to exactly 1.
            var peak = 0f;

            for (var step = 1; step < 100; step++)
            {
                peak = Math.Max(peak, Lift.Ease(step / 100f));
            }

            Assert.That(peak, Is.GreaterThan(1f));
            Assert.That(Lift.Ease(1f), Is.EqualTo(1f));
        }

        [Test]
        public void TheRevealEasing_IsQuickAway_SlowToLand_AndNeverOvershoots()
        {
            var previous = 0f;

            for (var step = 1; step <= 100; step++)
            {
                var value = Reveal.Ease(step / 100f);
                Assert.That(value, Is.GreaterThanOrEqualTo(previous - Tolerance), "it never goes back");
                Assert.That(value, Is.LessThanOrEqualTo(1f + Tolerance), "no overshoot");
                previous = value;
            }

            Assert.That(Reveal.Ease(0.5f), Is.GreaterThan(0.5f), "quick away: more than half done at half time");
        }

        [Test]
        public void ATimeControlPointOutsideZeroToOne_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CubicBezierEasing(-0.1f, 0f, 0.5f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CubicBezierEasing(0.5f, 0f, 1.1f, 1f));
        }
    }
}
