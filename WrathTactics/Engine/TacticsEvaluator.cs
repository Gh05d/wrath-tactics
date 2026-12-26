using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Controllers.Combat;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using WrathTactics.Compatibility;
using WrathTactics.Logging;
using WrathTactics.Models;
using WrathTactics.Persistence;

namespace WrathTactics.Engine {
    public static class TacticsEvaluator {
        static float lastTickTime;
        static float lastTickRealTime = float.NegativeInfinity;
        static float combatStartTime;
        static bool wasInCombat;
        static bool forceNextTick;
        static int tickCounter;

        // Per-rule cooldown tracking: (unitId, ruleId) -> last fire game time
        static readonly Dictionary<(string, string), float> cooldowns = new Dictionary<(string, string), float>();

        /// <summary>
        /// Evaluate on the next Update instead of waiting for the interval. Raised by
        /// CommandDiagnostics when a command WE issued ends: the party AI reacts to a free
        /// slot within a frame (its default action started 37 ms after Cackle ended on the
        /// deck), a 3 s poll cannot compete for the standard action. With the reactive
        /// tick our next rule is issued in the same window, so rules win over the
        /// right-click default action and cast → cackle → cast chains run back to back.
        /// Bounded by the number of own command ends, i.e. a few per unit per round.
        /// </summary>
        /// <summary>Floor between reactive ticks. Insurance against any future path that
        /// ends own commands faster than they can act — at worst the evaluator then runs
        /// twice a second instead of once per frame.</summary>
        internal const float ReactiveTickMinSpacingSeconds = 0.5f;
        static float lastReactiveTickTime;

        public static void RequestTick(string reason) {
            if (forceNextTick) return;
            float now = (float)Game.Instance.Player.GameTime.TotalSeconds;
            if (now - lastReactiveTickTime < ReactiveTickMinSpacingSeconds) {
                Log.Engine.Trace($"  reactive tick suppressed ({now - lastReactiveTickTime:F2}s since last): {reason}");
                return;
            }
            lastReactiveTickTime = now;
            forceNextTick = true;
            Log.Engine.Trace($"  reactive tick requested: {reason}");
        }

        /// <summary>
        /// Party-AI attacks a ready rule is waiting for (see HasCrossSlotConflict). A full
        /// attack fills the whole round and the next one lands its first swing as little as
        /// 70 ms later (deck 2026-12-16), so polling misses the gap between the two. The end
        /// of the awaited attack therefore triggers the evaluation itself.
        /// </summary>
        static readonly HashSet<UnitCommand> awaitedAttacks = new HashSet<UnitCommand>();

        /// <summary>Unit id → game time of the last auto-attack a rule cancelled (ActionSlots.MayCancelAttack).</summary>
        static readonly Dictionary<string, float> attackCancelled = new Dictionary<string, float>();

        /// <summary>Called for every ended command. No ReactiveTickMinSpacing here: each
        /// awaited attack has acted and ends once, so this cannot loop, and a suppressed
        /// request would cost the waiting rule a whole round.</summary>
        internal static void OnCommandEnded(UnitCommand command, string reason) {
            if (awaitedAttacks.Count == 0 || !awaitedAttacks.Remove(command)) return;
            if (forceNextTick || !Game.Instance.Player.IsInCombat) return;
            forceNextTick = true;
            Log.Engine.Trace($"  reactive tick requested: awaited {reason}");
        }

