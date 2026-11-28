using System;
using NUnit.Framework;
using Frogs.Core;

namespace Frogs.Core.Tests
{
    /// <summary>
    /// <see cref="TurnPanelPhase"/> is the fixed sequence the turn panel moves
    /// through — docs/specs/ui/turn-panel.md: "one panel in three phases",
    /// Ready, Rolling, Solving. The order these members are declared in is
    /// the order <see cref="TurnPanel"/> moves through them.
    /// </summary>
    public sealed class TurnPanelPhaseTests
    {
        [Test]
        public void TurnPanelPhase_HasExactlyTheThreeNamedMembersInOrder()
        {
            var members = Enum.GetNames(typeof(TurnPanelPhase));

            Assert.That(members, Is.EqualTo(new[] { "Ready", "Rolling", "Solving" }));
        }
    }
}
