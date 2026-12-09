using System;

namespace Frogs.Core
{
    /// <summary>
    /// A multiplication problem shaped to a pile, together with its true
    /// product — CONTEXT.md's glossary: "a single multiplication problem
    /// together with its answer". Drawn from the game's seeded
    /// <see cref="Rng"/> (#200) and from nothing else, so a given seed
    /// replays the same sequence of cards.
    ///
    /// docs/adr/0002-structured-working-out-grid.md pins exactly three
    /// shapes, read off the pile labels in the board photograph:
    ///
    /// | Pile | Shape | Example |
    /// | --- | --- | --- |
    /// | Easy | 2-digit × 1-digit | `68 × 5` |
    /// | Medium | 2-digit × 2-digit | `22 × 41` |
    /// | Hard | 3-digit × 2-digit | `331 × 41` |
    ///
    /// That table pins digit counts and nothing else. Which values inside a
    /// shape's bounds come up, and how often, is not decided by this type
    /// beyond the one floor Derek set — see <see cref="OneDigitMinimum"/> —
    /// and per docs/specs/reference/index.md
    /// #still-unsettled, the rest of what the classroom deck actually
    /// constrains (repeated digits, forced carries, trivial problems) waits on
    /// the real deck being photographed (#171).
    /// </summary>
    public sealed class Card
    {
        /// <summary>
        /// The lowest value a single-digit operand may draw: `2`.
        ///
        /// Derek's call, after playing it: "let's make the minimum number be
        /// 2. Multiplying by 0 and 1 is too easy." So the Easy pile never
        /// deals `× 0` or `× 1`, and its multiplier runs from 2 to 9. This was
        /// `0` before — a provisional reading of "single digit" (#203) — and
        /// is now a decision rather than a reading. It is a decision about this
        /// game, not a claim about what the classroom deck holds (#171).
        /// </summary>
        public const int OneDigitMinimum = 2;

        /// <summary>The highest value a single-digit operand may draw.</summary>
        public const int OneDigitMaximum = 9;

        /// <summary>The lowest value a 2-digit operand may draw.</summary>
        public const int TwoDigitMinimum = 10;

        /// <summary>The highest value a 2-digit operand may draw.</summary>
        public const int TwoDigitMaximum = 99;

        /// <summary>The lowest value a 3-digit operand may draw.</summary>
        public const int ThreeDigitMinimum = 100;

        /// <summary>The highest value a 3-digit operand may draw.</summary>
        public const int ThreeDigitMaximum = 999;

        Card(int multiplicand, int multiplier)
        {
            Multiplicand = multiplicand;
            Multiplier = multiplier;
        }

        /// <summary>
        /// A card with exactly these operands, built without a
        /// <see cref="Rng"/>.
        ///
        /// A real card only ever comes from <see cref="Draw"/>, which is why
        /// the constructor is private and this is <c>internal</c>: nothing
        /// outside the <c>Frogs.Core</c> assembly can reach it, so no shell
        /// code can conjure a card that no pile could deal. It exists so the
        /// fast suite can state the worked examples the specs are written in —
        /// `12 x 34`, `331 x 41` — instead of hunting for a seed that happens
        /// to draw them, and it applies no shape rule of its own, because a
        /// test asserting a bound across every shape ADR-0002 allows has to be
        /// able to build every one of them.
        /// </summary>
        internal static Card Of(int multiplicand, int multiplier)
        {
            return new Card(multiplicand, multiplier);
        }

        /// <summary>The first operand — printed first on the card, e.g. the `68` in `68 × 5`.</summary>
        public int Multiplicand { get; }

        /// <summary>The second operand — printed second on the card, e.g. the `5` in `68 × 5`.</summary>
        public int Multiplier { get; }

        /// <summary>
        /// The true product of <see cref="Multiplicand"/> and
        /// <see cref="Multiplier"/> — the only thing ADR-0002 says is graded.
        /// </summary>
        public int Product
        {
            get { return Multiplicand * Multiplier; }
        }

        /// <summary>
        /// A card shaped for <paramref name="pile"/>, drawn from
        /// <paramref name="rng"/> and from nothing else.
        /// </summary>
        public static Card Draw(Pile pile, Rng rng)
        {
            switch (pile)
            {
                case Pile.Easy:
                    return new Card(
                        rng.NextInt(TwoDigitMinimum, TwoDigitMaximum),
                        rng.NextInt(OneDigitMinimum, OneDigitMaximum));

                case Pile.Medium:
                    return new Card(
                        rng.NextInt(TwoDigitMinimum, TwoDigitMaximum),
                        rng.NextInt(TwoDigitMinimum, TwoDigitMaximum));

                case Pile.Hard:
                    return new Card(
                        rng.NextInt(ThreeDigitMinimum, ThreeDigitMaximum),
                        rng.NextInt(TwoDigitMinimum, TwoDigitMaximum));

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(pile),
                        pile,
                        $"no card shape is defined for {pile}.");
            }
        }
    }
}