        public static void Tick(float gameTimeSec) {
            bool inCombat = Game.Instance.Player.IsInCombat;
            EnemySight.Update(gameTimeSec, inCombat);

            // Combat-end transition: log + reset the foreign-command tracker. The legacy
            // RunPostCombatCleanup single-pass is gone — the next regular tick handles
            // cleanup with cooldowns honored.
            if (!inCombat && wasInCombat) {
                wasInCombat = false;
                awaitedAttacks.Clear();
                attackCancelled.Clear();
                PlayerCommandGuard.Reset();
                ActiveRuleTracker.Reset();
                Log.Engine.Info("Combat ended");
            }

            // Combat-start transition.
            if (inCombat && !wasInCombat) {
                wasInCombat = true;
                combatStartTime = gameTimeSec;
                // Fire the first combat tick immediately instead of waiting up to
                // TickIntervalSeconds — otherwise the party stands around for the
                // remainder of the previous tick window after combat begins.
                forceNextTick = true;
                PlayerCommandGuard.Reset();
                ActiveRuleTracker.Reset();
                Log.Engine.Info("Combat started");
                var partyNames = new List<string>();
                foreach (var u in Game.Instance.Player.PartyAndPets) {
                    partyNames.Add($"{u.CharacterName}({u.UniqueId}) inGame={u.IsInGame}");
                }
                Log.Engine.Info($"Combat party: {string.Join(", ", partyNames)}");
            }

            var config = ConfigManager.Current;
            float interval = inCombat
                ? config.TickIntervalSeconds
                : config.OutOfCombatTickIntervalSeconds;
            if (!forceNextTick && gameTimeSec - lastTickTime < interval) return;
            // Resting and global-map travel advance game time by many seconds per frame,
            // so out of combat the game-time interval alone passed every frame
            // (Kingmaker Tactics deck log 2026-10-03: 60 evaluations/s). Out of combat
            // the interval is therefore also a real-time floor.
            float realTime = UnityEngine.Time.unscaledTime;
            if (!forceNextTick && !inCombat && realTime - lastTickRealTime < interval) return;
            forceNextTick = false;
            lastTickTime = gameTimeSec;
            lastTickRealTime = realTime;

            tickCounter++;
            int evaluableUnits = 0;
            foreach (var u in Game.Instance.Player.PartyAndPets) {
                if (u.IsInGame && u.HPLeft > 0) evaluableUnits++;
            }
            Log.Engine.Trace($"Tick #{tickCounter} gameTime={gameTimeSec:F1}s inCombat={inCombat} evaluable={evaluableUnits}");

            if (BubbleBuffsCompat.IsExecuting()) return;

            ConditionEvaluator.ClearAttackBonusCache();
            try {
                foreach (var unit in Game.Instance.Player.PartyAndPets) {
                    if (!unit.IsInGame || unit.HPLeft <= 0) continue;
                    if (!config.IsEnabled(unit.UniqueId)) continue;
                    EvaluateUnit(unit, config, gameTimeSec, inCombat);
                }
            } finally {
                ConditionEvaluator.ClearAttackBonusCache();
            }
        }

        // Returns true iff the rule has at least one Combat.IsInCombat==false condition
        // anywhere in its ConditionGroups. Used as the out-of-combat opt-in gate; the
        // condition's actual matching during evaluation is handled by the existing
        // bucket-AND-OR logic in ConditionEvaluator.Evaluate. Looseness is intentional —
        // presence of the condition is the user's expressed "out-of-combat-fähig" intent.
        static bool RuleEnabledOutOfCombat(TacticsRule rule) {
            if (rule.ConditionGroups == null) return false;
            foreach (var group in rule.ConditionGroups) {
                if (group?.Conditions == null) continue;
                foreach (var c in group.Conditions) {
                    if (c.Subject != ConditionSubject.Combat) continue;
                    if (c.Property != ConditionProperty.IsInCombat) continue;
                    if (c.Operator != ConditionOperator.Equal) continue;
                    var v = c.Value?.Trim().ToLowerInvariant();
                    if (v == "false" || v == "0" || v == "no" || v == "nein") return true;
                }
            }
            return false;
        }

