using System.Collections.Generic;
using Frogs.Core;

namespace Frogs.Unity
{
    /// <summary>
    /// What the [turn panel](docs/specs/ui/turn-panel.md) needs from a turn:
    /// whose turn it is, a way to ask Core to roll, and — only once Core has
    /// rolled — what it rolled and the faces the die shows on the way there,
    /// and then a way to begin answering, which hands back the turn the
    /// working-out grid works on.
    ///
    /// **The panel's `Roll` asks; Core decides.** <see cref="Roll"/> is the
    /// one call that changes anything, and it changes it in Core
    /// (<see cref="Game.RollDie"/>). Everything else is a read of what Core
    /// already decided. The panel reads <see cref="Face"/>,
    /// <see cref="Pile"/> and <see cref="TumbleFaces"/> only after
    /// <see cref="Roll"/> has returned, which is the invariant "the roll
    /// happens in Core before anything of it is drawn on screen" as a
    /// calling order.
    ///
    /// The pile is reported, not derived: "the roll selects the pile" is a
    /// rule Core owns, and a second copy of it in a view is a copy that can
    /// drift.
    ///
    /// It is an interface so a test can hand the panel a fixed roll and a
    /// fixed tumble with no generator anywhere in it.
    /// </summary>
    public interface ITurnPanelTurn
    {
        /// <summary>The frog taking this turn — the chip in the header.</summary>
        FrogColour Frog { get; }

        /// <summary>What this frog's player is called. The chip draws it and only it.</summary>
        string FrogName { get; }

        /// <summary>
        /// Rolls the die and draws the card in Core, with a tumble of
        /// <paramref name="tumbleFaceCount"/> faces — the panel's
        /// <c>DieTumbleFaceCount</c>, passed in so Core reads no layout
        /// constant.
        /// </summary>
        void Roll(int tumbleFaceCount);

        /// <summary>The face that was rolled. Only after <see cref="Roll"/>.</summary>
        int Face { get; }

        /// <summary>The pile that face sent the turn to, as Core reported it. Only after <see cref="Roll"/>.</summary>
        Pile Pile { get; }

        /// <summary>The faces the die shows, in order, the last being <see cref="Face"/>. Only after <see cref="Roll"/>.</summary>
        IReadOnlyList<int> TumbleFaces { get; }

        /// <summary>
        /// Moves the turn on to answering in Core, as the panel moves to
        /// Solving, and returns the turn the grid works and submits through.
        /// Its <see cref="IWorkingOutTurn.Card"/> is the card drawn by
        /// <see cref="Roll"/>, which the panel turns over. Only after
        /// <see cref="Roll"/>, and once per turn.
        /// </summary>
        IWorkingOutTurn BeginAnswering();
    }
}
