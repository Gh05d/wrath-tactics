using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using WrathTactics.Models;

namespace WrathTactics.Engine {
    /// <summary>
    /// Spell groups usable as the ability filter of IsBeingCastOnByAlly. The filter stays a single
    /// string in Condition.Value: a 32-char GUID (one spell), empty (any) or "group:&lt;Key&gt;"
    /// (every spell that falls into the group). Not persisted as an enum, so no index to protect.
    /// </summary>
    [Flags]
    public enum AbilityGroup {
        None = 0,
        Healing = 1,
        Control = 2,
        Damage = 4
    }

    internal static class AbilityGroups {
        public const string Prefix = "group:";

        // Control: hard crowd-control and movement denial. Blindness is not in the mask: Flare and
        // Flare Burst carry it but only dazzle. The blinding spells are in ControlSpells instead.
        const SpellDescriptor ControlMask =
            SpellDescriptor.Paralysis | SpellDescriptor.Stun | SpellDescriptor.Sleep
            | SpellDescriptor.Daze | SpellDescriptor.Fear | SpellDescriptor.Compulsion
            | SpellDescriptor.Charm | SpellDescriptor.MovementImpairing
            | SpellDescriptor.Confusion | SpellDescriptor.Petrified | SpellDescriptor.Nauseated;

        /// <summary>
        /// Spells whose main effect is control but whose blueprint has no descriptor in ControlMask.
        /// Variants (Command: Halt, ...) match through their parent.
        /// </summary>
        internal static readonly HashSet<string> ControlSpells = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "f492622e473d34747806bdb39356eb89", // Slow
            "3ec75caee2a44997b90db04f354e0b65", // BloodSlowAbility
            "6b30813c3709fc44b92dc8fd8191f345", // SlowMud
            "feb70aab86cc17f4bb64432c83737ac2", // Command
            "cb15cc8d7a5480648855a23b3ba3f93d", // CommandGreater
            "97b3e5738b5db4e49a0274294d22148e", // HellknightCommandAbility
            "46fd02ad56c35224c9c91c88cd457791", // Blindness
            "71a0b8c29e35c6d4bb8a6d4dd8ccd33c", // BlindnessTiefling
            "e96424f70ff884947b06f41a765b7658", // Sunburst
            "ce7dad2b25acf85429b6c9550787b2d9", // Glitterdust
            "7b6bcd89a12c2954cae7821432c90a7e", // GlitterdustAasimar
            "68a9e6d7256f1354289a39003a46d826", // StinkingCloud
            "91da41b9793a4624797921f221db653c", // ColorSpray
            "b45ef568c664c6643982ba089339dbfc", // ColorSprayOread
            "4b8265132f9c8174f87ce7fa6d0fe47b", // RainbowPattern
            "4dc60d08c6c4d3c47b413904e4de5ff0", // ScintillatingPattern
            "12fb4a4c22549c74d949e2916a2f0b6a", // PhantasmalWeb
            "65e8d23aef5e7784dbeb27b1fca40931", // IcyPrison
            "1852a9393a23d5741b650a1ea7078abc", // IcyPrisonMass
        };

        // Fire, Cold, Electricity, Acid, Sonic. Shown as "Elemental damage"; the key stays "Damage".
        const SpellDescriptor DamageMask = SpellDescriptorOperations.ElementalDescriptors;

        // Heal by descriptor in addition to the name keywords of ActionValidator.ClassifyHeal:
        // RestoreHP / ChannelPositiveHeal are the engine's own flags for HP restoration.
        const SpellDescriptor HealMask = SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal;

        /// <summary>Filter value for a group, e.g. "group:Healing".</summary>
        public static string ToFilter(AbilityGroup group) => Prefix + group;

        public static bool IsGroupFilter(string filter) =>
            !string.IsNullOrEmpty(filter) && filter.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>Parses "group:Healing"; false for GUIDs, empty text, unknown or composite keys.</summary>
        public static bool TryParse(string filter, out AbilityGroup group) {
            group = AbilityGroup.None;
            if (!IsGroupFilter(filter)) return false;
            var key = filter.Substring(Prefix.Length);
            if (key != "Healing" && key != "Control" && key != "Damage") return false;
            return Enum.TryParse(key, false, out group);
        }

