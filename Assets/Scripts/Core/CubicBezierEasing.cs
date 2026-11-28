using System;

namespace Frogs.Core
{
    /// <summary>
    /// An easing written the way the specs write one: a CSS
    /// <c>cubic-bezier(x1, y1, x2, y2)</c> curve from (0, 0) to (1, 1), where
    /// x is the fraction of the motion's time gone and y the fraction of its
    /// travel done. docs/specs/ui/shared-components.md § Pile card names two,
    /// <c>PileCardLiftEasing</c> and <c>PileCardRevealEasing</c>.
    ///
    /// It is plain arithmetic, in Core so it is tested in milliseconds rather
    /// than in an editor. The control points are the caller's: Core reads no
    /// layout constant.
    ///
    /// A y control point may lie outside 0 to 1, which is how a curve
    /// overshoots. An x control point may not, because then one moment would
    /// have two positions, and CSS refuses it for the same reason.
    /// </summary>
    public readonly struct CubicBezierEasing
    {
        // Newton's method converges in a handful of steps for every curve the
        // specs use; bisection is the fallback where the slope is too flat.
        const int NewtonIterations = 8;
        const int BisectionIterations = 40;
        const double Precision = 1e-7;
        const double FlatSlope = 1e-6;

        readonly double _x1;
        readonly double _y1;
        readonly double _x2;
        readonly double _y2;

        /// <exception cref="ArgumentOutOfRangeException"><paramref name="x1"/> or <paramref name="x2"/> is outside 0 to 1.</exception>
        public CubicBezierEasing(float x1, float y1, float x2, float y2)
        {
            if (!(x1 >= 0f && x1 <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(x1), x1, "a time control point must be between 0 and 1.");
            }

            if (!(x2 >= 0f && x2 <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(x2), x2, "a time control point must be between 0 and 1.");
            }

            _x1 = x1;
            _y1 = y1;
            _x2 = x2;
            _y2 = y2;
        }

        /// <summary>
        /// How far the motion has got at <paramref name="time"/>, the fraction
        /// of its duration gone. Before the start (or not a number) it is 0;
        /// from the end on it is 1, exactly.
        /// </summary>
        public float Ease(float time)
        {
            if (float.IsNaN(time) || time <= 0f)
            {
                return 0f;
            }

            if (time >= 1f)
            {
                return 1f;
            }

            var along = ParameterFor(time);
            return (float)Coordinate(along, _y1, _y2);
        }

        // The curve's own parameter at which its x is the given time.
        double ParameterFor(double time)
        {
            var along = time;

            for (var step = 0; step < NewtonIterations; step++)
            {
                var error = Coordinate(along, _x1, _x2) - time;

                if (Math.Abs(error) < Precision)
                {
                    return along;
                }

                var slope = Slope(along, _x1, _x2);

                if (Math.Abs(slope) < FlatSlope)
                {
                    break;
                }

                along -= error / slope;
            }

            var low = 0.0;
            var high = 1.0;
            along = time;

            for (var step = 0; step < BisectionIterations; step++)
            {
                var x = Coordinate(along, _x1, _x2);

                if (Math.Abs(x - time) < Precision)
                {
                    break;
                }

                if (x < time)
                {
                    low = along;
                }
                else
                {
                    high = along;
                }

                along = (low + high) / 2.0;
            }

            return along;
        }

        // One coordinate of the curve whose end points are 0 and 1.
        static double Coordinate(double along, double first, double second)
        {
            var rest = 1.0 - along;
            return (3.0 * rest * rest * along * first)
                + (3.0 * rest * along * along * second)
                + (along * along * along);
        }

        static double Slope(double along, double first, double second)
        {
            var rest = 1.0 - along;
            return (3.0 * rest * rest * first)
                + (6.0 * rest * along * (second - first))
                + (3.0 * along * along * (1.0 - second));
        }
    }
}
