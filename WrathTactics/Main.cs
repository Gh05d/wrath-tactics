using System;
using HarmonyLib;
using Kingmaker;
using Kingmaker.PubSubSystem;
using UnityEngine;
using UnityModManagerNet;
using WrathTactics.Localization;
using WrathTactics.Logging;

namespace WrathTactics {
    static class Main {
        static Harmony harmony;
        public static UnityModManager.ModEntry ModEntry;
        public static string ModPath;
        static SaveLoadWatcher saveLoadWatcher;
        static Engine.CommandDiagnostics commandDiagnostics;

        static bool Load(UnityModManager.ModEntry modEntry) {
            ModEntry = modEntry;
            ModPath = modEntry.Path;
            modEntry.OnUnload = OnUnload;
            modEntry.OnUpdate = OnUpdate;
            modEntry.OnGUI = OnGUI;

            Logging.DebugLog.Init(modEntry.Path);
            Logging.Log.Engine.Info($"Wrath Tactics loading (session log: {Logging.DebugLog.CurrentSessionPath})");

            Localization.Strings.Initialise();

            harmony = new Harmony(modEntry.Info.Id);
            harmony.PatchAll();

            Engine.AssetLoader.Init();
            UI.ThemeProvider.Init();

            Engine.PresetRegistry.Reload();
            Engine.PackRegistry.Reload();

            UI.TacticsPanel.Install();

            EventBus.Subscribe(saveLoadWatcher = new SaveLoadWatcher());
            EventBus.Subscribe(commandDiagnostics = new Engine.CommandDiagnostics());

            Logging.Log.Engine.Info("Wrath Tactics loaded.");
            modEntry.Logger.Log("Wrath Tactics loaded.");
            return true;
        }

        static void OnUpdate(UnityModManager.ModEntry modEntry, float delta) {
            if (Game.Instance?.Player == null) return;
            var loading = Kingmaker.EntitySystem.Persistence.LoadingProcess.Instance;
            Logging.FrameProbe.BeginFrame(Time.unscaledDeltaTime, loading != null && loading.IsLoadingInProcess);
            var t = Logging.FrameProbe.Start();
            try {
                float gameTime = (float)Game.Instance.Player.GameTime.TotalSeconds;
                Engine.TacticsEvaluator.Tick(gameTime);
            } catch (Exception ex) {
                Logging.Log.Engine.Error(ex, "Tick error");
            }
            Logging.FrameProbe.Add(Logging.FrameProbe.Section.Tick, t);
            t = Logging.FrameProbe.Start();
            // One-time buff-index warm: serves the disk cache or drains a chunked full
            // pack scan across frames (hidden in the post-load window). Self-guards after
            // completion, so this is a cheap no-op every frame thereafter.
            try {
                Engine.BuffPackScanner.EnsureStarted();
                Engine.BuffPackScanner.Pump();
            } catch (Exception ex) {
                Logging.Log.Engine.Error(ex, "Buff pack scan error");
            }
            Logging.FrameProbe.Add(Logging.FrameProbe.Section.BuffScan, t);
            t = Logging.FrameProbe.Start();
            try {
                UI.PortraitToggleOverlay.Sync(delta);
            } catch (Exception ex) {
                Logging.Log.UI.Error(ex, "Portrait toggle sync error");
            }
            Logging.FrameProbe.Add(Logging.FrameProbe.Section.Overlay, t);
        }

        static void OnGUI(UnityModManager.ModEntry modEntry) {
            if (Game.Instance?.Player == null) {
                GUILayout.Label("settings.load_save_first".i18n());
                return;
            }
            var config = Persistence.ConfigManager.Current;
            bool newVal = GUILayout.Toggle(config.ShowPortraitToggles,
                " " + "settings.portrait_toggles".i18n());
            if (newVal != config.ShowPortraitToggles) {
                config.ShowPortraitToggles = newVal;
                Persistence.ConfigManager.Save();
            }
        }

        static bool OnUnload(UnityModManager.ModEntry modEntry) {
            try {
                UI.PortraitToggleOverlay.Cleanup();
                if (saveLoadWatcher != null) EventBus.Unsubscribe(saveLoadWatcher);
                UI.TacticsPanel.Uninstall();
                harmony.UnpatchAll(modEntry.Info.Id);
            } finally {
                Logging.DebugLog.Shutdown();
            }
            return true;
        }

        // === Thin-wrapper API for legacy callers ===
        // All existing Main.Log/DebugLog/Debug/Error calls delegate to Log.Engine
        // until they get migrated to the proper category in later tasks.

        public static void Log(string msg) {
            Logging.Log.Engine.Info(msg);
            ModEntry?.Logger?.Log(msg);
        }

        [System.Diagnostics.Conditional("DEBUG")]
        public static void Debug(string msg) => Logging.Log.Engine.Debug(msg);

        public static void DebugLog(string msg) {
            if (Persistence.ConfigManager.Current.DebugLogging)
                Logging.Log.Engine.Debug(msg);
        }

        public static void Error(string msg) {
            Logging.Log.Engine.Error(msg);
        }

        public static void Error(Exception ex, string context = null) {
            Logging.Log.Engine.Error(ex, context);
        }

        class SaveLoadWatcher : IAreaHandler {
            public void OnAreaDidLoad() {
                Persistence.ConfigManager.Reset();
                Engine.TacticsEvaluator.Reset();
                Logging.Log.Game.Info("Area loaded — config and evaluator state reset");
            }
            public void OnAreaBeginUnloading() { }
        }
    }
}
