using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.UI.MVVM._ConsoleView.Party;
using Kingmaker.UI.MVVM._PCView.Party;
using Kingmaker.UI.MVVM._VM.Party;
using Owlcat.Runtime.UI.MVVM;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WrathTactics.Persistence;

namespace WrathTactics.UI {
    // Attaches PortraitToggleBadge to every party portrait cell. Cells announce
    // themselves through Harmony postfixes on their BindViewImplementation overrides
    // (PC and console/gamepad view tree, both ViewBase<PartyCharacterVM>) and are
    // queued; Sync attaches badges on the main thread, per-frame work is only the cheap
    // state refresh. Pooled cells re-bind on paging/party changes and simply re-queue;
    // EnsureBadge skips cells that already carry a badge.
    //
    // NEVER poll with Object.FindObjectsOfType: it walks every loaded object, and the
    // former 1 s poll (two scans, since v1.23.0) caused rhythmic frame spikes on slow
    // CPUs (Nexus report 2026-12, same cause as Kingmaker Tactics 2026-10-06, where one
    // scan cost ~90 ms on the deck). One scan runs once per mod load, for cells bound
    // before the patches existed (mod enabled mid-session).
    public static class PortraitToggleOverlay {
        const string BadgeName = "WT_PortraitToggle";
        static readonly List<PortraitToggleBadge> badges = new List<PortraitToggleBadge>();
        static readonly List<ViewBase<PartyCharacterVM>> pending = new List<ViewBase<PartyCharacterVM>>();
        static bool initialScanDone;

        public static void Sync(float delta) {
            if (Game.Instance?.UI?.Canvas == null) return;

            if (!initialScanDone || pending.Count > 0) {
                var t = Logging.FrameProbe.Start();
                if (!initialScanDone) {
                    initialScanDone = true;
                    pending.AddRange(Object.FindObjectsOfType<PartyCharacterPCView>());
                    pending.AddRange(Object.FindObjectsOfType<PartyCharacterConsoleView>());
                }
                AttachPending();
                Logging.FrameProbe.Add(Logging.FrameProbe.Section.Discover, t);
            }

            bool show = ConfigManager.Current.ShowPortraitToggles;
            for (int i = badges.Count - 1; i >= 0; i--) {
                var badge = badges[i];
                if (badge == null) { badges.RemoveAt(i); continue; } // cell destroyed with area
                badge.Refresh(show);
            }
        }

        // Mirror of TacticsPanel.Uninstall(): badges live under GAME-owned
        // portrait cells, so mod-unload must destroy them explicitly or they
        // survive as clickable orphans that keep writing config.
        public static void Cleanup() {
            for (int i = badges.Count - 1; i >= 0; i--) {
                if (badges[i] != null)
                    UnityEngine.Object.Destroy(badges[i].gameObject);
            }
            badges.Clear();
            pending.Clear();
            initialScanDone = false;
        }

        static void AttachPending() {
            // FontScale is lazily refreshed by TacticsPanel.Toggle() only —
            // badges are usually created before any panel open, so refresh
            // here or 22f * FontScale silently multiplies by a stale 1.0.
            UIHelpers.RefreshFontScale();

            foreach (var cell in pending) {
                if (cell == null) continue; // destroyed before this frame
                EnsureBadge(cell);
            }
            pending.Clear();
        }

        [HarmonyPatch(typeof(PartyCharacterPCView), nameof(PartyCharacterPCView.BindViewImplementation))]
        static class PartyCharacterPCViewBindPatch {
            static void Postfix(PartyCharacterPCView __instance) => pending.Add(__instance);
        }

        [HarmonyPatch(typeof(PartyCharacterConsoleView), nameof(PartyCharacterConsoleView.BindViewImplementation))]
        static class PartyCharacterConsoleViewBindPatch {
            static void Postfix(PartyCharacterConsoleView __instance) => pending.Add(__instance);
        }

        static void EnsureBadge(ViewBase<PartyCharacterVM> cell) {
            if (cell.transform.Find(BadgeName) != null) return;

            var (go, rect) = UIHelpers.Create(BadgeName, cell.transform);
            rect.SetAnchor(0, 0, 1, 1); // point-anchor at the cell's top-left corner
            float size = 22f * UIHelpers.FontScale;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(size * 0.5f + 2f, -(size * 0.5f + 2f));

            UIHelpers.AddBackground(go, Theme.DimBackdrop);
            var label = Widgets.BandLabel(go, "T", 14f, TextAlignmentOptions.Midline);

            var badge = go.AddComponent<PortraitToggleBadge>();
            badge.Init(cell, label);
            go.AddComponent<Button>().onClick.AddListener(badge.OnClick);

            badges.Add(badge);
        }
    }
}
