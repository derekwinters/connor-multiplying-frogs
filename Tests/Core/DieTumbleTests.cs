using System;
using System.Collections.Generic;
using NUnit.Framework;
using Frogs.Core;

namespace Frogs.Core.Tests
{
    /// <summary>
    /// The faces the die shows as it tumbles (docs/specs/ui/turn-panel.md#tp-3):
    /// the requested number of them, ending on the rolled face, each one a face
    /// a real die could roll into from the face before it, and every face
    /// before the last drawn from the seeded <see cref="Rng"/> it is handed.
    /// </summary>
    public sealed class DieTumbleTests
    {
        const ulong Seed = 12345UL;
        const ulong OtherSeed = 12346UL;
        const int SampleFace = 4;
        const int RequestedFaceCount = 17;

        // Each face comes up about once in six seeds; a thousand makes not
        // finding one impossible in practice, and the search is deterministic.
        const ulong SeedsToSearchForAFace = 1000UL;

        // The walk rules are asserted over many tumbles of the spec's full
        // length, not one, so a rule broken only now and then is still seen.
        const ulong SeedsForWalkRules = 200UL;
        const int WalkLength = SpecFaceCount;

        // DieTumbleFaceCount in docs/specs/ui/turn-panel.md#the-timing.
        const int SpecFaceCount = 30;

        const int OppositeFacesSum = 7;

        [Test]
        public void TheSequence_HasExactlyTheRequestedNumberOfFaces()
        {
            var rng = Rng.FromSeed(Seed);
            var roll = Roll.Draw(rng);

            var faces = DieTumble.For(roll, rng, RequestedFaceCount);

            Assert.That(faces.Count, Is.EqualTo(RequestedFaceCount));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void TheLastFace_IsTheRolledFace(int face)
        {
            var roll = RollOf(face);

            var faces = DieTumble.For(roll, Rng.FromSeed(Seed), RequestedFaceCount);

            Assert.That(faces[RequestedFaceCount - 1], Is.EqualTo(face));
        }

        [Test]
        public void NoFace_EqualsTheFaceBeforeIt()
        {
            foreach (var faces in SequencesOverManySeeds())
            {
                for (var step = 1; step < faces.Count; step++)
                {
                    Assert.That(faces[step], Is.Not.EqualTo(faces[step - 1]),
                        $"faces {step - 1} and {step} of {string.Join(",", faces)}");
                }
            }
        }

        // Opposite faces of a die add up to 7, and a tumbling die cannot roll
        // straight onto the face opposite the one it shows.
        [Test]
        public void NoFace_IsTheOppositeOfTheFaceBeforeIt()
        {
            foreach (var faces in SequencesOverManySeeds())
            {
                for (var step = 1; step < faces.Count; step++)
                {
                    Assert.That(faces[step] + faces[step - 1], Is.Not.EqualTo(OppositeFacesSum),
                        $"faces {step - 1} and {step} of {string.Join(",", faces)}");
                }
            }
        }

        [Test]
        public void EveryFace_IsBetweenOneAndSix()
        {
            foreach (var faces in SequencesOverManySeeds())
            {
                Assert.That(faces, Is.All.InRange(Roll.MinimumFace, Roll.MaximumFace));
            }
        }

        // Guards against a walk that ignores the Rng it is handed: the same
        // roll tumbled from two differently seeded generators has to take a
        // different path to it.
        [Test]
        public void TwoDifferentSeeds_ProduceDifferentSequences()
        {
            var roll = RollOf(SampleFace);

            var first = DieTumble.For(roll, Rng.FromSeed(Seed), WalkLength);
            var second = DieTumble.For(roll, Rng.FromSeed(OtherSeed), WalkLength);

            Assert.That(second, Is.Not.EqualTo(first));
        }

        // The other half of the seed claim: a tumble is a pure function of
        // the roll and the generator's state, so two generators of the same
        // seed give the identical sequence, every time.
        [Test]
        public void TheSameSeedAndTheSameRoll_ProduceAnIdenticalSequence()
        {
            var roll = RollOf(SampleFace);

            var first = DieTumble.For(roll, Rng.FromSeed(Seed), WalkLength);
            var second = DieTumble.For(roll, Rng.FromSeed(Seed), WalkLength);

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void ACountOfOne_ReturnsJustTheRolledFace()
        {
            var roll = RollOf(SampleFace);

            var faces = DieTumble.For(roll, Rng.FromSeed(Seed), 1);

            Assert.That(faces, Is.EqualTo(new[] { SampleFace }));
        }

        // A tumble always ends on the rolled face, so it has at least one
        // face; a count below that is a caller's mistake, said out loud
        // rather than answered with an empty list.
        [TestCase(0)]
        [TestCase(-1)]
        public void ACountBelowOne_Throws(int faceCount)
        {
            var roll = RollOf(SampleFace);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => DieTumble.For(roll, Rng.FromSeed(Seed), faceCount));
        }

        // The turn panel's DieTumbleFaceCount (turn-panel.md#the-timing) is
        // what a tumble shows when no count is passed.
        [Test]
        public void TheDefaultCount_IsThirty()
        {
            var roll = RollOf(SampleFace);

            var faces = DieTumble.For(roll, Rng.FromSeed(Seed));

            Assert.That(faces.Count, Is.EqualTo(SpecFaceCount));
        }

        // A tumble for every seed in a range, each from its own roll, so the
        // walk is exercised from every rolled face and many random paths.
        static IEnumerable<IReadOnlyList<int>> SequencesOverManySeeds()
        {
            for (var seed = 0UL; seed < SeedsForWalkRules; seed++)
            {
                var rng = Rng.FromSeed(seed);
                var roll = Roll.Draw(rng);

                yield return DieTumble.For(roll, rng, WalkLength);
            }
        }

        // A Roll can only be drawn, never built with a chosen face, so a roll
        // of a given face is found by drawing from successive seeds until
        // that face comes up.
        static Roll RollOf(int face)
        {
            for (var seed = 0UL; seed < SeedsToSearchForAFace; seed++)
            {
                var roll = Roll.Draw(Rng.FromSeed(seed));

                if (roll.Face == face)
                {
                    return roll;
                }
            }

            throw new InvalidOperationException(
                $"no seed below {SeedsToSearchForAFace} rolls a {face}");
        }
    }
}
