using Kingmaker.UnitLogic.Commands.Base;
using WrathTactics.Models;

namespace WrathTactics.Engine {
    /// <summary>
    /// Pure core of the per-rule "Uninterruptible" flag (TacticsRule.Uninterruptible). While
    /// the unit's tracked command was issued by a flagged rule, no other rule may replace it:
    /// the ActiveRuleTracker gate closes for the whole Standard slot (not just rules below),
    /// and the two remaining ways to destroy a Standard command are shut explicitly — a Move
    /// command (paired slot) and a toggle (starts a Standard command). Swift and Free stay
    /// open: Run(Swift) never removes a Standard command, and ActionSlots.CheckConflict
    /// already makes a Swift wait for a pending or approaching Standard command.
    /// </summary>
    internal static class InterruptProtection {
        /// <summary>
        /// Upper bound for the protection, counted from the moment the command was issued.
        /// Stops a command that never starts (walks forever, target unreachable) from locking
        /// the unit out for the rest of the combat. Three rounds covers approach + wind-up.
        /// </summary>
        internal const float MaxProtectedSeconds = 18f;

        internal static bool IsActive(bool ruleFlag, float recordedAtSec, float nowSec) {
            return ruleFlag && nowSec - recordedAtSec <= MaxProtectedSeconds;
        }

        /// <summary>
        /// True when the rule that just executed must be protected for the rest of the same
        /// tick. ActiveRuleTracker only feeds the protection from the next tick on, and a
        /// toggle rule further down passes neither the slot budget nor the cross-slot check.
        /// </summary>
        internal static bool StartsWith(bool ruleFlag, UnitCommand.CommandType? slot, bool commandIssued) {
            return ruleFlag && commandIssued && ActionSlots.IsGated(slot);
        }

        /// <summary>
        /// Rule kinds that would replace the protected Standard command without going
        /// through the Standard priority gate: Move commands and switching a toggle on, which
        /// may start a UnitActivateAbility. Switching one off issues no command
        /// (IL: ActivatableAbility.OnDidTurnOff).
        /// </summary>
        internal static bool Blocks(ActionType type, UnitCommand.CommandType? slot, ToggleMode toggleMode) {
            return (type == ActionType.ToggleActivatable && toggleMode == ToggleMode.On)
                || slot == UnitCommand.CommandType.Move;
        }

        /// <summary>
        /// Exclusive priority limit for a Standard-slot rule: 0 (every rule waits) while a
        /// command is protected. DoNothing only claims Standard for bookkeeping and cancels
        /// nothing, so it keeps the normal limit and still stops the rules below it.
        /// </summary>
        internal static int GateLimit(ActionType type, int normalLimit, bool isProtected) {
            return isProtected && type != ActionType.DoNothing ? 0 : normalLimit;
        }

        /// <summary>
        /// Action types that can issue a Standard command worth protecting; the rule editor
        /// shows the checkbox only for these.
        /// </summary>
        internal static bool AppliesTo(ActionType type) {
            return ActionSlots.IssuesAnimatedCommand(type);
        }
    }
}
