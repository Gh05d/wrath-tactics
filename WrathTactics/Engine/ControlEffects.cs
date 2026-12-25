using System.Reflection;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.FactLogic;
using WrathTactics.Logging;

namespace WrathTactics.Engine {
    /// <summary>
    /// Detects mind-control effects (Dominated / Charmed) on a unit. The game has no
    /// UnitCondition for either: both are buffs whose components flip the unit's faction.
    /// IL/blueprint facts (Assembly-CSharp + blueprints.zip, 1.34.0):
    ///   Dominate Person / Command Undead / Vampire Dominate / Witch Animal Servant:
    ///     buff with ChangeFaction, m_Type = ToCaster (ChangeType: ToNeutrals 0, ToCaster 1, ToCustom 2).
    ///   Charm (9dc29118...): buff with NeutralToFaction(Player) — the unit stops being hostile.
    /// ChangeFaction.m_Type and its ChangeType enum are private, hence one cached reflection read.
    /// The party list (Player.PartyAndPets) keeps a dominated companion: ChangeFaction only
    /// switches faction + group (IL OnTurnOn), it never touches party membership.
    /// A suppressed buff (Unbreakable Heart on Dominate Person) does not count: the game keeps the
    /// fact in Buffs.RawFacts but turns it off, and ChangeFaction.OnTurnOff gives the unit back.
    /// A party member can also turn hostile without a master: Infectious Rage carries ChangeFaction
    /// ToCustom with a faction that fights everyone. ToCustom alone proves nothing (Raging and the
    /// polymorphs use it too), so party members are judged by the result: IsTurned.
    /// </summary>
    internal static class ControlEffects {
        internal const int ChangeTypeToCaster = 1;

        static readonly FieldInfo ChangeTypeField =
            typeof(ChangeFaction).GetField("m_Type", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Pure classification of one buff's faction components. A ChangeFaction buff counts as
        /// Dominated only for ToCaster (the unit fights for the caster); ToNeutrals (pacify)
        /// and ToCustom (polymorph/cutscene/rage effects) do not. changeType is -1 when the
        /// private field could not be read: then any ChangeFaction counts, as the safer
        /// reading of "someone else controls this unit".
        /// </summary>
        internal static bool IsDominatingEffect(bool hasChangeFaction, int changeType, bool suppressed) {
            if (!hasChangeFaction || suppressed) return false;
            return changeType < 0 || changeType == ChangeTypeToCaster;
        }

        internal static bool IsCharmingEffect(bool hasNeutralToFaction, bool suppressed) {
            return hasNeutralToFaction && !suppressed;
        }

        /// <summary>A party member who currently counts as the player's enemy, whatever effect did it.</summary>
        internal static bool IsTurnedMember(bool inParty, bool playersEnemy) => inParty && playersEnemy;

        /// <summary>A real opponent: the player's enemy, but not a turned party member.</summary>
        internal static bool IsOpponent(bool inParty, bool playersEnemy) => playersEnemy && !inParty;

        static bool InParty(UnitEntityData unit) => Game.Instance.Player.PartyAndPets.Contains(unit);

        internal static bool IsTurned(UnitEntityData unit) {
            if (unit == null || !unit.IsPlayersEnemy || !IsTurnedMember(InParty(unit), true)) return false;
            Log.Engine.Trace($"ControlEffects: {unit.CharacterName} turned against the party");
            return true;
        }

        /// <summary>Faction test of every enemy pool. A turned companion is never a target of enemy rules.</summary>
        internal static bool IsOpponent(UnitEntityData unit) {
            return unit != null && unit.IsPlayersEnemy && IsOpponent(InParty(unit), true);
        }

        /// <summary>HasCondition "Dominated" and the rule gate: a domination buff, or a turned party member.</summary>
        internal static bool IsUnderForeignControl(UnitEntityData unit) => IsDominated(unit) || IsTurned(unit);

        internal static bool IsDominated(UnitEntityData unit) {
            if (unit?.Buffs == null) return false;
            foreach (var buff in unit.Buffs.RawFacts) {
                var cf = buff.Blueprint?.GetComponent<ChangeFaction>();
                if (cf == null) continue;
                int type = ChangeTypeField != null ? (int)ChangeTypeField.GetValue(cf) : -1;
                if (!IsDominatingEffect(true, type, buff.IsSuppressed)) continue;
                Log.Engine.Trace($"ControlEffects: {unit.CharacterName} dominated by '{buff.Blueprint.name}' (ChangeFaction type={type})");
                return true;
            }
            return false;
        }

        internal static bool IsCharmed(UnitEntityData unit) {
            if (unit?.Buffs == null) return false;
            foreach (var buff in unit.Buffs.RawFacts) {
                if (!IsCharmingEffect(buff.Blueprint?.GetComponent<NeutralToFaction>() != null, buff.IsSuppressed)) continue;
                Log.Engine.Trace($"ControlEffects: {unit.CharacterName} charmed by '{buff.Blueprint.name}' (NeutralToFaction)");
                return true;
            }
            return false;
        }
    }
}
