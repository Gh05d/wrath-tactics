# Wrath Tactics

**Make Companions Smart Again.**

A Unity Mod Manager mod for **Pathfinder: Wrath of the Righteous** that brings Dragon Age Origins-style tactical AI to your party. Define priority-ordered rules per companion (and globally), and the mod evaluates them every few seconds in real-time combat — automatically casting spells, using items, activating class abilities, or picking attack targets based on the conditions you set.

---

## What it does

In real-time combat, companions follow your rules:

- **Daeran** heals himself with Cure Moderate Wounds when HP drops below 50%
- **Camellia** casts Evil Eye – AC on the highest-threat enemy with AC > 20
- **Ember** casts Phantasmal Web when Will Save of the biggest threat is low
- Global rule: anyone with HP < 30% drinks a healing potion

You set the rules once, the mod handles the rest while you focus on positioning and the fun stuff.

## Features

- **Priority-ordered rule list** per companion plus global rules
- **Compound conditions** — AND within groups, OR between groups
- **Rich condition subjects**: Self, Ally, Ally count, a specific ally, Enemy, Enemy count, Enemy sorted by threat / HP / AC / saves / HD / distance, Combat
- **Properties**: HP%, AC, Fortitude/Reflex/Will saves, buffs, debuffs (Evil Eye variants, curses, etc.), game conditions (Paralyzed, Stunned, ...), creature type, spell slots, combat rounds, range, flanking, who is targeting whom — full list in the [Glossary](#glossary)
- **Action types**: Cast Spell, Cast Ability, Use Item, Toggle Activatable, Attack, Heal (auto-picks best available heal across spells/scrolls/potions/wands), Throw Splash, Switch weapon set, Move to target, Move away from target, Do Nothing
- **Target selectors**: Self, Ally with lowest HP, Enemy with highest AC / biggest threat / specific creature type, the specific entity that matched the condition, or a ground point for summons and AoE
- **Ability variants supported** — Evil Eye – AC / Evil Eye – Attack / Channel Positive Energy – Damage Undead, etc., with full cast animations
- **BubbleBuffs compatible** — Wrath Tactics handles in-combat reactions while BubbleBuffs handles pre-combat buffing. No conflicts.
- **Per-session debug logging** to its own file (`Mods/WrathTactics/Logs/wrath-tactics-YYYY-MM-DD-HHmmss.log`) with levels (Trace/Debug/Info/Warn/Error) and categories (Engine/UI/Persistence/Compat/Game)

## Installation

1. Install [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) and enable it for Pathfinder: Wrath of the Righteous
2. Download the latest `WrathTactics-X.Y.Z.zip` from the [Releases](https://github.com/Gh05d/wrath-tactics/releases) page
3. Drag the zip onto the UMM window — it installs automatically
4. Launch the game

## Usage

1. Click the **helmet-with-gear button** next to the in-game HUD buttons (bottom edge of screen), or press **Ctrl+T**
2. Select a tab:
   - **Global** — rules that apply to every party member
   - **\<Character name\>** — rules specific to one companion
   - **Presets** — save/load rule collections (savegame-independent)
   - **Packs** — bundle presets into reusable, colour-coded loadouts you can apply to any companion (see [Rule Packs](#rule-packs) below)
3. Click **+ New Rule**, configure conditions and action, arrange priority with the ↑/↓ buttons — every term is explained in the [Glossary](#glossary)
4. Start combat — the mod evaluates rules every ~3 seconds (configurable). Rules only run **in combat** unless you explicitly opt them in for out-of-combat use — see [Out-of-combat rules](#out-of-combat-rules)

### Example: a "healer bot" rule set for Daeran

| Rule | IF | THEN |
|---|---|---|
| 1. Emergency self-heal | Self: HP% < 30 | Heal on Self (mode: Strongest) |
| 2. Revive dead allies | Ally count `>= 1` with Is dead | Cast Spell → Breath of Life on condition target |
| 3. Mass heal | Ally count `>= 3` with HP% < 60 | Cast Spell → Mass Cure Light Wounds on Self |
| 4. Keep Bless up | Self missing buff "Bless" | Cast Spell → Bless on Self |

### Rule Packs

A pack is a named, colour-coded bundle of presets — a reusable "loadout" you can apply to any
companion or pet. Packs live on their own **Packs** tab, after Presets.

**Built-in packs.** Five starter packs are there after installing, each made of presets you can
open and change on the Presets tab:

| Pack | Rules, in priority order |
|---|---|
| **Survival Basics** | Emergency self-heal below 30% HP · patch up after combat (spells and class abilities only, no potions or scrolls) · splash weapons against swarms · attack sleeping or paralyzed enemies. Works on any character. |
| **Party Healer** | Breath of Life on a dead ally · emergency self-heal · Channel Energy when 2+ allies are below 60% · heal the most wounded ally below 50% · Lesser Restoration on ability damage · heal the party after combat. |
| **Frontliner** | Emergency self-heal · attack sleeping or paralyzed enemies · Smite Evil · intercept the nearest enemy that is attacking an ally · otherwise attack the highest threat. |
| **Archer** | Step away when an enemy is in melee with you · finish enemies below 30% HP · focus enemy spellcasters · focus enemy archers. |
| **Blaster & Control** | Mirror Image when an enemy targets you · Fireball on the largest enemy cluster in the first two rounds (3+ enemies) · Haste against 3+ enemies · Hold Person on the humanoid with the lowest Will · Slow when 3+ enemies are not slowed. |

A rule whose spell or ability the character does not have is simply skipped, so a pack never
breaks a character it does not quite fit. Treat the packs as a starting point: delete what you
don't want, or edit the presets. A pack or preset you delete does not come back with an update.
Fireball does not spare your own party, which is why the built-in rule only fires in the opening
rounds.

- **Create one** on the **Packs** tab: hit **+ New Pack**, name it, pick a colour with the
  swatch, then open **Rules** and add existing presets to it — or build it later from a rule
  list, see below.
- **Apply a pack** to a companion or pet with **+ Apply Pack**, above their rule list. Any number
  of packs can be active on the same character at once — each pack's rules are tinted in its
  colour and shown as a chip above the list.
- **Save List as Pack** opens a dialog: a name field (pre-filled, editable) and a checkbox next
  to every rule currently on that companion's (or the Global) list, all checked by default and
  scrollable if the list is long. Uncheck anything you don't want in the pack, then confirm —
  only the checked rules are bundled, in their current list order, and any standalone ones among
  them are promoted to presets automatically. Cancel closes the dialog without changing anything;
  confirming with nothing checked shows a hint instead of saving. The button only works on the
  whole list, not a filtered view — it's disabled while a filter is active, to make that
  unambiguous.
- Rules inserted by a pack stay linked to their presets: edit the preset on the Presets tab and
  every character running that pack picks up the change. Re-applying a pack restores rules you
  deleted without duplicating the ones still there.
- **A preset never enters the same rule list twice, no matter which pack asks for it.** If two
  packs both include the same preset, applying both only ever produces one rule for it — the
  second pack simply shows no chip for that rule, since it's already covered. This matters when
  you delete: that shared rule "belongs" to whichever pack added it first, so deleting *that*
  pack's rules removes it too, even though another pack still lists it. If you only
  want a pack's colour tag gone without risking any rules, use "remove pack marking" (below)
  instead of deleting.
- **Click a chip to open a menu** with two choices: *"Remove pack marking"* leaves every rule
  exactly where it is, in order — only the colour and the chip disappear, and those rules become
  unowned (a later "Save List as Pack" can claim them again). *"Delete this pack's rules"*
  removes exactly the rules currently stamped with that pack, with no undo — the rule order that
  made up your setup is not restored by re-applying, only the rules themselves are. If any of
  those rules are also relied on by another pack, the menu tells you so before you commit.
- Deleting a pack's definition (on the Packs tab) does not touch already-applied rules — they
  stay on every character exactly as they are; only the chip and its colour go away.
- **Export** (on the Packs tab) copies a self-contained pack — including its presets — to the
  clipboard; the **Import** button on the Presets tab accepts both a pack bundle and the older
  preset-array format, so packs can be shared between players.

## Understanding conditions

A few mechanics that aren't obvious from the UI:

### Out-of-combat rules

By default, rules only fire **while the party is in combat** — so your setups don't go off while you explore, loot, or talk. To let a specific rule also run outside combat, add this condition to it:

```
Combat  →  Is In Combat  →  No
```

Any rule carrying that condition gets evaluated out of combat (every ~2 seconds instead of the in-combat ~3). Typical uses: keeping a long-duration buff up between fights, or re-toggling a stance that drops after combat ends. Two things to know:

- Rules **without** the condition are never evaluated outside combat — that's deliberate, not a bug.
- The condition is a real condition: while you're in combat it is *false*, so the group containing it won't match mid-fight. For a rule that should work in **both** states, put the condition in a second condition group (groups are OR'd).

### Groups: AND inside, OR between

Conditions stacked in the **same group** must *all* be true (AND). Add a **second group** for an "or else" branch (OR).

For **Enemy** and **Ally** conditions, AND is *same-unit*: every Enemy row in one group has to be true for **the same single enemy**. So `Enemy HP < 50%` AND `Enemy missing Bless` in one group means "one enemy that is both below 50% and unbuffed" — not two different enemies. To mean different enemies, split them into separate groups.

### "Lowest / Highest / Nearest" subjects sort — they don't stack

Subjects like **Enemy Lowest HP**, **Enemy Lowest AC** or **Enemy Nearest** tell a group *which order* to scan enemies in; they do **not** add an extra "must be the absolute lowest" test. Within one group, only the **first** such subject decides the order.

So a group of:

```
Enemy Lowest HP  →  Within range (<= Long)
Enemy Lowest AC  →  Within range (<= Long)
```

resolves to **the lowest-HP enemy that is within Long range**. The "Lowest AC" row just repeats the range check — it does *not* also require that enemy to be the lowest-AC one. There is no way to demand "lowest HP and lowest AC at the same time"; pick the one that matters and express the other as a plain property (e.g. *Enemy Lowest HP* with *AC < 25*). And if you only want to hit the weakest enemy in range, you don't even need a condition — just set the action's **target** directly to *Enemy Lowest HP*.

### DC – Save

Takes the **save DC of the spell this rule will cast** (your live caster DC, with all buffs and feats) and subtracts the target's matching saving throw — Fortitude, Reflex or Will, whichever that spell uses:

```
DC – Save = margin
```

A **positive** margin means the enemy is *likely to fail* the save; negative means they'll probably make it. Use it to fire save-or-die / save-or-suck spells only at worthwhile targets, e.g. *cast Phantasmal Killer if Enemy DC – Save ≥ 0*. It only produces a value for spells that actually force a saving throw — spells with no save (Magic Missile) and non-save effects like Demoralize can't be measured this way.

The margin also counts situational save bonuses the target carries against this spell: bonuses against the spell's descriptor (for example mind-affecting or fear), against its school, and against arcane or divine spells, plus any extra save DC your caster gets for that save type. Bonuses of the same non-stacking type count once, and only the part above what the save already includes. Bonuses tied to specific spells or ability types, and Mythic halving, are not counted.

### Penetration – SR

Takes your **penetration** for the spell this rule will cast — caster level plus Spell Penetration, Greater Spell Penetration and the mythic penetration bonus — and subtracts the target's **spell resistance**:

```
Penetration – SR = margin
```

The game succeeds against spell resistance when `d20 + penetration >= SR`, so a margin of **−9** is a 60 % chance, **−16** only 25 %, and **−1** or more is certain. Use it to keep a precious slot away from targets that would shrug the spell off, e.g. *cast Hold Monster if Enemy Penetration – SR ≥ −9*. Spells that never check spell resistance and targets without any spell resistance report **+99**, so the row never blocks them. A target that is immune to the spell reports **−99** and fails the row. Some niche penetration sources (class-bound spell lists, a few monster abilities) are not counted.

### Hit Margin (AB − AC)

Your **ally's attack bonus** minus the **enemy's AC**:

```
AB − AC = margin
```

A **positive** margin means you hit easily — it's how many points of slack you have before penalties start costing you hits. A **negative** margin is how far short you are. Both numbers are the *current* values with every active buff, stance and debuff folded in, so you never have to track exact numbers yourself. The attack bonus is the one against that specific enemy, so target-side modifiers such as shooting into melee, flanking and concealment count too. With the `(Ally)` field empty, the best ally is picked separately for each enemy. The `(Ally)` field picks whose attack bonus to use: leave it empty for the party's best, or pin a specific companion. Great for stance decisions, e.g. *toggle Power Attack on only while Hit Margin ≥ -1*.

### Range brackets

**Within range** uses brackets, not raw meters: Melee (≤2 m), Cone (≤5 m), Short (≤10 m), Medium (≤20 m), Far (≤30 m), Long (≤40 m). Use **`<= Short`** for "within 10 m or closer" — `= Short` means *only* the 5–10 m band and excludes anything nearer. Note: Far (20–30 m) overlaps Long (20–40 m) — Long kept its original band so rules created before Far existed behave unchanged.

## Glossary

Every term in the rule editor, in UI order. All checks are **snapshots**: a condition says whether something is true *right now* when the rule is evaluated, never "keep doing X until it changes".

### How a rule is evaluated

- Every tick the **Global** list is checked first, then the companion's own list, each **top to bottom**. Priority is the list position; there is no separate priority number.
- A rule fires when its conditions pass, its target can be resolved and its action is possible right now. If any of those fail, the rule is skipped *for this tick* and the next rule is tried.
- Each tick a companion may issue at most **one command per action slot** (standard, move, swift, free). So a cast from a higher rule and a swift action from a lower rule can both fire in one tick; two rules that need the same slot: the upper one wins.
- While a standard-action command (cast, attack, item) is still running, lower rules wait; only rules *above* it may pre-empt it.
- An attack the party AI started on its own does not hold a rule back as long as its first swing has not happened yet: a rule that fires cancels it, whatever its slot, and the AI attacks again once the rule's command has finished. Once the first swing is done, swift and free rules wait for the rest of the attack and fire right after it. An attack you ordered by hand still holds back swift and standard rules (move rules still override it).
- **Do nothing** is the one hard stop: everything below it is ignored while its conditions hold.
- In combat the lists are re-evaluated every ~3 s (configurable), out of combat every ~2 s — but out of combat only for rules carrying `Combat → Is in combat → No`.
- **Cooldown (rounds)**: after the rule fires, it stays quiet for that many 6-second rounds. `0` = may fire every tick. "Do nothing" has no cooldown.
- **Once per combat**: in combat, the rule fires at most once per companion for each fight. The next combat arms it again. Out of combat the box has no effect, and the cooldown keeps applying as set.
- **Uninterruptible (no other rule may cancel it)**: while this rule's standard-action command (cast, attack, item) is queued or running, no other rule may replace it, not even a rule above it. Move rules and rules that switch a toggle on wait too, since they could cancel it. Swift and free actions, switching a toggle off and *Do nothing* rules work as usual. The box only appears for actions that can use a standard action, and has no effect when the spell is a swift or move action. The protection ends after 18 s (3 rounds) at the latest, so a command that never starts cannot lock the unit out.
- **Enabled**: unticked rules are skipped entirely.

### Condition subjects (who is checked)

| Subject | Meaning |
|---|---|
| **Self** | The companion this rule belongs to. |
| **Ally** | *Any one* party member or pet other than Self. Several Ally rows in the same group must all be true for the **same** ally. |
| **Ally count** | Counts party members and pets, Self included, that satisfy the property; the count is compared with the number on the right (`>= 1`, `< 3`, …). The trace log lists each ally that fails a row with the value it measured, e.g. `count HpPercent LessThan 40 (actual 79)`, or `(actual downed)` for an ally at 0 HP or less, who never counts for HP rows. |
| **Enemy** | *Any one* visible, living enemy currently in combat with the party. Several Enemy rows in a group must all be true for the **same** enemy. |
| **Enemy count** | Counts those enemies; `Enemy count = 0` is a valid gate ("no enemy in combat"). |
| **Enemy: biggest / lowest threat** | Scans enemies in that order (threat ≈ attack bonus + expected damage per hit) and takes the first one that passes the row's property. Also decides which enemy **Condition target** points at. |
| **Enemy: highest / lowest HP%, AC, Fort, Reflex, Will, HD** | Same as above, sorted by that stat. Only the *first* sorted subject in a group sets the order — a second one does not add a "must also be lowest X" test. |
| **Enemy: nearest** | Same, sorted by distance to Self. |
| **Specific ally** | One pinned companion or pet, picked by name. |
| **Combat** | The fight as a whole: `Is in combat` (Yes/No) and `Combat rounds` (6-second rounds since combat started). |

### Properties (what is checked)

| Property | Value | Meaning |
|---|---|---|
| **HP%** | number | Current HP as a percentage of max HP. Downed units count as 0. |
| **Current HP** | number | Current hit points, flat; temporary HP not included. |
| **AC** | number | Current Armor Class with every active buff and debuff. |
| **Fortitude save / Reflex save / Will save** | number | Current saving-throw bonus. |
| **Hit dice** | number | Hit dice (character level without mythic ranks). |
| **Has buff** | buff | The unit carries exactly that buff (picked from the buff list). `!=` means "is missing it". |
| **Has condition** | condition | The unit has that game condition (Paralyzed, Stunned, Frightened, Nauseated, Confused, Blinded, Prone, Entangled, Exhausted, Fatigued, Shaken, Sickened, Sleeping, Petrified, Slowed, Staggered, Dazed, Dazzled, Helpless, Cowering, Death's Door, Dominated, Charmed). On a party member, Dominated also matches when any other effect has turned them against the party. |
| **Affected by** | Poison / Disease / Bleed | Any active effect of that kind, no matter which spell or monster caused it. |
| **Immune to energy** | Fire / Cold / Electricity / Acid / Sonic | The unit is fully immune to that energy type. |
| **Resists energy** | Fire / Cold / Electricity / Acid / Sonic | The unit currently has energy resistance above 0 against that type (Resist Energy, Protection from Energy, race, gear). A used-up Protection from Energy pool does not count, and immunity is not resistance: use **Immune to energy** for that. `!=` means "no resistance". On every subject except Ally count, Enemy count and a named ally an optional amount field next to the energy type compares the unit's highest resistance against that type with the operator (`>=` 20 on Fire matches a unit with Fire resistance 20 or more). Resistances from different sources do not add up; the highest one counts. Leave the amount empty for the plain "has resistance" check. On Ally count and Enemy count the number is the count threshold. |
| **Immune to condition** | condition | The game will never give the unit that condition (same list as **Has condition**), e.g. oozes cannot be knocked prone. `!=` means "can get it". An immune unit never counts as having the condition, so `Has condition != Prone` alone keeps matching it — add `Immune to condition != Prone` to stop recasting Grease on it. |
| **Creature type** | type | Aberration, Animal, Construct, Dragon, Fey, Humanoid, Magical Beast, Monstrous Humanoid, Ooze, Outsider, Plant, Swarm, Undead, Vermin, Incorporeal. Uses the same type facts the game's own spells use; "Humanoid" means "none of the other types". |
| **Alignment** | Good / Evil / Lawful / Chaotic / Neutral | Alignment axis. "Neutral" = neither Good nor Evil (LN, N, CN). |
| **Has class** | class or group | The unit has at least one level in that class, or belongs to the group: Spellcaster (has any spellbook), Arcane, Divine, Martial (a class that is neither arcane nor divine). |
| **Is dead** | Yes/No | Truly dead — needs Raise Dead / Breath of Life. A companion who is down but will get up after the fight does **not** count; use **Downed** for that. |
| **Downed** | Yes/No | Down in combat but not finally dead: the portrait is red and the companion gets up after the fight. Unconscious units (Death's Door) do not count. Only possible while the difficulty option that lets fallen companions rise after combat is on; with it off they are truly dead at once, so use **Is dead**. Ally subjects only. |
| **Is summon** | Yes/No | A summoned monster (Summon Monster, Animate Dead, …) of your party. Pets and companions are not summons. `Ally count  Is summon = Yes  < 2` means "fewer than two of our summons are out". |
| **Is pet** | Yes/No | Animal companion, Aivu, skeletal champion, eidolon, clone or similar. |
| **Wields ranged weapon** | Yes/No | The unit's current weapon is a bow, crossbow, firearm, sling or thrown weapon. Re-checked every tick, so a weapon swap changes it. |
| **Is flying** | Yes/No | The unit flies (winged and airborne creatures). Flyers ignore ground effects such as Grease without being immune to Prone, so pair it with **Immune to condition** for knock-down spells. |
| **Is visible** | Yes/No | The party can currently see the unit (not in fog of war, not invisible). Enemy subjects only. "No" matches enemies the party has seen in this fight and lost sight of within the last two rounds. **Point at condition target**, point spells and walks at the **Condition target** then go to the place where that enemy was last seen, not to where it really is; attacks and single-target spells are not possible. |
| **Is flanked** | Yes/No | The game's own flanking state: at least two enemies are engaging the unit in melee (and it has no "cannot be flanked" feature). This is about attackers, not about being surrounded geometrically. |
| **Enemies adjacent** | number | How many living enemies in combat stand within 2 m of the unit (centre to centre, so a large creature next to the unit can count as 0 — use **Enemies in melee (engaged)** for "is this unit in melee"). |
| **Enemies in melee (engaged)** | number | How many living enemies the game itself treats as in melee with the unit: enemies it threatens plus enemies threatening it, each counted once. Uses the game's own reach (creature size + weapon reach, line of sight), so large creatures and reach weapons count. Self / Ally / Ally count only. |
| **Ability damage** | Yes/No | One of the six ability scores carries temporary damage (what Lesser Restoration cures). Drain is not counted. |
| **Negative levels** | Yes/No | The unit has negative levels (energy drain), temporary or permanent. |
| **Spell slots at level** | spell level (+ optional count) | The unit still has at least one unused spell slot of exactly that level (any spellbook). Fill in the *Min. count* field to compare the number of free slots with the operator instead, e.g. `>= 2` keeps the last slot in reserve. |
| **Spell slots from level** | spell level (+ optional count) | At least one unused slot of that level *or higher*; with *Min. count*, the number of such slots is compared with the operator. |
| **Resource** | resource GUID (+ optional amount) | The unit has at least one use left of that class resource (Ki, Lay on Hands, Arcane Reservoir, …). Fill in the *Amount* field to compare the remaining uses with the operator instead, e.g. `>= 2`. An empty or unusable amount keeps "at least one use left". A GUID the game does not know never matches. Self only. |
| **Within range** | bracket | Distance between Self and the checked unit — see [Range brackets](#range-brackets). Self → Within range is meaningless (always 0 m). |
| **DC – Save** | number | Save DC of the spell this rule will cast minus the target's matching save, including its situational save bonuses against that spell (descriptor, school, arcane/divine) — see [DC – Save](#dc--save). Enemy subjects only. |
| **Penetration – SR** | number | Caster level plus penetration bonuses of the spell this rule will cast minus the target's spell resistance — see [Penetration – SR](#penetration--sr). No resistance → +99, immune → −99. Enemy subjects only. |
| **Hit margin (AB – AC)** | number | An ally's attack bonus against that enemy minus the enemy's AC — see [Hit Margin](#hit-margin-ab--ac). Enemy subjects only. |
| **HD – PartyMax** | number | Enemy hit dice minus the party's highest character + mythic level. Positive = the enemy outlevels you. Enemy subjects only. |
| **HD – PartyMedian** | number | Enemy hit dice minus the median character + mythic level of the active party (mean of the two middle levels when the party size is even, so the margin can end in .5). Pets, reserve companions and ex-companions are not counted. One high-level outlier does not move it. Enemy subjects only. |
| **Targeting me** | Yes/No | This enemy's current attack or spell is aimed at Self. Enemy subjects only. |
| **Targeting ally** | Yes/No | This enemy is aiming at a party member (optionally one pinned companion). Enemy subjects only. |
| **Targeted by ally** | Yes/No | A party member (optionally a pinned one) is attacking this enemy. Enemy subjects only. |
| **Targeted by enemy** | Yes/No | Some enemy is attacking this ally. Ally subjects only. |
| **Cast on it by ally** | ability (+ optional ally) | A party member is casting a spell or ability at this unit right now, including a cast waiting in that companion's queue. Leave the picker on *any spell or ability* to match every cast, pick a group (Healing, Control, Elemental damage) to match every cast in that group, or pick one spell to match only that one (a variant also matches its parent spell, and a group also matches a variant whose parent spell is in it). Healing covers heal spells and anything flagged as restoring HP, and Inflict and Harm spells on an ally healed by negative energy; Control covers paralysis, stun, sleep, daze, fear, compulsion, charm, confusion, petrification, nausea and movement-impairing effects, plus a fixed list of control spells the game does not flag as such (among them Slow, Command, Blindness, Glitterdust, Stinking Cloud, Color Spray and Icy Prison), but never an ability that only targets yourself or allies, such as Rage; Elemental damage covers fire, cold, electricity, acid and sonic, not force, holy or physical damage. A spell can sit in several groups. Without a pinned ally the rule owner's own cast is ignored, so a rule can ask "is a companion already healing this ally?". Weapon attacks never count, and neither do swift-action casts (such as Quickened spells) or casts aimed at a point on the ground. `!=` means "nobody is casting it on this unit". Ally and Enemy subjects. |
| **Is in combat** | Yes/No | Whether the party is in combat. Subject Combat only — see [Out-of-combat rules](#out-of-combat-rules). |
| **Combat rounds** | number | 6-second rounds elapsed since the current fight began. Subject Combat only. |

**Operators:** `<`, `>`, `<=`, `>=`, `=`, `!=`. Yes/No properties only use `=` and `!=`. For **Within range** the operator compares *brackets*, not meters: `<= Short` = within 10 m, `< Short` = within 5 m, `= Short` = the 5–10 m band only.

### Actions (what the companion does)

| Action | Meaning |
|---|---|
| **Cast spell** | Casts the chosen spell. *Sources* chooses where it may come from: spellbook (also wands in quickslots), scrolls, potions. Optional fallbacks are tried in order when the first spell is unavailable. Optional metamagic rod and Arcane Reservoir boost. |
| **Use ability** | Uses a class or racial ability that is not a spell (Lay on Hands, Kinetic Blast, Evil Eye, …). |
| **Use item** | Uses a specific usable item: an equipped wand/scroll/trinket first, otherwise from the shared inventory (potion, then scroll, then wand, then rods and other devices). |
| **Toggle ability** | Switches a toggle ability (Power Attack, Fighting Defensively, stances, Smite …) **On** or **Off**. Fires only when the toggle is not already in that state. |
| **Attack target** | Makes a normal weapon attack on the target. |
| **Heal** | Picks a heal automatically. *Mode* Strongest/Any = highest-ranked (spellbook spell by level > class feature > scroll > potion), Weakest = lowest-ranked. *Sources* can exclude scrolls or potions. *Energy* Auto heals living with Cure and undead with Inflict; Positive/Negative force one. Scrolls that would need a risky Use Magic Device check are only used as a last resort. |
| **Throw splash weapon** | Throws a splash weapon (Alchemist's Fire, Acid Flask, Holy Water …). Any = first in inventory, Strongest = highest damage, Cheapest = lowest value. |
| **Switch weapon set** | Switches to weapon set 1–4. |
| **Move to target** | Walks toward the target until within the chosen bracket ("stop within Melee / Cone / Short …"). Re-checked every tick, so a moving target is followed. Does nothing when already within that distance — which is why **Target: Self** never moves. While the walk is running, lower rules that would need the move or standard action are held back. |
| **Move away from target** | Walks away from the target until farther than the chosen bracket ("until beyond Short" = more than 10 m). Tries straight away first, then sideways and diagonal directions, and takes the reachable point that gains the most distance — a wall behind the unit yields a sideways escape; a cornered unit stays put. **Target: Self** means "away from the enemies around me" (those within 10 m, else the nearest). Re-checked every tick, so a pursuing enemy triggers the next step, and lower move/standard rules are held while the walk runs, same as Move to target. Pair it with a condition such as `Self → Is flanked → Yes` or `Self → Enemies adjacent → >= 2`. |
| **Do nothing** | Issues no command and stops every rule below it for as long as its conditions hold (it has no cooldown). Use it as a blocker, e.g. "if Self HP% < 20 do nothing" above a charge rule. |

### Targets (whom the action is aimed at)

| Target | Meaning |
|---|---|
| **Self** | The companion itself. |
| **Ally: lowest HP** | Party member or pet (not Self) with the lowest HP%. |
| **Ally with condition** | First ally (not Self) with the chosen condition. |
| **Ally missing buff** | First ally (not Self) without the chosen buff. |
| **Specific ally** | One pinned companion or pet. |
| **Ally: most clustered (5 m)** | The ally with the most other living allies within 5 m — for area buffs. |
| **Enemy: nearest / lowest HP / highest HP / highest AC / lowest AC / … / highest HD / lowest HD** | Sorts the visible enemies in combat by that stat and takes the first. |
| **Enemy: highest threat** | Enemy with the highest threat score (attack bonus + expected damage). Default target for attack rules. |
| **Enemy: creature type** | First enemy of the chosen creature type. |
| **Enemy: most clustered (5 m)** | The enemy with the most other enemies within 5 m — for Fireball-style spells. |
| **Condition target** | The unit that made the conditions pass: the enemy matched by an Enemy row, else the ally matched by an Ally row, else Self when only Self rows matched. |
| **Condition target (ally)** | The ally matched by an Ally row, even when an Enemy row in the same group also matched. Never the companion itself. Without a matched ally the rule is skipped, also for Heal and Toggle. |
| **Point at self** | A ground point ~1.5 m in front of the companion — for summons and ground-targeted spells. |
| **Point at condition target** | A ground point ~1.5 m from the condition target, on the side facing the companion. Same enemy > ally > self preference as **Condition target**. With **Is visible** = No it is the place where the enemy was last seen. |

If the target cannot be resolved (no enemy of that type, no ally missing the buff, …), the rule is skipped for this tick and the next rule is tried.

## BubbleBuffs compatibility

Wrath Tactics plays nicely with [Buff It 2 The Limit (BubbleBuffs)](https://www.nexusmods.com/pathfinderwrathoftherighteous/mods/948). The HUD button for Wrath Tactics is placed next to BubbleBuffs' quick-buttons when both mods are installed. There are no shared state conflicts — BubbleBuffs handles pre-combat buff routines, Wrath Tactics handles in-combat tactical decisions.

## Inspiration

Dragon Age: Origins had a wonderful **Tactics** system that let you program companion behavior with slot-based condition-action rules. This mod brings that concept to Pathfinder: WotR.

## Development

See [CLAUDE.md](CLAUDE.md) for dev notes. Built with:

- .NET Framework 4.8.1
- [BepInEx.AssemblyPublicizer.MSBuild](https://github.com/BepInEx/BepInEx.AssemblyPublicizer) for accessing private game fields
- [HarmonyLib](https://github.com/pardeike/Harmony) for game patches
- [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) framework

### Build

```bash
~/.dotnet/dotnet build WrathTactics/WrathTactics.csproj -p:SolutionDir=$(pwd)/
```

On Linux, symlink or create `GamePath.props` pointing to the game's `Wrath_Data/Managed` directory.

## License

MIT
