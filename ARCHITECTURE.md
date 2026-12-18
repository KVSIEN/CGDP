# Architecture

How the systems fit together. [README.md](README.md) lists the folders,
[SETUP.md](SETUP.md) says how to wire a scene, [FEATURES.md](FEATURES.md) says what the
game does. This file explains **who talks to whom, and why** — read it before adding a
system, so it plugs into the existing seams instead of growing a parallel one.

## The idea in one paragraph

Gameplay is built from small components that don't know about each other. They meet in
three ways: a **serialized reference** for things that always belong together (a weapon and
its owner's inventory), a **static event bus** for "something happened, whoever cares can
react" (a hit, a noise, a quest signal), and a **ScriptableObject asset** for tuning and
content. Rules (damage maths, loot rolls, pacing, locks, map generation) live in plain C#
classes with no Unity dependency so they can be unit-tested; MonoBehaviours own the
lifecycle, hold the references and forward the work.

## Layers

```
 Data assets (ScriptableObjects)   WeaponData, EnemyData, LootTable, MapGenerationSettings …
        │ read by
 Rules (plain C#)                  HealthManager maths, LootTable, PacingCycle, LockProgress,
        │ driven by                RoomStructurePlanner, ModifierSet, Conversation …
 Components (MonoBehaviours)       Player*, Enemy*, Weapon*, Door, Pickup … own Unity lifecycle
        │ announce through
 Event buses (static events)       CombatEvents, Noise, ImpactEvents, FeedbackBus, QuestEvents …
        │ listened to by
 Presentation                      HUD, FeedbackPlayer, ImpactSpawner, CameraEffects, DirectorMusic
```

Dependencies point **down and across buses, never up**: a weapon never references the HUD;
the HUD (or `FeedbackPlayer`) listens to a bus. Nothing in `CGD.Runtime` may reference the
`CGD.Editor` assembly.

## Scene start-up

Order matters; `[DefaultExecutionOrder]` makes it explicit:

| Order | Component | Why it goes then |
|---|---|---|
| -1000 | `PlayerInputHandler` | Input is built before anyone reads it. |
| -500 | `LevelBuilder` | The level (rooms, NavMesh, player placement) exists before other components wake. |
| -200 | `GameFlow` | Game state exists before anything asks it to change. |
| -190 | `GameTime` | Pause / time scale are ready. |
| -100 | `PlayerMantle` | The mantle runs ahead of movement. |
| -50 | `WorldMapArea` | Fits itself to the built level. |
| 100 | `CameraEffectsController`, `PlayerDodge`, `ExpeditionRunner` | Run after the player's own setup (starting stacks, loadout). |

Scene-level singletons: `GameFlow`, `GameTime` and `ExpeditionSession` (all on the
`GameFlow` prefab, persisting across scene loads) and `AudioPool` (on `GameManager`).
They are reached through `Instance`, and every caller must tolerate it being absent so a
scene still plays on its own. Each resets its static in a `RuntimeInitializeOnLoadMethod`
so Enter Play Mode without domain reload stays safe. Add a singleton only for something
that genuinely exists once per game.

## Event buses

All are `static event` + a `Report/Emit/Play` method. **Subscribe in `OnEnable`, unsubscribe
in `OnDisable`** (static events outlive scenes). Payload types live beside the bus, never in a
listener's code, and values a caller could mix up (several floats) go in a named struct such as
`NoiseEvent` or `CameraImpulse`.

| Bus | Raised by | Heard by |
|---|---|---|
| `CombatEvents.DamageDealt` | `HealthManager` once a hit is resolved | `CombatFeedback` (hit markers, kills), `PlayerHealth`, `PlayerPerks`, `CombatActions`, `GameDirector` (stress) |
| `Noise.Emitted` | weapons, melee swings, grenades, abilities, enemies | `EnemyAI` perception (hearing), `Stealthable` (reveal) |
| `ImpactEvents.Occurred` | projectiles, hitscan, melee hits (each carries its shooter's `DamageSource`) | `ImpactSpawner` (decals, sparks, sounds per surface), `EnemyPerception` (near misses → under fire) |
| `FeedbackBus.Requested` | pickups, shop, crafting, encounters, quests, director, perks … | `FeedbackPlayer` (feed, flash, rumble, shake) |
| `QuestEvents.Reported` | enemy deaths, pickups, resource nodes, `QuestSignal` | `QuestTracker` (objectives), `ConditionLock` (door locks) |
| `CameraImpulses.Emitted` | grenades and other explosions | `CameraEffectsController` |
| `ObjectiveFeed.Changed` | Siege / Gauntlet encounters | `ObjectiveHUD` |
| `HitMarkerFeed.Raised` | `CombatFeedback`, for hits the Player deals | `HitMarkerHUD` |
| `LevelExit.Used` | the level's exit | `ExpeditionRunner` |
| `Vendor.Opened`, `CraftingStation.Opened`, `Npc.ConversationStarted` | interactables | `ShopPanel`, `CraftingPanel`, `DialoguePanel` |
| `GameSettings.Changed` | the settings menu, after applying | `CrosshairHUD`, `AudioMixerController` |
| `EnemyCallouts.Raised` | `CalloutSender`, `AlarmPanel`, `SurveyBeacon` | `EnemyAI` perception, `EnemySquad` (relays to the squad) |
| `FallenAllies.Fell` | `EnemyAI` as it dies | `EnemyAI` perception, `EnemySquad` |
| `EnemyBarks.Spoken` | `EnemyVoice` after a bark plays | nothing yet (meant for captions and HUD hints) |

Rule of thumb: if the sender would otherwise need a reference to the HUD, audio or
camera, use a bus. If two components always travel together, use a serialized reference.

## Following one thing through the code

**A shot lands.** `PlayerInputHandler` (attack bound via `InputBindingSettings`) →
`WeaponController` asks `WeaponTrigger` what the button means → `WeaponFireBehavior`
raycasts/spawns a `Projectile` (pooled) along `PlayerCamera`'s aim — from the eye toward
the point under the crosshair, so in third person cover in front of the character stops it → `Hitbox.TakeDamage` forwards to its
`HealthManager` → damage resolves in one place: region multiplier → armor → interceptors
(a raised guard) → shield → health → `CombatEvents.Report`. Beside that, the shot reports
`ImpactEvents` (surface effects) and `Noise` (enemies hear it). Stats flow in through
`CharacterStats` (base data → equipment → presets → timed buffs). The player's movement reads it (and `Stunnable`'s slow) through one `MovementModifiers`, cached and recomputed only when a movement stat or the slow changes (`Stunnable.SpeedChanged`); add a movement source by modifying an `ItemStat`, not by touching the movement code. Reading a stat goes through `StatReading` (`Resolve` for a base value, `Scale` for a multiplier with a floor) and the named rules in `MovementStatRules`, `PlayerStatRules` (acting, stealth, cooldowns) and `CombatStatRules` (what a hit carries — `HitStats` — plus fire rate, reload, range, recoil and spread, shared by guns, melee and enemies); meters take their capacity and regen from stats named on their `MeterDefinition` (`MeterSet`). Swapping one source's modifiers for another's (worn gear re-applied, armor replaced) goes inside `CharacterStats.Batch()`, so listeners (`HealthManager`, `MeterSet`) hear each stat once with its final value instead of a dip in between. A preset with *Refresh When Reapplied* restarts its running copy on re-cast rather than stacking.

**An enemy notices you.** `EnemyAI` is a thin MonoBehaviour: it builds the plain classes that
make up the enemy (`EnemyMotion` for speed and facing, `EnemyRouting` for paths, melee,
`EnemyRangedCombat`, perception, tactics…), ticks them and its behavior tree, and handles
stuns, staggers, death and pooling. Nodes reach the parts through it (`Ai.Motion`,
`Ai.Perception`); attacks go through the same `IDamageable` path as the player's.
`EnemyPerception` is the only place an enemy learns anything: it samples sight and
footsteps on a staggered timer, takes `Noise`, hits and `EnemyCallouts` as they happen,
and turns them into an `AwarenessMeter` value, an `AwarenessLevel` and a belief
(`LastKnownPosition`, a guess once the target is out of sight). With several hostiles in
its senses it picks its target by how strongly it senses each, multiplied by the
`TargetWeights` of its data's `TargetPriorities` (focus, retaliation, wounded, distracted) —
how a faction's temperament shows in a crowded fight. Tree nodes read
`TargetPosition` — the real position only while the target is sensed — so no node can
know more than the enemy saw. `EnemySearch` is the notice → approach → look-around
routine behind Investigate. Space works the same
way: a scene's `CoverMap` lists every cover spot (scanned from the NavMesh), but each
enemy's `CoverKnowledge` holds only the spots it has learned (home turf, then what it
sees), and `EnemyTactics` answers cover / flank / hiding-spot questions from that and the
believed threat position. Longer routines live in plain classes the nodes call
(`Enemies/Routines/`): `EnemySearch`, `ReturnStep`, `RetreatStep`, `RaiseAlarmStep`; beside them `EnemyPost` (guarding),
`EnemyMorale`, `AttackTokens` (how many enemies may melee or shoot one target at once).
Nodes stay thin wrappers that decide *when*; they report `AiState` and `EngageStep` so
visuals, animation and audio follow.

