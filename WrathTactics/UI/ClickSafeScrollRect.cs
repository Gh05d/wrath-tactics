using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WrathTactics.UI {
    /// <summary>
    /// ScrollRect that keeps clicks when the hand slips. The game's input module starts a drag after
    /// EventSystem.pixelDragThreshold (5 px) and cancels the click then, so a hand that moved
    /// slightly while clicking a dropdown or button lost the click (Deck 2026-12-22, sideways within
    /// the button: 4 px opened the dropdown, 16 px did nothing). A press on a control therefore
    /// becomes a list drag only after a clear vertical move; popup lists consist of buttons only,
    /// so without that they could not be dragged at all (Deck touchscreen).
    /// </summary>
    public class ClickSafeScrollRect : ScrollRect {
        const float DragStartScreenFraction = 0.04f;   // 32 px on the Deck
        PointerEventData heldPress;

        public override void OnInitializePotentialDrag(PointerEventData eventData) {
            base.OnInitializePotentialDrag(eventData);
            // pointerPress is the control that took the press; null on labels and bare paper.
            heldPress = eventData.pointerPress != null ? eventData : null;
            if (heldPress != null) eventData.pointerDrag = null;
        }

        void Update() {
            if (heldPress == null) return;
            // Released, or another handler took the drag.
            if (heldPress.pointerPress == null || heldPress.pointerDrag != null) { heldPress = null; return; }
            if (Mathf.Abs(heldPress.position.y - heldPress.pressPosition.y) < Screen.height * DragStartScreenFraction) return;
            // The input module starts the drag on the next move and drops the click itself.
            heldPress.pointerDrag = gameObject;
            heldPress = null;
        }

        protected override void OnDisable() {
            heldPress = null;
            base.OnDisable();
        }
    }
}
