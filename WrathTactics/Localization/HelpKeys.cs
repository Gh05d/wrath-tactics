using WrathTactics.Models;

namespace WrathTactics.Localization {
    /// <summary>
    /// Locale key of the tooltip text per enum value. Values that work the same way share one
    /// text (all "Enemy: lowest X" picks). LocalizationParityTests walks every enum value, so a
    /// new member without a help text fails the tests.
    /// Text format: "explanation|example", the example is optional.
    /// </summary>
    public static class HelpKeys {
        public static string For(ConditionSubject v) {
            switch (v) {
                case ConditionSubject.Self:       return "help.subject.self";
                case ConditionSubject.Ally:       return "help.subject.ally";
                case ConditionSubject.AllyCount:  return "help.subject.ally_count";
                case ConditionSubject.AllyByName: return "help.subject.ally_by_name";
                case ConditionSubject.Enemy:      return "help.subject.enemy";
                case ConditionSubject.EnemyCount: return "help.subject.enemy_count";
                case ConditionSubject.Combat:     return "help.subject.combat";
                case ConditionSubject.EnemyBiggestThreat:
                case ConditionSubject.EnemyLowestThreat: return "help.subject.enemy_threat";
                default: return v.ToString().StartsWith("Enemy") ? "help.subject.enemy_pick" : $"help.subject.{v}";
            }
        }

        public static string For(ConditionProperty v) => $"help.property.{v}";
        public static string For(ActionType v) => $"help.action.{v}";

        public static string For(TargetType v) {
            switch (v) {
                case TargetType.Self:                    return "help.target.self";
                case TargetType.AllyLowestHp:            return "help.target.ally_lowest_hp";
                case TargetType.AllyWithCondition:       return "help.target.ally_with_condition";
                case TargetType.AllyMissingBuff:         return "help.target.ally_missing_buff";
                case TargetType.ConditionTarget:         return "help.target.condition_target";
                case TargetType.ConditionTargetAlly:     return "help.target.condition_target_ally";
                case TargetType.PointAtSelf:             return "help.target.point_self";
                case TargetType.PointAtConditionTarget:  return "help.target.point_condition";
                case TargetType.SpecificAlly:            return "help.target.specific_ally";
                case TargetType.EnemyMostEnemyNeighbors: return "help.target.enemy_cluster";
                case TargetType.AllyMostAllyNeighbors:   return "help.target.ally_cluster";
                default: return v.ToString().StartsWith("Enemy") ? "help.target.enemy_pick" : $"help.target.{v}";
            }
        }
    }
}
