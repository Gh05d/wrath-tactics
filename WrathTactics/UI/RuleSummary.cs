using System;
using System.Collections.Generic;
using System.Text;
using WrathTactics.Engine;
using WrathTactics.Localization;
using WrathTactics.Models;

namespace WrathTactics.UI {
    /// <summary>
    /// One-line plain-language description of a rule for collapsed and preset-linked cards:
    /// "If Enemy: AC >= 25 then Cast spell: True Strike on Self". Blueprint and unit names come
    /// in as delegates, so the text logic runs without the game.
    /// </summary>
    static class RuleSummary {
        public class Names {
            public Func<string, string> Ability = s => s;    // stored ability key -> display name
            public Func<string, string> Blueprint = s => s;  // buff / resource GUID -> display name
            public Func<string, string> Unit = s => s;       // UniqueId -> character name
            public Func<string, string> Class = s => s;      // class value -> label
        }

        public static int ConditionCount(TacticsRule rule) {
            int n = 0;
            if (rule?.ConditionGroups == null) return 0;
            foreach (var g in rule.ConditionGroups) n += g?.Conditions?.Count ?? 0;
            return n;
        }

        /// <param name="maxConditions">Further conditions collapse into "+N more"; the action is the
        /// part a player looks for, so it must not be pushed off the line.</param>
        public static string Describe(TacticsRule rule, Names names, int maxConditions, Func<string, string> keyword = null) {
            keyword = keyword ?? (s => s);
            string Word(string key) => keyword(key.i18n());
            var sb = new StringBuilder();
            sb.Append(Word("summary.if")).Append(' ');

            int total = ConditionCount(rule), shown = 0;
            if (total == 0) sb.Append("summary.always".i18n());
            else {
                foreach (var g in rule.ConditionGroups) {
                    if (g?.Conditions == null) continue;
                    bool firstInGroup = true;
                    foreach (var c in g.Conditions) {
                        if (shown >= maxConditions) break;
                        if (shown > 0) sb.Append(' ').Append(Word(firstInGroup ? "summary.or" : "summary.and")).Append(' ');
                        sb.Append(DescribeCondition(c, names));
                        firstInGroup = false;
                        shown++;
                    }
                }
                if (total > shown) sb.Append(' ').Append(keyword(Strings.Format("summary.more", total - shown)));
            }

            sb.Append(' ').Append(Word("summary.then")).Append(' ').Append(DescribeAction(rule.Action, names));
            if (rule.Action.Type != ActionType.DoNothing && rule.Action.Type != ActionType.SwitchWeaponSet)
                sb.Append(' ').Append(Word("summary.on")).Append(' ').Append(DescribeTarget(rule.Target, names));
            return sb.ToString();
        }

        internal static string DescribeCondition(Condition c, Names names) {
            string subject = EnumLabels.For(c.Subject);
            if (c.Subject == ConditionSubject.AllyByName && !string.IsNullOrEmpty(c.Value2))
                subject = names.Unit(c.Value2);
            else if (c.Subject == ConditionSubject.AllyCount || c.Subject == ConditionSubject.EnemyCount)
                subject = $"{subject} {Op(c.CountOperator)} {(string.IsNullOrEmpty(c.Value2) ? "1" : c.Value2)}";
            // French and Chinese labels bring their own spacing around the colon; ": " reads fine in all five.
            return $"{subject}: {DescribeProperty(c, names)}";
        }

