namespace Frogs.Core
{
    /// <summary>
    /// One of the five panels the <see cref="ScreenRouter"/> can hold at most
    /// one of at a time, layered over whichever <see cref="Screen"/> is
    /// current — issue #213's navigation graph. Dialogs never stack: opening
    /// one while another is open closes the first before the second becomes
    /// current. See docs/specs/ui/shared-components.md#dialog.
    /// </summary>
    public enum Dialog
    {
        /// <summary>
        /// [Turn panel](docs/specs/ui/turn-panel.md): the one dialog a turn's
        /// roll, draw and working-out happen on, in its three
        /// <see cref="TurnPanelPhase"/>s. It replaced roll and card and the
        /// working-out grid, which were two dialogs (#404). Hardware back is
        /// inert here, in every phase.
        /// </summary>
        TurnPanel,

        /// <summary>[Answer result](docs/specs/ui/answer-result.md). Hardware back is inert here.</summary>
        AnswerResult,

        /// <summary>[A player has won](docs/specs/ui/player-won.md). Hardware back is inert here.</summary>
        PlayerWon,

        /// <summary>[Settings dialog](docs/specs/ui/settings-dialog.md), opened from the game board.</summary>
        Settings,

        /// <summary>[End-game confirm](docs/specs/ui/end-game-confirm.md), reached only from settings.</summary>
        EndGameConfirm
    }
}
