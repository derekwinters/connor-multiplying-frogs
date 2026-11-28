using System;
using System.Collections.Generic;
using NUnit.Framework;
using Frogs.Core;

namespace Frogs.Core.Tests
{
    /// <summary>
    /// <see cref="TurnPanel"/> holds which <see cref="TurnPanelPhase"/> the
    /// one turn panel is in — docs/specs/ui/turn-panel.md#how-the-phases-line-up-with-the-turn:
    /// "The panel moves forward one phase at a time and never back, the way
    /// `TurnPhase` does."
    /// </summary>
    public sealed class TurnPanelTests
    {
        const ulong Seed = 404;

        [Test]
        public void ANewPanel_OpensInReady()
        {
            var panel = new TurnPanel();

            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Ready));
        }

        [Test]
        public void Advance_MovesReadyToRollingToSolving_OneStepAtATime()
        {
            var panel = new TurnPanel();

            panel.Advance();
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Rolling));

            panel.Advance();
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Solving));
        }

        [Test]
        public void MoveTo_TheNextPhase_IsAccepted()
        {
            var panel = new TurnPanel();

            panel.MoveTo(TurnPanelPhase.Rolling);
            panel.MoveTo(TurnPanelPhase.Solving);

            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Solving));
        }

        [Test]
        public void MoveTo_SkippingRolling_IsRefused_AndThePanelStaysInReady()
        {
            var panel = new TurnPanel();

            Assert.Throws<InvalidOperationException>(() => panel.MoveTo(TurnPanelPhase.Solving));
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Ready));
        }

        [Test]
        public void Advance_PastSolving_IsRefused_AndThePanelStaysInSolving()
        {
            var panel = new TurnPanel();
            panel.Advance();
            panel.Advance();

            Assert.Throws<InvalidOperationException>(() => panel.Advance());
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Solving));
        }

        [TestCase(TurnPanelPhase.Rolling, TurnPanelPhase.Ready)]
        [TestCase(TurnPanelPhase.Solving, TurnPanelPhase.Rolling)]
        [TestCase(TurnPanelPhase.Solving, TurnPanelPhase.Ready)]
        public void MoveTo_AnEarlierPhase_IsRefused_AndThePanelStaysWhereItIs(
            TurnPanelPhase reached, TurnPanelPhase earlier)
        {
            var panel = PanelIn(reached);

            Assert.Throws<InvalidOperationException>(() => panel.MoveTo(earlier));
            Assert.That(panel.Phase, Is.EqualTo(reached));
        }

        [TestCase(TurnPanelPhase.Ready)]
        [TestCase(TurnPanelPhase.Rolling)]
        [TestCase(TurnPanelPhase.Solving)]
        public void MoveTo_ThePhaseItIsAlreadyIn_IsRefused(TurnPanelPhase phase)
        {
            var panel = PanelIn(phase);

            Assert.Throws<InvalidOperationException>(() => panel.MoveTo(phase));
            Assert.That(panel.Phase, Is.EqualTo(phase));
        }

        // Steps a new panel forward to `phase`, a fixed number of steps, so
        // a panel that fails to move fails the assertion rather than looping.
        static TurnPanel PanelIn(TurnPanelPhase phase)
        {
            var panel = new TurnPanel();
            for (var step = 0; step < (int)phase; step++)
            {
                panel.Advance();
            }

            Assert.That(panel.Phase, Is.EqualTo(phase), "the fixture reached the phase under test");
            return panel;
        }

        // turn-panel.md: a turn used to cross roll and card and then the
        // separate working-out grid. Now Rolling and Solving are phases of
        // one dialog, so the router is asked for exactly one dialog between
        // the board's `Roll` and `Check it`, and the game's own TurnPhase
        // lines up with the panel's phase at each step, per the table in
        // turn-panel.md#how-the-phases-line-up-with-the-turn.
        [Test]
        public void ATurn_ReachesSolving_WithoutASecondDialogBeingOpened()
        {
            var game = new Game(new[] { FrogColour.Green, FrogColour.Blue }, Seed);
            var router = new ScreenRouter();
            router.NavigateToScreen(Screen.GameBoard);

            var observed = new List<Dialog?>();
            router.StateChanged += () => observed.Add(router.CurrentDialog);

            // The board's `Roll` opens the panel in Ready (TP-1).
            router.OpenDialog(Dialog.TurnPanel);
            var panel = new TurnPanel();
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Ready));
            Assert.That(game.Phase, Is.EqualTo(TurnPhase.WaitingToRoll));

            // The panel's own `Roll` rolls in Core and starts the tumble (TP-2).
            game.RollDie();
            panel.Advance();
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Rolling));
            Assert.That(game.Phase, Is.EqualTo(TurnPhase.RolledAndCardDrawn));

            // The card is turned over and the grid comes in (TP-6, TP-7).
            game.BeginAnswering();
            panel.Advance();
            Assert.That(panel.Phase, Is.EqualTo(TurnPanelPhase.Solving));
            Assert.That(game.Phase, Is.EqualTo(TurnPhase.Answering));

            Assert.That(observed, Is.EqualTo(new Dialog?[] { Dialog.TurnPanel }),
                "one dialog opened, and nothing else changed on the router");
            Assert.That(router.CurrentDialog, Is.EqualTo(Dialog.TurnPanel));
        }
    }
}