        static string DescribeProperty(Condition c, Names names) {
            string label = EnumLabels.For(c.Property);
            // On these subjects Value2 is the count or the named ally, never a pin or an amount.
            string extra = c.Subject == ConditionSubject.AllyCount || c.Subject == ConditionSubject.EnemyCount
                || c.Subject == ConditionSubject.AllyByName ? "" : c.Value2 ?? "";
            string pin = extra == "" ? "" : $" ({names.Unit(extra)})";
            string Eq(string value) => $"{label} {(c.Operator == ConditionOperator.NotEqual ? "!=" : "=")} {value}";
            switch (c.Property) {
                case ConditionProperty.HasBuff:             return Eq(names.Blueprint(c.Value));
                case ConditionProperty.HasClass:            return Eq(names.Class(c.Value));
                case ConditionProperty.HasCondition:        return Eq(Keyed("condition", c.Value));
                case ConditionProperty.CreatureType:        return Eq(Keyed("creature_type", c.Value));
                case ConditionProperty.Alignment:           return Eq(Keyed("alignment", c.Value));
                case ConditionProperty.HasDescriptorEffect: return Eq(Keyed("descriptor", c.Value));
                case ConditionProperty.ImmuneToEnergy:      return Eq(Keyed("energy", c.Value));
                case ConditionProperty.WithinRange:
                    return $"{label} {Op(c.Operator)} "
                        + (RangeBrackets.TryParse(c.Value, out var b) ? RangeBrackets.EffectiveLabel(b, c.Operator) : c.Value);
                case ConditionProperty.SpellSlotsAtLevel:
                case ConditionProperty.SpellSlotsAboveLevel:
                    return $"{label} {c.Value} {(extra == "" ? "> 0" : $"{Op(c.Operator)} {extra}")}";
                case ConditionProperty.ImmuneToCondition:   return Eq(Keyed("condition", c.Value));
                // Without an amount: has any resistance (=) or none (!=).
                case ConditionProperty.HasEnergyResistance:
                    return extra == "" ? Eq(Keyed("energy", c.Value))
                        : $"{label} {Keyed("energy", c.Value)} {Op(c.Operator)} {extra}";
                case ConditionProperty.IsBeingCastOnByAlly:
                    if (AbilityGroups.TryParse(c.Value, out var group)) return Eq(EnumLabels.For(group)) + pin;
                    return Eq(string.IsNullOrEmpty(c.Value) ? "placeholder.any_ability".i18n() : names.Ability(c.Value)) + pin;
                case ConditionProperty.Resource:
                    return $"{label} {names.Blueprint(c.Value)} {(extra == "" ? "> 0" : $"{Op(c.Operator)} {extra}")}";
                case ConditionProperty.ABMinusAC:
                    return $"{label} {Op(c.Operator)} {c.Value}{pin}";
                case ConditionProperty.IsTargetingAlly:
                case ConditionProperty.IsTargetedByAlly:
                    return YesNo(label, c) + pin;
                case ConditionProperty.IsDead:
                case ConditionProperty.IsInCombat:
                case ConditionProperty.IsTargetingSelf:
                case ConditionProperty.IsTargetedByEnemy:
                case ConditionProperty.IsSummon:
                case ConditionProperty.IsPet:
                case ConditionProperty.IsDowned:
                case ConditionProperty.IsFlying:
                case ConditionProperty.IsVisible:
                case ConditionProperty.IsFlanked:
                case ConditionProperty.AbilityDamage:
                case ConditionProperty.NegativeLevels:
                case ConditionProperty.WieldsRangedWeapon:
                    return YesNo(label, c);
                default:
                    return $"{label} {Op(c.Operator)} {c.Value}";
            }
        }

        static string DescribeAction(ActionDef a, Names names) {
            string label = EnumLabels.For(a.Type);
            switch (a.Type) {
                case ActionType.CastSpell:
                case ActionType.CastAbility:
                case ActionType.UseItem:
                    return With(label, names.Ability(a.AbilityId));
                case ActionType.ToggleActivatable:
                    return With(label, $"{names.Ability(a.AbilityId)} ({EnumLabels.For(a.ToggleMode)})");
                case ActionType.Heal:
                    return a.HealMode == HealMode.Any ? label : With(label, EnumLabels.For(a.HealMode));
                case ActionType.ThrowSplash:
                    return a.SplashMode == ThrowSplashMode.Any ? label : With(label, EnumLabels.For(a.SplashMode));
                case ActionType.SwitchWeaponSet:
                    return With(label, Strings.Format("weapon_set.label", a.WeaponSetIndex + 1));
                case ActionType.MoveToTarget:
                    return With(label, "action.move.within".i18n() + " " + EnumLabels.For(a.MoveWithin));
                case ActionType.MoveAwayFromTarget:
                    return With(label, "action.move.beyond".i18n() + " " + EnumLabels.For(a.MoveWithin));
                default:
                    return label;
            }
        }

        static string DescribeTarget(TargetDef t, Names names) {
            string label = EnumLabels.For(t.Type);
            if (string.IsNullOrEmpty(t.Filter)) return label;
            switch (t.Type) {
                case TargetType.SpecificAlly:      return names.Unit(t.Filter);
                case TargetType.AllyMissingBuff:   return $"{label}: {names.Blueprint(t.Filter)}";
                case TargetType.AllyWithCondition:
                case TargetType.EnemyCreatureType: return $"{label}: {t.Filter}";
                default:                           return label;
            }
        }

        static string With(string label, string detail) => string.IsNullOrEmpty(detail) ? label : $"{label}: {detail}";

        static string YesNo(string label, Condition c) =>
            // Empty counts as "no", like ConditionEvaluator.ParseBoolValue.
            string.IsNullOrEmpty(c.Value) || string.Equals(c.Value, "false", StringComparison.OrdinalIgnoreCase)
                ? $"{label}: {"bool.no".i18n()}" : label;

        // Falls back to the stored key when a hand-edited value has no label.
        static string Keyed(string type, string value) {
            string key = $"enum.{type}.{value}", text = key.i18n();
            return text == key ? value : text;
        }

        // ASCII: the game font has no ≤ ≥ ≠ (they render as nothing), and the dropdowns use the same signs.
        internal static string Op(ConditionOperator op) {
            switch (op) {
                case ConditionOperator.LessThan:       return "<";
                case ConditionOperator.GreaterThan:    return ">";
                case ConditionOperator.Equal:          return "=";
                case ConditionOperator.NotEqual:       return "!=";
                case ConditionOperator.GreaterOrEqual: return ">=";
                default:                               return "<=";
            }
        }
    }
}
