using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Frogs.Core;
using Frogs.Unity.Views;
// UnityEngine.UI also declares a Button type — the same collision
// ButtonTests.cs and GameBoardScreenViewTests.cs work around — so the shared
// components are pulled in by explicit alias, and a bare `Button` in this file
// always means the shared component's.
using Button = Frogs.Unity.UI.Button;
using DialogPanel = Frogs.Unity.UI.DialogPanel;
using CardFlipEffect = Frogs.Unity.UI.CardFlipEffect;
using PileCard = Frogs.Unity.UI.PileCard;
using PlayerChipState = Frogs.Unity.UI.PlayerChipState;

namespace Frogs.Unity.EditModeTests
{
    /// <summary>
    /// The turn panel — Ready and Rolling (#405) and Solving (#406), built to
    /// docs/specs/ui/turn-panel.md and its mockups
    /// (<c>turn-panel-ready-piles-beside.html</c>, <c>turn-panel-rolling.html</c>,
    /// <c>turn-panel-solving.html</c>). Written before the code they test and
    /// pushed unexecuted: there is no editor here, so CI is where these go red
    /// and then green (docs/engineering/testing.md).
    ///
    /// **There is no randomness in this file.** The roll, the card and the
    /// tumble all happen in Core; every test drives the view from a
    /// <see cref="StubTurn"/> that reports a fixed face and a fixed tumble,
    /// and refuses to report either until it has been asked to roll — which
    /// is how "the roll happens in Core before anything is drawn" is tested
    /// rather than trusted.
    /// </summary>
    public sealed class TurnPanelViewTests
    {
        // The mockup's rolling picture lands on a six — the hard pile.
        const int RolledFace = 6;

        // A short tumble that obeys TP-3's neighbour rule (never the same
        // face twice, never its opposite) and ends on RolledFace.
        static readonly int[] Tumble = { 1, 3, 2, 4, 5, 3, 2, RolledFace };

        // --- Ready ------------------------------------------------------------

        [Test]
        public void ThePanel_OpensInReady_WithThreeFaceDownCards_AndRollEnabled()
        {
            var turn = new StubTurn();
            var view = CreateView(turn);

            try
            {
                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Ready));
                Assert.That(view.Dialog.IsOpen, Is.True);

                Assert.That(view.PileCards.Count, Is.EqualTo(3));
                Assert.That(view.PileCards.All(card => card.IsFaceDown), Is.True, "nothing is turned over in Ready");
                Assert.That(
                    view.PileCards.Select(card => card.Pile),
                    Is.EqualTo(new[] { Pile.Easy, Pile.Medium, Pile.Hard }),
                    "Easy at the top, Medium, then Hard");

                Assert.That(view.RollButton.IsDisabled, Is.False);
                Assert.That(view.RollButton.IsHidden, Is.False);
                Assert.That(view.RollFade.alpha, Is.EqualTo(1f));

                Assert.That(view.DieFace, Is.EqualTo(1), "the die rests on 1 in Ready (turn-panel.md § The die)");
                Assert.That(view.VisiblePips.Count, Is.EqualTo(1));

                Assert.That(view.PromptText.text, Is.EqualTo("Roll the die"));
                Assert.That(view.WhoseChip.State, Is.EqualTo(PlayerChipState.Active));
                Assert.That(view.WhoseChip.Name, Is.EqualTo(PlayerName.DefaultFor(FrogColour.Green)));

                Assert.That(view.SkipHintFade.alpha, Is.EqualTo(0f), "the hint only shows while the animation runs");
                Assert.That(view.GlowFade.alpha, Is.EqualTo(0f));