**Abilities are built from action timelines.** An `Ability` is what a slot holds: cost, cooldown,
charges, cast time and an `Execute(AbilityContext)`. A hand-written ability class suits a one-off
(a summon, a stealth); anything made of *a move, a strike, a shot, a heal, a buff, a reflect* in
some order is a `TimelineAbility` over an `ActionTimeline` instead: events on integer frames
(one per physics tick) that hit shapes (`ShapeHitEvent`, `SwingHitEvent`, `BeamEvent`), fire
(`SpawnProjectileEvent`), leave ground (`SpawnZoneEvent`), push (`ForceEvent`) and, in
`Abilities/Events/`, act on the caster and its targets: `DashEvent`, `BlinkEvent`,
`ApplyEffectsEvent` (heal, shield, plating, cleanse, status effects, timed buffs on self, the
struck or a `TargetSelector`'s picks), `ReflectEvent`, `InvulnerableEvent`. Events share one
`ActionContext`, which remembers everything struck (`Struck`) so later events can act on it, and
any event can be gated by `ActionCondition` (always / if something was hit / if nothing was). The
ability's runner hands its events an `AbilityActionContext` carrying the `AbilityContext`, so caster
events work for the player and for enemies alike; a timeline played any other way (a weapon swing,
a reflect's counter) has a plain context and caster events do nothing there. Combat does not
depend on Abilities. What a caster can do beyond that is a capability interface on `AbilityContext`
(`IDasher`, `ITeleporter`, ...) implemented once by the player and once by enemies. Hit shapes can
be stopped by scenery (`ActionTimeline.CoverMask`, the same `CoverCheck` rule blasts use). Hit
events in a *hit group* strike as one attack, fighting-game style: they offer their hits to
`ActionContext.Groups` (`HitGroups`), and once every event has ticked each target takes only the
highest-priority hit its group offered, each group striking a target once per timeline; ungrouped
events land their hits straight away. Both paths land a hit through `ActionHits`. A
`SwingHitEvent`'s damage also varies along its blade, by a shared `BladeProfile` asset per weapon blade (its `BladeZone`s), and over its frames (a curve). Sweet spots are optional game-wide: `CombatRules` (registered by `GameFlow` through `GameFlowSettings` into `CombatRuleset`, as the difficulty table is) can switch every profile off; with no rules registered every optional mechanic is on.

**Melee moves branch in `MeleeMoves`.** `MeleeController` reads the press (light or heavy) and
asks `MeleeMoves.Pick` for the attack: a heavy after light step N is that step's finisher
(`MeleeWeaponData.HeavyFinishers`), a light press that opens a combo is the air, dodge or sprint
opener when the weapon has one (`MeleeMoveContext`), anything else the light combo or heavy
attack. Optional slots are `OptionalMeleeAttack` (Unity can't leave an inline attack empty).

**The player's abilities: slots, caster, gear.** `PlayerAbilities` only reads the four slot inputs.
What is slotted is `AbilitySlots` (plain C#, changed with `Assign`/`Clear`, which refuse abilities the
player can't cast: `Ability.Users`, which events narrow through `IAbilityUsers`). Every cast, from a slot
or a held tome, goes through one `AbilityCaster`: it checks, pays, executes and spends, runs the single
cast allowed at a time, and keeps one `AbilityState` per *ability* (charges, recharge, Surge), so a
cooldown belongs to the ability and never to the slot or the item that offers it. Gear grants abilities
through `AbilityPerk` (an ordinary rolled or guaranteed perk): `PlayerGearAbilities` watches the gear in
effect (worn armor, the weapon in hand, a held artifact) and `GearAbilities` slots what it grants into
free slots and takes it back when the gear comes off. The Character window's `AbilitySlotsSection` and
`AbilityHUD` read the same `AbilitySlots`.

Enemies use the player's ability system as-is: `AbilityContext` describes any caster
(`CasterTransform`, `CasterRigidbody`, `AimTransform`, `Health`), and `EnemyAbilities` /
`GrenadeThrower` are plain classes owned by `EnemyAI`. Group behaviour coordinates
without taking control. **Encounters** (`EncounterBoard`, a static list the enemies tick a
couple of times a second) group kin of one faction fighting the same target; each picks a
lead (`Succession`) and hands out a `SquadRole` per member from its faction's doctrine
(`RoleAssignment`, both pure), and shifts posture when its lead falls. **Faction overseers**
(`Overseers`, also ticked by the enemies) are each faction's own director: a `MenaceGauge`
that can hold the faction back, vague hints to calm members, and escalation. An
**`EnemySquad`** placed in a scene only adds a radio relay and leader-loss morale (and makes
its members coordinate). Tree nodes read `EnemyAI.SquadRole` and the blackboard keys these
publish, and decide for themselves.

**An enemy decides with a behavior tree.** Every enemy runs the `BehaviorTreeAsset` named by
its `EnemyData` (there is no other brain): `EnemyAI` ticks a `BehaviorTree` — the agent's own copy of the
asset's nodes (the asset is shared and never changes at runtime; per-agent state lives on
the copies, made with `CreateInstance`). A `Subtree` node instantiates its asset into the same copy, so
shared branches cost nothing extra and keep one blackboard. That is what a *behavior* is: a
branch in its own asset, run by a Subtree, which the Behavior Composer
(`Editor/BehaviorTrees/Behaviors/`) adds to enemy types, reorders and switches off (an off
Subtree fails at once and never builds its tree), so enemy types are put together from
shared behaviors rather than copied trees. A behavior can name some of its node values as
*settings* (`BehaviorSetting`, on the asset); each Subtree passes its own values, and an
`EnemyData`'s `BehaviorTuning` list layers that enemy type's values (and per-type switch-offs)
on top. `BehaviorTree.Instantiate` writes them into the agent's node copies as the tree is
built (`BehaviorSettings`, reflection at spawn only — nothing per tick), so one asset runs
with different numbers per use and per enemy type without being copied. Interruptions use abort modes
(`AbortMode` on Sequence/Selector): composites re-check only *conditional* nodes —
conditions, and gates like Cooldown that answer "may this run now?" — never actions.
Debugging hooks stay out of the hot path: nodes only report to a `BtTrace` when the
editor has started one for the agent it watches, and the editor's `BtTreeValidator`
checks authored assets, not running ones. Nodes call the same `EnemyAI` capabilities the
states use (movement, `EnemyPerception`, `EnemyRangedCombat`, melee) and report the
`AiState` the visuals show. Stuns pause the tree; death aborts it. The editor
(`Editor/BehaviorTrees/`) is a GraphView over the asset, editing it through an
`internal` authoring API (`InternalsVisibleTo CGD.Editor`) so gameplay code can't rewire a
shared tree. In Play mode it reads the selected `IBehaviorTreeOwner`'s copy for the live view.

**A run.** `GameFlow` (state: Playing / Paused / Victory / GameOver…) is the only thing that
pauses time or loads scenes. `ExpeditionSession` keeps the ship's hold between scenes;
`ExpeditionRunner` hands the packed kit to the player at the start and, when `GameFlow`
reaches Victory (extract) or GameOver (death), settles it through `ExpeditionLedger`.

**A generated level.** `Map/Generation` passes build a `MapGraph` (rooms, connections,
factions, gates, objectives) from a `MapGenerationSettings` style and a seed →
`LevelBuilder` turns it into geometry: `LevelLayoutBuilder` (grid placement, corridors) →
`LevelGeometryBuilder` / `LevelWallBuilder` (floors, walls, structure split into full-height
and low cover by `CoverHeights`; laid as boxes in `Geometry/Meshing`: floor tiles merged by `TileSlabs`,
faces pressed together dropped by `HiddenFaceCuller`, meshes in cullable chunks by `BoxMeshBuilder`) → `DoorwaySignBuilder` (signs and room labels) →
`RoomPopulator` (props planned by `RoomFurnisher`, enemies, loot, encounters per room function and faction) → NavMesh
bake → `CoverMap` scan → player to the Start room, `LevelExit` in the Exit room. Meshes,
materials and the map texture made on the way are tracked in `GeneratedAssets` and freed
with the `LevelBuilder`. Same seed ⇒ same level (`Core/Random`). The editor previews run the same
passes without spawning anything: the Map Graph window's Blueprint (`LevelLayoutBuilder` + `RoomFurnisher`)
and the Room Lab (`RoomSampleBuilder`: one room, either from a one-room graph or a room of a saved graph).

**Pacing.** `GameDirector` turns damage taken and kills into an intensity and a pacing
phase; `ReinforcementSpawner`, `SupplySpawner`, `DirectorMusic` and `PatrolProbes` read its
phase and pressure and decide for themselves what to do. The director never spawns anything.
Enemies hear it without a reference: each frame it publishes an `EnemyPacingState` to the
static `EnemyPacing` (phase, pressure, stress and that phase's `PhaseConduct` — bold-move
budget, attacker / search / fall-back scales), cleared to `Undirected` when it goes away.
It only shapes *how boldly* enemies act — attack token limits, search time, morale break
point, the level-wide `BoldMovePermits` that `Director Permit` nodes take — never what they
know, so honest senses stay honest. Trees read it as blackboard keys and `Pacing Is`.
`DirectorNarration` turns phase changes into a HUD line and a shout from a nearby enemy
that is already engaged.

**Enemies speak.** `EnemyVoice` (a plain class `EnemyAI` owns) maps the enemy's own events —
state and engage-step changes, throws — to a `BarkKind`, looks the line up in its type's
`EnemyBarkSet` and asks the level-wide `BarkRules` (in `EnemyBarks`) whether it may speak
now. Trees and the director ask for extra barks through the same path, so spacing holds
for everything; `EnemyBarks.Spoken` lets captions or HUD hints follow without touching
enemies. The tree editor stays generic: agents that implement `IBtAgentStatus` add their
own rows to the live view (`EnemyStatusReport` for enemies).

## Conventions that keep this working

- **One home per rule.** Damage maths live in `HealthManager`, state in `GameFlow`, time in
  `GameTime`, cooldowns in `CooldownTimer`, stat maths in `ModifierSet`. Extend those
  rather than re-implementing them.
- **Data in assets.** New tunables go in a ScriptableObject under `Data/<Feature>/`, not as
  constants in a component.
- **Extension points are subclasses of an asset.** New fire behavior → `WeaponFireBehavior`;
  new artifact kind → `OffhandBehavior` + `OffhandUse`; new encounter → `RoomEncounter`;
  new room look → `FactionDesign` / `RoomFunction`; new dialogue effect → a dialogue
  action or condition; new AI behavior → a `BtAction` / `BtCondition` (enemy ones derive
  `EnemyAction` / `EnemyCondition`, in the folder matching their menu path) tagged
  `[BtNodeInfo]`, which the tree editor lists itself; a decorator that gates its child
  overrides `IsConditional` / `CheckCondition` so abort modes respect it.
- **Pool what spawns often** (`PrefabPool`, `IPoolable`) — projectiles, grenades, popups.
- **Tests** cover the plain-C# rules (`Tests/EditMode`); a new rule class should come with one.
- **Docs move with the code:** gameplay change → FEATURES.md, scene wiring change → SETUP.md.
