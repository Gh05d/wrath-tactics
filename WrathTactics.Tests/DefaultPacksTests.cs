using System.Collections.Generic;
using System.IO;
using System.Linq;
using WrathTactics.Engine;
using WrathTactics.Models;
using WrathTactics.Persistence;
using Xunit;

namespace WrathTactics.Tests {
    public class DefaultPacksTests {
        static string TempDir() {
            var dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            return dir;
        }

        static TacticsPack Pack(string id, params string[] presetIds) => new TacticsPack {
            Id = id,
            Name = id,
            PresetIds = new List<string>(presetIds),
        };

        static bool Always(string id) => true;

        // --- Shipped data ---

        [Fact]
        public void Default_preset_ids_are_unique() {
            var ids = DefaultPresets.Build().Select(p => p.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }

        [Fact]
        public void Default_pack_ids_and_names_are_unique() {
            var packs = DefaultPacks.Build();
            Assert.Equal(packs.Count, packs.Select(p => p.Id).Distinct().Count());
            Assert.Equal(packs.Count, packs.Select(p => p.Name).Distinct().Count());
        }

        [Fact]
        public void Every_default_pack_member_is_a_default_preset() {
            var presetIds = new HashSet<string>(DefaultPresets.Build().Select(p => p.Id));
            foreach (var pack in DefaultPacks.Build()) {
                Assert.NotEmpty(pack.PresetIds);
                Assert.Equal(pack.PresetIds.Count, pack.PresetIds.Distinct().Count());
                foreach (var id in pack.PresetIds)
                    Assert.True(presetIds.Contains(id), $"pack '{pack.Name}' lists unknown preset '{id}'");
            }
        }

        [Fact]
        public void Every_new_default_preset_is_used_by_a_pack() {
            // The six presets that predate the packs may stand alone; everything added
            // with the packs exists to be a pack member.
            var standalone = new HashSet<string> { "default-channel-vs-undead" };
            var used = new HashSet<string>(DefaultPacks.Build().SelectMany(p => p.PresetIds));
            foreach (var preset in DefaultPresets.Build())
                Assert.True(used.Contains(preset.Id) || standalone.Contains(preset.Id),
                    $"default preset '{preset.Id}' is in no pack");
        }

        [Fact]
        public void Default_pack_colours_are_inside_the_palette() {
            foreach (var pack in DefaultPacks.Build())
                Assert.InRange(pack.ColorIndex, 0, 5);
        }

        // --- Seeding ---

        [Fact]
        public void Seeding_a_fresh_directory_writes_every_pack() {
            var dir = TempDir();
            try {
                int written = PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1"), Pack("b", "p2") }, Always);
                Assert.Equal(2, written);
                Assert.Equal(new[] { "a", "b" }, PackManager.LoadAllFrom(dir).Select(p => p.Id).ToArray());
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void A_deleted_default_pack_is_not_seeded_again() {
            var dir = TempDir();
            try {
                PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1") }, Always);
                Assert.True(PackManager.DeleteFrom(dir, "a"));

                int written = PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1") }, Always);
                Assert.Equal(0, written);
                Assert.Empty(PackManager.LoadAllFrom(dir));
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void An_edited_default_pack_is_not_overwritten() {
            var dir = TempDir();
            try {
                PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1", "p2") }, Always);
                var edited = PackManager.LoadAllFrom(dir).Single();
                edited.Name = "Mine";
                edited.PresetIds.Remove("p2");
                Assert.True(PackManager.SaveTo(dir, edited));

                PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1", "p2") }, Always);
                var loaded = PackManager.LoadAllFrom(dir).Single();
                Assert.Equal("Mine", loaded.Name);
                Assert.Equal(new[] { "p1" }, loaded.PresetIds);
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void A_default_added_in_a_later_version_is_seeded_once() {
            var dir = TempDir();
            try {
                PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1") }, Always);
                int written = PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1"), Pack("b", "p2") }, Always);
                Assert.Equal(1, written);
                Assert.Equal(2, PackManager.LoadAllFrom(dir).Count);
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void Members_whose_preset_is_gone_are_left_out() {
            var dir = TempDir();
            try {
                PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1", "gone", "p2") }, id => id != "gone");
                Assert.Equal(new[] { "p1", "p2" }, PackManager.LoadAllFrom(dir).Single().PresetIds);
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void A_pack_with_no_member_left_is_skipped_for_good() {
            var dir = TempDir();
            try {
                Assert.Equal(0, PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "gone") }, id => false));
                // The preset coming back later must not make the pack appear out of nowhere.
                Assert.Equal(0, PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "gone") }, Always));
                Assert.Empty(PackManager.LoadAllFrom(dir));
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void A_user_pack_file_with_a_default_id_is_kept() {
            var dir = TempDir();
            try {
                var own = Pack("a", "x");
                own.Name = "Own";
                Assert.True(PackManager.SaveTo(dir, own));

                Assert.Equal(0, PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1") }, Always));
                Assert.Equal("Own", PackManager.LoadAllFrom(dir).Single().Name);
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void The_sentinel_is_not_loaded_as_a_pack() {
            var dir = TempDir();
            try {
                PackManager.SeedDefaultsIn(dir, new[] { Pack("a", "p1") }, Always);
                Assert.True(File.Exists(Path.Combine(dir, PackManager.SeedSentinelName)));
                Assert.Single(PackManager.LoadAllFrom(dir));
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