        static void EvaluateUnit(UnitEntityData unit, TacticsConfig config, float gameTimeSec, bool inCombat) {
            // Foreign-cast gate: player- or other-mod-issued casts in the Standard slot
            // suppress evaluation entirely. Orthogonal to our own in-flight rule (handled
            // below via ActiveRuleTracker).
            if (PlayerCommandGuard.HasForeignActiveCommand(unit)) {
                Log.Engine.Trace($"  Skip {unit.CharacterName}: player/foreign command active");
                return;
            }

            // A dominated or otherwise turned companion (Infectious Rage) becomes the player's enemy but stays
            // in PartyAndPets. The companion's rules pause until the effect ends. Before, the companion was part
            // of their own enemy pool (1.33.0 log: a dominated Sosiel attacked himself via EnemyNearest).
            if (ControlEffects.IsUnderForeignControl(unit)) {
                Log.Engine.Trace($"  Skip {unit.CharacterName}: dominated or turned (rules suspended)");
                return;
            }

            var globalRules = config.GlobalRules;
            var charRules = config.GetRulesForCharacter(unit.UniqueId);

            // Priority gate: while our own previously-issued UnitCommand is still in flight,
            // only rules strictly above it in the global-then-character priority order may
            // preempt. Lower-priority matches wait until the current command finishes.
            int globalGate = int.MaxValue;
            int charGate = int.MaxValue;
            string protectedBy = null;
            RefundVanishedCommands(unit);
            var active = ActiveRuleTracker.GetActive(unit);
            if (active.HasValue) {
                var res = ActiveRuleTracker.Resolve(
                    active.Value.Source, active.Value.EntryId, globalRules, charRules);
                if (res.Stale) {
                    // Entry was deleted/edited out of its list mid-combat — drop the gate.
                    ActiveRuleTracker.Clear(unit);
                } else {
                    globalGate = res.GlobalGate;
                    charGate = res.CharGate;
                    // Uninterruptible active rule: TryExecuteRules closes the Standard gate for
                    // every rule (GateLimit) and locks Move and toggle-on rules out (Blocks).
                    var activeList = active.Value.Source == RuleListSource.Global ? globalRules : charRules;
                    var activeRule = PresetRegistry.Resolve(activeList[res.ActiveIndex]);
                    if (InterruptProtection.IsActive(activeRule.Uninterruptible, active.Value.RecordedAtSec, gameTimeSec)) {
                        protectedBy = $"\"{activeRule.Name}\" ({active.Value.Source})";
                    }
                    Log.Engine.Trace($"  {unit.CharacterName}: active rule {active.Value.Source}/{active.Value.EntryId} -> gate G<{globalGate} C<{charGate}>"
                        + (protectedBy != null ? $", uninterruptible: {protectedBy}" : ""));
                }
            }

            Log.Engine.Trace($"  Evaluating {unit.CharacterName} (hp={unit.HPLeft}/{unit.Stats.HitPoints.ModifiedValue}, id={unit.UniqueId}, inCombat={inCombat})");

            // Per-tick action-slot budget, indexed by (int)UnitCommand.CommandType
            // (Free = 0, Standard = 1, Swift = 2, Move = 3). Shared across the global and
            // character lists so a standard-action rule in the global list still blocks a
            // standard-action rule in the character list within the same tick.
            // Toggle rules issue no command, so the slot budget cannot bound them. Bound them
            // per activatable instead — see the TogglesUsed check in TryExecuteRules.
            var tick = new UnitTickState { ProtectedBy = protectedBy };

            // TryExecuteRules now returns "stop evaluating this unit", not "something fired".
            if (TryExecuteRules(globalRules, unit, RuleListSource.Global, gameTimeSec, inCombat, globalGate, tick))
                return;
            TryExecuteRules(charRules, unit, RuleListSource.Character, gameTimeSec, inCombat, charGate, tick);
        }

        /// <summary>Per-unit, per-tick state shared by the global and character passes.</summary>
        sealed class UnitTickState {
            /// <summary>One command per slot per tick, indexed by (int)UnitCommand.CommandType.</summary>
            public readonly bool[] SlotUsed = new bool[4];
            public readonly HashSet<string> TogglesUsed = new HashSet<string>();
            /// <summary>Set when an own weapon switch was issued or is under way, or when a MoveToTarget / MoveAwayFromTarget rule matched and its own walk is still under
            /// way: label of that rule. Lower rules must not issue a Standard or Move command —
            /// either would cancel the walk (paired slots), inverting the list priority
            /// (Nexus, 1.31.0: Cackle below the walk rule stopped the walk every tick).</summary>
            public string WalkHold;
            /// <summary>Label of an active Uninterruptible rule; Standard rules
            /// (InterruptProtection.GateLimit), Move and toggle-on rules (Blocks) wait for it.</summary>
            public string ProtectedBy;
        }

        // Returns true when evaluation of this unit must stop for the whole tick
        // (DoNothing only). A successful execution no longer ends the pass — the loop
        // continues so the unit can spend its remaining action slots.
        static bool TryExecuteRules(List<TacticsRule> rules, UnitEntityData unit,
            RuleListSource source, float gameTimeSec, bool inCombat, int priorityLimit,
            UnitTickState tick) {
            for (int i = 0; i < rules.Count; i++) {
                var entry = rules[i];
                if (!entry.Enabled) continue;

                var rule = PresetRegistry.Resolve(entry);

                // Out-of-combat opt-in gate. Rules without a Combat.IsInCombat==false
                // condition keep their pre-1.7.0 behavior (in-combat-only).
                if (!inCombat && !RuleEnabledOutOfCombat(rule)) {
                    continue;
                }

                // Own switch still under way: let it finish and keep the paired slots for it.
                // Must precede the cooldown check: at combat start a switch can stay pending for
                // seconds (8.3 s measured), and the rule is on its own cooldown all that time.
                if (rule.Action.Type == ActionType.SwitchWeaponSet
                    && ActionValidator.SwitchInProgress(unit, rule.Action.WeaponSetIndex)) {
                    if (tick.WalkHold == null) tick.WalkHold = $"Rule {i} \"{rule.Name}\" ({source})";
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): weapon switch in progress");
                    continue;
                }

                // Check cooldown — key on entry.Id so linked copies cooldown independently
                var cooldownKey = (unit.UniqueId, entry.Id);
                float cooldownSec = CooldownPolicy.CooldownSeconds(rule.Action.Type, rule.CooldownRounds);
                if (cooldowns.TryGetValue(cooldownKey, out float lastFired)) {
                    if (gameTimeSec - lastFired < cooldownSec) {
                        Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\": on cooldown ({gameTimeSec - lastFired:F1}s / {cooldownSec:F0}s)");
                        continue;
                    }
                }

