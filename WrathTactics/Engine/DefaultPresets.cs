using System.Collections.Generic;
using WrathTactics.Models;

namespace WrathTactics.Engine {
    /// <summary>
    /// Seeded once per fresh install via PresetRegistry.SeedDefaults. Uses fixed IDs so
    /// "file exists?" check is idempotent across mod reloads and version bumps. User
    /// deletions and manual edits are never overwritten.
    ///
    /// Names stay English: SeedDefaults runs from Main.Load (UMM init), but
    /// LocalizationManager.CurrentLocale only becomes safe after game settings load —
    /// any i18n() here NREs at startup. Users can rename via the Presets tab.
    /// </summary>
    public static class DefaultPresets {
        public static List<TacticsRule> Build() {
            return new List<TacticsRule> {
                EmergencySelfHeal(),
                PartyChannelHeal(),
                CounterSwarms(),
                CoupDeGrace(),
                ChannelVsUndead(),
                SmiteEvil(),
                PatchUpAfterCombat(),
                BreathOfLife(),
                HealWoundedAlly(),
                HealPartyAfterCombat(),
                LesserRestoration(),
                InterceptAttacker(),
                AttackHighestThreat(),
                KeepDistance(),
                FinishWeakened(),
                FocusCasters(),
                FocusArchers(),
                MirrorImageWhenTargeted(),
                OpeningFireball(),
                HasteWhenMissing(),
                HoldPersonLowestWill(),
                SlowGroup(),
            };
        }

        // Compact builders for the presets added with the default packs. Values use
        // the same storage keys the editor writes: "true"/"false" for Yes/No rows, the
        // EnumLabels keys for conditions and creature types, blueprint GUIDs for buffs.
        static Condition Cond(ConditionSubject subject, ConditionProperty property,
            ConditionOperator op, string value, string value2 = "") => new Condition {
            Subject = subject, Property = property, Operator = op, Value = value, Value2 = value2,
        };

        static ConditionGroup Group(params Condition[] conditions) =>
            new ConditionGroup { Conditions = new List<Condition>(conditions) };

        static Condition OutOfCombat() => Cond(ConditionSubject.Combat,
            ConditionProperty.IsInCombat, ConditionOperator.Equal, "false");

        // "At least `count` living enemies": EnemyCount counts enemies with HP% > 0.
        static Condition LivingEnemies(int count) => Cond(ConditionSubject.EnemyCount,
            ConditionProperty.HpPercent, ConditionOperator.GreaterThan, "0", count.ToString());

        static TacticsRule Preset(string id, string name, int cooldown, ActionDef action,
            TargetDef target, params ConditionGroup[] groups) => new TacticsRule {
            Id = id,
            Name = name,
            Enabled = true,
            CooldownRounds = cooldown,
            ConditionGroups = new List<ConditionGroup>(groups),
            Action = action,
            Target = target,
        };

        static TargetDef At(TargetType type) => new TargetDef { Type = type };

        static ActionDef Cast(string abilityId, params string[] fallbacks) => new ActionDef {
            Type = ActionType.CastSpell,
            AbilityId = abilityId,
            FallbackAbilityIds = new List<string>(fallbacks),
        };

        static ActionDef Attack() => new ActionDef { Type = ActionType.AttackTarget };

        // --- Survival Basics ---

        static TacticsRule PatchUpAfterCombat() => Preset(
            "default-patch-up-after-combat", "Patch Up After Combat (no potions/scrolls)", 1,
            new ActionDef { Type = ActionType.Heal, HealMode = HealMode.Weakest, HealSources = HealSourceMask.Spell },
            At(TargetType.Self),
            Group(OutOfCombat(),
                Cond(ConditionSubject.Self, ConditionProperty.HpPercent, ConditionOperator.LessThan, "70")));

        // --- Party Healer ---

        static TacticsRule BreathOfLife() => Preset(
            "default-breath-of-life", "Breath of Life on Dead Ally", 1,
            Cast("d5847cad0b0e54c4d82d6c59a3cda6b0"),  // BreathOfLifeCast
            At(TargetType.ConditionTargetAlly),
            Group(Cond(ConditionSubject.Ally, ConditionProperty.IsDead, ConditionOperator.Equal, "true")));

        static TacticsRule HealWoundedAlly() => Preset(
            "default-heal-wounded-ally", "Heal Wounded Ally", 1,
            new ActionDef { Type = ActionType.Heal, HealMode = HealMode.Any },
            At(TargetType.AllyLowestHp),
            Group(Cond(ConditionSubject.Ally, ConditionProperty.HpPercent, ConditionOperator.LessThan, "50")));

        static TacticsRule HealPartyAfterCombat() => Preset(
            "default-heal-party-after-combat", "Heal Party After Combat (no potions/scrolls)", 1,
            new ActionDef { Type = ActionType.Heal, HealMode = HealMode.Weakest, HealSources = HealSourceMask.Spell },
            At(TargetType.AllyLowestHp),
            Group(OutOfCombat(),
                Cond(ConditionSubject.Ally, ConditionProperty.HpPercent, ConditionOperator.LessThan, "70")));

