using UnityEngine;
using WrathTactics.Engine;
using Xunit;

namespace WrathTactics.Tests {
    public class EnemySightTests {
        static readonly Vector3 Spot = new Vector3(3f, 1f, 7f);

        [Fact]
        public void Remembers_the_place_of_the_last_sighting() {
            var memory = new LastSeenMemory();
            memory.Record("e", new Vector3(1f, 0f, 1f), 10f);
            memory.Record("e", Spot, 11f);
            Assert.True(memory.TryGet("e", 12f, out var position));
            Assert.Equal(Spot, position);
        }

        [Fact]
        public void An_enemy_never_seen_has_no_place() {
            var memory = new LastSeenMemory();
            memory.Record("other", Spot, 10f);
            Assert.False(memory.TryGet("e", 10f, out _));
        }

        [Theory]
        [InlineData(LastSeenMemory.MemorySeconds, true)]
        [InlineData(LastSeenMemory.MemorySeconds + 0.1f, false)]
        public void A_sighting_is_forgotten_after_two_rounds(float age, bool known) {
            var memory = new LastSeenMemory();
            memory.Record("e", Spot, 100f);
            Assert.Equal(known, memory.TryGet("e", 100f + age, out _));
        }

        // Loading an earlier save sets the game time back; a sighting "from the future" is another fight's.
        [Fact]
        public void A_sighting_from_the_future_does_not_count() {
            var memory = new LastSeenMemory();
            memory.Record("e", Spot, 100f);
            Assert.False(memory.TryGet("e", 50f, out _));
        }

        [Fact]
        public void Clear_forgets_everything() {
            var memory = new LastSeenMemory();
            memory.Record("e", Spot, 10f);
            memory.Clear();
            Assert.False(memory.TryGet("e", 10f, out _));
        }

        [Theory]
        // visible, known, wantVisible, notEqual, expected
        [InlineData(true, true, true, false, true)]
        [InlineData(true, true, false, false, false)]
        [InlineData(false, true, false, false, true)]   // lost sight of it: "No" matches
        [InlineData(false, true, true, false, false)]
        [InlineData(false, true, true, true, true)]     // != Yes
        [InlineData(false, false, false, false, false)] // never seen: the party can't know it is there
        [InlineData(false, false, true, true, false)]
        [InlineData(true, false, true, false, true)]    // visible right now, not recorded yet
        public void Is_visible_never_reveals_an_unknown_enemy(bool visible, bool known, bool wantVisible, bool notEqual, bool expected) {
            Assert.Equal(expected, EnemySight.MatchesVisibility(visible, known, wantVisible, notEqual));
        }
    }
}
