using System;
using Frogs.Core;

namespace Frogs.Unity.UI
{
    /// <summary>
    /// Which pips a die face shows, on a three-by-three grid numbered 0 to 8
    /// across from the top left — docs/specs/ui/shared-components.md § The
    /// back: "1 → centre; 2 → top left, bottom right; 3 → those and the
    /// centre; 4 → the four corners; 5 → the corners and the centre; 6 → the
    /// left and right columns."
    ///
    /// One table, used by both the turn panel's die and the small die
    /// pictures on every pile card, because the invariant is that the card's
    /// dice are drawn "in the same arrangement as the die on the panel". Two
    /// copies of the table are two arrangements waiting to happen.
    ///
    /// It is the ordinary arrangement of a die face, not a rule of this game:
    /// nothing here says which face was rolled.
    /// </summary>
    public static class DieFacePips
    {
        /// <summary>Pips across, and down.</summary>
        public const int Across = 3;

        /// <summary>Places on the grid: <see cref="Across"/> squared.</summary>
        public const int Places = Across * Across;

        const int TopLeft = 0;
        const int TopRight = 2;
        const int MiddleLeft = 3;
        const int Centre = 4;
        const int MiddleRight = 5;
        const int BottomLeft = 6;
        const int BottomRight = 8;

        static readonly int[][] Layouts =
        {
            new[] { Centre },
            new[] { TopLeft, BottomRight },
            new[] { TopLeft, Centre, BottomRight },
            new[] { TopLeft, TopRight, BottomLeft, BottomRight },
            new[] { TopLeft, TopRight, Centre, BottomLeft, BottomRight },
            new[] { TopLeft, MiddleLeft, BottomLeft, TopRight, MiddleRight, BottomRight }
        };

        /// <summary>True when <paramref name="face"/> puts a pip at grid place <paramref name="place"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> is not a die face.</exception>
        public static bool Shows(int face, int place)
        {
            if (face < Roll.MinimumFace || face > Roll.MaximumFace)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(face),
                    face,
                    $"a die face is {Roll.MinimumFace} to {Roll.MaximumFace}; {face} is not a face.");
            }

            return Array.IndexOf(Layouts[face - Roll.MinimumFace], place) >= 0;
        }

        /// <summary>Grid place <paramref name="place"/>'s column, 0 to 2 from the left.</summary>
        public static int ColumnOf(int place)
        {
            return place % Across;
        }

        /// <summary>Grid place <paramref name="place"/>'s row, 0 to 2 from the top.</summary>
        public static int RowOf(int place)
        {
            return place / Across;
        }
    }
}
