namespace Frogs.Core
{
    /// <summary>
    /// One of the five moments a turn is in, in the fixed order a turn moves
    /// through them — docs/specs/ui/game-board.md#behaviour (`Roll` → the
    /// turn panel → answer result → back on the board with the frog moved and
    /// the turn passed to the next frog in order) and CONTEXT.md's definition
    /// of hand-off ("the board is on screen during a hand-off and not during
    /// the rest of a turn").
    ///
    /// <see cref="RolledAndCardDrawn"/> and <see cref="Answering"/> both
    /// happen inside the one [turn panel](docs/specs/ui/turn-panel.md), its
    /// <see cref="TurnPanelPhase.Rolling"/> and <see cref="TurnPanelPhase.Solving"/>
    /// phases; they used to be two dialogs (#404).
    ///
    /// A <see cref="Game"/> only ever moves one step forward through this
    /// order; it never skips a phase and never goes backwards. Grading an
    /// answer (what happens inside <see cref="Answering"/> and
    /// <see cref="ResultShown"/>) and how a game ends are not this type's
    /// concern — see <see cref="Game"/>.
    /// </summary>
    public enum TurnPhase
    {
        /// <summary>[Game board](docs/specs/ui/game-board.md): `Roll` enabled, nothing rolled yet.</summary>
        WaitingToRoll,

        /// <summary>
        /// The [turn panel](docs/specs/ui/turn-panel.md)'s
        /// <see cref="TurnPanelPhase.Rolling"/> phase: Core has rolled and
        /// drawn, the die tumbles and lands, the drawn pile glows.
        /// </summary>
        RolledAndCardDrawn,

        /// <summary>
        /// The [turn panel](docs/specs/ui/turn-panel.md)'s
        /// <see cref="TurnPanelPhase.Solving"/> phase: the drawn card turned
        /// over, and the working-out grid and its keypad filling in the
        /// answer row, in the same dialog.
        /// </summary>
        Answering,

        /// <summary>
        /// [Answer result](docs/specs/ui/answer-result.md): right or wrong,
        /// the frog's move stated in words before it happens.
        /// </summary>
        ResultShown,

        /// <summary>
        /// Back on the [game board](docs/specs/ui/game-board.md): the frog's
        /// hop animates, then the device passes to the next frog.
        /// </summary>
        HandOff
    }
}
