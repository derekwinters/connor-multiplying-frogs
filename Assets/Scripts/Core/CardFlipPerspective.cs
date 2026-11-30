using System;

namespace Frogs.Core
{
    /// <summary>
    /// Where a point on the pile card is drawn while the card flips over
    /// about its own vertical axis, seen from <c>PileCardFlipPerspective</c>
    /// in front of the canvas — docs/specs/ui/shared-components.md § Pile
    /// card, PC-7 and The motion (#542).
    ///
    /// The app's canvas draws flat, so the perspective is worked out here and
    /// the card's mesh is moved to match. Mid-flip the card is a trapezoid:
    /// the edge coming towards you is taller than the card, the edge going
    /// away shorter, and the card is edge-on half way over.
    ///
    /// It is the browser's model, because the agreed prototype was drawn in
    /// one: CSS <c>perspective</c> on the card's container, the vanishing
    /// point on the card's centre, and <c>rotateY</c> by the flip angle. A
    /// positive angle takes the card's right edge away from you and brings its
    /// left edge towards you, as CSS does. Points are in canvas pixels from
    /// the card's centre, x along the card and y up the flip axis; y's sign
    /// does not matter, because the flip is about it.
    ///
    /// Plain arithmetic, so it is tested without an editor. The distance is
    /// the caller's: Core reads no layout constant.
    /// </summary>
    public readonly struct CardFlipPerspective
    {
        const float FullTurn = 360f;

        readonly double _cos;
        readonly double _sin;
        readonly double _perspective;
        readonly bool _isFlat;

        /// <param name="flipDegrees">How far over the card is: 0 as it started, 180 turned over.</param>
        /// <param name="perspective">How far in front of the canvas it is seen from, in canvas pixels.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="perspective"/> is not a positive, finite distance.</exception>
        public CardFlipPerspective(float flipDegrees, float perspective)
        {
            if (!(perspective > 0f) || float.IsInfinity(perspective))
            {
                throw new ArgumentOutOfRangeException(nameof(perspective), perspective, "the card must be seen from a positive, finite distance.");
            }

            var radians = flipDegrees * Math.PI / 180.0;
            _cos = Math.Cos(radians);
            _sin = Math.Sin(radians);
            _perspective = perspective;
            _isFlat = flipDegrees % FullTurn == 0f;
        }

        /// <summary>True when the card is not flipped at all, so every point is drawn where it is.</summary>
        public bool IsFlat
        {
            get { return _isFlat; }
        }

        /// <summary>
        /// Where the point <paramref name="x"/>, <paramref name="y"/> on the
        /// card is drawn. The flip turns it to <c>x cos a</c> across and
        /// <c>x sin a</c> away from you; the perspective then draws it larger
        /// the nearer it is, by <c>d / (d + x sin a)</c>.
        /// </summary>
        public void Project(float x, float y, out float projectedX, out float projectedY)
        {
            // CSS's z is towards the viewer; rotateY takes +x away.
            var towards = -x * _sin;
            var nearer = _perspective / (_perspective - towards);
            projectedX = (float)(x * _cos * nearer);
            projectedY = (float)(y * nearer);
        }
    }
}