                Assert.That(turn.RollCount, Is.Zero, "opening the panel rolls nothing (TP-1)");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void EachCard_CarriesItsPilesTwoDieFacesOnLilyPads_AndItsNameOnTheLog()
        {
            var view = CreateView(new StubTurn());

            try
            {
                var expected = new[]
                {
                    new { Pile = Pile.Easy, Left = 1, Right = 2, Name = "Easy" },
                    new { Pile = Pile.Medium, Left = 3, Right = 4, Name = "Medium" },
                    new { Pile = Pile.Hard, Left = 5, Right = 6, Name = "Hard" }
                };

                for (var index = 0; index < expected.Length; index++)
                {
                    var card = view.PileCards[index];
                    var want = expected[index];

                    Assert.That(card.Pile, Is.EqualTo(want.Pile));
                    Assert.That(card.LeftFace, Is.EqualTo(want.Left), $"{want.Pile}: the lower face on the left pad");
                    Assert.That(card.RightFace, Is.EqualTo(want.Right), $"{want.Pile}: the higher face on the right pad");
                    Assert.That(card.LeftPips.Count(pip => pip.gameObject.activeSelf), Is.EqualTo(want.Left), "drawn as pips");
                    Assert.That(card.RightPips.Count(pip => pip.gameObject.activeSelf), Is.EqualTo(want.Right), "drawn as pips");

                    // Each die picture sits on its own pad (PC-3).
                    Assert.That(Centre(card.LeftDieRect), Is.EqualTo(Centre(card.LeftPadSlot)).Using(Vector2Comparer));
                    Assert.That(Centre(card.RightDieRect), Is.EqualTo(Centre(card.RightPadSlot)).Using(Vector2Comparer));

                    Assert.That(card.NameText.text, Is.EqualTo(want.Name));
                    Assert.That(card.NameText.rectTransform.IsChildOf(card.LogRect), Is.True, "the name is carved on the log");

                    // Never a numeral on a die picture.
                    Assert.That(card.LeftDieRect.GetComponentsInChildren<Text>(true), Is.Empty);
                    Assert.That(card.RightDieRect.GetComponentsInChildren<Text>(true), Is.Empty);
                }
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void EachCard_ShowsExactlyTheTwoDieFacesCoreSendsToItsPile()
        {
            var view = CreateView(new StubTurn());

            try
            {
                for (var face = Roll.MinimumFace; face <= Roll.MaximumFace; face++)
                {
                    var pile = Roll.PileForFace(face);
                    var card = view.PileCards.Single(c => c.Pile == pile);

                    Assert.That(new[] { card.LeftFace, card.RightFace }, Does.Contain(face),
                        $"a {face} goes to the {pile} pile, so its card shows a {face}");
                }

                var shown = view.PileCards.SelectMany(card => new[] { card.LeftFace, card.RightFace }).ToArray();
                Assert.That(shown, Is.EquivalentTo(new[] { 1, 2, 3, 4, 5, 6 }), "each face is on exactly one card");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheCards_PadTurns_AreTheFixedOnesForEachPile_NotRandom()
        {
            // shared-components.md § The back: Easy 15° anticlockwise, Medium
            // 20° clockwise, Hard 30° anticlockwise. Unity's Z is
            // anticlockwise-positive, so +15, −20, +30 — and the left pad is
            // the same turn plus 180°, so the two notches face apart.
            Assert.That(PileCard.PadTurnFor(Pile.Easy), Is.EqualTo(15f));
            Assert.That(PileCard.PadTurnFor(Pile.Medium), Is.EqualTo(-20f));
            Assert.That(PileCard.PadTurnFor(Pile.Hard), Is.EqualTo(30f));

            var view = CreateView(new StubTurn());

            try
            {
                foreach (var card in view.PileCards)
                {
                    var turn = PileCard.PadTurnFor(card.Pile);

                    Assert.That(Mathf.DeltaAngle(card.RightPad.rectTransform.localEulerAngles.z, turn), Is.EqualTo(0f).Within(0.01f),
                        $"{card.Pile}: the right pad is render B turned by PileCardPadTurn");
                    Assert.That(Mathf.DeltaAngle(card.LeftPad.rectTransform.localEulerAngles.z, turn + 180f), Is.EqualTo(0f).Within(0.01f),
                        $"{card.Pile}: the left pad is render A turned 180° plus PileCardPadTurn");
                    Assert.That(card.LeftPad.texture, Is.Not.Null, "render A loaded");
                    Assert.That(card.RightPad.texture, Is.Not.Null, "render B loaded");
                    Assert.That(card.LeftPad.texture, Is.Not.SameAs(card.RightPad.texture), "A and B are the two notch widths");
                    Assert.That(card.Water.texture, Is.Not.Null, "the pond-water tile loaded");
                }
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void NoPile_IsDrawnAsWorthMoreThanAnother()
        {
            var view = CreateView(new StubTurn());

            try
            {
                var sizes = view.PileCards.Select(card => card.RectTransform.rect.size).Distinct().Count();
                var nameSizes = view.PileCards.Select(card => card.NameText.fontSize).Distinct().Count();
                var nameColours = view.PileCards.Select(card => card.NameText.color).Distinct().Count();

                Assert.That(sizes, Is.EqualTo(1), "the three piles are drawn the same size");
                Assert.That(nameSizes, Is.EqualTo(1));
                Assert.That(nameColours, Is.EqualTo(1));
            }
            finally
            {
                Destroy(view);
            }

            var forbidden = new[] { "Point", "Bonus", "Score", "Reward", "Difficulty", "Tier", "Star" };

            foreach (var type in new[] { typeof(TurnPanelView), typeof(PileCard) })
            {
                foreach (var member in DeclaredMembers(type))
                {
                    foreach (var word in forbidden)
                    {
                        Assert.That(
                            member.IndexOf(word, StringComparison.OrdinalIgnoreCase),
                            Is.LessThan(0),
                            $"{type.Name}.{member} looks like {word}: every pile is worth the same one lily pad");
                    }
                }
            }
        }

        [Test]
        public void TappingAnywhereInReady_DoesNothing()
        {
            var turn = new StubTurn();
            var view = CreateView(turn);

            try
            {
                TapCatcher(view.PanelSkipCatcher);
                TapCatcher(view.ScrimSkipCatcher);

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Ready), "only Roll rolls");
                Assert.That(turn.RollCount, Is.Zero);
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Ready → Rolling --------------------------------------------------

        [Test]
        public void PressingRoll_RollsInCoreFirst_ThenMovesThePanelToRolling()
        {
            var turn = new StubTurn();
            var view = CreateView(turn);

            try
            {
                Tap(view.RollButton);

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Rolling));
                Assert.That(turn.RollCount, Is.EqualTo(1), "TP-2: the panel's Roll rolls the die in Core");
                Assert.That(turn.FaceCountAskedFor, Is.EqualTo(TurnPanelView.DieTumbleFaceCount),
                    "Core is asked for DieTumbleFaceCount faces");

                Assert.That(view.RollButton.IsDisabled, Is.True, "it cannot be pressed again");
                Tap(view.RollButton);
                Assert.That(turn.RollCount, Is.EqualTo(1), "a second press rolls nothing");

                Assert.That(view.PromptText.text, Is.EqualTo("Roll the die"), "the words do not change until Solving");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheClickThatPressedRoll_DoesNotAlsoSkipTheTumble()
        {
            // The shared Button handles press and release, not click, so the
            // click from the same press bubbles up to the panel behind it.
            // That click began on Roll, not on the panel, so it is not a tap
            // anywhere and must not skip the tumble the press just started.
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.PanelSkipCatcher.OnPointerClick(new PointerEventData(null));

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Rolling));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void Roll_FadesOutOverItsDuration_AndTheHintFadesIn()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);

                view.Advance(TurnPanelView.TurnPanelRollFadeDuration / 2f);
                Assert.That(view.RollFade.alpha, Is.EqualTo(0.5f).Within(0.01f), "halfway through TurnPanelRollFadeDuration");
                Assert.That(view.SkipHintFade.alpha, Is.EqualTo(0.5f).Within(0.01f), "halfway through TurnPanelSkipHintFade");

                view.Advance(TurnPanelView.TurnPanelRollFadeDuration / 2f);
                Assert.That(view.RollFade.alpha, Is.EqualTo(0f).Within(0.001f));
                Assert.That(view.RollFade.blocksRaycasts, Is.False, "a faded Roll is not a target for a tap");
                Assert.That(view.SkipHintFade.alpha, Is.EqualTo(1f).Within(0.001f));
                Assert.That(view.SkipHintText.text, Is.EqualTo("Tap anywhere to skip"));
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Rolling ----------------------------------------------------------

        [Test]
        public void TheFacesPlayed_AreExactlyTheSequenceCoreReturned_InOrder()
        {
            var turn = new StubTurn();
            var view = CreateView(turn);

            try
            {
                Tap(view.RollButton);

                var played = new List<int> { view.DieFace };

                for (var step = 1; step < Tumble.Length; step++)
                {
                    view.Advance(TurnPanelView.DieTumbleStepDuration);
                    played.Add(view.DieFace);
                }

                Assert.That(played, Is.EqualTo(Tumble), "one face per DieTumbleStepDuration, in Core's order");
                Assert.That(view.VisiblePips.Count, Is.EqualTo(RolledFace));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheDie_JigglesAlternately_AndLandsUnturnedOnTheRolledFace()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);

                // TP-4: clockwise on the first face (Unity's negative Z), the
                // same anticlockwise on the second, and so on.
                for (var step = 0; step < Tumble.Length - 1; step++)
                {
                    var expected = (step % 2 == 0 ? -1f : 1f) * TurnPanelView.DieTumbleJiggle;

                    Assert.That(Mathf.DeltaAngle(0f, view.DieRect.localEulerAngles.z), Is.EqualTo(expected).Within(0.01f),
                        $"face {step + 1}");

                    view.Advance(TurnPanelView.DieTumbleStepDuration);
                }

                Assert.That(view.DieFace, Is.EqualTo(RolledFace), "the die settles on the rolled face");
                Assert.That(Mathf.DeltaAngle(0f, view.DieRect.localEulerAngles.z), Is.EqualTo(0f).Within(0.01f), "0° on the last face");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void WhenTheDieSettles_ThePileItSendsYouToGlows_AndNoOther()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(TumbleDuration());

                Assert.That(view.GlowFade.alpha, Is.EqualTo(0f).Within(0.001f), "the glow starts as the last face lands");

                view.Advance(TurnPanelView.PileGlowFade);

                Assert.That(view.GlowFade.alpha, Is.EqualTo(1f).Within(0.001f), "TP-5: faded in over PileGlowFade");

                var hard = view.PileCards.Single(card => card.Pile == Pile.Hard);
                Assert.That(Centre(view.GlowRect), Is.EqualTo(Centre(hard.RectTransform)).Using(Vector2Comparer),
                    "round the drawn pile's card: a six is Hard");

                var ringOut = TurnPanelView.PileGlowGap + TurnPanelView.PileGlowWidth;
                Assert.That(view.GlowRect.rect.size, Is.EqualTo(new Vector2(
                    PileCard.PileCardLongSide + (2f * ringOut),
                    PileCard.PileCardShortSide + (2f * ringOut))).Using(Vector2Comparer));

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Rolling), "the die rests for DieSettleHold first");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheGlow_IsALimeRing_WithTheGapAndTheCardShowingThroughIt()
        {
            var view = CreateView(new StubTurn());

            try
            {
                var glow = view.GlowRect.GetComponent<Image>();
                Assert.That(glow.color, Is.EqualTo((Color)new Color32(0x87, 0xBD, 0x01, 0xFF)), "`Lime`");
                Assert.That(glow.type, Is.EqualTo(Image.Type.Sliced), "the ring keeps its width at any size");

                var texture = glow.sprite.texture;
                var middle = texture.width / 2;

                Assert.That(texture.GetPixel(middle, middle).a, Is.EqualTo(0f).Within(0.01f), "hollow: the 4 px gap is not painted");
                Assert.That(texture.GetPixel(1, middle).a, Is.EqualTo(1f).Within(0.01f), "the ring itself is solid");
                Assert.That(
                    texture.GetPixel((int)TurnPanelView.PileGlowWidth + 1, middle).a,
                    Is.EqualTo(0f).Within(0.01f),
                    "and only PileGlowWidth wide");
                Assert.That(glow.sprite.border.x, Is.EqualTo(TurnPanelView.PileGlowRadius), "its outer corner is PileGlowRadius");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void AfterTheDieHasRestedForDieSettleHold_ThePanelMovesToSolving_Once()
        {
            var view = CreateView(new StubTurn());
            var reached = 0;
            view.SolvingReached += () => reached++;

            try
            {
                Tap(view.RollButton);
                view.Advance(TumbleDuration());
                view.Advance(TurnPanelView.DieSettleHold - 0.01f);

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Rolling));
                Assert.That(reached, Is.Zero);

                view.Advance(0.02f);

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Solving));
                Assert.That(reached, Is.EqualTo(1));

                view.Advance(1f);
                Assert.That(reached, Is.EqualTo(1), "Solving is reached once");
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Skip -------------------------------------------------------------

        [Test]
        public void TappingDuringTheTumble_JumpsToTheSettledState_StillOnTheRolledFace()
        {
            foreach (var tapTheScrim in new[] { true, false })
            {
                var view = CreateView(new StubTurn());
                var reached = 0;
                view.SolvingReached += () => reached++;

                try
                {
                    Tap(view.RollButton);
                    view.Advance(TurnPanelView.DieTumbleStepDuration * 3f);
                    Assert.That(view.DieFace, Is.Not.EqualTo(RolledFace), "the fixture: still mid-tumble");

                    TapCatcher(tapTheScrim ? view.ScrimSkipCatcher : view.PanelSkipCatcher);

                    Assert.That(view.DieFace, Is.EqualTo(RolledFace), "skipping lands on the rolled face, not another");
                    Assert.That(Mathf.DeltaAngle(0f, view.DieRect.localEulerAngles.z), Is.EqualTo(0f).Within(0.01f));
                    Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Solving), "TP-8: straight to the settled Solving state");
                    Assert.That(view.SkipHintFade.alpha, Is.EqualTo(0f), "the hint is gone");
                    Assert.That(view.GlowFade.alpha, Is.EqualTo(0f), "the glow is off");
                    Assert.That(view.IsSettled, Is.True);
                    Assert.That(view.DieFade.alpha, Is.EqualTo(0f), "the die is gone");
                    Assert.That(view.DrawnCard.IsFaceDown, Is.False, "the drawn card is turned over in its final place");
                    Assert.That(view.WorkingOutGridFade.alpha, Is.EqualTo(1f), "the grid and keypad are in");
                    Assert.That(view.PromptText.text, Is.EqualTo("Work it out"));
                    Assert.That(reached, Is.EqualTo(1));

                    // A second tap does nothing more.
                    TapCatcher(view.PanelSkipCatcher);
                    Assert.That(reached, Is.EqualTo(1));
                }
                finally
                {
                    Destroy(view);
                }
            }
        }

        // --- Back -------------------------------------------------------------

        [Test]
        public void HardwareBack_DoesNothing_InReadyRollingOrSolving()
        {
            var router = new ScreenRouter();
            router.NavigateToScreen(Frogs.Core.Screen.GameBoard);
            router.OpenDialog(Frogs.Core.Dialog.TurnPanel);

            var turn = new StubTurn();
            var view = CreateView(turn);

            try
            {
                router.HandleBack();
                Assert.That(router.CurrentDialog, Is.EqualTo(Frogs.Core.Dialog.TurnPanel), "TP-9: back is inert in Ready");
                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Ready));

                Tap(view.RollButton);
                router.HandleBack();
                Assert.That(router.CurrentDialog, Is.EqualTo(Frogs.Core.Dialog.TurnPanel), "and in Rolling");
                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Rolling));

