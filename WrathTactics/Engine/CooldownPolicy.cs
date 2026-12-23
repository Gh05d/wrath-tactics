using WrathTactics.Models;

namespace WrathTactics.Engine {
    internal static class CooldownPolicy {
        /// <summary>
        /// "Do nothing" has no cooldown: it is a blocker that must hold in every tick its
        /// conditions match. With the default of one round it stopped the rules below it for a
        /// single tick and then let them fire for six seconds. A stored value is ignored.
        /// </summary>
        public static bool HasCooldown(ActionType type) {
            return type != ActionType.DoNothing;
        }

        public static float CooldownSeconds(ActionType type, int rounds) {
            return HasCooldown(type) ? rounds * 6f : 0f;
        }

        /// <summary>
        /// Pure decision for the "once per combat" rule flag. Blocks only while in combat, when the
        /// flag is set and the rule already fired for this unit at or after the current combat's
        /// start. A firing from before the combat started (previous combat, out of combat) does not
        /// count, so the rule is armed again for every new combat.
        /// </summary>
        public static bool BlockedByOncePerCombat(bool oncePerCombat, bool inCombat, bool hasFired, float lastFiredSec, float combatStartSec) {
            return oncePerCombat && inCombat && hasFired && lastFiredSec >= combatStartSec;
        }
    }
}
