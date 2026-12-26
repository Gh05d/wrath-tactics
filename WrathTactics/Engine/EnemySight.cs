using System.Collections.Generic;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using UnityEngine;

namespace WrathTactics.Engine {
    /// <summary>Where each unit was last seen, and when (game time). Pure; tested.</summary>
    internal sealed class LastSeenMemory {
        /// <summary>Two rounds: long enough for one busy caster to react, short enough that
        /// a rule does not empty the spellbook onto a place the enemy left long ago.</summary>
        internal const float MemorySeconds = 12f;

        readonly Dictionary<string, KeyValuePair<Vector3, float>> sightings =
            new Dictionary<string, KeyValuePair<Vector3, float>>();

        internal void Record(string id, Vector3 position, float now) =>
            sightings[id] = new KeyValuePair<Vector3, float>(position, now);

        internal bool TryGet(string id, float now, out Vector3 position) {
            position = default;
            if (!sightings.TryGetValue(id, out var seen)) return false;
            float age = now - seen.Value;
            if (age < 0f || age > MemorySeconds) return false;
            position = seen.Key;
            return true;
        }

        internal void Clear() => sightings.Clear();
    }

    /// <summary>
    /// What the party can know about enemies it does not see. The enemy pools hold every enemy in
    /// combat, seen or not, so a rule with "Is visible = No" could read the true position of an
    /// invisible enemy (1.45.0: Glitterdust always hit the right spot). Such a rule now only
    /// matches enemies seen within MemorySeconds and aims at the place of the last sighting.
    /// </summary>
    internal static class EnemySight {
        /// <summary>Game seconds between two passes over the units. The rule tick (3 s by default)
        /// is too coarse: an enemy walks up to 9 m in that time before it vanishes.</summary>
        const float RecordIntervalSeconds = 0.2f;

        static readonly LastSeenMemory memory = new LastSeenMemory();
        static float lastRecord = float.NegativeInfinity;

        static float Now => (float)Game.Instance.Player.GameTime.TotalSeconds;

        /// <summary>Called every frame; records the position of every enemy the party sees in combat.</summary>
        internal static void Update(float now, bool inCombat) {
            if (!inCombat) {
                if (!float.IsNegativeInfinity(lastRecord)) Reset();
                return;
            }
            if (now >= lastRecord && now - lastRecord < RecordIntervalSeconds) return;
            lastRecord = now;
            foreach (var unit in Game.Instance.State.Units) {
                if (!unit.IsInGame || !unit.IsVisibleForPlayer || !ControlEffects.IsOpponent(unit)) continue;
                memory.Record(unit.UniqueId, unit.Position, now);
            }
        }

        internal static void Reset() {
            memory.Clear();
            lastRecord = float.NegativeInfinity;
        }

        /// <summary>The place of the last sighting; false when the party never saw the enemy or lost it too long ago.</summary>
        internal static bool TryGetLastSeen(UnitEntityData enemy, out Vector3 position) =>
            memory.TryGet(enemy.UniqueId, Now, out position);

        /// <summary>The "Is visible" condition for one enemy.</summary>
        internal static bool MatchesVisibility(UnitEntityData enemy, bool wantVisible, bool notEqual) {
            bool visible = enemy.IsVisibleForPlayer;
            return MatchesVisibility(visible, visible || TryGetLastSeen(enemy, out _), wantVisible, notEqual);
        }

        /// <summary>An unseen enemy the party does not know about matches neither Yes nor No.</summary>
        internal static bool MatchesVisibility(bool visible, bool known, bool wantVisible, bool notEqual) {
            if (!visible && !known) return false;
            return (visible == wantVisible) != notEqual;
        }
    }
}