        // Second group carries the IsInCombat = No marker so the rule is also evaluated out
        // of combat (TacticsEvaluator.RuleEnabledOutOfCombat); the first group covers combat.
        static TacticsRule LesserRestoration() => Preset(
            "default-lesser-restoration", "Lesser Restoration on Ability Damage", 2,
            Cast("e84fc922ccf952943b5240293669b171",   // RestorationLesser
                 "f2115ac1148256b4ba20788f7e966830"),  // Restoration
            At(TargetType.ConditionTargetAlly),
            Group(Cond(ConditionSubject.Ally, ConditionProperty.AbilityDamage, ConditionOperator.Equal, "true")),
            Group(OutOfCombat(),
                Cond(ConditionSubject.Ally, ConditionProperty.AbilityDamage, ConditionOperator.Equal, "true")));

        // --- Frontliner ---

        static TacticsRule InterceptAttacker() => Preset(
            "default-intercept-attacker", "Intercept Enemy Attacking an Ally", 1,
            Attack(),
            At(TargetType.ConditionTarget),
            Group(Cond(ConditionSubject.EnemyNearest, ConditionProperty.IsTargetingAlly, ConditionOperator.Equal, "true")));

        static TacticsRule AttackHighestThreat() => Preset(
            "default-attack-highest-threat", "Attack Highest Threat", 1,
            Attack(),
            At(TargetType.EnemyHighestThreat));

        // --- Archer ---

        // Cooldown 2: after stepping away the unit gets two rounds to shoot before the
        // next step, instead of running for as long as something keeps chasing it.
        static TacticsRule KeepDistance() => Preset(
            "default-keep-distance", "Keep Distance When in Melee", 2,
            new ActionDef { Type = ActionType.MoveAwayFromTarget, MoveWithin = RangeBracket.Short },
            At(TargetType.Self),
            Group(Cond(ConditionSubject.Self, ConditionProperty.EngagedEnemyCount, ConditionOperator.GreaterOrEqual, "1")));

        static TacticsRule FinishWeakened() => Preset(
            "default-finish-weakened", "Finish Weakened Enemy", 1,
            Attack(),
            At(TargetType.ConditionTarget),
            Group(Cond(ConditionSubject.EnemyLowestHp, ConditionProperty.HpPercent, ConditionOperator.LessThan, "30")));

        static TacticsRule FocusCasters() => Preset(
            "default-focus-casters", "Focus Enemy Spellcasters", 1,
            Attack(),
            At(TargetType.ConditionTarget),
            Group(Cond(ConditionSubject.Enemy, ConditionProperty.HasClass, ConditionOperator.Equal, "group:spellcaster")));

        static TacticsRule FocusArchers() => Preset(
            "default-focus-archers", "Focus Enemy Archers", 1,
            Attack(),
            At(TargetType.ConditionTarget),
            Group(Cond(ConditionSubject.Enemy, ConditionProperty.WieldsRangedWeapon, ConditionOperator.Equal, "true")));

        // --- Blaster & Control ---

        static TacticsRule MirrorImageWhenTargeted() => Preset(
            "default-mirror-image", "Mirror Image When Targeted", 1,
            Cast("3e4ab69ada402d145a5e0ad3ad4b8564"),  // MirrorImage
            At(TargetType.Self),
            Group(Cond(ConditionSubject.Enemy, ConditionProperty.IsTargetingSelf, ConditionOperator.Equal, "true"),
                Cond(ConditionSubject.Self, ConditionProperty.HasBuff, ConditionOperator.NotEqual,
                    "98dc7e7cc6ef59f4abe20c65708ac623")));  // MirrorImageBuff

        // First two rounds only: Fireball does not spare allies, so it is limited to the
        // opening, before the front line has closed with the enemy.
        static TacticsRule OpeningFireball() => Preset(
            "default-opening-fireball", "Opening Fireball (3+ enemies, first 2 rounds)", 1,
            Cast("2d81362af43aeac4387a3d4fced489c3"),  // Fireball
            At(TargetType.EnemyMostEnemyNeighbors),
            Group(Cond(ConditionSubject.Combat, ConditionProperty.CombatRounds, ConditionOperator.LessThan, "2"),
                LivingEnemies(3)));

        static TacticsRule HasteWhenMissing() => Preset(
            "default-haste", "Haste (3+ enemies)", 1,
            Cast("486eaff58293f6441a5c2759c4872f98"),  // Haste
            At(TargetType.Self),
            Group(Cond(ConditionSubject.Self, ConditionProperty.HasBuff, ConditionOperator.NotEqual,
                    "03464790f40c3c24aa684b57155f3280"),  // HasteBuff
                LivingEnemies(3)));

