using System;
using NUnit.Framework;
using Frogs.Core;

namespace Frogs.Core.Tests
{
    /// <summary>
    /// The pile card's flip, drawn with its perspective — docs/specs/ui/
    /// shared-components.md § Pile card, PC-7 and The motion
    /// (<c>PileCardFlipPerspective</c>, #542). The card turns about its own
    /// vertical axis and is seen from <c>PileCardFlipPerspective</c> in front
    /// of the canvas, so mid-flip it is a trapezoid: the edge coming towards
    /// you taller, the edge going away shorter.
    /// </summary>
    public sealed class CardFlipPerspectiveTests
    {
        // PileCardFlipPerspective, by value.
        const float Perspective = 2400f;

        // The card picked up, in canvas pixels from its centre: 360 × 200 at
        // PileCardLiftScale 1.3, which is how big it is as the flip begins.
        const float HalfWidth = 360f * 1.3f / 2f;
        const float HalfHeight = 200f * 1.3f / 2f;

        const float Tolerance = 0.001f;

        [TestCase(0f)]
        [TestCase(180f)]
        public void FlatOn_BothEdgesAreTheCardsOwnHeight(float flip)
        {
            var view = new CardFlipPerspective(flip, Perspective);

            Assert.That(LeftEdgeHeight(view), Is.EqualTo(2f * HalfHeight).Within(Tolerance));
            Assert.That(RightEdgeHeight(view), Is.EqualTo(2f * HalfHeight).Within(Tolerance));
        }

        [Test]
        public void HalfWayOver_TheCardIsEdgeOn()
        {
            var view = new CardFlipPerspective(90f, Perspective);

            foreach (var x in new[] { -HalfWidth, 0f, HalfWidth })
            {
                view.Project(x, HalfHeight, out var across, out _);
                Assert.That(across, Is.EqualTo(0f).Within(Tolerance), "every point is on the axis");
            }
        }

        // The flip is CSS's rotateY by a positive angle, the way the spec
        // writes PileCardRevealFlip: the card's right edge goes away from you
        // and its left edge comes towards you, so the left edge is the near
        // one all the way over. Once past half way that edge is on the right
        // of the screen, because the card is showing its other side.
        [TestCase(15f)]
        [TestCase(45f)]
        [TestCase(89f)]
        [TestCase(91f)]
        [TestCase(135f)]
        [TestCase(165f)]
        public void PartWayOver_TheNearEdgeIsTaller_AndTheFarEdgeShorter(float flip)
        {
            var view = new CardFlipPerspective(flip, Perspective);

            Assert.That(LeftEdgeHeight(view), Is.GreaterThan(2f * HalfHeight), "the near edge grows");
            Assert.That(RightEdgeHeight(view), Is.LessThan(2f * HalfHeight), "the far edge shrinks");
        }

        // The prototype drew the flip in a browser: `perspective: 2400px` on
        // the card's container and `transform: rotateY(…)` on the card, the
        // vanishing point on the card's centre. These are the corners a
        // browser computes for that, from the CSS Transforms matrices —
        // perspective(d) is the identity with m34 = -1/d, rotateY(a) is
        // [cos a, 0, sin a; 0, 1, 0; -sin a, 0, cos a] — multiplied out and
        // divided by w, independently of this code, for the 360 × 200 card
        // picked up at 1.3. y is the card's top edge, x either side.
        [TestCase(30f, -213.0354f, 136.6623f, 193.2300f, 123.9571f)]
        [TestCase(45f, -177.7152f, 139.6262f, 154.7912f, 121.6155f)]
        [TestCase(60f, -127.7903f, 141.9892f, 107.8900f, 119.8778f)]
        [TestCase(120f, 127.7903f, 141.9892f, -107.8900f, 119.8778f)]
        [TestCase(150f, 213.0354f, 136.6623f, -193.2300f, 123.9571f)]
        public void TheCorners_AreWhereTheBrowserDrewThem(float flip, float leftX, float leftY, float rightX, float rightY)
        {
            var view = new CardFlipPerspective(flip, Perspective);
            const float Pinned = 0.0005f;

            view.Project(-HalfWidth, HalfHeight, out var x, out var y);
            Assert.That(x, Is.EqualTo(leftX).Within(Pinned), "left corner, across");
            Assert.That(y, Is.EqualTo(leftY).Within(Pinned), "left corner, up");

            view.Project(HalfWidth, HalfHeight, out x, out y);
            Assert.That(x, Is.EqualTo(rightX).Within(Pinned), "right corner, across");
            Assert.That(y, Is.EqualTo(rightY).Within(Pinned), "right corner, up");
        }

        // A viewer on the canvas, or behind it, sees no picture at all.
        [TestCase(0f)]
        [TestCase(-2400f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void APerspectiveThatIsNotAPositiveDistance_IsRefused(float perspective)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CardFlipPerspective(45f, perspective));
        }

        // Unflipped, the card is drawn exactly as it was, so the view can
        // leave its mesh alone. Turned over is not unflipped: it is the
        // card's other side, its picture mirrored.
        [TestCase(0f, true)]
        [TestCase(360f, true)]
        [TestCase(-360f, true)]
        [TestCase(0.01f, false)]
        [TestCase(90f, false)]
        [TestCase(180f, false)]
        public void OnlyAnUnflippedCard_IsFlat(float flip, bool flat)
        {
            Assert.That(new CardFlipPerspective(flip, Perspective).IsFlat, Is.EqualTo(flat));
        }

        static float LeftEdgeHeight(CardFlipPerspective view)
        {
            view.Project(-HalfWidth, HalfHeight, out _, out var top);
            view.Project(-HalfWidth, -HalfHeight, out _, out var bottom);
            return top - bottom;
        }

        static float RightEdgeHeight(CardFlipPerspective view)
        {
            view.Project(HalfWidth, HalfHeight, out _, out var top);
            view.Project(HalfWidth, -HalfHeight, out _, out var bottom);
            return top - bottom;
        }
    }
}
