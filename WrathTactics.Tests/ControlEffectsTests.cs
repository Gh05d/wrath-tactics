using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using WrathTactics.Engine;
using WrathTactics.Localization;
using WrathTactics.Models;
using Xunit;

namespace WrathTactics.Tests {
    public class ControlEffectsTests {
        [Fact]
        public void Persisted_index_is_pinned() {
            Assert.Equal(43, (int)ConditionProperty.IsVisible);
        }

        [Theory]
        [InlineData(true, 1, true)]    // ToCaster: Dominate Person, Command Undead
        [InlineData(true, 0, false)]   // ToNeutrals: pacify effects
        [InlineData(true, 2, false)]   // ToCustom: polymorph / cutscene
        [InlineData(true, -1, true)]   // field unreadable: err towards "controlled"
        [InlineData(false, 1, false)]  // no ChangeFaction component
        public void Dominating_effect_requires_change_faction_to_caster(bool has, int type, bool expected) {
            Assert.Equal(expected, ControlEffects.IsDominatingEffect(has, type, suppressed: false));
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void Charming_effect_is_neutral_to_faction(bool has, bool expected) {
            Assert.Equal(expected, ControlEffects.IsCharmingEffect(has, suppressed: false));
        }

        // Unbreakable Heart suppresses Dominate Person: the buff stays on the unit but is turned off, and the
        // companion is back under control. Counting it kept the freed companion's rules suspended.
        [Fact]
        public void Suppressed_effect_no_longer_controls_the_unit() {
            Assert.False(ControlEffects.IsDominatingEffect(true, 1, suppressed: true));
            Assert.False(ControlEffects.IsDominatingEffect(true, -1, suppressed: true));
            Assert.False(ControlEffects.IsCharmingEffect(true, suppressed: true));
        }

        // Infectious Rage (ChangeFaction ToCustom) turned Seelah and Camellia without a domination buff:
        // the party attacked them as enemies while healing them as allies.
        [Theory]
        [InlineData(true, true, true, false)]    // turned companion: never an opponent
        [InlineData(true, false, false, false)]  // companion on our side
        [InlineData(false, true, false, true)]   // real enemy
        [InlineData(false, false, false, false)] // neutral or summoned helper
        public void Party_member_is_turned_and_never_an_opponent(bool inParty, bool enemy, bool turned, bool opponent) {
            Assert.Equal(turned, ControlEffects.IsTurnedMember(inParty, enemy));
            Assert.Equal(opponent, ControlEffects.IsOpponent(inParty, enemy));
        }

        [Fact]
        public void Condition_keys_include_new_members_appended() {
            var keys = EnumLabels.KeysForHasCondition();
            Assert.Equal("DeathDoor", keys[keys.Count - 3]);
            Assert.Equal("Dominated", keys[keys.Count - 2]);
            Assert.Equal("Charmed", keys[keys.Count - 1]);
        }

        // ImmuneToCondition parses its key to an engine UnitCondition; the faction-flip
        // states have none, so its dropdown must not offer them.
        [Fact]
        public void Faction_flip_keys_stay_out_of_the_engine_condition_list() {
            Assert.DoesNotContain("Dominated", EnumLabels.KeysForCondition());
            Assert.DoesNotContain("Charmed", EnumLabels.KeysForCondition());
            Assert.Equal(EnumLabels.KeysForCondition(),
                EnumLabels.KeysForHasCondition().GetRange(0, EnumLabels.KeysForCondition().Count));
        }

        [Theory]
        [InlineData("en_GB")]
        [InlineData("de_DE")]
        [InlineData("fr_FR")]
        [InlineData("ru_RU")]
        [InlineData("zh_CN")]
        public void New_labels_are_localized(string locale) {
            var pack = LoadLocale(locale);
            foreach (var key in new[] { "enum.condition.Dominated", "enum.condition.Charmed", "enum.property.IsVisible" }) {
                Assert.True(pack.TryGetValue(key, out var value), $"{locale} missing {key}");
                Assert.False(string.IsNullOrWhiteSpace(value), $"{locale} empty {key}");
            }
        }

        static Dictionary<string, string> LoadLocale(string locale) {
            var assembly = typeof(ConditionProperty).Assembly;
            using var stream = assembly.GetManifestResourceStream($"WrathTactics.Localization.{locale}.json");
            Assert.NotNull(stream);
            using var reader = new StreamReader(stream);
            return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
        }
    }
}
