using System;
using System.Collections.Generic;
using Frogs.Core;

namespace Frogs.Unity
{
    /// <summary>
    /// The runtime <see cref="ITurnPanelTurn"/>: a live <see cref="Game"/>.
    /// <see cref="Roll"/> is <see cref="Game.RollDie"/>; every property is a
    /// straight read of what the game already decided. There is no
    /// arithmetic in this type and no generator: the face, the card and the
    /// tumble all come out of the game's own seeded one, inside Core.
    /// </summary>
    public sealed class GameTurnPanelTurn : ITurnPanelTurn
    {
        readonly Game _game;

        /// <exception cref="ArgumentNullException"><paramref name="game"/> is null.</exception>
        public GameTurnPanelTurn(Game game)
        {
            _game = game ?? throw new ArgumentNullException(nameof(game));
        }

        /// <inheritdoc />
        public FrogColour Frog
        {
            get { return _game.ActiveFrog; }
        }

        /// <inheritdoc />
        public string FrogName
        {
            get { return _game.NameFor(_game.ActiveFrog); }
        }

        /// <inheritdoc />
        public void Roll(int tumbleFaceCount)
        {
            _game.RollDie(tumbleFaceCount);
        }

        /// <inheritdoc />
        public int Face
        {
            get { return RequireRoll().Face; }
        }

        /// <inheritdoc />
        public Pile Pile
        {
            get { return RequireRoll().Pile; }
        }

        /// <inheritdoc />
        public IReadOnlyList<int> TumbleFaces
        {
            get
            {
                RequireRoll();
                return _game.DrawnTumble;
            }
        }

        /// <summary>
        /// <see cref="Game.BeginAnswering"/>, then the turn the grid answers
        /// through: a <see cref="GameWorkingOutTurn"/> on the card the game
        /// drew. Kept as <see cref="WorkingOutTurn"/>, because the answer
        /// result is drawn from the verdict it holds.
        /// </summary>
        public IWorkingOutTurn BeginAnswering()
        {
            RequireRoll();

            _game.BeginAnswering();
            WorkingOutTurn = new GameWorkingOutTurn(_game);
            return WorkingOutTurn;
        }

        /// <summary>The turn <see cref="BeginAnswering"/> handed back, or null before it has been called.</summary>
        public GameWorkingOutTurn WorkingOutTurn { get; private set; }

        // Asking before the roll is a wiring mistake, and it says so rather
        // than reporting a face of zero that would draw a die with no pips.
        Frogs.Core.Roll RequireRoll()
        {
            var roll = _game.DrawnRoll;

            if (roll == null)
            {
                throw new InvalidOperationException("this turn has not rolled yet; there is nothing to show.");
            }

            return roll;
        }
    }
}
