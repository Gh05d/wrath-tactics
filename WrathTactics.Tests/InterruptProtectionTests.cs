using Kingmaker.UnitLogic.Commands.Base;
using Newtonsoft.Json;
using WrathTactics.Engine;
using WrathTactics.Models;
using Xunit;

namespace WrathTactics.Tests {
    public class InterruptProtectionTests {
        [Fact]
        public void unflagged_rule_is_never_protected() {
            Assert.False(InterruptProtection.IsActive(false, 100f, 101f));
        }

        [Fact]
        public void flagged_rule_is_protected_right_after_issue() {
            Assert.True(InterruptProtection.IsActive(true, 100f, 100f));
            Assert.True(InterruptProtection.IsActive(true, 100f, 103f));
        }

        [Fact]
        public void protection_ends_at_the_time_cap() {
            Assert.True(InterruptProtection.IsActive(true, 100f, 100f + InterruptProtection.MaxProtectedSeconds));
            Assert.False(InterruptProtection.IsActive(true, 100f, 100.1f + InterruptProtection.MaxProtectedSeconds));
        }

        [Fact]
        public void move_rules_and_toggles_are_blocked() {
            Assert.True(InterruptProtection.Blocks(ActionType.MoveToTarget, UnitCommand.CommandType.Move, ToggleMode.On));
            Assert.True(InterruptProtection.Blocks(ActionType.CastAbility, UnitCommand.CommandType.Move, ToggleMode.On));
            Assert.True(InterruptProtection.Blocks(ActionType.ToggleActivatable, null, ToggleMode.On));
        }

        [Fact]
        public void weapon_switch_is_blocked_through_the_move_slot() {
            var slot = ActionSlots.Classify(ActionType.SwitchWeaponSet, null);
            Assert.Equal(UnitCommand.CommandType.Move, slot);
            Assert.True(InterruptProtection.Blocks(ActionType.SwitchWeaponSet, slot, ToggleMode.On));
        }

        [Fact]
        public void protection_starts_with_the_standard_command_of_a_flagged_rule() {
            Assert.True(InterruptProtection.StartsWith(true, UnitCommand.CommandType.Standard, true));
            Assert.False(InterruptProtection.StartsWith(false, UnitCommand.CommandType.Standard, true));
            // No command in flight (inventory item, thrown flask): nothing to protect.
            Assert.False(InterruptProtection.StartsWith(true, UnitCommand.CommandType.Standard, false));
            Assert.False(InterruptProtection.StartsWith(true, UnitCommand.CommandType.Swift, true));
            Assert.False(InterruptProtection.StartsWith(true, UnitCommand.CommandType.Move, true));
            Assert.False(InterruptProtection.StartsWith(true, null, true));
        }

        [Fact]
        public void swift_free_and_standard_rules_are_not_blocked_here() {
            // Standard is held back by the tracker gate, Swift/Free cannot remove a Standard command.
            Assert.False(InterruptProtection.Blocks(ActionType.CastSpell, UnitCommand.CommandType.Swift, ToggleMode.On));
            Assert.False(InterruptProtection.Blocks(ActionType.CastAbility, UnitCommand.CommandType.Free, ToggleMode.On));
            Assert.False(InterruptProtection.Blocks(ActionType.CastSpell, UnitCommand.CommandType.Standard, ToggleMode.On));
        }

        [Fact]
        public void switching_a_toggle_off_is_not_blocked() {
            Assert.False(InterruptProtection.Blocks(ActionType.ToggleActivatable, null, ToggleMode.Off));
        }

        [Theory]
        [InlineData(ActionType.CastSpell, 3, false, 3)]
        [InlineData(ActionType.CastSpell, 3, true, 0)]
        [InlineData(ActionType.AttackTarget, int.MaxValue, true, 0)]
        [InlineData(ActionType.DoNothing, 3, true, 3)]
        public void protection_closes_the_gate_except_for_DoNothing(ActionType type, int normal, bool isProtected, int expected) {
            Assert.Equal(expected, InterruptProtection.GateLimit(type, normal, isProtected));
        }

        [Theory]
        [InlineData(ActionType.CastSpell, true)]
        [InlineData(ActionType.CastAbility, true)]
        [InlineData(ActionType.UseItem, true)]
        [InlineData(ActionType.AttackTarget, true)]
        [InlineData(ActionType.Heal, true)]
        [InlineData(ActionType.ToggleActivatable, false)]
        [InlineData(ActionType.DoNothing, false)]
        [InlineData(ActionType.ThrowSplash, false)]
        [InlineData(ActionType.SwitchWeaponSet, false)]
        [InlineData(ActionType.MoveToTarget, false)]
        [InlineData(ActionType.MoveAwayFromTarget, false)]
        public void checkbox_is_offered_where_it_has_an_effect(ActionType type, bool expected) {
            Assert.Equal(expected, InterruptProtection.AppliesTo(type));
        }

        [Fact]
        public void resolve_reports_the_active_index() {
            var globals = new System.Collections.Generic.List<TacticsRule> { new TacticsRule { Id = "a" }, new TacticsRule { Id = "b" } };
            var chars = new System.Collections.Generic.List<TacticsRule>();
            Assert.Equal(1, ActiveRuleTracker.Resolve(RuleListSource.Global, "b", globals, chars).ActiveIndex);
            Assert.Equal(-1, ActiveRuleTracker.Resolve(RuleListSource.Global, "zz", globals, chars).ActiveIndex);
        }

        [Fact]
        public void json_field_defaults_to_false_and_round_trips() {
            Assert.False(JsonConvert.DeserializeObject<TacticsRule>("{}").Uninterruptible);
            var rule = JsonConvert.DeserializeObject<TacticsRule>("{\"Uninterruptible\":true}");
            Assert.True(rule.Uninterruptible);
            Assert.Contains("\"Uninterruptible\":true", JsonConvert.SerializeObject(rule));
        }
    }
}