                if (cooldowns.TryGetValue(cooldownKey, out float lastFiredInCombat)
                    && CooldownPolicy.BlockedByOncePerCombat(rule.OncePerCombat, inCombat, true, lastFiredInCombat, combatStartTime)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\": already fired this combat (once per combat)");
                    continue;
                }

                ConditionEvaluator.ClearMatchedEntities();

                bool match = ConditionEvaluator.Evaluate(rule, unit);
                if (!match) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): conditions not met");
                    continue;
                }

                var target = TargetResolver.Resolve(rule.Target, unit);

                // Heal/Toggle/etc. are exempt from RequiresValidTarget and CommandExecutor falls
                // back to the owner, so an empty ally-only condition target must skip the rule here.
                if (TargetTypeTraits.SkipsWhenUnresolved(rule.Target.Type, target.IsValid)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): no ally condition target — skipped");
                    continue;
                }

                // The slot is only known once the AbilityData is resolved, so validation
                // must run before the gate and budget checks.
                if (!ActionValidator.CanExecute(rule.Action, unit, target, out var abilitySlot)) {
                    // MoveToTarget falls through by design once the unit is inside its
                    // bracket (validator traced "already within"); that is not a WARN. A walk
                    // still under way keeps this rule's priority: hold the paired slots.
                    if (ActionValidator.IsWalkAction(rule.Action.Type)) {
                        if (tick.WalkHold == null && ActionValidator.WalkInProgress(unit, target, rule.Action)) {
                            tick.WalkHold = $"Rule {i} \"{rule.Name}\" ({source})";
                        }
                        Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): move not needed or not possible");
                    } else {
                        Log.Engine.Warn($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): MATCH but action not executable");
                    }
                    continue;
                }

                var slot = ActionSlots.Classify(rule.Action.Type, abilitySlot);

                // Priority gate: only Standard-slot rules participate in DAO-style
                // preemption, because ActiveRuleTracker only ever records those.
                // Move/swift/free rules are exempt — that is the whole feature.
                int limit = InterruptProtection.GateLimit(priorityLimit, tick.ProtectedBy != null);
                if (ActionSlots.IsGated(slot) && i >= limit) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): gated by active rule (limit {limit})");
                    continue;
                }

                // Uninterruptible rule in flight: Standard rules are already gated (limit 0);
                // a Move command (paired slot) or switching a toggle on would still replace its command.
                if (tick.ProtectedBy != null && InterruptProtection.Blocks(rule.Action.Type, slot, rule.Action.ToggleMode)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): blocked by uninterruptible rule {tick.ProtectedBy}");
                    continue;
                }

                // A higher rule's walk is under way: a Standard or Move command from a lower
                // rule would cancel it (paired slots). Swift/Free commands leave it alone.
                if (tick.WalkHold != null && ActionSlots.HeldByWalk(slot)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): waiting for walk or weapon switch ({tick.WalkHold})");
                    continue;
                }

                // Per-tick budget: one command per slot. Without it two swift rules in the
                // same tick would destroy each other via InterruptAndRemoveCommand(Swift).
                if (slot.HasValue && tick.SlotUsed[(int)slot.Value]) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): slot {slot.Value} already used this tick");
                    continue;
                }

                // Engine action budget (v1.30): skip while the slot's action is spent for
                // this round and would not free before the next tick. Standard commands used
                // to be issued regardless and buffer in their slot — which, through the
                // paired-slot rule, starved every Move rule below a cooldown-0 Standard rule.
                if (slot.HasValue && ActionSlots.UsesActionBudget(rule.Action.Type)
                    && IsActionSpent(unit, slot.Value, out var spentReason)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): {spentReason}");
                    continue;
                }

                // Toggle rules claim no slot, so the budget above cannot bound them, and an
                // "X on" / "X off" pair on the SAME activatable can both match in one tick
                // (e.g. a mixed enemy group satisfying "any enemy is a demon" and "any enemy
                // is not"). Before per-slot evaluation the upper rule won because the tick
                // ended on it; without this guard the lower rule would silently overwrite it.
                // Keyed per ability, so unrelated toggles still fire in the same tick.
                if (rule.Action.Type == ActionType.ToggleActivatable
                    && !string.IsNullOrEmpty(rule.Action.AbilityId)
                    && tick.TogglesUsed.Contains(rule.Action.AbilityId)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): activatable already toggled this tick");
                    continue;
                }

                // Cross-tick self-interrupt guard. Non-Standard rules leave no tracker entry,
                // so without this they would re-fire next tick and cut off their own
                // still-running command.
                if (slot.HasValue && !ActionSlots.IsGated(slot) && IsSlotBusyWithAbility(unit, slot.Value)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): slot {slot.Value} busy (UnitUseAbility in flight)");
                    continue;
                }

                // Cross-slot animation guard (v1.29.1). Two animated commands (UnitUseAbility /
                // UnitAttack) must never run at the same time on one unit — the second one's
                // animation releases the first's, and the engine interrupts a command whose
                // animation "is done but not acted". The engine only serialises Standard-
                // behind-running-Move; every other overlap is ours to prevent. Applies to
                // Standard rules too: a Standard cast issued over a pending Move ability
                // would be cut down the moment that Move's cooldown expires.
                UnitCommand foreignAttack = null;
                if (slot.HasValue && ActionSlots.NeedsCrossSlotCheck(rule.Action.Type)
                    && HasCrossSlotConflict(unit, slot.Value, out var conflictReason, out foreignAttack)) {
                    Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): unit busy — {conflictReason}");
                    continue;
                }

                // The cross-slot guard let us through because the occupant is the party
                // AI's auto-attack. End it now, or a pending one starts later on top of our
                // animation and aborts it. The AI waits while our command is unfinished
                // (TickBrain skips a unit holding a command it cannot interrupt) and attacks
                // again afterwards. Same engine call as TickBrain's own cleanup.
                if (foreignAttack != null) {
                    float? lastCancel = attackCancelled.TryGetValue(unit.UniqueId, out var at) ? at : (float?)null;
                    if (!ActionSlots.MayCancelAttack(gameTimeSec, lastCancel)) {
                        Log.Engine.Trace($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): unit busy — already cancelled an attack this round");
                        continue;
                    }
                    attackCancelled[unit.UniqueId] = gameTimeSec;
                    Log.Engine.Trace($"  {unit.CharacterName}: {slot.Value} cancels foreign attack in {foreignAttack.Type} (re-issued by the party AI)");
                    var attack = foreignAttack;
                    unit.Commands.InterruptAll(c => ReferenceEquals(c, attack));
                }

                // Diagnostic only: remember which own commands this Standard rule may replace.
                // Looked up before Execute (afterwards they are finished), written after it
                // succeeds, because Execute may veto, merge or bypass Commands.Run.
                var preempted = slot == UnitCommand.CommandType.Standard ? CaptureOwnPreemption(unit) : null;

                if (CommandExecutor.Execute(rule.Action, unit, target, out var issuedCmd)) {
                    cooldowns[cooldownKey] = gameTimeSec;
                    ConditionEvaluator.ClearAttackBonusCache();
                    if (issuedCmd != null) RememberIssued(unit, issuedCmd, cooldownKey, $"Rule {i} \"{rule.Name}\" ({source})");
                    if (slot.HasValue) tick.SlotUsed[(int)slot.Value] = true;
                    if (rule.Action.Type == ActionType.ToggleActivatable
                        && !string.IsNullOrEmpty(rule.Action.AbilityId)) {
                        tick.TogglesUsed.Add(rule.Action.AbilityId);
                    }
                    // Only gated (Standard) rules go into the tracker, so its contents keep
                    // exactly their present meaning and ActiveRuleTracker stays untouched.
                    if (issuedCmd != null && ActionSlots.IsGated(slot)) {
                        ActiveRuleTracker.Record(unit, source, entry.Id, issuedCmd, gameTimeSec);
                    }
                    // Protect the fresh command from toggle rules further down in this tick.
                    if (InterruptProtection.StartsWith(rule.Uninterruptible, slot, issuedCmd != null)) {
                        tick.ProtectedBy = $"\"{rule.Name}\" ({source})";
                    }
                    // The walk holds its priority from the tick it is issued in. Without this
                    // a lower Standard rule fired in the same tick and cancelled the fresh walk
                    // (paired slots); the hold above only started on the next tick, when the
                    // validator declines the rule with "walk in progress". A weapon switch sits in
                    // the same slot and is lost the same way (switch rule above an attack rule).
                    if (ActionSlots.HoldsLowerRulesOnceIssued(rule.Action.Type) && issuedCmd != null && tick.WalkHold == null) {
                        tick.WalkHold = $"Rule {i} \"{rule.Name}\" ({source})";
                    }
                    Log.Engine.Info($"{unit.CharacterName} Rule {i} \"{rule.Name}\" ({source}): EXECUTED [{SlotLabel(slot)}] -> {FormatTarget(target)}");
                    if (preempted != null && issuedCmd != null) LogPreemption(unit, i, rule.Name, source, issuedCmd, preempted);

                    // DoNothing is the only hard stop: it means "this unit does nothing else
                    // this tick", which is exactly the pre-change semantics.
                    if (rule.Action.Type == ActionType.DoNothing) return true;
                }
            }
            return false;
        }

        // Engine action budget: HasCooldownForCommand(slot) is the engine's verdict, the
        // Cooldown float only feeds the buffering tolerance (ActionSlots.ActionSpent).
        static bool IsActionSpent(UnitEntityData unit, UnitCommand.CommandType slot, out string reason) {
            reason = null;
            var combat = unit.CombatState;
            if (combat == null) return false;
            float remaining = RemainingActionCooldown(combat, slot);
            float tick = ConfigManager.Current?.TickIntervalSeconds ?? 3f;
            if (!ActionSlots.ActionSpent(combat.HasCooldownForCommand(slot), remaining, tick)) return false;
            reason = $"{slot} action spent ({remaining:F1}s left)";
            return true;
        }

        static float RemainingActionCooldown(UnitCombatState combat, UnitCommand.CommandType slot) {
            var cd = combat.Cooldown;
            if (cd == null) return 0f;
            switch (slot) {
                case UnitCommand.CommandType.Standard: return cd.StandardAction;
                case UnitCommand.CommandType.Move: return cd.MoveAction;
                case UnitCommand.CommandType.Swift: return cd.SwiftAction;
                default: return 0f;
            }
        }

        // True when the given slot holds an unfinished ability command. Deliberately
        // restricted to UnitUseAbility: the Move slot is near-permanently occupied by
        // engine-issued UnitMoveTo (approach, formation), so a bare occupancy check would
        // mean a move-action ability never fires while the unit walks — the same over-block
        // regression already documented for PlayerCommandGuard. Source-agnostic on purpose:
        // it also skips when the ability command in that slot came from the player.
        static bool IsSlotBusyWithAbility(UnitEntityData unit, UnitCommand.CommandType slot) {
            var slots = unit.Commands?.Raw;
            if (slots == null) return false;
            int idx = (int)slot;
            if (idx < 0 || idx >= slots.Length) return false;
            return slots[idx] is UnitUseAbility cmd && !cmd.IsFinished;
        }

        // Scans every OTHER slot for an unfinished UnitUseAbility / UnitAttack and asks
        // ActionSlots.CheckConflict whether issuing into `issuing` may overlap it. Engine
        // inputs: HasCooldownForCommand(issuing) says whether our command would start this
        // frame; Cooldown.StandardAction is how long a pending Standard is still held back.
        // Same-slot occupants are skipped on purpose — Run replaces them (that IS priority
        // preemption for Standard) and IsSlotBusyWithAbility covers the non-Standard case.
        // Commands we issued, with the cooldown they stamped, until their outcome is known.
        // The engine charges the action at the act point, not at issue: a command that
        // ends without acting (cancelled by a player move order, pre-empted by a higher
        // rule, wiped from Commands.Queue by a later Run()) cost the unit nothing, and a
        // burnt rule cooldown would make the unit sit out a round for it (Nexus 1.29.1
        // follow-up: Protective Luck cancelled by a move click, "on cooldown 1.5s / 6s").
        struct IssuedCommand {
            public UnitEntityData Unit;
            public UnitCommand Command;
            public (string, string) CooldownKey;
            public string Label;
        }
        static readonly List<IssuedCommand> issued = new List<IssuedCommand>();
        const int MaxTrackedIssued = 256;

        static void RememberIssued(UnitEntityData unit, UnitCommand cmd, (string, string) cooldownKey, string label) {
            if (issued.Count >= MaxTrackedIssued) issued.RemoveAt(0);
            issued.Add(new IssuedCommand { Unit = unit, Command = cmd, CooldownKey = cooldownKey, Label = label });
        }

        static void RefundVanishedCommands(UnitEntityData unit) {
            for (int i = issued.Count - 1; i >= 0; i--) {
                var e = issued[i];
                if (!ReferenceEquals(e.Unit, unit)) continue;
                var cmd = e.Command;
                bool resident = unit.Commands != null && unit.Commands.ContainsOrQueued(cmd);
                // UnitMoveTo never reports IsActed; a walk that finished with Success did
                // its job, so a Success result counts as acted for every command class.
                bool acted = cmd.IsActed || (cmd.IsFinished && cmd.Result == UnitCommand.ResultType.Success);
                switch (IssuedCommandPolicy.Classify(cmd.IsStarted, cmd.IsFinished, acted, resident)) {
                    case IssuedCommandOutcome.Keep:
                        continue;
                    case IssuedCommandOutcome.Spent:
                        issued.RemoveAt(i);
                        continue;
                    case IssuedCommandOutcome.Refund:
                        issued.RemoveAt(i);
                        if (cooldowns.Remove(e.CooldownKey)) {
                            string why = cmd.IsFinished
                                ? $"ended {cmd.Result} without acting"
                                : "vanished before starting";
                            Log.Engine.Info($"{unit.CharacterName} {e.Label}: command {why} — cooldown refunded");
                        }
                        continue;
                }
            }
        }

        // `foreignAttack` is set on a clean pass when the guard let us through only because the
        // occupant is the party AI's auto-attack in a slot other than Move: the caller
        // must interrupt it before issuing. Move needs no help, Run(Move) removes the paired
        // Standard command itself. A player-ordered attack (no AiAction) still blocks.
        static bool HasCrossSlotConflict(UnitEntityData unit, UnitCommand.CommandType issuing, out string reason, out UnitCommand foreignAttack) {
            reason = null;
            foreignAttack = null;
            // Our own command parked in Commands.Queue: the engine will run it when the slot
            // frees, but ANY Run() we do now clears that queue first (m_Queue.Clear() in
            // UnitCommands.Run) — including a Move rule "overlapping" it. Wait.
            var queue = unit.Commands?.Queue;
            if (queue != null && queue.Count > 0) {
                foreach (var queued in queue) {
                    if (queued == null || !PlayerCommandGuard.IsOurs(unit, queued)) continue;
                    string queuedWhat = queued is UnitUseAbility qa ? (qa.Ability?.Name ?? "ability") : "attack";
                    reason = $"own {queuedWhat} queued in {queued.Type} (any new command would clear the queue)";
                    return true;
                }
            }
            var slots = unit.Commands?.Raw;
            if (slots == null) return false;

            var combat = unit.CombatState;
            bool issuingOnCooldown = combat != null && combat.HasCooldownForCommand(issuing);
            float standardRemaining = combat?.Cooldown?.StandardAction ?? 0f;

            for (int i = 0; i < slots.Length; i++) {
                if (i == (int)issuing) continue;
                var cmd = slots[i];
                if (cmd == null || cmd.IsFinished) continue;
                if (!(cmd is UnitUseAbility) && !(cmd is UnitAttack)) continue;

                var occupied = (UnitCommand.CommandType)i;
                bool approaching = !cmd.IsStarted && !cmd.IsUnitCloseEnough();
                bool own = PlayerCommandGuard.IsOurs(unit, cmd);
                bool isCast = cmd is UnitUseAbility;
                // Every command the party AI issues carries an AiAction (AiBrainController.
                // SelectAction sets it before Commands.Run, IL-verified); a click never does.
                // So an attack without one is the player's order, or the weapon attack a
                // touch spell delivers (Spellstrike; UnitUseAbility creates it without one):
                // leave it alone, as before. (Move keeps overriding it, unchanged.)
                if (cmd is UnitAttack && !own && cmd.AiAction == null && issuing != UnitCommand.CommandType.Move) {
                    reason = $"foreign attack in {occupied} not started by the party AI";
                    return true;
                }
                // A full attack lands its swings one after another (UnitAttack.m_AllAttacks).
                // Once the first has acted the action is spent, so cancelling now would only
                // throw the remaining swings away. Wait for its end (OnCommandEnded).
                if (cmd is UnitAttack && !own && cmd.IsActed && issuing != UnitCommand.CommandType.Move) {
                    reason = $"foreign attack in {occupied} already landing its swings";
                    awaitedAttacks.Add(cmd);
                    return true;
                }
                var verdict = ActionSlots.CheckConflict(issuing, occupied, cmd.IsStarted, approaching, own, isCast, issuingOnCooldown, standardRemaining);
                string what = (own ? "own " : "foreign ") + (cmd is UnitUseAbility ua ? (ua.Ability?.Name ?? "ability") : "attack");
                switch (verdict) {
                    case SlotConflict.Running:
                        reason = $"{what} running in {occupied}";
                        return true;
                    case SlotConflict.Approaching:
                        reason = $"{what} in {occupied} still approaching its target";
                        return true;
                    case SlotConflict.PairedOwn:
                        reason = $"{what} {(cmd.IsStarted ? "running" : "pending")} in {occupied} — a {issuing} command would cancel it (paired slot)";
                        return true;
                    case SlotConflict.Pending:
                        reason = $"{what} pending in {occupied} (Standard cooldown {standardRemaining:F1}s, {issuing} on cooldown={issuingOnCooldown})";
                        return true;
                    default:
                        if (issuing == UnitCommand.CommandType.Move && occupied == UnitCommand.CommandType.Standard)
                            Log.Engine.Trace($"  {unit.CharacterName}: Move will cancel {what} in Standard (engine command, re-issued by the party AI)");
                        else if (!own && !isCast)
                            foreignAttack = cmd;
                        else
                            Log.Engine.Trace($"  {unit.CharacterName}: {issuing} may overlap pending {what} in {occupied} — engine holds Standard for {standardRemaining:F1}s");
                        break;
                }
            }
            return false;
        }

        struct OwnCommand {
            public UnitCommand Command;
            public string Issuer;
            public bool Started;
        }

        // Own unfinished commands in the Standard slot and in Commands.Queue (Run() clears
        // both). "Own" = tracked in `issued` by reference. Returns null, without
        // allocating, when there are none.
        static List<OwnCommand> CaptureOwnPreemption(UnitEntityData unit) {
            var commands = unit.Commands;
            if (commands == null) return null;
            List<OwnCommand> found = null;
            var raw = commands.Raw;
            int standard = (int)UnitCommand.CommandType.Standard;
            if (raw != null && standard < raw.Length) CaptureIfOwn(unit, raw[standard], ref found);
            var queue = commands.Queue;
            if (queue == null || queue.Count == 0) return found;
            foreach (var queued in queue) CaptureIfOwn(unit, queued, ref found);
            return found;
        }

        static void CaptureIfOwn(UnitEntityData unit, UnitCommand cmd, ref List<OwnCommand> found) {
            if (cmd == null || cmd.IsFinished) return;
            var issuer = IssuerLabel(unit, cmd);
            if (issuer == null) return;
            if (found == null) found = new List<OwnCommand>();
            found.Add(new OwnCommand { Command = cmd, Issuer = issuer, Started = cmd.IsStarted });
        }

        // Skips the command Execute just returned (same-ability merge keeps the old occupant).
        static void LogPreemption(UnitEntityData unit, int ruleIndex, string ruleName, RuleListSource source,
                UnitCommand issuedCmd, List<OwnCommand> preempted) {
            foreach (var old in preempted) {
                if (ReferenceEquals(old.Command, issuedCmd)) continue;
                string what = old.Command is UnitUseAbility ua ? (ua.Ability?.Name ?? "ability") : "attack";
                Log.Engine.Info($"{unit.CharacterName} Rule {ruleIndex} \"{ruleName}\" ({source}) preempts own {what} [Standard] by {old.Issuer}, {(old.Started ? "started" : "pending")}");
            }
        }

        // Rule label of the rule that issued `cmd`, matched by reference; null when the
        // command is not one of ours.
        static string IssuerLabel(UnitEntityData unit, UnitCommand cmd) {
            for (int i = issued.Count - 1; i >= 0; i--) {
                var e = issued[i];
                if (ReferenceEquals(e.Command, cmd) && ReferenceEquals(e.Unit, unit)) return e.Label;
            }
            return null;
        }

        static string SlotLabel(UnitCommand.CommandType? slot) {
            return slot.HasValue ? slot.Value.ToString() : "no-slot";
        }

        public static float GetCombatRoundsElapsed(float gameTimeSec) {
            if (!wasInCombat) return 0;
            return (gameTimeSec - combatStartTime) / 6f;
        }

        public static void Reset() {
            lastTickTime = 0;
            lastTickRealTime = float.NegativeInfinity;
            combatStartTime = 0;
            wasInCombat = false;
            forceNextTick = false;
            tickCounter = 0;
            cooldowns.Clear();
            issued.Clear();
            awaitedAttacks.Clear();
            attackCancelled.Clear();
            lastReactiveTickTime = 0;
            ActiveRuleTracker.Reset();
            EnemySight.Reset();
            ConditionEvaluator.ResetEngagedTraceCache();
            ConditionEvaluator.ResetSlotTraceCache();
        }

        static string FormatTarget(ResolvedTarget target) {
            if (target.Unit != null) return target.Unit.CharacterName;
            if (target.Point.HasValue) {
                var p = target.Point.Value;
                return $"point({p.x:F1},{p.y:F1},{p.z:F1})";
            }
            return "self";
        }
    }
}
