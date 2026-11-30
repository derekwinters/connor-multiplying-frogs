using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Frogs.Core;
using CardFlipEffect = Frogs.Unity.UI.CardFlipEffect;

namespace Frogs.Unity.EditModeTests
{
    /// <summary>
    /// The pile card's flip in perspective (#542): the mesh effect that draws
    /// a graphic of the card where <see cref="CardFlipPerspective"/> says the
    /// flip puts it. Driven through
    /// <see cref="CardFlipEffect.ModifyMesh(VertexHelper)"/> directly, on a
    /// hand-made quad, the way <c>LetteringEffectTests</c> drives its effect,
    /// so the mesh is checked without a canvas rebuild.
    ///
    /// Written before the code and pushed unexecuted: there is no editor
    /// here, so CI is where these go red and then green
    /// (docs/engineering/testing.md).
    /// </summary>
    public sealed class CardFlipEffectTests
    {
        // PileCardFlipPerspective.
        const float Perspective = 2400f;

        // The card picked up: 360 × 200 at 1.3.
        const float Width = 360f;
        const float Height = 200f;
        const float Scale = 1.3f;

        const float Tolerance = 0.01f;

        [Test]
        public void Unflipped_TheMeshIsLeftExactlyAsItWas()
        {
            var effect = CreateEffect(out var frame);

            try
            {
                effect.SetFlip(0f);
                var output = Run(effect);

                Assert.That(output.Count, Is.EqualTo(6), "the same two triangles, not cut up");
                var extent = Extent(output, frame);
                Assert.That(extent.xMin, Is.EqualTo(-Width / 2f).Within(Tolerance));
                Assert.That(extent.xMax, Is.EqualTo(Width / 2f).Within(Tolerance));
                Assert.That(extent.yMin, Is.EqualTo(-Height / 2f).Within(Tolerance));
                Assert.That(extent.yMax, Is.EqualTo(Height / 2f).Within(Tolerance));
            }
            finally
            {
                Object.DestroyImmediate(frame.gameObject);
            }
        }

        [TestCase(30f)]
        [TestCase(60f)]
        [TestCase(120f)]
        [TestCase(150f)]
        public void PartWayOver_TheCornersAreWhereThePerspectiveDrawsThem(float flip)
        {
            var effect = CreateEffect(out var frame);

            try
            {
                effect.SetFlip(flip);
                var output = Run(effect);
                var view = new CardFlipPerspective(flip, Perspective);

                // Each corner of the card, in the frame's units: the
                // perspective is in canvas pixels, and the frame is the card
                // grown by Scale on the canvas.
                foreach (var corner in new[]
                {
                    new Vector2(-Width / 2f, -Height / 2f), new Vector2(-Width / 2f, Height / 2f),
                    new Vector2(Width / 2f, Height / 2f), new Vector2(Width / 2f, -Height / 2f)
                })
                {
                    view.Project(corner.x * Scale, corner.y * Scale, out var x, out var y);
                    var expected = new Vector2(x / Scale, y / Scale);

                    Assert.That(
                        output.Any(vertex => ((Vector2)InFrame(vertex, frame) - expected).magnitude < Tolerance),
                        Is.True,
                        $"{flip}°: the corner {corner} is drawn at {expected}");
                }
            }
            finally
            {
                Object.DestroyImmediate(frame.gameObject);
            }
        }

        [Test]
        public void PartWayOver_TheNearEdgeIsTaller_AndTheFarEdgeShorter()
        {
            var effect = CreateEffect(out var frame);

            try
            {
                effect.SetFlip(45f);
                var output = Run(effect).Select(vertex => (Vector2)InFrame(vertex, frame)).ToList();

                var leftmost = output.Min(point => point.x);
                var rightmost = output.Max(point => point.x);
                var leftHeight = EdgeHeight(output, leftmost);
                var rightHeight = EdgeHeight(output, rightmost);

                Assert.That(leftHeight, Is.GreaterThan(Height), "the edge coming towards you grows");
                Assert.That(rightHeight, Is.LessThan(Height), "the edge going away shrinks");
                Assert.That(rightmost - leftmost, Is.LessThan(Width), "and the card narrows as it turns");
            }
            finally
            {
                Object.DestroyImmediate(frame.gameObject);
            }
        }

