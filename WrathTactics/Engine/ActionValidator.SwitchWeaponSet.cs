using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using WrathTactics.Logging;

namespace WrathTactics.Engine {
    public static partial class ActionValidator {
        // Bounds-check the target slot and reject if the unit is already on it. The
        // already-on check is load-bearing: without it the rule re-fires every tick and
        // the engine keeps issuing UnitSwitchHandEquipmentSet commands — which, since
        // SwitchWeaponSet doesn't queue a tracker-watched UnitCommand for ActiveRuleTracker
        // in some edge cases, lets lower-priority rules thrash.
        public static bool CanSwitchWeaponSet(UnitEntityData owner, int targetIndex) {
            if (owner?.Body == null) return false;
            var sets = owner.Body.HandsEquipmentSets;
            if (sets == null) return false;
            if (targetIndex < 0 || targetIndex >= sets.Count) {
                Log.Engine.Trace($"CanSwitchWeaponSet: index {targetIndex} out of range (count={sets.Count}) for {owner.CharacterName}");
                return false;
            }
            var current = owner.Body.CurrentHandsEquipmentSet;
            int currentIndex = current != null ? sets.IndexOf(current) : -1;
            if (currentIndex == targetIndex) {
                Log.Engine.Trace($"CanSwitchWeaponSet: {owner.CharacterName} already on set {targetIndex}");
                return false;
            }
            return true;
        }

        /// <summary>True while an own switch to this set is pending or running. The set index only
        /// changes when the command acts, so CanSwitchWeaponSet still says yes; issuing again would
        /// interrupt the running switch and start over.</summary>
        internal static bool SwitchInProgress(UnitEntityData owner, int targetIndex) {
            var slots = owner?.Commands?.Raw;
            int move = (int)UnitCommand.CommandType.Move;
            if (slots == null || move >= slots.Length) return false;
            return slots[move] is UnitSwitchHandEquipmentSet cmd && !cmd.IsFinished
                && cmd.HandEquipmentSetIndex == targetIndex && PlayerCommandGuard.IsOurs(owner, cmd);
        }
    }
}
