using HarmonyLib;
using Kingmaker.View;
using UnityEngine;

namespace WrathTactics.UI {
    /// <summary>
    /// Keeps the world camera still while the Tactics panel is open. The game's edge scrolling
    /// (CameraRig.GetCameraScrollShiftByMouse) only compares the mouse with the screen borders and
    /// never asks whether the cursor is over UI, and CameraZoom.TickZoom reads the wheel directly.
    /// Patching the rig covers every caller and holds no state that could outlive the panel.
    /// </summary>
    static class CameraInputBlock {
        [HarmonyPatch(typeof(CameraRig), nameof(CameraRig.TickScroll))]
        static class TickScrollPatch {
            // A scripted scroll or a middle-mouse drag that was already running still needs its
            // tick to finish, otherwise the rig keeps the stale routine / drag anchor.
            static bool Prefix(CameraRig __instance) {
                if (!TacticsPanel.IsOpen || __instance.m_ScrollRoutine != null || __instance.m_BaseMousePoint.HasValue)
                    return true;
                // AddLeft/AddRight/... (keyboard) add up here and only TickScroll clears them:
                // without this the camera would jump when the panel closes.
                __instance.m_ScrollOffset = Vector2.zero;
                __instance.m_ScrollBy2D = Vector2.zero;
                return false;
            }
        }

        [HarmonyPatch(typeof(CameraZoom), nameof(CameraZoom.TickZoom))]
        static class ZoomPatch {
            // Scripted zooms run in their own coroutine; TickZoom already returns early for those.
            static bool Prefix() => !TacticsPanel.IsOpen;
        }
    }
}