        [Test]
        public void ABigTriangle_IsCutIntoPieces_SoATextureBendsWithTheCard()
        {
            var effect = CreateEffect(out var frame);

            try
            {
                effect.SetFlip(45f);
                var output = Run(effect);

                Assert.That(output.Count, Is.GreaterThan(6), "the card-sized quad is cut up");

                // A piece of the card's middle is where the perspective puts
                // it, not where straight interpolation would.
                var view = new CardFlipPerspective(45f, Perspective);
                view.Project(0f, 0f, out var x, out var y);
                Assert.That(
                    output.Any(vertex => ((Vector2)InFrame(vertex, frame) - new Vector2(x, y) / Scale).magnitude < Tolerance),
                    Is.True,
                    "the card's centre is a vertex, drawn on the flip axis");
            }
            finally
            {
                Object.DestroyImmediate(frame.gameObject);
            }
        }

        [Test]
        public void AGraphicTurnedOnTheCard_IsDrawnInTheCardsPerspective_NotItsOwn()
        {
            // A pad turned on the card: its own rect is turned and moved, and
            // its corners still land where the card's perspective puts them.
            var effect = CreateEffect(out var frame);

            try
            {
                var turned = new GameObject("Turned", typeof(RectTransform), typeof(RawImage));
                var rect = (RectTransform)turned.transform;
                rect.SetParent(frame, worldPositionStays: false);
                rect.sizeDelta = new Vector2(Width, Height);
                rect.anchoredPosition = new Vector2(40f, -20f);
                rect.localEulerAngles = new Vector3(0f, 0f, 30f);

                var padEffect = turned.AddComponent<CardFlipEffect>();
                padEffect.Configure(frame, Perspective);
                padEffect.SetFlip(60f);

                var view = new CardFlipPerspective(60f, Perspective);
                var corner = (Vector2)(Quaternion.Euler(0f, 0f, 30f) * new Vector3(Width / 2f, Height / 2f, 0f)) + new Vector2(40f, -20f);
                view.Project(corner.x * Scale, corner.y * Scale, out var x, out var y);

                var output = Run(padEffect);
                Assert.That(
                    output.Any(vertex => ((Vector2)InFrame(vertex, frame) - new Vector2(x, y) / Scale).magnitude < Tolerance),
                    Is.True,
                    "the turned graphic's corner is projected in the card's frame");
            }
            finally
            {
                Object.DestroyImmediate(frame.gameObject);
            }
        }

        // A card-sized frame grown by Scale, with a RawImage filling it.
        static CardFlipEffect CreateEffect(out RectTransform frame)
        {
            var frameGO = new GameObject("Frame", typeof(RectTransform));
            frame = (RectTransform)frameGO.transform;
            frame.sizeDelta = new Vector2(Width, Height);
            frame.localScale = new Vector3(Scale, Scale, 1f);

            var go = new GameObject("Graphic", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)go.transform;
            rect.SetParent(frame, worldPositionStays: false);
            rect.sizeDelta = new Vector2(Width, Height);

            var effect = go.AddComponent<CardFlipEffect>();
            effect.Configure(frame, Perspective);
            return effect;
        }

        // The graphic's rect as one quad, the way a simple image draws it.
        static List<UIVertex> Run(CardFlipEffect effect)
        {
            var rect = ((RectTransform)effect.transform).rect;

            using (var helper = new VertexHelper())
            {
                var quad = new UIVertex[4];
                var corners = new[]
                {
                    new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin, rect.yMax),
                    new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMax, rect.yMin)
                };

                for (var i = 0; i < 4; i++)
                {
                    quad[i] = UIVertex.simpleVert;
                    quad[i].position = corners[i];
                    quad[i].uv0 = new Vector2(i >= 2 ? 1f : 0f, i == 1 || i == 2 ? 1f : 0f);
                }

                helper.AddUIVertexQuad(quad);
                effect.ModifyMesh(helper);

                var output = new List<UIVertex>();
                helper.GetUIVertexStream(output);

                // Every vertex taken from the graphic's own space to the world's,
                // so a test can read it in the frame's.
                return output.Select(vertex =>
                {
                    vertex.position = effect.transform.TransformPoint(vertex.position);
                    return vertex;
                }).ToList();
            }
        }

        // A vertex, already in world space, in the frame's own space.
        static Vector3 InFrame(UIVertex vertex, RectTransform frame)
        {
            return frame.InverseTransformPoint(vertex.position);
        }

        static Rect Extent(List<UIVertex> output, RectTransform frame)
        {
            var points = output.Select(vertex => (Vector2)InFrame(vertex, frame)).ToList();
            var min = new Vector2(points.Min(p => p.x), points.Min(p => p.y));
            var max = new Vector2(points.Max(p => p.x), points.Max(p => p.y));
            return new Rect(min, max - min);
        }

        // The height of the card's edge at x: its highest point there less its lowest.
        static float EdgeHeight(List<Vector2> points, float x)
        {
            var edge = points.Where(point => Mathf.Abs(point.x - x) < Tolerance).ToList();
            return edge.Max(point => point.y) - edge.Min(point => point.y);
        }
    }
}
