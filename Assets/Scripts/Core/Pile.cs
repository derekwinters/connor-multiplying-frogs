namespace Frogs.Core
{
    /// <summary>
    /// Which of the three sources a card is drawn from. A pile is decided by
    /// the roll (see <see cref="Roll"/>) and never chosen by the player.
    ///
    /// Named to match CONTEXT.md's glossary exactly — on the
    /// [turn panel](docs/specs/ui/turn-panel.md) each pile card's log is
    /// carved `Easy`, `Medium` or `Hard`, beside the two die faces that reach
    /// it (docs/specs/ui/shared-components.md#pile-card) — and deliberately
    /// not "Tier" or "Difficulty",
    /// which CONTEXT.md's avoid-list rules out even though ADR-0002's prose
    /// calls the piles "difficulty tiers".
    /// docs/specs/rules.md — "the roll's mapping to piles is fixed".
    /// </summary>
    public enum Pile
    {
        /// <summary>2-digit × 1-digit. Reached by a roll of 1 or 2.</summary>
        Easy,

        /// <summary>2-digit × 2-digit. Reached by a roll of 3 or 4.</summary>
        Medium,

        /// <summary>3-digit × 2-digit. Reached by a roll of 5 or 6.</summary>
        Hard
    }
}