        /// <summary>
        /// Groups of a cast at <paramref name="victim"/>. A real variant (Command: Halt) also counts
        /// with its parent's groups. A spontaneous conversion does not: its ConvertedFrom is the
        /// unrelated prepared spell that was given up (Hold Person turned into a Cure).
        /// </summary>
        public static AbilityGroup ClassifyCast(AbilityData ability, UnitEntityData victim) {
            var blueprint = ability?.Blueprint;
            if (blueprint == null) return AbilityGroup.None;
            var groups = Classify(blueprint);
            var source = ability.ConvertedFrom?.Blueprint;
            if (IsVariantOf(blueprint, source)) groups |= Classify(source);
            // Inflict/Harm heal a unit with negative energy affinity; the affinity lookup walks
            // features, so it only runs for those spells.
            if ((groups & AbilityGroup.Healing) == 0
                && ActionValidator.ClassifyHeal(blueprint) == HealEnergyType.Negative
                && ActionValidator.IsNegativeEnergyAffine(victim)) {
                groups |= AbilityGroup.Healing;
            }
            return groups;
        }

        // Asks the source's variant list, not blueprint.Parent: 164 of the game's 837 variants
        // have no Parent or a different one.
        static bool IsVariantOf(BlueprintAbility blueprint, BlueprintAbility source) {
            if (source == null) return false;
            var variants = source.ComponentsArray?.OfType<AbilityVariants>().FirstOrDefault();
            if (variants == null) return false;
            foreach (var variant in variants.Variants) {
                if (variant == blueprint) return true;
            }
            return false;
        }

        /// <summary>
        /// Groups of a blueprint: heal by ClassifyHeal name keywords, control also by ControlSpells,
        /// rest by descriptor bits. A sticky-touch cast counts with the descriptor of the touch it
        /// delivers: Breath of Life itself only carries Cure, its touch carries RestoreHP.
        /// </summary>
        public static AbilityGroup Classify(BlueprintAbility blueprint) {
            if (blueprint == null) return AbilityGroup.None;
            var descriptor = blueprint.SpellDescriptor;
            var touch = blueprint.StickyTouch?.TouchDeliveryAbility;
            if (touch != null) descriptor |= touch.SpellDescriptor;
            return Classify(ActionValidator.ClassifyHeal(blueprint) == HealEnergyType.Positive, descriptor,
                IsControlSpell(blueprint.AssetGuid.ToString(), blueprint.Parent?.AssetGuid.ToString()),
                CanAffectEnemies(blueprint.CanTargetEnemies, blueprint.CanTargetFriends, blueprint.CanTargetPoint));
        }

        /// <summary>
        /// Entangle and its variants are point-only: no unit flag for enemies or friends, yet the
        /// mod casts them at an enemy unit. Friendly area buffs (Blessing of Luck and
        /// Resolve, Mass) are point-castable too, but carry the friends flag.
        /// </summary>
        internal static bool CanAffectEnemies(bool targetsEnemies, bool targetsFriends, bool targetsPoint) =>
            targetsEnemies || (targetsPoint && !targetsFriends);

        /// <summary>
        /// Pure lookup in ControlSpells by the ability's own GUID or that of its variant parent.
        /// </summary>
        internal static bool IsControlSpell(string guid, string parentGuid) =>
            (guid != null && ControlSpells.Contains(guid)) || (parentGuid != null && ControlSpells.Contains(parentGuid));

        /// <summary>
        /// Groups of a cast ability. <paramref name="isPositiveHeal"/> is the name-keyword verdict
        /// (<c>ClassifyHeal == Positive</c>); the descriptor bits come from
        /// <c>BlueprintAbility.SpellDescriptor</c>. An ability that cannot affect enemies (<see cref="CanAffectEnemies"/>) is never
        /// Control: Rage and Blessing of Luck and Resolve carry Compulsion. A spell can be in several groups.
        /// </summary>
        public static AbilityGroup Classify(bool isPositiveHeal, SpellDescriptor descriptor,
            bool isControlSpell = false, bool canAffectEnemies = true) {
            var groups = AbilityGroup.None;
            if (isPositiveHeal || (descriptor & HealMask) != 0) groups |= AbilityGroup.Healing;
            if (canAffectEnemies && (isControlSpell || (descriptor & ControlMask) != 0)) groups |= AbilityGroup.Control;
            if ((descriptor & DamageMask) != 0) groups |= AbilityGroup.Damage;
            return groups;
        }
    }
}
