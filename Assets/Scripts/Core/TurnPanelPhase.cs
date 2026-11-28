namespace Frogs.Core
{
    /// <summary>
    /// One of the three phases of the turn panel, in the fixed order it moves
    /// through them — docs/specs/ui/turn-panel.md: "one panel in three
    /// phases". The panel is one <see cref="Dialog.TurnPanel"/> throughout;
    /// the phase is the panel's own, and the <see cref="ScreenRouter"/> never
    /// sees it.
    ///
    /// <see cref="TurnPanel"/> moves through this order one step at a time
    /// and never back, the way <see cref="Game"/> moves through
    /// <see cref="TurnPhase"/>. Each phase lines up with one
    /// <see cref="TurnPhase"/> — turn-panel.md#how-the-phases-line-up-with-the-turn.
    /// </summary>
    public enum TurnPanelPhase
    {
        /// <summary>
        /// The three piles face down, the die on 1, and `Roll` live. Nothing
        /// has been rolled yet: <see cref="TurnPhase.WaitingToRoll"/>.
        /// </summary>
        Ready,

        /// <summary>
        /// The die tumbling, then resting on the rolled face, and the drawn
        /// pile glowing. Core has already rolled and drawn:
        /// <see cref="TurnPhase.RolledAndCardDrawn"/>.
        /// </summary>
        Rolling,

        /// <summary>
        /// The drawn card turned over across all three piles, then the
        /// working-out grid and keypad: <see cref="TurnPhase.Answering"/>.
        /// </summary>
        Solving
    }
}