        static TacticsRule HoldPersonLowestWill() => Preset(
            "default-hold-person", "Hold Person on Weakest-Willed Humanoid", 2,
            Cast("c7104f7526c4c524f91474614054547e"),  // HoldPerson
            At(TargetType.ConditionTarget),
            Group(Cond(ConditionSubject.EnemyLowestWill, ConditionProperty.CreatureType, ConditionOperator.Equal, "Humanoid"),
                Cond(ConditionSubject.EnemyLowestWill, ConditionProperty.HasCondition, ConditionOperator.NotEqual, "Paralyzed")));

        static TacticsRule SlowGroup() => Preset(
            "default-slow", "Slow (3+ enemies not slowed)", 2,
            Cast("f492622e473d34747806bdb39356eb89"),  // Slow
            At(TargetType.EnemyMostEnemyNeighbors),
            Group(Cond(ConditionSubject.EnemyCount, ConditionProperty.HasCondition, ConditionOperator.NotEqual, "Slowed", "3")));

        static TacticsRule EmergencySelfHeal() => new TacticsRule {
            Id = "default-emergency-self-heal",
            Name = "Emergency Self-Heal",
            Enabled = true,
            CooldownRounds = 1,
            ConditionGroups = new List<ConditionGroup> {
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.Self,
                        Property = ConditionProperty.HpPercent,
                        Operator = ConditionOperator.LessThan,
                        Value = "30",
                    },
                }},
            },
            Action = new ActionDef { Type = ActionType.Heal, HealMode = HealMode.Any },
            Target = new TargetDef { Type = TargetType.Self },
        };

        static TacticsRule PartyChannelHeal() => new TacticsRule {
            Id = "default-party-channel-heal",
            Name = "Party Heal (Channel Positive)",
            Enabled = true,
            CooldownRounds = 1,
            ConditionGroups = new List<ConditionGroup> {
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.AllyCount,
                        Property = ConditionProperty.HpPercent,
                        Operator = ConditionOperator.LessThan,
                        Value = "60",
                        Value2 = "2",
                    },
                }},
            },
            Action = new ActionDef {
                Type = ActionType.CastAbility,
                AbilityId = "f5fc9a1a2a3c1a946a31b320d1dd31b2",  // Cleric ChannelEnergy (heal)
            },
            Target = new TargetDef { Type = TargetType.Self },
        };

        static TacticsRule CounterSwarms() => new TacticsRule {
            Id = "default-counter-swarms",
            Name = "Counter Swarms (Splash)",
            Enabled = true,
            CooldownRounds = 1,
            ConditionGroups = new List<ConditionGroup> {
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.Enemy,
                        Property = ConditionProperty.CreatureType,
                        Operator = ConditionOperator.Equal,
                        Value = "Swarm",
                    },
                }},
            },
            Action = new ActionDef { Type = ActionType.ThrowSplash, SplashMode = ThrowSplashMode.Strongest },
            Target = new TargetDef { Type = TargetType.EnemyNearest },
        };

        static TacticsRule CoupDeGrace() => new TacticsRule {
            Id = "default-coup-de-grace",
            Name = "Coup de Grace on Helpless",
            Enabled = true,
            CooldownRounds = 1,
            ConditionGroups = new List<ConditionGroup> {
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.Enemy,
                        Property = ConditionProperty.HasCondition,
                        Operator = ConditionOperator.Equal,
                        Value = "Sleeping",
                    },
                }},
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.Enemy,
                        Property = ConditionProperty.HasCondition,
                        Operator = ConditionOperator.Equal,
                        Value = "Paralyzed",
                    },
                }},
            },
            Action = new ActionDef { Type = ActionType.AttackTarget },
            Target = new TargetDef { Type = TargetType.ConditionTarget },
        };

        static TacticsRule ChannelVsUndead() => new TacticsRule {
            Id = "default-channel-vs-undead",
            Name = "Channel Against Undead",
            Enabled = true,
            CooldownRounds = 1,
            ConditionGroups = new List<ConditionGroup> {
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.EnemyCount,
                        Property = ConditionProperty.CreatureType,
                        Operator = ConditionOperator.Equal,
                        Value = "Undead",
                        Value2 = "3",
                    },
                }},
            },
            Action = new ActionDef {
                Type = ActionType.CastAbility,
                AbilityId = "279447a6bf2d3544d93a0a39c3b8e91d",  // Cleric ChannelPositiveHarm
            },
            Target = new TargetDef { Type = TargetType.Self },
        };

        static TacticsRule SmiteEvil() => new TacticsRule {
            Id = "default-smite-evil",
            Name = "Smite Evil",
            Enabled = true,
            CooldownRounds = 1,
            ConditionGroups = new List<ConditionGroup> {
                new ConditionGroup { Conditions = new List<Condition> {
                    new Condition {
                        Subject = ConditionSubject.Enemy,
                        Property = ConditionProperty.Alignment,
                        Operator = ConditionOperator.Equal,
                        Value = "Evil",
                    },
                }},
            },
            Action = new ActionDef {
                Type = ActionType.CastAbility,
                AbilityId = "7bb9eb2042e67bf489ccd1374423cdec",  // Paladin SmiteEvilAbility
            },
            Target = new TargetDef { Type = TargetType.EnemyHighestThreat },
        };
    }
}