                view.Advance(LongEnough);
                TypeDigit(view.WorkingOutGrid, 7);
                var answer = view.WorkingOutGrid.AnswerText;

                router.HandleBack();
                Assert.That(router.CurrentDialog, Is.EqualTo(Frogs.Core.Dialog.TurnPanel), "and in Solving");
                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Solving));
                Assert.That(view.WorkingOutGrid.AnswerText, Is.EqualTo(answer), "nothing in the grid changes");
                Assert.That(turn.Answering.Submitted, Is.Empty, "back is not a `Check it` in disguise");
                Assert.That(view.DrawnCard.IsFaceDown, Is.False, "and the card is still turned over");

                // Nominating a least-destructive button is what would turn a
                // back press into a press of it.
                Assert.That(view.Dialog.LeastDestructiveButton, Is.Null);
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Readout, not source ----------------------------------------------

        [Test]
        public void TheView_PicksNoFaceOfItsOwn_AndRunsNoCoroutine()
        {
            var forbidden = new[] { "Random", "Rng", "Seed", "Shuffle" };

            foreach (var type in new[] { typeof(TurnPanelView), typeof(PileCard), typeof(GameTurnPanelTurn) })
            {
                foreach (var member in DeclaredMembers(type))
                {
                    foreach (var word in forbidden)
                    {
                        Assert.That(
                            member.IndexOf(word, StringComparison.OrdinalIgnoreCase),
                            Is.LessThan(0),
                            $"{type.Name}.{member} looks like {word}: the tumble is a readout of Core's roll");
                    }
                }

                var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
                Assert.That(fields.Where(field => field.FieldType == typeof(System.Random) || field.FieldType == typeof(Rng)), Is.Empty,
                    $"{type.Name} holds no generator");

                var coroutines = type
                    .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(method => typeof(IEnumerator).IsAssignableFrom(method.ReturnType))
                    .ToArray();

                Assert.That(coroutines, Is.Empty, $"{type.Name} starts no coroutine: the sequence is advanced, not scheduled");
            }
        }

        [Test]
        public void GameTurn_RollsInCore_AndReportsWhatCoreDrew()
        {
            var game = new Game(new[] { FrogColour.Orange, FrogColour.Pink }, 20260810UL);
            var turn = new GameTurnPanelTurn(game);

            Assert.That(turn.Frog, Is.EqualTo(FrogColour.Orange));
            Assert.That(turn.FrogName, Is.EqualTo(game.NameFor(FrogColour.Orange)));
            Assert.That(game.Phase, Is.EqualTo(TurnPhase.WaitingToRoll), "making the turn rolls nothing");

            turn.Roll(7);

            Assert.That(game.Phase, Is.EqualTo(TurnPhase.RolledAndCardDrawn));
            Assert.That(turn.Face, Is.EqualTo(game.DrawnRoll.Face));
            Assert.That(turn.Pile, Is.EqualTo(game.DrawnRoll.Pile), "the pile Core reported");
            Assert.That(turn.TumbleFaces, Is.EqualTo(game.DrawnTumble));
            Assert.That(turn.TumbleFaces.Count, Is.EqualTo(7), "the count the panel asked for");
            Assert.That(turn.TumbleFaces.Last(), Is.EqualTo(turn.Face));
        }

        // --- Geometry ---------------------------------------------------------

        [Test]
        public void ThePanel_AndItsRegions_SitWhereTheSpecsArithmeticPutsThem()
        {
            var view = CreateView(new StubTurn());

            try
            {
                var panel = view.Dialog.PanelRect;
                Assert.That(panel.rect.size, Is.EqualTo(new Vector2(TurnPanelView.TurnPanelWidth, TurnPanelView.TurnPanelHeight)).Using(Vector2Comparer));

                // piles: 360 × 648 at (56, 216); the cards 24 apart.
                AssertAt(panel, view.PilesRect, 56f, 216f, 360f, 648f, "piles");
                AssertAt(panel, view.PileCards[0].RectTransform, 56f, 216f, 360f, 200f, "Easy");
                AssertAt(panel, view.PileCards[1].RectTransform, 56f, 440f, 360f, 200f, "Medium");
                AssertAt(panel, view.PileCards[2].RectTransform, 56f, 664f, 360f, 200f, "Hard");

                // stage: 648 = 80 + 260 (die) + 100 + 128 (Roll) + 80.
                AssertAt(panel, view.DieRect, 962f, 296f, 260f, 260f, "die");
                AssertAt(panel, view.RollButton.RectTransform, 882f, 656f, 420f, 128f, "Roll");

                // hint: right edge on the content's, bottom 32 above the panel's.
                Assert.That(RightEdge(panel) - RightEdge(view.SkipHintText.rectTransform), Is.EqualTo(DialogPanel.DialogPadding).Within(0.01f));
                Assert.That(BottomEdge(view.SkipHintText.rectTransform) - BottomEdge(panel), Is.EqualTo(TurnPanelView.TurnPanelSkipHintBottom).Within(0.01f));
                Assert.That(view.SkipHintText.fontSize, Is.EqualTo((int)TurnPanelView.TurnPanelSkipHintSize));

                // header: the working-out grid's band, unchanged.
                Assert.That(TopEdge(panel) - TopEdge(view.WhoseChip.RectTransform), Is.EqualTo(WorkingOutGridView.GridHeaderTop).Within(0.01f));
                Assert.That(LeftEdge(view.WhoseChip.RectTransform) - LeftEdge(panel), Is.EqualTo(DialogPanel.DialogPadding).Within(0.01f));
                Assert.That(view.PromptText.fontSize, Is.EqualTo((int)WorkingOutGridView.GridPromptSize));

                Assert.That(view.RollButton.Label.fontSize, Is.EqualTo((int)TurnPanelView.TurnPanelRollLabelSize));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheDie_IsDrawnToItsTable()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Assert.That(
                    view.DieFaceImage.rectTransform.rect.size,
                    Is.EqualTo(Vector2.one * (TurnPanelView.DieFaceSize - (2f * TurnPanelView.DieBorderWidth))).Using(Vector2Comparer),
                    "DieBorderWidth of outline all round");

                foreach (var pip in view.Pips)
                {
                    Assert.That(pip.rectTransform.rect.size, Is.EqualTo(Vector2.one * TurnPanelView.DiePipDiameter).Using(Vector2Comparer));
                }

                // 260 − 2 × 7 − 2 × 36 = 174: three cells of 58.
                const float cell = 58f;
                Assert.That(view.VisiblePips.Single().rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero).Using(Vector2Comparer), "a 1 is the centre pip");
                Assert.That(
                    view.Pips.Select(pip => pip.rectTransform.anchoredPosition).Max(position => position.x),
                    Is.EqualTo(cell).Within(0.01f));

                Assert.That(view.DieRect.GetComponentsInChildren<Text>(true), Is.Empty, "pips, never a numeral");
                Assert.That(view.DieShadow.rectTransform.anchoredPosition.y, Is.EqualTo(-TurnPanelView.ShadowDie).Within(0.01f));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheCardBack_IsLaidOutToThePileCardsTable()
        {
            var view = CreateView(new StubTurn());

            try
            {
                foreach (var card in view.PileCards)
                {
                    var outer = card.RectTransform;
                    Assert.That(outer.rect.size, Is.EqualTo(new Vector2(PileCard.PileCardLongSide, PileCard.PileCardShortSide)).Using(Vector2Comparer));

                    // Pads: 114 square, 48 from the left, 36 apart, 2 from the top.
                    AssertAt(outer, card.LeftPadSlot, 48f, 2f, 114f, 114f, $"{card.Pile} left pad");
                    AssertAt(outer, card.RightPadSlot, 198f, 2f, 114f, 114f, $"{card.Pile} right pad");

                    // Die pictures: 56 square, centred on their pads, 94 apart.
                    AssertAt(outer, card.LeftDieRect, 77f, 31f, 56f, 56f, $"{card.Pile} left die");
                    AssertAt(outer, card.RightDieRect, 227f, 31f, 56f, 56f, $"{card.Pile} right die");
                    Assert.That(LeftEdge(card.RightDieRect) - RightEdge(card.LeftDieRect), Is.EqualTo(PileCard.PileCardDieFaceGap).Within(0.01f));

                    // Log: 228 × 52, 16 from the bottom, starting 64 in so the
                    // log and its 4 px-proud end are centred together.
                    AssertAt(outer, card.LogRect, 64f, 132f, 228f, 52f, $"{card.Pile} log");
                    Assert.That(card.LogEndRect.rect.size, Is.EqualTo(new Vector2(PileCard.PileCardLogEndWidth, PileCard.PileCardLogHeight)).Using(Vector2Comparer));
                    Assert.That(RightEdge(card.LogEndRect) - LeftEdge(outer), Is.EqualTo(296f).Within(0.01f));

                    Assert.That(card.NameText.fontSize, Is.EqualTo((int)PileCard.PileCardNameSize));

                    // Pips: 10 across, outer centres 16 from the picture's edge, 12 apart.
                    foreach (var pip in card.LeftPips.Concat(card.RightPips))
                    {
                        Assert.That(pip.rectTransform.rect.size, Is.EqualTo(Vector2.one * PileCard.PileCardDiePipDiameter).Using(Vector2Comparer));
                    }

                    var xs = card.RightPips.Select(pip => Centre(pip.rectTransform).x - LeftEdge(card.RightDieRect)).Distinct(FloatComparer).OrderBy(x => x).ToArray();
                    Assert.That(xs, Is.EqualTo(new[] { 16f, 28f, 40f }).Within(0.01f), "the full lattice, 12 apart");
                }
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Constants --------------------------------------------------------

        [Test]
        public void EveryConstantUsed_MatchesTheTurnPanelTable_ByNameAndValue()
        {
            // docs/specs/ui/turn-panel.md#named-constants — every row the
            // panel owns. The pile card's and the grid's rows are theirs.
            var expected = new Dictionary<string, float>
            {
                { "TurnPanelWidth", 1824f },
                { "TurnPanelHeight", 1104f },
                { "TurnPanelPileTop", 216f },
                { "DieFaceSize", 260f },
                { "DieCornerRadius", 52f },
                { "DieBorderWidth", 7f },
                { "DiePipInset", 36f },
                { "DiePipDiameter", 46f },
                { "ShadowDie", 12f },
                { "TurnPanelDieRollGap", 100f },
                { "TurnPanelRollButtonWidth", 420f },
                { "TurnPanelRollButtonHeight", 128f },
                { "TurnPanelRollLabelSize", 60f },
                { "TurnPanelRollFadeDuration", 0.2f },
                { "PileGlowWidth", 10f },
                { "PileGlowGap", 4f },
                { "PileGlowRadius", 36f },
                { "PileGlowFade", 0.15f },
                { "PileGlowOffDelay", 0.245f },
                { "TurnPanelSkipHintSize", 28f },
                { "TurnPanelSkipHintBottom", 32f },
                { "TurnPanelSkipHintFade", 0.2f },
                { "DieTumbleFaceCount", 30f },
                { "DieTumbleStepDuration", 0.04f },
                { "DieTumbleJiggle", 8f },
                { "DieSettleHold", 0.35f },
                { "PhaseRevealDuration", 0.25f }
            };

            AssertConstantsAre(typeof(TurnPanelView), expected);

            // "PileGlowOffDelay: 0.245 s, 35 % of PileCardRevealDuration".
            Assert.That(TurnPanelView.PileGlowOffDelay, Is.EqualTo(0.35f * PileCard.PileCardRevealDuration).Within(0.0001f));

            // The relationships the table states rather than restates.
            Assert.That(TurnPanelView.TurnPanelWidth, Is.EqualTo(DialogPanel.DialogMaxWidth));
            Assert.That(TurnPanelView.TurnPanelHeight, Is.EqualTo(DialogPanel.DialogMaxHeight));
            Assert.That(TurnPanelView.TurnPanelPileTop, Is.EqualTo(WorkingOutGridView.KeypadTop));
            Assert.That(TurnPanelView.TurnPanelRollButtonHeight, Is.EqualTo(WorkingOutGridView.CheckButtonHeight));
            Assert.That(TurnPanelView.DieTumbleFaceCount, Is.EqualTo(DieTumble.DefaultFaceCount));

            // The stage's sums come out exactly (turn-panel.md § The horizontal arithmetic).
            const float content = TurnPanelView.TurnPanelWidth - (2f * DialogPanel.DialogPadding);
            Assert.That(content, Is.EqualTo(1712f));
            Assert.That(
                (3f * PileCard.PileCardShortSide) + (2f * PileCard.PileCardGap),
                Is.EqualTo(648f),
                "the pile column");

            // Shared constants are referenced, never redeclared.
            foreach (var name in new[] { "DialogPadding", "DialogRadius", "GridPromptSize", "GridHeaderTop", "GridHeaderGap", "PileCardGap" })
            {
                Assert.That(
                    typeof(TurnPanelView).GetField(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly),
                    Is.Null,
                    $"TurnPanelView must reference {name}, not redeclare it");
            }
        }

        [Test]
        public void EveryConstantUsed_MatchesThePileCardTable_ByNameAndValue()
        {
            // docs/specs/ui/shared-components.md § Pile card — the card, its
            // back, its front and its motion.
            var expected = new Dictionary<string, float>
            {
                { "ShadowPileCardLifted", 22f },
                { "PileCardRevealScale", 1.8f },
                { "RevealedCardProblemSize", 60f },
                { "RevealedCardProblemLinePitch", 64f },
                { "RevealedCardProblemTop", 80f },
                { "RevealedCardProblemRight", 50f },
                { "RevealedCardRuleThickness", 5f },
                { "RevealedCardRuleGap", 5f },
                { "RevealedCardLogWidth", 134f },
                { "RevealedCardLogHeight", 35f },
                { "RevealedCardLogBottom", 20f },
                { "RevealedCardNameSize", 20f },
                { "PileCardLiftScale", 1.3f },
                { "PileCardLiftDuration", 0.3f },
                { "PileCardLiftHold", 0.15f },
                { "PileCardRevealDuration", 0.7f },
                { "PileCardRevealFlip", 180f },
                { "PileCardRevealTurn", 90f },
                { "PileCardFlipPerspective", 2400f },
                { "PileCardShortSide", 200f },
                { "PileCardLongSide", 360f },
                { "PileCardGap", 24f },
                { "PileCardRadius", 26f },
                { "PileCardBorderWidth", 6f },
                { "ShadowPileCard", 10f },
                { "PileCardWaterTileSize", 256f },
                { "PileCardPadSize", 114f },
                { "PileCardPadGap", 36f },
                { "PileCardPadLeft", 48f },
                { "PileCardPadTop", 2f },
                { "PileCardPadOutline", 3f },
                { "ShadowPileCardPad", 6f },
                { "PileCardDieFaceSize", 56f },
                { "PileCardDieFaceGap", 94f },
                { "PileCardDieFaceRadius", 11f },
                { "PileCardDieFaceOutline", 4f },
                { "PileCardDiePipDiameter", 10f },
                { "PileCardDiePipPitch", 12f },
                { "PileCardLogWidth", 228f },
                { "PileCardLogHeight", 52f },
                { "PileCardLogBottom", 16f },
                { "PileCardLogRadius", 20f },
                { "PileCardLogOutline", 5f },
                { "PileCardLogEndWidth", 30f },
                { "ShadowPileCardLog", 6f },
                { "PileCardNameSize", 34f },
                { "PileCardNameOutline", 6f }
            };

            AssertConstantsAre(typeof(PileCard), expected);

            // L² = 3S² + 2GS, exactly.
            const float s = PileCard.PileCardShortSide;
            const float l = PileCard.PileCardLongSide;
            const float g = PileCard.PileCardGap;
            Assert.That(l * l, Is.EqualTo((3f * s * s) + (2f * g * s)));

            // PileCardRevealScale is L / S, not a fourth number.
            Assert.That(PileCard.PileCardRevealScale, Is.EqualTo(l / s));

            // The two easings, by their control points: each matches the CSS
            // curve the table writes, sampled across the motion.
            var lift = new CubicBezierEasing(0.34f, 1.4f, 0.64f, 1f);
            var reveal = new CubicBezierEasing(0.3f, 0.7f, 0.25f, 1f);
            for (var step = 0; step <= 10; step++)
            {
                var time = step / 10f;
                Assert.That(PileCard.PileCardLiftEasing.Ease(time), Is.EqualTo(lift.Ease(time)).Within(0.0001f), "PileCardLiftEasing");
                Assert.That(PileCard.PileCardRevealEasing.Ease(time), Is.EqualTo(reveal.Ease(time)).Within(0.0001f), "PileCardRevealEasing");
            }

            // The derived rows.
            Assert.That(PileCard.PileCardPadLeft, Is.EqualTo((l - (2f * PileCard.PileCardPadSize) - PileCard.PileCardPadGap) / 2f));
            Assert.That(PileCard.PileCardDieFaceGap, Is.EqualTo(PileCard.PileCardPadGap + PileCard.PileCardPadSize - PileCard.PileCardDieFaceSize));
            Assert.That(
                16f + PileCard.PileCardDiePipPitch + PileCard.PileCardDiePipPitch + 16f,
                Is.EqualTo(PileCard.PileCardDieFaceSize),
                "16 + 12 + 12 + 16 = 56");
        }


        // --- Solving: the reveal (#406) ----------------------------------------

        [Test]
        public void WhenTheDieSettles_TheDrawnPilesCardReveals_AndTheOtherTwoDoNot()
        {
            foreach (var face in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var turn = new StubTurn(face);
                var view = CreateView(turn);

                try
                {
                    Tap(view.RollButton);
                    view.Advance(LongEnough);

                    var drawn = Frogs.Core.Roll.PileForFace(face);
                    Assert.That(view.DrawnCard, Is.Not.Null, face + ": a card is drawn");
                    Assert.That(view.DrawnCard.Pile, Is.EqualTo(drawn), face + ": the card turned over is the drawn pile's");
                    Assert.That(view.DrawnCard.IsFaceDown, Is.False, face + ": and it is turned over");

                    foreach (var card in view.PileCards.Where(card => card.Pile != drawn))
                    {
                        Assert.That(card.IsFaceDown, Is.True, face + ": " + card.Pile + " is not turned over");
                    }

                    Assert.That(turn.BeginAnsweringCount, Is.EqualTo(1), "the turn begins answering once, as Solving arrives");
                }
                finally
                {
                    Destroy(view);
                }
            }
        }

        [Test]
        public void TheCard_IsPickedUpFirst_FaceDownWhereItLies_ThenTurnedOver()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart());

                var hard = view.PileCards.Single(card => card.Pile == Pile.Hard);
                var restCentre = Centre(hard.RectTransform);
                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Solving), "Solving begins as the card is picked up");

                // PC-6: grown to PileCardLiftScale about its own centre, still
                // face down, its shadow deepened, over PileCardLiftDuration.
                view.Advance(PileCard.PileCardLiftDuration);
                Assert.That(hard.IsFaceDown, Is.True);
                Assert.That(hard.Scale, Is.EqualTo(PileCard.PileCardLiftScale).Within(0.001f));
                Assert.That(Centre(hard.BodyRect), Is.EqualTo(restCentre).Using(Vector2Comparer), "picked up where it lies");
                Assert.That(Mathf.DeltaAngle(0f, hard.BodyRect.localEulerAngles.z), Is.EqualTo(0f).Within(0.01f), "not turned yet");
                Assert.That(
                    Centre(hard.RectTransform).y - Centre(hard.Shadow.rectTransform).y,
                    Is.EqualTo(PileCard.ShadowPileCardLifted).Within(0.01f),
                    "the shadow deepens to ShadowPileCardLifted, straight down");
                Assert.That(
                    hard.RectTransform.GetSiblingIndex(),
                    Is.GreaterThan(view.PileCards.Where(card => card != hard).Max(card => card.RectTransform.GetSiblingIndex())),
                    "drawn above the other two");

                // It rests for PileCardLiftHold, still picked up.
                view.Advance(PileCard.PileCardLiftHold - 0.01f);
                Assert.That(hard.IsFaceDown, Is.True);
                Assert.That(hard.Scale, Is.EqualTo(PileCard.PileCardLiftScale).Within(0.001f));

                // Then the turn-over, as one motion, over PileCardRevealDuration.
                view.Advance(0.01f + (PileCard.PileCardRevealDuration / 2f));
                Assert.That(hard.Turn, Is.GreaterThan(0f).And.LessThan(PileCard.PileCardRevealTurn), "turning");
                Assert.That(hard.Scale, Is.GreaterThan(PileCard.PileCardLiftScale).And.LessThan(PileCard.PileCardRevealScale), "and growing");

                view.Advance(PileCard.PileCardRevealDuration / 2f);
                Assert.That(hard.IsFaceDown, Is.False, "and it lands front up");
                Assert.That(hard.Scale, Is.EqualTo(PileCard.PileCardRevealScale).Within(0.001f));
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Solving: the flip in perspective (#542) ----------------------------

        [TestCase(0.2f)]
        [TestCase(0.5f)]
        [TestCase(0.8f)]
        public void MidFlip_EveryPieceOfTheCard_TurnsInTheOnePerspective_AndNoneStaysFlat(float timeFraction)
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart() + PileCard.PileCardLiftDuration + PileCard.PileCardLiftHold
                    + (timeFraction * PileCard.PileCardRevealDuration));

                var card = view.DrawnCard;
                Assert.That(card.Flip, Is.GreaterThan(0f).And.LessThan(PileCard.PileCardRevealFlip), "part way over");

                // The flip is drawn by the perspective, not by squashing the
                // body flat: the body grows the same both ways.
                Assert.That(card.BodyRect.localScale.x, Is.EqualTo(card.Scale).Within(0.0001f), "not squashed across");
                Assert.That(card.BodyRect.localScale.y, Is.EqualTo(card.Scale).Within(0.0001f));

                // Every graphic on the card, the water, the pads, the dice,
                // the log and the text, back and front, shown or not, turns
                // with the body in the same perspective at the same angle.
                // The front is the card's other side: half a turn on.
                var graphics = card.BodyRect.GetComponentsInChildren<Graphic>(true);
                Assert.That(graphics, Is.Not.Empty);

                foreach (var graphic in graphics)
                {
                    var effect = graphic.GetComponent<CardFlipEffect>();
                    var onFront = graphic.transform.IsChildOf(card.FrontRect);
                    var expected = onFront ? card.Flip - PileCard.PileCardRevealFlip : card.Flip;

                    Assert.That(effect, Is.Not.Null, graphic.name + " is drawn in perspective");
                    Assert.That(effect.Frame, Is.SameAs(card.BodyRect), graphic.name + " turns about the card's own axis");
                    Assert.That(effect.Perspective, Is.EqualTo(PileCard.PileCardFlipPerspective), graphic.name + ": PileCardFlipPerspective");
                    Assert.That(effect.FlipDegrees, Is.EqualTo(expected).Within(0.0001f), graphic.name + " is at the card's angle, not lagging");

                    var modifiers = graphic.GetComponents<IMeshModifier>();
                    Assert.That(modifiers.Last(), Is.SameAs(effect), graphic.name + ": the perspective is the last thing done to the mesh, so outlines turn too");
                }

                // The shadow and the glow go with it, about their own centres.
                var shadow = card.Shadow.GetComponent<CardFlipEffect>();
                Assert.That(shadow, Is.Not.Null, "the shadow is drawn in perspective");
                Assert.That(shadow.Frame, Is.SameAs(card.Shadow.rectTransform));
                Assert.That(shadow.FlipDegrees, Is.EqualTo(card.Flip).Within(0.0001f));

                var glow = view.GlowRect.GetComponent<CardFlipEffect>();
                Assert.That(glow, Is.Not.Null, "the glow is drawn in perspective");
                Assert.That(glow.Frame, Is.SameAs(view.GlowRect));
                Assert.That(glow.FlipDegrees, Is.EqualTo(card.Flip).Within(0.0001f));
                Assert.That(view.GlowRect.localScale.x, Is.EqualTo(card.Scale).Within(0.0001f), "the glow is not squashed either");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void FaceDown_AndTurnedOver_TheCardIsDrawnFlat_AsItWasBefore()
        {
            var view = CreateView(new StubTurn());

            try
            {
                foreach (var card in view.PileCards)
                {
                    foreach (var effect in card.BodyRect.GetComponentsInChildren<CardFlipEffect>(true)
                        .Where(effect => !effect.transform.IsChildOf(card.FrontRect)))
                    {
                        Assert.That(effect.FlipDegrees, Is.EqualTo(0f), card.Pile + ": " + effect.name + " lies flat face down");
                    }
                }

                Tap(view.RollButton);
                view.Advance(LongEnough);

                var drawn = view.DrawnCard;
                Assert.That(drawn.Flip, Is.EqualTo(PileCard.PileCardRevealFlip).Within(0.0001f));

                foreach (var effect in drawn.FrontRect.GetComponentsInChildren<CardFlipEffect>(true))
                {
                    Assert.That(effect.FlipDegrees, Is.EqualTo(0f).Within(0.0001f), effect.name + ": the front lies flat once it is up");
                }
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheNextTurn_StartsWithTheGlowUnflipped()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart() + PileCard.PileCardLiftDuration + PileCard.PileCardLiftHold
                    + (PileCard.PileCardRevealDuration / 4f));
                Assert.That(view.GlowRect.GetComponent<CardFlipEffect>().FlipDegrees, Is.GreaterThan(0f), "the fixture: the glow is part way over");

                view.Advance(LongEnough);
                view.Initialize(new StubTurn());

                Assert.That(view.GlowRect.GetComponent<CardFlipEffect>().FlipDegrees, Is.EqualTo(0f), "laid back down with the piles");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheRevealedCard_EndsAQuarterTurnClockwiseFromTheBackItStartedAs()
        {
            var view = CreateView(new StubTurn());

            try
            {
                var hard = view.PileCards.Single(card => card.Pile == Pile.Hard);
                Assert.That(Mathf.DeltaAngle(0f, hard.BodyRect.localEulerAngles.z), Is.EqualTo(0f).Within(0.01f), "the back lies unturned");

                Tap(view.RollButton);
                view.Advance(LongEnough);

                // Unity's Z is anticlockwise-positive: a quarter turn
                // clockwise is -90°.
                Assert.That(hard.Turn, Is.EqualTo(PileCard.PileCardRevealTurn).Within(0.001f));
                Assert.That(Mathf.DeltaAngle(0f, hard.BodyRect.localEulerAngles.z), Is.EqualTo(-PileCard.PileCardRevealTurn).Within(0.01f));

                // And the front reads the right way up: landscape back, portrait front.
                var front = Corners(hard.FrontRect);
                var across = Mathf.Abs(front[2].x - front[0].x);
                var down = Mathf.Abs(front[2].y - front[0].y);
                Assert.That(down, Is.GreaterThan(across), "the turned-over card is tall");
                Assert.That(
                    Centre(hard.MultiplicandText.rectTransform).y,
                    Is.GreaterThan(Centre(hard.MultiplierText.rectTransform).y),
                    "the multiplicand is above the multiplier on screen");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheRevealedCard_CoversTheFootprintOfAllThreePiles_Exactly()
        {
            foreach (var face in new[] { 1, 3, 6 })
            {
                var view = CreateView(new StubTurn(face));

                try
                {
                    Tap(view.RollButton);
                    view.Advance(LongEnough);

                    var drawn = view.DrawnCard;
                    var corners = Corners(drawn.BodyRect);
                    var piles = Corners(view.PilesRect);

                    // 360 × 648 at (56, 216): the pile column, three cards and two gaps.
                    Assert.That(corners.Min(corner => corner.x), Is.EqualTo(piles[0].x).Within(0.01f), drawn.Pile + ": left");
                    Assert.That(corners.Max(corner => corner.x), Is.EqualTo(piles[2].x).Within(0.01f), drawn.Pile + ": right");
                    Assert.That(corners.Min(corner => corner.y), Is.EqualTo(piles[0].y).Within(0.01f), drawn.Pile + ": bottom");
                    Assert.That(corners.Max(corner => corner.y), Is.EqualTo(piles[2].y).Within(0.01f), drawn.Pile + ": top");

                    AssertAt(view.Dialog.PanelRect, view.PilesRect, 56f, 216f, 360f, 648f, "piles");
                }
                finally
                {
                    Destroy(view);
                }
            }
        }

        [Test]
        public void TheTwoUndrawnCards_AreStillThere_Unmoved_AndBehindTheRevealedCard()
        {
            var view = CreateView(new StubTurn(3));

            try
            {
                var before = view.PileCards.ToDictionary(card => card.Pile, card => Corners(card.BodyRect));

                Tap(view.RollButton);
                view.Advance(LongEnough);

                var drawn = view.DrawnCard;
                Assert.That(drawn.Pile, Is.EqualTo(Pile.Medium), "the fixture: a three is Medium");

                foreach (var card in view.PileCards.Where(card => card != drawn))
                {
                    Assert.That(card.gameObject.activeInHierarchy, Is.True, card.Pile + " is not unloaded");
                    Assert.That(card.IsFaceDown, Is.True, card.Pile + " is still face down");
                    AssertSameCorners(card.BodyRect, before[card.Pile], card.Pile + " has not moved, shrunk or turned");
                    Assert.That(card.Scale, Is.EqualTo(1f));

                    Assert.That(
                        card.GetComponentsInChildren<CanvasGroup>(true).All(group => group.alpha == 1f),
                        Is.True,
                        card.Pile + " does not fade");

                    Assert.That(
                        card.RectTransform.GetSiblingIndex(),
                        Is.LessThan(drawn.RectTransform.GetSiblingIndex()),
                        card.Pile + " is drawn under the revealed card: z-order is the whole mechanism");
                }
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheRevealedFront_CarriesTheDrawnCardsProblem_AndThePilesName_AndNeverTheAnswer()
        {
            var card = CardFrom(Pile.Hard, 331, 41);
            var view = CreateView(new StubTurn(6, card));

            try
            {
                Tap(view.RollButton);
                view.Advance(LongEnough);

                var drawn = view.DrawnCard;
                Assert.That(drawn.MultiplicandText.text, Is.EqualTo("331"));
                Assert.That(drawn.MultiplierText.text, Is.EqualTo("× 41"), "`×` before the second number");
                Assert.That(drawn.FrontNameText.text, Is.EqualTo("Hard"), "the front names the pile");
                Assert.That(drawn.MultiplicandText.fontSize, Is.EqualTo((int)PileCard.RevealedCardProblemSize));
                Assert.That(drawn.FrontNameText.fontSize, Is.EqualTo((int)PileCard.RevealedCardNameSize));

                // Both lines right-aligned to one edge, RevealedCardProblemRight
                // in: 90 px on screen at 9/5.
                var scale = PileCard.PileCardRevealScale;
                Assert.That(drawn.MultiplicandText.alignment, Is.EqualTo(TextAnchor.MiddleRight));
                Assert.That(drawn.MultiplierText.alignment, Is.EqualTo(TextAnchor.MiddleRight));
                Assert.That(
                    RightEdge(view.PilesRect) - RightEdge(drawn.MultiplicandText.rectTransform),
                    Is.EqualTo(PileCard.RevealedCardProblemRight * scale).Within(0.01f));
                Assert.That(
                    TopEdge(drawn.MultiplicandText.rectTransform) - TopEdge(drawn.MultiplierText.rectTransform),
                    Is.EqualTo(PileCard.RevealedCardProblemLinePitch * scale).Within(0.01f));
                Assert.That(
                    TopEdge(view.PilesRect) - TopEdge(drawn.MultiplicandText.rectTransform),
                    Is.EqualTo(PileCard.RevealedCardProblemTop * scale).Within(0.01f));

                // The rule: as wide as the wider line, under both.
                var widest = Mathf.Max(drawn.MultiplicandText.preferredWidth, drawn.MultiplierText.preferredWidth);
                Assert.That(drawn.RuleRect.rect.width, Is.EqualTo(widest).Within(0.01f));
                Assert.That(drawn.RuleRect.rect.height, Is.EqualTo(PileCard.RevealedCardRuleThickness).Within(0.01f));
                Assert.That(RightEdge(drawn.RuleRect), Is.EqualTo(RightEdge(drawn.MultiplicandText.rectTransform)).Within(0.01f));
                Assert.That(
                    BottomEdge(drawn.MultiplierText.rectTransform) - TopEdge(drawn.RuleRect),
                    Is.EqualTo(PileCard.RevealedCardRuleGap * scale).Within(0.01f));

                // The small log: RevealedCardLogWidth × RevealedCardLogHeight,
                // RevealedCardLogBottom up from the bottom.
                Assert.That(drawn.FrontLogRect.rect.size, Is.EqualTo(new Vector2(PileCard.RevealedCardLogWidth, PileCard.RevealedCardLogHeight)).Using(Vector2Comparer));
                Assert.That(
                    BottomEdge(drawn.FrontLogRect) - BottomEdge(view.PilesRect),
                    Is.EqualTo(PileCard.RevealedCardLogBottom * scale).Within(0.01f));

                // Nothing on the card says what the answer is.
                var answer = card.Product.ToString();
                Assert.That(
                    drawn.GetComponentsInChildren<Text>(true).Where(text => text.text.Contains(answer)),
                    Is.Empty,
                    "the card shows the problem, never the answer");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheGlow_GoesWithTheCard_AndFadesOutPileGlowOffDelayIntoTheTurnOver()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart() + PileCard.PileCardLiftDuration);

                Assert.That(view.GlowFade.alpha, Is.EqualTo(1f).Within(0.001f), "still on while the card is picked up");
                Assert.That(Centre(view.GlowRect), Is.EqualTo(Centre(view.DrawnCard.BodyRect)).Using(Vector2Comparer), "round the lifted card");
                Assert.That(view.GlowRect.localScale.y, Is.EqualTo(PileCard.PileCardLiftScale).Within(0.001f), "grown with it");

                view.Advance(PileCard.PileCardLiftHold + TurnPanelView.PileGlowOffDelay - 0.01f);
                Assert.That(view.GlowFade.alpha, Is.EqualTo(1f).Within(0.001f), "on until PileGlowOffDelay into the turn-over");

                view.Advance(0.01f + TurnPanelView.PileGlowFade);
                Assert.That(view.GlowFade.alpha, Is.EqualTo(0f).Within(0.001f), "then faded out over PileGlowFade");
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Solving: the phase reveal ------------------------------------------

        [Test]
        public void TheDie_FadesOut_AndTheGrid_FadesIn_OnceTheCardHasLanded()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart() + PhaseRevealStart() - 0.01f);

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Solving));
                Assert.That(view.DieFade.alpha, Is.EqualTo(1f), "the die stays until the card lands");
                Assert.That(view.WorkingOutGridFade.alpha, Is.EqualTo(0f), "and the grid is not in yet");
                Assert.That(view.WorkingOutGridFade.blocksRaycasts, Is.False);
                Assert.That(view.PromptText.text, Is.EqualTo("Roll the die"));
                Assert.That(view.SkipHintFade.alpha, Is.EqualTo(1f).Within(0.001f), "the hint shows while the animation runs");

                // TP-7: at the start of the fade, the words change.
                view.Advance(0.01f + (TurnPanelView.PhaseRevealDuration / 2f));
                Assert.That(view.PromptText.text, Is.EqualTo("Work it out"));
                Assert.That(view.DieFade.alpha, Is.EqualTo(0.5f).Within(0.05f), "the die fades out where it stands");
                Assert.That(view.WorkingOutGridFade.alpha, Is.EqualTo(0.5f).Within(0.05f), "the grid fades in where it stands");
                Assert.That(view.WorkingOutGridFade.blocksRaycasts, Is.False, "nothing takes a tap until the panel settles");
                Assert.That(view.IsSettled, Is.False);

                view.Advance((TurnPanelView.PhaseRevealDuration / 2f) + 0.01f);
                Assert.That(view.IsSettled, Is.True, "about three seconds, end to end");
                Assert.That(view.DieFade.alpha, Is.EqualTo(0f), "the die is gone once Solving has arrived");
                Assert.That(view.WorkingOutGridFade.alpha, Is.EqualTo(1f));
                Assert.That(view.WorkingOutGridFade.blocksRaycasts, Is.True);
                Assert.That(view.WorkingOutGridFade.interactable, Is.True);
                Assert.That(view.SkipHintFade.alpha, Is.EqualTo(0f), "the hint is gone");

                // Nothing slid: the die is where it always was.
                AssertAt(view.Dialog.PanelRect, view.DieRect, 962f, 296f, 260f, 260f, "die");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheCard_StaysOnScreen_ForTheWholeOfSolving()
        {
            var turn = new StubTurn();
            var view = CreateView(turn);

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart());

                var drawn = view.DrawnCard;
                var steps = 0;

                while (!view.IsSettled)
                {
                    AssertCardShows(drawn, "during the move into Solving");
                    view.Advance(0.02f);
                    steps++;
                    Assert.That(steps, Is.LessThan(1000), "the move into Solving ends");
                }

                AssertCardShows(drawn, "settled");
                Assert.That(drawn.IsFaceDown, Is.False);

                // The player works; the card stays.
                TypeDigit(view.WorkingOutGrid, 1);
                view.Advance(LongEnough);
                AssertCardShows(drawn, "while the player works");
                Assert.That(drawn.IsFaceDown, Is.False, "face up");
                Assert.That(drawn.MultiplicandText.text, Is.EqualTo(turn.Answering.Card.Multiplicand.ToString()));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TappingDuringTheMoveIntoSolving_JumpsToTheSettledState()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(SolvingStart() + PileCard.PileCardLiftDuration + 0.05f);
                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Solving));
                Assert.That(view.IsSettled, Is.False, "the fixture: mid-way through the move");

                TapCatcher(view.PanelSkipCatcher);

                Assert.That(view.IsSettled, Is.True);
                Assert.That(view.DrawnCard.IsFaceDown, Is.False);
                Assert.That(view.DrawnCard.Turn, Is.EqualTo(PileCard.PileCardRevealTurn).Within(0.001f));
                Assert.That(view.DieFade.alpha, Is.EqualTo(0f));
                Assert.That(view.GlowFade.alpha, Is.EqualTo(0f));
                Assert.That(view.WorkingOutGridFade.alpha, Is.EqualTo(1f));
                Assert.That(view.SkipHintFade.alpha, Is.EqualTo(0f));
                Assert.That(view.PromptText.text, Is.EqualTo("Work it out"));

                // The tap that skips does nothing else: no digit, no move.
                Assert.That(view.WorkingOutGrid.AnswerText, Is.Empty);
            }
            finally
            {
                Destroy(view);
            }
        }

        // --- Solving: the grid in its new home -----------------------------------

        [Test]
        public void TheGrid_AppearsWithTheSameColumnsItHasToday_ForAllThreeProblemShapes()
        {
            // turn-panel.md § The horizontal arithmetic: the grid's left edge
            // from the panel's, and its width, for each shape.
            var shapes = new[]
            {
                new { Face = 1, Pile = Pile.Easy, Multiplicand = 68, Multiplier = 5, Columns = 4, Left = 750f, Width = 440f },
                new { Face = 3, Pile = Pile.Medium, Multiplicand = 22, Multiplier = 41, Columns = 5, Left = 694f, Width = 552f },
                new { Face = 6, Pile = Pile.Hard, Multiplicand = 331, Multiplier = 41, Columns = 6, Left = 638f, Width = 664f }
            };

            foreach (var shape in shapes)
            {
                var card = CardFrom(shape.Pile, shape.Multiplicand, shape.Multiplier);
                var view = CreateView(new StubTurn(shape.Face, card));

                try
                {
                    Tap(view.RollButton);
                    view.Advance(LongEnough);

                    var grid = view.WorkingOutGrid;
                    var model = WorkingOutGrid.For(card, WorkingOutGrid.GridAdditionRowsAtStart);
                    var name = shape.Multiplicand + " × " + shape.Multiplier;

                    Assert.That(model.ColumnCount, Is.EqualTo(shape.Columns), name + ": the fixture");
                    Assert.That(grid.RowKinds, Is.EqualTo(model.Rows.Select(row => row.Kind).ToArray()), name + ": Core's rows");
                    Assert.That(grid.Cells.All(row => row.Count == shape.Columns), Is.True, name + ": Core's columns");

                    var panel = view.Dialog.PanelRect;
                    Assert.That(LeftEdge(grid.GridRect) - LeftEdge(panel), Is.EqualTo(shape.Left).Within(0.01f), name + ": grid left");
                    Assert.That(grid.GridRect.rect.width, Is.EqualTo(shape.Width).Within(0.01f), name + ": grid width");

                    // Clear of the card on its left and of the keypad on its right.
                    Assert.That(LeftEdge(grid.GridRect), Is.GreaterThan(Corners(view.DrawnCard.BodyRect).Max(corner => corner.x)), name + ": beside the card");
                    Assert.That(RightEdge(grid.GridRect), Is.LessThan(LeftEdge(grid.KeypadRect)), name + ": and the keypad");
                }
                finally
                {
                    Destroy(view);
                }
            }
        }

        [Test]
        public void TheGridAndKeypad_SitWhereTheSolvingMockupPutsThem()
        {
            var card = CardFrom(Pile.Hard, 331, 41);
            var view = CreateView(new StubTurn(6, card));

            try
            {
                Tap(view.RollButton);
                view.Advance(LongEnough);

                var panel = view.Dialog.PanelRect;
                var grid = view.WorkingOutGrid;

                // The grid lies over the whole panel and measures from its edges.
                AssertSameCorners(grid.RectTransform, Corners(panel), "the grid's frame is the panel");

                // 948 = 62 + 160 + 664 + 62; grid at 638, and 228 down as dealt.
                AssertAt(panel, grid.GridRect, 638f, 228f, 664f, 732f, "grid");

                // keypad: 404 wide, pinned right, 216 down; Check it under it.
                AssertAt(panel, grid.KeypadRect, 1364f, 216f, WorkingOutGridView.KeypadWidth, 696f, "keypad");
                AssertAt(panel, grid.CheckItButton.RectTransform, 1364f, 784f, 404f, 128f, "Check it");
                AssertAt(panel, grid.Keys[0].RectTransform, 1364f, 216f, 124f, 124f, "the 1 key");

                // header: Help me at the content's right edge, in Solving only.
                AssertAt(panel, grid.HelpMeButton.RectTransform, 1448f, 44f, 320f, 96f, "Help me");

                // No card readout pill: the card itself is on screen.
                Assert.That(
                    grid.GetComponentsInChildren<Text>(true).Where(text => text.text.Contains("pile")),
                    Is.Empty,
                    "the readout pill is gone");

                // The chip and the words are the panel's, once each.
                Assert.That(view.GetComponentsInChildren<Frogs.Unity.UI.PlayerChip>(true).Length, Is.EqualTo(1));
                Assert.That(view.GetComponentsInChildren<Text>(true).Count(text => text.text == "Work it out"), Is.EqualTo(1));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void CheckIt_ArrivesDisabled_AndStaysSoUntilADigitIsEntered()
        {
            var view = CreateView(new StubTurn());

            try
            {
                Tap(view.RollButton);
                view.Advance(LongEnough);

                var grid = view.WorkingOutGrid;
                Assert.That(grid.CheckItButton.IsDisabled, Is.True, "an empty answer is not a wrong answer");

                TypeDigit(grid, 4);
                Assert.That(grid.CheckItButton.IsDisabled, Is.False);
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void CheckingAnAnswer_HandsOffExactlyAsItDidBefore()
        {
            var router = new ScreenRouter();
            router.NavigateToScreen(Frogs.Core.Screen.GameBoard);
            router.OpenDialog(Frogs.Core.Dialog.TurnPanel);

            var turn = new StubTurn();
            var view = CreateView(turn, router);
            var raised = new List<int>();
            view.WorkingOutGrid.AnswerSubmitted += raised.Add;

            try
            {
                Tap(view.RollButton);
                view.Advance(LongEnough);

                TypeDigit(view.WorkingOutGrid, 4);
                TypeDigit(view.WorkingOutGrid, 2);
                Tap(view.WorkingOutGrid.CheckItButton);

                Assert.That(turn.Answering.Submitted, Is.EqualTo(new[] { 42 }), "the answer row's digits, to the turn Core is answering");
                Assert.That(raised, Is.EqualTo(new[] { 42 }));
                Assert.That(router.CurrentDialog, Is.EqualTo(Frogs.Core.Dialog.AnswerResult), "`Check it` goes to the answer result");
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void TheNextTurn_OpensInReady_WithLastTurnsCardFaceDownAgain_AndNoGrid()
        {
            var view = CreateView(new StubTurn());

            try
            {
                var before = view.PileCards.Select(card => Corners(card.BodyRect)).ToArray();

                Tap(view.RollButton);
                view.Advance(LongEnough);
                Assert.That(view.DrawnCard.IsFaceDown, Is.False, "the fixture: a card was turned over");

                view.Initialize(new StubTurn(2));

                Assert.That(view.Phase, Is.EqualTo(TurnPanelPhase.Ready));
                Assert.That(view.IsSettled, Is.False);
                Assert.That(view.DrawnCard, Is.Null);
                Assert.That(view.PileCards.All(card => card.IsFaceDown), Is.True);
                for (var index = 0; index < view.PileCards.Count; index++)
                {
                    AssertSameCorners(view.PileCards[index].BodyRect, before[index], view.PileCards[index].Pile + " is back where it lies");
                }
                Assert.That(
                    view.PileCards.Select(card => card.RectTransform.GetSiblingIndex()).ToArray(),
                    Is.Ordered,
                    "Easy, Medium, Hard, in order again");
                Assert.That(view.DieFade.alpha, Is.EqualTo(1f));
                Assert.That(view.WorkingOutGridFade.alpha, Is.EqualTo(0f));
                Assert.That(view.WorkingOutGridFade.blocksRaycasts, Is.False);
                Assert.That(view.PromptText.text, Is.EqualTo("Roll the die"));
            }
            finally
            {
                Destroy(view);
            }
        }

        [Test]
        public void GameTurn_BeginsAnsweringInCore_OnTheCardCoreDrew()
        {
            var game = new Game(new[] { FrogColour.Orange, FrogColour.Pink }, 20260810UL);
            var turn = new GameTurnPanelTurn(game);

            Assert.Throws<InvalidOperationException>(() => turn.BeginAnswering(), "nothing to answer before the roll");

            turn.Roll(7);
            var answering = turn.BeginAnswering();

            Assert.That(game.Phase, Is.EqualTo(TurnPhase.Answering));
            Assert.That(answering.Card, Is.SameAs(game.DrawnCard));
            Assert.That(turn.WorkingOutTurn, Is.SameAs(answering));
        }

        // --- Helpers ----------------------------------------------------------

        // Long enough for any turn's whole sequence, about three seconds.
        const float LongEnough = 10f;

        // When Solving begins: the tumble, then the die's rest.
        static float SolvingStart()
        {
            return TumbleDuration() + TurnPanelView.DieSettleHold;
        }

        // When the phase reveal begins, measured from SolvingStart: the
        // pick-up, the hold, the turn-over.
        static float PhaseRevealStart()
        {
            return PileCard.PileCardLiftDuration + PileCard.PileCardLiftHold + PileCard.PileCardRevealDuration;
        }

        static void AssertSameCorners(RectTransform rect, Vector3[] expected, string what)
        {
            var actual = Corners(rect);

            for (var index = 0; index < actual.Length; index++)
            {
                Assert.That((Vector2)actual[index], Is.EqualTo((Vector2)expected[index]).Using(Vector2Comparer), what);
            }
        }

        static void AssertCardShows(PileCard card, string when)
        {
            Assert.That(card.gameObject.activeInHierarchy, Is.True, "the card is on screen " + when);
            Assert.That(
                card.GetComponentsInChildren<Graphic>(false).Any(graphic => graphic.isActiveAndEnabled && graphic.color.a > 0f),
                Is.True,
                "and something of it is drawn " + when);
            Assert.That(card.GetComponentsInParent<CanvasGroup>(true).All(group => group.alpha > 0f), Is.True, "and not faded " + when);
        }

        // One digit typed on the grid's keypad, at the caret.
        static void TypeDigit(WorkingOutGridView grid, int digit)
        {
            grid.Keys.Single(key => key.Kind == KeypadKeyKind.Digit && key.Digit == digit).OnPointerClick(new PointerEventData(null));
        }

        // Card only builds through Card.Draw, so a named card is found: the
        // first seed whose draw for the pile is this card. Deterministic.
        static Card CardFrom(Pile pile, int multiplicand, int multiplier)
        {
            const ulong SeedsToTry = 1000000UL;

            for (var seed = 1UL; seed < SeedsToTry; seed++)
            {
                var card = Card.Draw(pile, Rng.FromSeed(seed));

                if (card.Multiplicand == multiplicand && card.Multiplier == multiplier)
                {
                    return card;
                }
            }

            throw new AssertionException("no seed under " + SeedsToTry + " deals " + multiplicand + " x " + multiplier);
        }

        static float TumbleDuration()
        {
            // Every face, the last included, is held for
            // DieTumbleStepDuration: turn-panel.md's sequence runs the 30
            // faces from 0 to 1.2 s and rests the die from 1.2 s.
            return Tumble.Length * TurnPanelView.DieTumbleStepDuration;
        }

        static void AssertConstantsAre(Type type, Dictionary<string, float> expected)
        {
            var constants = type
                .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(field => field.IsLiteral && !field.IsInitOnly)
                .ToArray();

            Assert.That(
                constants.Select(field => field.Name).OrderBy(name => name),
                Is.EqualTo(expected.Keys.OrderBy(name => name)),
                $"{type.Name}'s public constants are exactly the spec table's, under the identical names");

            foreach (var field in constants)
            {
                Assert.That(
                    Convert.ToSingle(field.GetValue(null)),
                    Is.EqualTo(expected[field.Name]).Within(0.0001f),
                    $"{type.Name}.{field.Name}");
            }
        }

        static void AssertAt(RectTransform frame, RectTransform rect, float left, float top, float width, float height, string what)
        {
            Assert.That(LeftEdge(rect) - LeftEdge(frame), Is.EqualTo(left).Within(0.01f), $"{what}: left");
            Assert.That(TopEdge(frame) - TopEdge(rect), Is.EqualTo(top).Within(0.01f), $"{what}: top");
            Assert.That(RightEdge(rect) - LeftEdge(rect), Is.EqualTo(width).Within(0.01f), $"{what}: width");
            Assert.That(TopEdge(rect) - BottomEdge(rect), Is.EqualTo(height).Within(0.01f), $"{what}: height");
        }

        static readonly IEqualityComparer<Vector2> Vector2Comparer = new ToleranceComparer();
        static readonly IEqualityComparer<float> FloatComparer = new ToleranceComparer();

        sealed class ToleranceComparer : IEqualityComparer<Vector2>, IEqualityComparer<float>
        {
            const float Tolerance = 0.01f;

            public bool Equals(Vector2 a, Vector2 b) => Mathf.Abs(a.x - b.x) <= Tolerance && Mathf.Abs(a.y - b.y) <= Tolerance;

            public int GetHashCode(Vector2 value) => 0;

            public bool Equals(float a, float b) => Mathf.Abs(a - b) <= Tolerance;

            public int GetHashCode(float value) => 0;
        }

        static IEnumerable<string> DeclaredMembers(Type type)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            return type.GetMembers(flags).Select(member => member.Name);
        }

        static Vector3[] Corners(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return corners;
        }

        static float LeftEdge(RectTransform rect) => Corners(rect)[0].x;

        static float RightEdge(RectTransform rect) => Corners(rect)[2].x;

        static float TopEdge(RectTransform rect) => Corners(rect)[2].y;

        static float BottomEdge(RectTransform rect) => Corners(rect)[0].y;

        static Vector2 Centre(RectTransform rect)
        {
            var corners = Corners(rect);
            return (Vector2)(corners[0] + corners[2]) / 2f;
        }

        static TurnPanelView CreateView(ITurnPanelTurn turn, ScreenRouter router = null)
        {
            var host = new GameObject(nameof(TurnPanelViewTests), typeof(RectTransform));
            var view = host.AddComponent<TurnPanelView>();
            view.Initialize(turn, router);
            return view;
        }

        static void Destroy(TurnPanelView view)
        {
            UnityEngine.Object.DestroyImmediate(view.gameObject);
        }

        static void Tap(Button button)
        {
            var eventData = new PointerEventData(null) { position = Centre(button.RectTransform) };

            button.OnPointerDown(eventData);
            button.OnPointerUp(eventData);
        }

        // A tap that begins and ends on the catcher — what a finger on the
        // panel or the scrim delivers.
        static void TapCatcher(TurnPanelSkipCatcher catcher)
        {
            var eventData = new PointerEventData(null);

            catcher.OnPointerDown(eventData);
            catcher.OnPointerClick(eventData);
        }

        /// <summary>
        /// A fixed roll and a fixed tumble. It refuses to say what was rolled
        /// until it has been asked to roll, so a view that drew a face before
        /// Core rolled fails loudly here. Beginning to answer hands back a
        /// <see cref="StubAnswering"/> on a fixed card from the rolled pile.
        /// </summary>
        sealed class StubTurn : ITurnPanelTurn
        {
            readonly int _face;
            readonly int[] _tumble;
            readonly Card _card;

            public StubTurn(int face = RolledFace, Card card = null)
            {
                _face = face;
                _tumble = face == RolledFace ? Tumble : new[] { FaceBefore(face), face };
                _card = card ?? Card.Draw(Frogs.Core.Roll.PileForFace(face), Rng.FromSeed(20260810UL));
            }

            public FrogColour Frog => FrogColour.Green;

            public string FrogName => PlayerName.DefaultFor(Frog);

            public int RollCount { get; private set; }

            public int FaceCountAskedFor { get; private set; }

            public int BeginAnsweringCount { get; private set; }

            public StubAnswering Answering { get; private set; }

            public void Roll(int tumbleFaceCount)
            {
                RollCount++;
                FaceCountAskedFor = tumbleFaceCount;
            }

            public int Face => Rolled(_face);

            public Pile Pile => Rolled(Frogs.Core.Roll.PileForFace(_face));

            public IReadOnlyList<int> TumbleFaces => Rolled<IReadOnlyList<int>>(_tumble);

            public IWorkingOutTurn BeginAnswering()
            {
                Rolled(_face);
                BeginAnsweringCount++;
                Answering = new StubAnswering { Pile = Pile, Card = _card };
                return Answering;
            }

            T Rolled<T>(T value)
            {
                if (RollCount == 0)
                {
                    throw new InvalidOperationException("the view asked what was rolled before Core rolled");
                }

                return value;
            }

            // A face a real die could have rolled into this one from: never
            // the same, never its opposite.
            static int FaceBefore(int face)
            {
                return face != 2 && face != 5 ? 2 : 3;
            }
        }

        sealed class StubAnswering : IWorkingOutTurn
        {
            public FrogColour Frog => FrogColour.Green;

            public string FrogName => PlayerName.DefaultFor(Frog);

            public Pile Pile { get; set; }

            public Card Card { get; set; }

            public List<int> Submitted { get; } = new List<int>();

            public void SubmitAnswer(int answer)
            {
                Submitted.Add(answer);
            }
        }
    }
}
