using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WrathTactics.UI {
    /// <summary>
    /// ScrollRect that never turns a press on a control into a list drag. The game's input module
    /// starts a drag after EventSystem.pixelDragThreshold (5 px) and cancels the click then, so a
    /// hand that moved slightly while clicking a dropdown or button lost the click (Deck
    /// 2026-12-22, sideways within the button: 4 px opened the dropdown, 16 px did nothing).
    /// Dragging from an empty spot still scrolls (Deck touchscreen).
    /// </summary>
    public class ClickSafeScrollRect : ScrollRect {
        public override void OnInitializePotentialDrag(PointerEventData eventData) {
            base.OnInitializePotentialDrag(eventData);
            // pointerPress is the control that took the press; null on labels and bare paper.
            if (eventData.pointerPress != null) eventData.pointerDrag = null;
        }
    }
}
