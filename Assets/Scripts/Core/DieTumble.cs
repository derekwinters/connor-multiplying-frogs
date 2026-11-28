using System;
using System.Collections.Generic;

namespace Frogs.Core
{
    /// <summary>
    /// The faces the die shows as it tumbles, the last being the face that
    /// was rolled (docs/specs/ui/turn-panel.md#tp-3).
    ///
    /// The roll has already happened by the time this is asked for:
    /// <see cref="Roll.Draw"/> picked the face from the game's seeded
    /// <see cref="Rng"/>. The tumble is a readout of that result, never a
    /// source of one, so the faces before the last come from the same
    /// <see cref="Rng"/> and from nothing else, and the view never picks a
    /// face of its own (turn-panel.md#invariants).
    ///
    /// Every face is one a real die could roll into from the face before it:
    /// never the same face, and never its opposite (opposite faces add up to
    /// 7), which leaves four neighbours. The walk is built backwards from the
    /// rolled face. Adjacency is symmetric, so the backwards walk read forwards
    /// is a valid tumble that ends exactly where it has to.
    ///
    /// This is presentation, not layout: how many faces to show is the turn
    /// panel's <c>DieTumbleFaceCount</c>, and it arrives here as an argument.
    /// </summary>
    public static class DieTumble
    {
        /// <summary>
        /// How many faces a tumble shows when no count is given — the turn
        /// panel's <c>DieTumbleFaceCount</c> (turn-panel.md#the-timing).
        /// </summary>
        public const int DefaultFaceCount = 30;

        // Opposite faces of a six-sided die add up to this: 1 and 6, 2 and 5,
        // 3 and 4.
        const int OppositeFacesSum = Roll.MinimumFace + Roll.MaximumFace;

        // A face has four neighbours: every face but itself and its opposite.
        const int NeighbourCount = 4;

        /// <summary>
        /// The <paramref name="faceCount"/> faces the die shows for
        /// <paramref name="roll"/>, in the order they are shown. The last is
        /// <paramref name="roll"/>'s face; every other face is drawn from
        /// <paramref name="rng"/>.
        /// </summary>
        public static IReadOnlyList<int> For(Roll roll, Rng rng, int faceCount = DefaultFaceCount)
        {
            if (faceCount < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(faceCount),
                    faceCount,
                    $"a tumble shows at least the rolled face; {faceCount} faces is not a tumble.");
            }

            var faces = new int[faceCount];
            faces[faceCount - 1] = roll.Face;

            for (var index = faceCount - 2; index >= 0; index--)
            {
                faces[index] = NeighbourOf(faces[index + 1], rng);
            }

            return faces;
        }

        // One of the four faces a die showing `face` can tumble onto, each
        // equally likely.
        static int NeighbourOf(int face, Rng rng)
        {
            var pick = rng.NextInt(0, NeighbourCount - 1);

            for (var candidate = Roll.MinimumFace; candidate <= Roll.MaximumFace; candidate++)
            {
                if (candidate == face || candidate + face == OppositeFacesSum)
                {
                    continue;
                }

                if (pick == 0)
                {
                    return candidate;
                }

                pick--;
            }

            throw new InvalidOperationException($"a die face of {face} has no neighbours.");
        }
    }
}
