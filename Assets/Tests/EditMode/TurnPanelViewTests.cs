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
using PileCard = Frogs.Unity.UI.PileCard;
using PlayerChipState = Frogs.Unity.UI.PlayerChipState;

namespace Frogs.Unity.EditModeTests
{
    /// <summary>
    /// The turn panel's Ready and Rolling phases — issue #405, built to
    /// docs/specs/ui/turn-panel.md and its mockups
    /// (<c>turn-panel-ready-piles-beside.html</c>, <c>turn-panel-rolling.html</c>).
    /// Written before <see cref="TurnPanelView"/> exists and pushed
    /// unexecuted: there is no editor here, so CI is where these go red and
    /// then green (docs/engineering/testing.md).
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
        public void HardwareBack_DoesNothing_InReadyOrRolling()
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
            // docs/specs/ui/turn-panel.md#named-constants — the rows Ready and
            // Rolling use. PileGlowOffDelay and PhaseRevealDuration belong to
            // the move into Solving (#406) and are not declared here yet.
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
                { "TurnPanelSkipHintSize", 28f },
                { "TurnPanelSkipHintBottom", 32f },
                { "TurnPanelSkipHintFade", 0.2f },
                { "DieTumbleFaceCount", 30f },
                { "DieTumbleStepDuration", 0.04f },
                { "DieTumbleJiggle", 8f },
                { "DieSettleHold", 0.35f }
            };

            AssertConstantsAre(typeof(TurnPanelView), expected);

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
            // docs/specs/ui/shared-components.md § Pile card — the card and
            // its back. The front and the motion are #406's.
            var expected = new Dictionary<string, float>
            {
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

            // The derived rows.
            Assert.That(PileCard.PileCardPadLeft, Is.EqualTo((l - (2f * PileCard.PileCardPadSize) - PileCard.PileCardPadGap) / 2f));
            Assert.That(PileCard.PileCardDieFaceGap, Is.EqualTo(PileCard.PileCardPadGap + PileCard.PileCardPadSize - PileCard.PileCardDieFaceSize));
            Assert.That(
                16f + PileCard.PileCardDiePipPitch + PileCard.PileCardDiePipPitch + 16f,
                Is.EqualTo(PileCard.PileCardDieFaceSize),
                "16 + 12 + 12 + 16 = 56");
        }

        // --- Helpers ----------------------------------------------------------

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

        static TurnPanelView CreateView(ITurnPanelTurn turn)
        {
            var host = new GameObject(nameof(TurnPanelViewTests), typeof(RectTransform));
            var view = host.AddComponent<TurnPanelView>();
            view.Initialize(turn);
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
        /// Core rolled fails loudly here.
        /// </summary>
        sealed class StubTurn : ITurnPanelTurn
        {
            public FrogColour Frog => FrogColour.Green;

            public string FrogName => PlayerName.DefaultFor(Frog);

            public int RollCount { get; private set; }

            public int FaceCountAskedFor { get; private set; }

            public void Roll(int tumbleFaceCount)
            {
                RollCount++;
                FaceCountAskedFor = tumbleFaceCount;
            }

            public int Face => Rolled(RolledFace);

            public Pile Pile => Rolled(Frogs.Core.Roll.PileForFace(RolledFace));

            public IReadOnlyList<int> TumbleFaces => Rolled<IReadOnlyList<int>>(Tumble);

            T Rolled<T>(T value)
            {
                if (RollCount == 0)
                {
                    throw new InvalidOperationException("the view asked what was rolled before Core rolled");
                }

                return value;
            }
        }
    }
}
