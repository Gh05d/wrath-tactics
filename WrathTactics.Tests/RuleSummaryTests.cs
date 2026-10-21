using System.Collections.Generic;
using WrathTactics.Localization;
using WrathTactics.Models;
using WrathTactics.UI;
using UnityEngine;
using Xunit;

namespace WrathTactics.Tests {
    public class RuleSummaryTests {
        public RuleSummaryTests() {
            Strings.Initialise();
            Strings.LocaleForTests = Kingmaker.Localization.Shared.Locale.enGB;
        }

        static readonly RuleSummary.Names Names = new RuleSummary.Names { Ability = _ => "Hold Person", Unit = _ => "Linzi" };

        static TacticsRule Rule(ActionType action, TargetType target, params ConditionGroup[] groups) => new TacticsRule {
            ConditionGroups = new List<ConditionGroup>(groups),
            Action = new ActionDef { Type = action, AbilityId = "x" },
            Target = new TargetDef { Type = target },
        };

        static ConditionGroup Group(params Condition[] c) => new ConditionGroup { Conditions = new List<Condition>(c) };

        static Condition Cond(ConditionSubject s, ConditionProperty p, ConditionOperator op, string v, string v2 = "") =>
            new Condition { Subject = s, Property = p, Operator = op, Value = v, Value2 = v2 };

        [Fact]
        public void No_conditions_reads_as_always() =>
            Assert.Equal("If always then Attack target on Enemy: highest threat",
                RuleSummary.Describe(Rule(ActionType.AttackTarget, TargetType.EnemyHighestThreat), Names, 2));

        [Fact]
        public void Groups_are_joined_with_or_and_rows_with_and() {
            var rule = Rule(ActionType.Heal, TargetType.ConditionTarget,
                Group(Cond(ConditionSubject.Ally, ConditionProperty.HpPercent, ConditionOperator.LessThan, "35"),
                      Cond(ConditionSubject.Ally, ConditionProperty.IsPet, ConditionOperator.Equal, "false")),
                Group(Cond(ConditionSubject.Self, ConditionProperty.HpPercent, ConditionOperator.LessOrEqual, "50")));
            Assert.Equal("If Ally: HP% < 35 and Ally: Is pet: No or Self: HP% <= 50 then Heal on Condition target",
                RuleSummary.Describe(rule, Names, 9));
        }

        [Theory]
        [InlineData("", "Is pet: No")]
        [InlineData("false", "Is pet: No")]
        [InlineData("true", "Is pet")]
        public void Yes_no_reads_like_it_evaluates(string value, string expected) =>
            Assert.Equal($"If Ally: {expected} then Heal on Condition target",
                RuleSummary.Describe(Rule(ActionType.Heal, TargetType.ConditionTarget,
                    Group(Cond(ConditionSubject.Ally, ConditionProperty.IsPet, ConditionOperator.Equal, value))), Names, 9));

        [Fact]
        public void Surplus_conditions_are_counted_and_the_action_stays() {
            var c = Cond(ConditionSubject.Enemy, ConditionProperty.AC, ConditionOperator.GreaterOrEqual, "25");
            Assert.Equal("If Enemy: AC >= 25 and Enemy: AC >= 25 +2 more then Cast spell: Hold Person on Condition target",
                RuleSummary.Describe(Rule(ActionType.CastSpell, TargetType.ConditionTarget, Group(c, c, c), Group(c)), Names, 2));
        }

        [Fact]
        public void Second_value_is_read_per_subject_and_property() {
            Assert.Equal("Enemy count >= 3: HP% < 50", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.EnemyCount, ConditionProperty.HpPercent, ConditionOperator.LessThan, "50", "3"), Names));
            Assert.Equal("Linzi: Is dead", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.AllyByName, ConditionProperty.IsDead, ConditionOperator.Equal, "true", "id"), Names));
            Assert.Equal("Enemy: Targeting ally (Linzi)", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.Enemy, ConditionProperty.IsTargetingAlly, ConditionOperator.Equal, "true", "id"), Names));
        }

        [Fact]
        public void Is_visible_reads_as_yes_no() =>
            Assert.Equal("Enemy: Is visible: No", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.Enemy, ConditionProperty.IsVisible, ConditionOperator.Equal, "false"), Names));

        [Fact]
        public void A_count_is_not_mistaken_for_an_ally_or_an_amount() {
            Assert.Equal("Enemy count >= 3: Hit margin (AB – AC) >= -10", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.EnemyCount, ConditionProperty.ABMinusAC, ConditionOperator.GreaterOrEqual, "-10", "3"), Names));
            Assert.Equal("Ally count >= 2: Resource rage > 0", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.AllyCount, ConditionProperty.Resource, ConditionOperator.LessThan, "rage", "2"), Names));
        }

        [Fact]
        public void Energy_resistance_and_slots_show_their_optional_amount() {
            Assert.Equal("Enemy: Resists energy = Fire", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.Enemy, ConditionProperty.HasEnergyResistance, ConditionOperator.Equal, "Fire"), Names));
            Assert.Equal("Enemy: Resists energy Fire >= 20", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.Enemy, ConditionProperty.HasEnergyResistance, ConditionOperator.GreaterOrEqual, "Fire", "20"), Names));
            Assert.Equal("Self: Spell slots at level 3 >= 2", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.Self, ConditionProperty.SpellSlotsAtLevel, ConditionOperator.GreaterOrEqual, "3", "2"), Names));
        }

        [Theory]
        [InlineData("group:Healing", ConditionOperator.NotEqual, "", "!= Healing")]
        [InlineData("group:Control", ConditionOperator.Equal, "id", "= Control (Linzi)")]
        [InlineData("group:Damage", ConditionOperator.Equal, "", "= Elemental damage")]
        [InlineData("", ConditionOperator.Equal, "", "= (any spell or ability)")]
        [InlineData("aaaa0000000000000000000000000001", ConditionOperator.Equal, "", "= Hold Person")]
        public void Cast_filter_reads_as_group_or_spell(string value, ConditionOperator op, string pin, string expected) =>
            Assert.Equal($"Ally: Cast on it by ally {expected}", RuleSummary.DescribeCondition(
                Cond(ConditionSubject.Ally, ConditionProperty.IsBeingCastOnByAlly, op, value, pin), Names));

        static readonly Rect Area = new Rect(-500, -300, 1000, 600);
        static readonly Vector2 Size = new Vector2(400, 150);

        [Fact]
        public void Tooltip_opens_right_below_the_cursor_when_there_is_room() =>
            Assert.Equal(new Vector2(20, -20), TooltipPlacement.Place(Area, Size, 0, 20, 0, 20));

        [Theory]
        [InlineData(480, 0)] [InlineData(480, -290)] [InlineData(-490, 295)] [InlineData(0, -290)]
        public void Tooltip_stays_on_screen_and_off_the_cursor(float x, float y) {
            var p = TooltipPlacement.Place(Area, Size, x, x + 20, y, 20);
            var sheet = new Rect(p.x, p.y - Size.y, Size.x, Size.y);
            Assert.True(sheet.xMin >= Area.xMin && sheet.xMax <= Area.xMax && sheet.yMin >= Area.yMin && sheet.yMax <= Area.yMax);
            Assert.False(sheet.Contains(new Vector2(x, y)) && sheet.xMax > x && sheet.yMin < y && sheet.xMin < x);
        }
    }
}
