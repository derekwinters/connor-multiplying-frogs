using System;

namespace Frogs.Core
{
    /// <summary>
    /// Which <see cref="TurnPanelPhase"/> the one turn panel is in —
    /// docs/specs/ui/turn-panel.md#how-the-phases-line-up-with-the-turn: "The
    /// panel moves forward one phase at a time and never back, the way
    /// `TurnPhase` does."
    ///
    /// A new panel is in <see cref="TurnPanelPhase.Ready"/>. It goes forward
    /// one phase at a time to <see cref="TurnPanelPhase.Solving"/>, and every
    /// other move is refused: skipping a phase, standing still, going back,
    /// or going past Solving. Once the panel's `Roll` is pressed the card is
    /// drawn and the turn is under way, so nothing on this panel undoes it.
    ///
    /// It draws nothing and opens nothing. The panel is one
    /// <see cref="Dialog.TurnPanel"/> on the <see cref="ScreenRouter"/> in
    /// every phase; this type only says which phase that dialog shows. It
    /// does not roll or draw either: that is <see cref="Game.RollDie"/>.
    /// </summary>
    public sealed class TurnPanel
    {
        /// <summary>The phase the panel is in. Starts at <see cref="TurnPanelPhase.Ready"/>.</summary>
        public TurnPanelPhase Phase { get; private set; } = TurnPanelPhase.Ready;

        /// <summary>Moves to the phase after <see cref="Phase"/>.</summary>
        /// <exception cref="InvalidOperationException">The panel is already in <see cref="TurnPanelPhase.Solving"/>.</exception>
        public void Advance()
        {
            if (Phase == TurnPanelPhase.Solving)
            {
                throw new InvalidOperationException(
                    "the turn panel is in Solving, the last of its phases; there is nothing to advance to.");
            }

            Phase = Phase + 1;
        }

        /// <summary>
        /// Moves to <paramref name="next"/>, which must be the phase straight
        /// after <see cref="Phase"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// <paramref name="next"/> is not the phase straight after <see cref="Phase"/>:
        /// a skip, the same phase, an earlier one, or anything after Solving.
        /// </exception>
        public void MoveTo(TurnPanelPhase next)
        {
            if (Phase == TurnPanelPhase.Solving || next != Phase + 1)
            {
                throw new InvalidOperationException(
                    $"the turn panel moves one phase forward at a time; it is in {Phase} and cannot move to {next}.");
            }

            Phase = next;
        }
    }
}
