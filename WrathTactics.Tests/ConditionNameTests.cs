using Kingmaker.UnitLogic;
using WrathTactics.Engine;
using WrathTactics.Localization;
using WrathTactics.Models;
using Xunit;

namespace WrathTactics.Tests {
    // HasCondition and ImmuneToCondition share one key → UnitCondition parser and the
    // KeysForCondition dropdown list. A key in the list that the parser does not know would
    // silently evaluate as "not prone / not immune" for every unit.
    public class ConditionNameTests {
        [Fact]
        public void Every_dropdown_key_parses() {
            foreach (var key in EnumLabels.KeysForCondition()) {
                Assert.True(ConditionEvaluator.TryParseConditionName(key, out _), key);
            }
        }

        [Theory]
        [InlineData("Prone", UnitCondition.Prone)]
        [InlineData("prone", UnitCondition.Prone)]
        [InlineData("Confused", UnitCondition.Confusion)]
        [InlineData("Blinded", UnitCondition.Blindness)]
        [InlineData("DeathDoor", UnitCondition.DeathDoor)]
        public void Keys_map_to_engine_conditions(string key, UnitCondition expected) {
            Assert.True(ConditionEvaluator.TryParseConditionName(key, out var cond));
            Assert.Equal(expected, cond);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Poison")]
        public void Unknown_keys_do_not_parse(string key) {
            Assert.False(ConditionEvaluator.TryParseConditionName(key, out _));
        }

        [Fact]
        public void New_properties_append_at_the_end() {
            Assert.Equal(38, (int)ConditionProperty.IsDowned);
            Assert.Equal(39, (int)ConditionProperty.ImmuneToCondition);
            Assert.Equal(40, (int)ConditionProperty.IsFlying);
        }
    }
}
