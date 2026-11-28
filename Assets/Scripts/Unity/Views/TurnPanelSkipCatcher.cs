using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Frogs.Unity.Views
{
    /// <summary>
    /// A tap, anywhere on the surface it is attached to —
    /// docs/specs/ui/turn-panel.md#tp-8: "A tap anywhere on the screen during
    /// Rolling ... jumps straight to the settled Solving state." A four-player
    /// game plays the tumble forty times, and by the fortieth nobody wants to
    /// watch it.
    ///
    /// It is the old roll-and-card dialog's catcher carried over (#405), and
    /// it exists as its own component, attached by <see cref="TurnPanelView"/>
    /// to the shared Dialog's scrim and panel, for the same reason it did
    /// then: the shared <see cref="Frogs.Unity.UI.DialogPanel"/> says its
    /// scrim "carries no click handler of any kind", because a dialog that
    /// decides something has no tap-outside-to-dismiss. This is not a dismiss.
    /// It hurries an animation along and can do nothing else, which is why it
    /// can sit over a panel that cannot be dismissed at all.
    ///
    /// **A tap is a press and a click that both land here.** The shared
    /// Button handles press and release, not click, so the click from the
    /// press that rolled the die bubbles up to the panel behind `Roll`. That
    /// click began on `Roll`, not here, and counting it would skip the tumble
    /// in the same instant it started. A click with no press of its own is
    /// therefore not a tap.
    /// </summary>
    public sealed class TurnPanelSkipCatcher : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        bool _pressedHere;

        /// <summary>A tap landed. The only thing this component can say.</summary>
        public event Action Tapped;

        public void OnPointerDown(PointerEventData eventData)
        {
            _pressedHere = true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_pressedHere)
            {
                return;
            }

            _pressedHere = false;

            var handler = Tapped;
            if (handler != null)
            {
                handler();
            }
        }
    }
}
