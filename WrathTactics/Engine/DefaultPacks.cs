using System.Collections.Generic;
using WrathTactics.Models;

namespace WrathTactics.Engine {
    /// <summary>
    /// Built-in rule packs, seeded once via PackRegistry.Reload (sentinel
    /// {ModPath}/Packs/.seeded-defaults, same contract as the default presets: a deleted
    /// pack stays deleted, an edited one stays edited, a pack added in a later version
    /// slots in once). Members are DefaultPresets ids; PresetIds order is the rule order
    /// a pack is applied in, i.e. the priority.
    ///
    /// Names stay English for the same reason as in DefaultPresets (no i18n at Main.Load).
    /// Rules whose spell a character lacks are skipped by the validator, so a class pack
    /// on the wrong character is harmless.
    /// </summary>
    public static class DefaultPacks {
        public static List<TacticsPack> Build() {
            return new List<TacticsPack> {
                Pack("default-pack-survival-basics", "Survival Basics", 1,
                    "default-emergency-self-heal",
                    "default-patch-up-after-combat",
                    "default-counter-swarms",
                    "default-coup-de-grace"),
                Pack("default-pack-party-healer", "Party Healer", 5,
                    "default-breath-of-life",
                    "default-emergency-self-heal",
                    "default-party-channel-heal",
                    "default-heal-wounded-ally",
                    "default-lesser-restoration",
                    "default-heal-party-after-combat"),
                Pack("default-pack-frontliner", "Frontliner", 0,
                    "default-emergency-self-heal",
                    "default-coup-de-grace",
                    "default-smite-evil",
                    "default-intercept-attacker",
                    "default-attack-highest-threat"),
                Pack("default-pack-archer", "Archer", 3,
                    "default-keep-distance",
                    "default-finish-weakened",
                    "default-focus-casters",
                    "default-focus-archers"),
                Pack("default-pack-blaster-control", "Blaster & Control", 4,
                    "default-mirror-image",
                    "default-opening-fireball",
                    "default-haste",
                    "default-hold-person",
                    "default-slow"),
            };
        }

        static TacticsPack Pack(string id, string name, int colorIndex, params string[] presetIds) =>
            new TacticsPack {
                Id = id,
                Name = name,
                ColorIndex = colorIndex,
                PresetIds = new List<string>(presetIds),
            };
    }
}
