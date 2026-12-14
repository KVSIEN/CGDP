# CSS Paradise: Game Design Document

## About This Document

Each section describes the design first. Where the Unity prototype already does something, an **In the Prototype** block says what is built. Where design and prototype disagree, the difference is listed under Open Questions instead of being decided here.

| Label | Meaning |
|-------|---------|
| **Built** | In the prototype as a baseline. Values and content are placeholders to test and tune |
| **Designed** | Decided, not built yet |
| **Proposed** | An idea to evaluate, not decided |
| **TBD** | Not defined yet. Left open on purpose, no assumptions made |

Prototype details live in FEATURES.md (what the game does) and WEAPON_BALANCE.md (weapon tuning targets). The In the Prototype blocks were last checked against the prototype on 2026-12-06.

### Contents

1. Game Overview: Vision, Design Pillars, Player Experience, References
2. Gameplay: Core Loop, Docked Ship and Extraction, Starting Room, Movement and Controls, Combat System, Gear and Items, Damage Calculation, Status Effects, Stealth, Enemies, Reality Mechanics, Reality Signatures, Map Structure, Resources, Economy NPCs and Quests, Progression
3. World: World at a Glance, The Incident, The Quantum Core, The Three Realities, The CSS Paradise
4. Characters: The Player, The Captain, Paradise, The Central Tension, The Inhabitants
5. Realities: Overview, TECH, BIO, VOID, Three Worlds Aboard
6. Narrative
7. Art and Audio
8. Interface
9. Production
10. Open Questions
11. Proposed Concepts

---

# 1. Game Overview

## Vision

### Elevator Pitch

You are aboard the CSS Paradise, a colonial starship torn apart by a cosmic anomaly and stitched back together by an AI that broke its own rules to save the colonists. Three incompatible realities, technological, biological and cosmic, now occupy the same hull and bleed into one another without warning. The AI that saved everyone is still there, holding the realities together from the ship's core. It is no longer the mind that was meant to be in charge, and no one knows what it wants.

Each run drops you into a procedurally generated section of the ship. The layout, reality balance and threats change every time. The world, its history and its mysteries persist across runs.

### Genre

Extraction roguelite with exploration, survival and narrative elements: procedurally generated runs, a risk and reward extraction loop, persistent lore and meta progression across runs.

### Platform

TBD. The prototype is built in Unity 6 (URP).

### Target Audience

Players who value atmosphere, discovery and narrative ambiguity over explicit objectives. People who liked piecing together the story of Outer Wilds, the systemic environment of Prey or the tension of Alien: Isolation, and who are drawn to the *questions* more than the combat.

### What Makes It Different

* **The environment is the central system.** Reality itself is unstable, not just the enemies or puzzles.
* **The realities share one space.** They are not levels or biomes. They contest the same rooms at the same time.
* **The antagonist, if there is one, is the ship's own mind.** Not evil, just unbound.
* **The player starts knowing nothing.** The ship's history, the realities, Paradise and their own identity are all mysteries uncovered through play.

## Design Pillars

Every design decision is measured against these.

1. **Unstable Ground.** The world never feels reliable. Not through jump scares or unfairness, but through the sense that the space you are in might not stay the way it is. Reality instability is the world, the mechanic and the theme.
2. **Neither Side Is Wrong.** The Captain and Paradise are a genuine dilemma, not good versus evil. Every piece of evidence complicates the picture instead of simplifying it.
3. **Discovery Over Direction.** Answers are earned through survival, exploration and evidence gathered across runs. Minimal waypoints, quest markers and explicit objectives. The ship is the puzzle, the player's curiosity is the engine.
4. **The Environment Tells the Story.** Logs and dialogue supplement, but the space itself is the main storytelling medium: a corridor overtaken by BIO, a terminal still running TECH diagnostics, a room where VOID has bent the geometry.
5. **Systems That Reflect the World.** Mechanics emerge from the fiction. If reality is unstable, the player's tools are unstable too. If the ship's mind is split, the systems the player touches reflect that split.

## Player Experience

TBD.

## References

Games this document points to as touchstones:

| Game | What it informs |
|------|-----------------|
| Outer Wilds | Piecing a story together through discovery |
| Prey | A systemic environment |
| Alien: Isolation | Tension |
| Hades, Enter the Gungeon | Escalating tiers with the main antagonist as the final wall |
| Dark Souls | Shortcuts that only open from the far side |
| God of War | The sidestep into roll dodge |
| Arc Raiders | Lower tier materials crafting into higher tiers, so they stay useful (see Tier Upscaling) |

---

# 2. Gameplay

## Core Loop

> Docked Ship → Starting Room → Explore → Gather → Craft → Push → Boss → Extract → back to the Docked Ship

| Step | What happens |
|------|--------------|
| **1. Docked Ship** | Choose which stored gear to bring. Anything brought can be lost on death |
| **2. Starting Room** | Receive a random starting loadout. Craft at the hub. The room is always safe |
| **3. Explore** | Push into the generated map. Read which reality holds each room. The way to the boss is never shown |
| **4. Gather** | Collect resources from enemies and the environment. Each reality yields its own materials |
| **5. Craft** | Return to the hub and turn materials into gear, consumables and upgrades. Higher quality resources raise the chance of higher tier gear |
| **6. Push** | Go back in better equipped. Complete the boss unlock conditions while rooms repopulate around you |
| **7. Boss** | Fight the map's boss. Its reality stays unknown until you reach the boss room |
| **8. Extract** | Victory keeps everything. Death loses everything brought and found |

### The Tension

Every run is a bet placed before the player knows what they are walking into:

* **Bring nothing**: rely on the random starting loadout. Low risk, harder run.
* **Bring everything**: best odds, but lose it all on death. High risk, easier run.
* **Bring selectively**: weigh the stakes against the map's difficulty. The sweet spot most players find.

### Meta Loop

What persists across runs and deaths:

* **Docked ship storage**: gear and resources from successful extractions.
* **Skill trees**: permanent passive upgrades (see Progression).
* **Player knowledge**: systems, enemy patterns, reality cues and lore.
* **Boss progression**: advancing through difficulty tiers toward Paradise.

The character forgets. The player does not. The gap between what the character knows and what the player knows is the narrative engine. Mechanical and narrative progression run side by side: the player gets stronger and learns the truth at the same time.

### In the Prototype

**Built.** The full loop runs in the MapGenerator scene: start in the hub, pick up the run's kit, explore, finish the main objectives to open the boss room, kill the boss to open the Exit, extract, review the run on the ship screen, pack a kit and deploy again. The ship's hold is saved between play sessions. Permanent progression is a placeholder: **ship upgrades** bought with what extractions bring home (see Docked Ship and Extraction). Not built yet: skill trees.

## Docked Ship and Extraction

The player's persistent base is a small vessel docked to the hull of the CSS Paradise. It sits outside the anomaly and outside the tug of war between realities.

* **Storage**: gear, resources and items brought back from runs.
* **Loadout**: the player chooses what to bring before each run.
* **Safety**: the only guaranteed safe space.

The player always enters through the same docking port. The port is fixed, but the interior rearranges between runs as the realities shift, so the same airlock leads somewhere new every time.

| Outcome | Result |
|---------|--------|
| **Victory** | Keep all looted gear, resources and crafted items. Everything goes to the docked ship |
| **Death** | Lose all gear brought and everything found. The player is cloned and their memory resets. Gear stored on the docked ship is never at risk |

Better gear makes runs easier but raises the stakes. The starting room hub still provides a baseline loadout each run, so stored gear supplements it and is never required.

### In the Prototype

**Built.**

* The Exit room's pad is the extraction point (hold Interact). Everything carried, pack, weapons and worn armor, goes into the ship's hold.
* After every run a ship screen shows the result (EXTRACTED, or KILLED IN ACTION with what was lost), the hold and the kit for the next run. **Deploy** starts a run with the packed kit on top of the starting loadout.
* Leaving a run early (restart or main menu) counts as not making it out.
* **Emergency Exit** rooms hold an escape pod that ends the run early. Weapons and worn armor make it home, but only half of each stack in the pack fits and loose gear in the pack is left behind.
* The hold, the packed kit and the ship upgrades are saved to disk and survive quitting the game. A run in progress is never saved: quitting mid run loses what was taken in.
* **Ship upgrades** are permanent and bought with credits plus scrap, cloth or data cores from the hold: Hull Plating (max health), Reactive Armor (armor), Servo Tuning (move speed), Targeting Suite (damage) and Ability Coolant (ability cooldowns), each with two or three levels. They stand in for the skill trees until those are designed.
* The ship screen also shows **run statistics**: the run's length, kills by enemy tier and damage dealt and taken, plus lifetime totals.
* The docked ship is a screen, not a scene yet.

## Starting Room

A safe room at the start of every map. It is both the launch point and a hub to return to during the run.

It solves two problems:

1. **Fair start**: the player always begins with enough to survive if they play well.
2. **Persistent hub**: a place to craft, upgrade and restock between pushes.

### Starting Gear

| Slot | What | Purpose |
|------|------|---------|
| **Weapon** | 1 random weapon, ranged or melee, with ammo if it needs it | Baseline combat option |
| **Gear** | 1 random armor piece | Baseline survivability |
| **Cash** | Starter credits | A first purchase or trade |
| **Consumables** | A small supply of healing and utility items | Early sustain |
| **Crafting materials** | A starter bundle of basic resources | Enough for first upgrades or extra consumables |

The set is fully random: not tailored to the map, but always viable for the early game. The player never starts with a full loadout or four abilities. Filling the weapon wheel, equipment slots and ability slots is part of the run.

### Hub Stations

| Station | Function |
|---------|----------|
| **Crafting** | Combine materials into items, components and tools |
| **Cooking** | Prepare food, healing items and buffs |
| **Smithing** | Forge and upgrade weapons and armor |

Stations are always available. What the player can make depends on the materials and recipes they have found.

The starting room is never contested by the realities and never repopulates.

### Flow

The starting room creates a rhythm:

1. **Spawn**: assess the starting gear and use stations if materials allow.
2. **Push**: venture into the map, gather resources, fight and explore.
3. **Return**: come back to the hub with the gathered materials.
4. **Upgrade**: craft, cook and smith with what was found.
5. **Push again**: re-enter the map better equipped.

### In the Prototype

**Built.**

* No enemies spawn in the starting room. The player arrives empty handed and picks up the run's kit around the room:

| Station | What it gives |
|---------|---------------|
| **Weapon locker** | One random Common weapon (Modular Pistol, pistol, SMG, assault rifle, shotgun, dagger, arming sword or axe) and 3 to 5 magazines of its ammo |
| **Gear locker** | One random Common armor piece, worn on pickup |
| **Supply table** | Bandages, sometimes a combat stim, one or two frag grenades, some scrap metal and cloth, and 150 to 250 credits |
| **Quartermaster** | A vendor selling ammo, bandages, stims, grenades, scrap metal, cloth and one or two Common guns. Buys loot and takes trade ins |
| **Hub Workbench** | Crafts Common and Uncommon recipes (see Crafting) |

* The kit is rolled from the level's seed. Gear packed on the docked ship is added on top of it.
* Cooking and smithing stations are not built.

## Movement and Controls

**Built.** Not part of the original design. These are baselines for playtesting.

* **Movement**: walk, sprint, crouch, slide, jump and mantle (pulling up onto ledges). Movement is physical and tuned for responsiveness rather than realism.
* **Dodge**: a short evasive move. Rolls and dashes give brief invulnerability and block attacks until they finish. Several styles are prototyped to find the right fit: sidestep into roll (default), committed roll, steerable boost, long dash and air dash. The final choice is TBD.
* **Traversal**: maps span several decks. The player moves between them by stairwells, ladders through floor hatches, gallery lifts and balconies with stairs down into a room. Open stairwells can be jumped down for a quick one way drop. There is no fall damage. Crawlspaces are low holes through walls that only a crouching player fits through, and windows let the player look into the next room before entering.
* **Camera**: first and third person, switchable at any time, with aim down sights in both, a shoulder swap and a lock on. The final perspective is TBD.
* **Input**: keyboard, mouse and gamepad, every action rebindable. Holding a weapon or item key opens a selection wheel. Optional input buffering remembers a press briefly and acts on it as soon as possible.

## Combat System

### Weapon Wheel

The player carries up to four weapons and switches between them mid combat.

* Any combination is allowed: melee, ranged, relic, from any reality.
* Ranged weapons are powerful but use ammo. Melee costs stamina instead. VOID relics run on cooldowns.
* Using an ability tied to a weapon switches to that weapon. This is a setting the player can turn off.
* Mixing weapon types and resource models opens up combos.

**In the Prototype (Built):** four slots, picked with keys 1 to 4, the scroll wheel, a hold wheel or a "last weapon" toggle. Each weapon has its own draw time, and swapping then dodging skips the draw. Picking up a weapon with a full wheel swaps out the one in hand. A quick melee attack is always available alongside a gun. Weapon abilities are not built.

Each slot holds a **main** weapon and an **offhand**: a shield, a VOID artifact or a one handed melee weapon. The offhand only works under a one handed main (pistol, SMG, dagger, sword, axe), and holding one costs a gun some accuracy. So *sword and shield*, *shotgun*, *pistol and mirror* are each one key press.

### Weapon Types by Reality

**Designed.**

| Reality | Role | Melee | Ranged | Resource model |
|---------|------|-------|--------|----------------|
| **BIO** | Melee dominant, the wheel's backbone | Daggers, swords, axes, hammers, spears, shields | Bows, crossbows, early black powder guns (see Cultural Weapon Styles) | Melee is free and always reliable. Arrows and bolts are crafted from common materials. Black powder guns draw on the shared bullets pool |
| **TECH** | Ranged dominant | Combat knives, blades, batons, for when the ammo runs dry (see Cultural Weapon Styles) | Pistols, rifles, shotguns, SMGs, energy weapons | Bullets and energy cells, both scarce |
| **VOID** | Relics and noir firearms | Ritual daggers, sacrificial blades, occult tools (see Cultural Weapon Styles) | **Relics**: sceptres, wands, books, staves. **Antique firearms**: revolvers, lever action rifles, double barrel shotguns | Relics run on cooldowns, stronger ones recharge slower. Firearms use bullets |

VOID relics never compete for ammo. They fill the gaps between reloads and give ranged options to a melee build.

**In the Prototype (Built):** VOID relics exist as **artifacts** held in the offhand, not as weapons on the wheel. An artifact gives its rolled stats while held (a curse is just a negative stat), and some also have an active use on the right mouse: tap to cast, or hold to keep a ward or buff up while it drains stamina. Included: **Hand Mirror** (hold to throw back hits from the front), **Whispering Tome** (a spell with two charges that pierces armor), **Bone Idol** (more crit, less max health, no active use) and **Oil Lantern** (hold for steadier aim and status resistance). They are rare loot in VOID territory.

### Cultural Weapon Styles

**Proposed.** Each reality's weapons follow its cultural influence (see Art and Audio, Cultural Influence), so a weapon tells the player which reality it came from before they read the tooltip. The cultural style is the look, name and animation of a weapon. Stats, tiers and quality follow the weapon family (dagger, sword, axe, hammer, spear), so a family plays the same in every reality and only its regional form changes.

| Family | TECH: Asian | BIO: European | VOID: American |
|--------|-------------|---------------|----------------|
| **Dagger** | Tanto style utility knife, kunai style tool, box cutter | Dagger, misericorde, rondel | Ritual dagger, stiletto, switchblade |
| **Sword** | Katana style blade, nodachi, jian | Arming sword, longsword, falchion | Cane sword, cavalry sabre, ceremonial blade |
| **Axe** | Kama, hatchet, ono | Battle axe, bearded axe | Fire axe, woodsman's axe, butcher's cleaver |
| **Hammer** | Industrial mallet, kanabo, iron staff | War hammer, mace, maul | Sledgehammer, gavel, tire iron |
| **Spear** | Naginata, yari, bo staff | Spear, halberd, pike | Wooden stake, pitchfork, fireplace poker |
| **Other melee** | Tonfa, sai, collapsible baton, stun baton | Shield, flail | Cane, crucifix, brass knuckles |

* **TECH** melee is practical and engineered: clean, precise tools, often with a powered edge or an electric charge, in white and gray with orange or red trim. Nothing is ornamental. It looks like it came out of a security office or a lab, and the Japanese forms (a blade with a clean line, a staff, a baton) are modern and mass produced, not ceremonial.
* **BIO** melee is the classic medieval arsenal: forged, heavy and hand made, with wood, leather and iron. It fits the faction's melee dominant role, and its shields have no counterpart in the other two.
* **VOID** melee is American noir and classic horror: everyday objects and old tools turned into occult weapons. A stake, a crucifix, a silver blade, a fire axe from a haunted house. They are worn, kept and sometimes cursed, which suits the artifacts of this reality.
* **Weapons are loose.** Weapons are portable, so they are not locked to the faction that holds the room (see Places Are Strict, Portable Things Are Loose). A weapon keeps its own style wherever it is found, so a katana style blade on a BIO ship reads as an out of place find, and the wheel can carry all three.
* **Respect over costume.** As with the art direction, use specific real forms rather than generic "samurai" or "knight" props, and avoid stereotype.

#### Ranged Weapons

Firearms are not a TECH exclusive. Any reality can have a pistol, shotgun, rifle or SMG, and each reality's version belongs to a different era of gun. Melee follows culture, ranged follows era. As with melee, stats follow the weapon family (pistol, shotgun, rifle, SMG, sniper, LMG, bow, crossbow), so only the look, sound and name change.

| Family | TECH: modern and future | BIO: black powder and medieval | VOID: early 20th century |
|--------|-------------------------|--------------------------------|--------------------------|
| **Pistol** | Compact sidearm, hand cannon, energy pistol | Flintlock pistol, matchlock pistol | Revolver, break open revolver, semi auto of the 1920s |
| **Shotgun** | Combat shotgun, energy scatter | Blunderbuss | Double barrel, pump, sawed off |
| **Rifle** | Assault rifle, marksman rifle, energy rifle | Musket, matchlock arquebus | Lever action, bolt action |
| **SMG** | Modern SMG, machine pistol | None. A rare find at best | Drum magazine SMG of the 1920s |
| **Sniper** | Modern precision rifle, railgun | Long barreled fowling piece | Scoped bolt action |
| **LMG** | Belt fed, magazine fed | None | Rare. Old drum or pan fed gun |
| **Bow and crossbow** | Compound bow, autoloader crossbow | Longbow, recurve, crossbow, ballista | Rare. A hunting bow or old repeating crossbow as a find |
| **Relic** | None | Biological tricks: spore, venom, bone | Sceptres, wands, books, staves, mirrors, lanterns |

* **TECH** firearms are clean, engineered and electronic: uniform casings, white and gray with orange or red trim, readouts and powered cells. Energy weapons and autoloaders belong here.
* **BIO** guns are early, crude and hand made: iron, wood and leather, slow to load, and loud. They are the faction's rare, expensive answer to the bow, and the bow and crossbow remain its core. They draw on the same scarce bullets pool as every other firearm, so a black powder gun competes for ammo with the rest of the loadout.
* **VOID** firearms are worn, old and a little wrong: dark metal, cracked grips, engraved symbols. Relics are the faction's other ranged option and run on cooldowns, not ammo.
* **Gaps are on purpose.** Heavy modern weapons (LMGs, assault rifles, grenade launchers) and automatic weapons are TECH's. BIO and VOID have few of them, so each reality keeps its own pace: Bio is slow and heavy, Void is deliberate and eerie, Tech is fast and precise.
* **Out of scope.** Weapons tied to cultures outside these three (for example scimitars, macuahuitl or boomerangs) and overtly fantasy weapons (runic swords, magic staffs) do not fit any of the aesthetics. Add one only as a deliberate exception.

**Scope for the prototype.** Everything in this section is the long term direction, not a near term requirement. To keep scope small, the prototype keeps one shared weapon pool that any reality can drop, and gives each reality its own look for the same families, starting with melee and bows. Locking weapons to a faction, and tagging firearm models by era, are left for a later pass.

#### BIO: Black Powder Era Firearms

**Proposed.** BIO's firearms are the black powder era as a whole, from the first hand cannons up to the arrival of smokeless powder in the 1880s, not only flintlocks and cannons. The rule is simple: if it burns black powder, it can be a BIO gun. This widens the BIO column of the ranged weapons table above, which only lists the earliest guns. The era spans hand made, European designs, so BIO has a firearm for most categories.

| Category | BIO examples |
|----------|--------------|
| **Pistol** | Flintlock and wheellock pistols, cap and ball revolvers, pinfire revolvers |
| **SMG** | Pepperbox, Nordenfelt style volley guns, multi barrel hand guns |
| **Assault rifle** | Matchlock arquebus, Ferguson breech loader, Dreyse needle gun, Martini-Henry |
| **DMR** | Sharps rifle, Whitworth rifle, Girandoni air rifle (a period repeater that runs on air, not powder) |
| **Sniper** | Long rifle, jezail, fowling piece, Whitworth rifle |
| **Shotgun** (later) | Blunderbuss, double barrel fowler |
| **LMG** (later) | Hand cannon, ribauldequin, hand cranked Gatling gun |

* **Slow and heavy.** Black powder guns hit hard and are loud, but they load slowly and give off smoke. They suit BIO's melee dominant role as an expensive, deliberate answer to the bow and crossbow, which remain the core of its ranged kit.
* **Hand made look.** The guns follow BIO's art direction: iron, wood and leather, weathered and overgrown, never clean or uniform.
* **Ammo.** They draw on the shared bullets pool like every other firearm.


| Ammo | Source | Used by |
|------|--------|---------|
| **None** | | Melee of every reality |
| **Arrows and bolts** | Crafted from common materials | Bows, crossbows |
| **Bullets** | Scarce | Ballistic firearms of every reality: TECH ballistic weapons, VOID antique firearms, BIO black powder guns |
| **Energy cells** | TECH resources, scarce | TECH energy weapons |
| **Cooldown** | Recharges over time | VOID relics |

**In the Prototype (Built):** reserve ammo is a shared pool per caliber (Light, Standard and Heavy Rounds, Shotgun Shells, Arrows, Energy Cells). Two weapons of the same caliber draw from one pool, so the loadout becomes a supply decision. Each weapon keeps its own loaded magazine. Calibers stand in for the reality ammo above.

### Prototype Weapon Families

**Built.** Placeholder families that stand in for the reality weapon types until those are designed. Every weapon is generated per drop by tier and quality.

| Ranged | Identity |
|--------|----------|
| **Assault rifle** | All rounder |
| **SMG** | High fire rate, short range, burns ammo |
| **Pistol** | Accurate and ammo efficient, from light sidearm to hand cannon |
| **Modular Pistol** | One of the starting weapons. Rolls a firing style (semi, burst, machine or scatter) and a stat style (heavy, marksman, rapid or carbine), so it can play like a small version of any family |
| **Sniper** | Slow, heavy hits at long range, poor hip fire |
| **LMG** | Large belt, sustained fire, slow reload |
| **Shotgun** | Pellet cone at very short range |
| **Bow** | Hold to draw, arrows drop with physics, nearly silent. Some loose 2 or 3 arrows at once. Vertical draw hits harder and tighter, horizontal draw is faster and wider |
| **Crossbow** | Hits harder and flatter than a bow and pierces armor, slow to crank. Some have autoloaders |

| Melee | Identity |
|-------|----------|
| **Dagger** | Very fast, short reach, long parry window, weak block |
| **Sword** | All rounder. A parry is answered with a riposte slash. Thirteen swords, each with its own moveset: Arming Sword, Broadsword, Rapier, Sabre, Scimitar, Shamshir, Cutlass, Kukri, Khopesh, Cleaver, and the two handed Katana, Claymore and Zweihänder |
| **Axe** | Slower, bites through armor |
| **Hammer** | Slow area slams that crush armor, sturdiest block, tightest parry |
| **Spear** | Long reach, narrow guard |

| Shield (offhand) | Identity |
|------------------|----------|
| **Buckler** | Small and light, blocks least, longest parry window |
| **Riot Shield** | Widest arc, strongest block |
| **Tower Shield** | Blocks from the front without being raised, so a gun can still aim |

Ranged weapons can be semi auto, full auto, burst or charge. Their stats group into **Accuracy** (spread), **Control** (recoil) and **Handling** (draw and sway).

### Weapon Names

**TBD.** The prototype names every firearm after a real model (see Prototype Weapon Families). These are placeholders. Every name is to be replaced before release, and the list below collects the replacements as they're decided. Fill in the **Game name** columns. A variant shown as "Burst M4" is the model's name with a prefix, so it follows the model's game name; a variant with its own name (M16A3, AWP, Sawed-Off) needs one of its own. Stats, series and variants stay as they are; only the names shown to the player change.

Naming rules:

* No manufacturer names or logos (Remington, Mossberg, Benelli, Beretta, Glock, Heckler & Koch, Barrett, Colt, Kalashnikov…). These are trademarks, and several manufacturers have taken action against games.
* No product names a manufacturer uses as a brand (Desert Eagle, Glock, Tommy Gun, Shockwave, Five-seveN, Vector). Treat any name that points to a single company's product as a trademark.
* Generic words and real designations are lower risk but still need a check: common words like "Striker" are fine as a game name when the gun doesn't copy the real one's look; military designations (M4, M16, AK-47) are widely used, but some manufacturers have registered them as trademarks.
* The weapon's look matters as much as its name. A distinctive design copied closely (trade dress) can be a problem even under a new name, so models should be inspired by real guns rather than replicate one.
* Every final list gets a legal check before release. These rules are a starting point, not legal advice.

#### Assault Rifles

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| M-Series (AR platform) | TBD | M4 | TBD | Burst M4 | (follows the game name) |
|  |  | M16 | TBD | M16A3 | TBD |
|  |  | M14 | TBD | Auto M14 | (follows the game name) |
|  |  | M27 | TBD |  |  |
| AK-Series (Kalashnikovs) | TBD | AK-47 | TBD |  |  |
|  |  | AK-74u | TBD |  |  |
|  |  | AKM | TBD |  |  |
|  |  | AK-12 | TBD | Burst AK-12 | (follows the game name) |
| B-Series (bullpups) | TBD | FAMAS | TBD | Auto FAMAS | (follows the game name) |
|  |  | AUG | TBD |  |  |
|  |  | TAR-21 | TBD |  |  |
|  |  | F2000 | TBD |  |  |
| H-Series (battle rifles) | TBD | FAL | TBD | Burst FAL | (follows the game name) |
| | | | | Auto FAL | (follows the game name) |
|  |  | SCAR-H | TBD |  |  |
|  |  | G3 | TBD |  |  |
|  |  | HK416 | TBD |  |  |
| C-Series (compacts) | TBD | G36C | TBD |  |  |
|  |  | Galil | TBD |  |  |
|  |  | AM-17 | TBD |  |  |
|  |  | QBZ-95 | TBD |  |  |

#### SMGs

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| MP-Series (German MPs) | TBD | MP5 | TBD | Burst MP5 | (follows the game name) |
|  |  | MP5K | TBD |  |  |
|  |  | MP7 | TBD |  |  |
|  |  | MPL | TBD |  |  |
| V-Series (vintage) | TBD | Thompson | TBD |  |  |
|  |  | MP40 | TBD |  |  |
|  |  | Uzi | TBD |  |  |
|  |  | PM12 | TBD |  |  |
| X-Series (machine pistols) | TBD | MAC-10 | TBD |  |  |
|  |  | Scorpion EVO | TBD | Burst Scorpion EVO | (follows the game name) |
|  |  | MP9 | TBD |  |  |
|  |  | PP2000 | TBD |  |  |
| T-Series (modern tactical) | TBD | UMP-45 | TBD | Burst UMP-45 | (follows the game name) |
|  |  | MPX | TBD |  |  |
|  |  | APC9 | TBD |  |  |
|  |  | PMX | TBD |  |  |
| P-Series (unconventional) | TBD | P90 | TBD |  |  |
|  |  | Vector | TBD | Burst Vector | (follows the game name) |
|  |  | QCW-05 | TBD |  |  |
|  |  | PP-19 Bizon | TBD |  |  |

#### Pistols

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| S-Series (service) | TBD | Makarov | TBD |  |  |
|  |  | M9 | TBD |  |  |
|  |  | USP | TBD |  |  |
|  |  | MP-443 | TBD |  |  |
| C-Series (classics) | TBD | M1911 | TBD |  |  |
|  |  | Luger P08 | TBD |  |  |
|  |  | Walther PP | TBD |  |  |
|  |  | Mauser C96 | TBD | M712 | TBD |
| A-Series (automatics) | TBD | Glock 18 | TBD | Glock 17 | TBD |
|  |  | TEC-9 | TBD |  |  |
|  |  | Beretta 93R | TBD |  |  |
|  |  | CZ 75 Auto | TBD |  |  |
| H-Series (high power) | TBD | Desert Eagle | TBD |  |  |
|  |  | .44 Magnum | TBD |  |  |
|  |  | Taurus Judge | TBD |  |  |
|  |  | Chiappa Rhino | TBD |  |  |
| T-Series (tactical) | TBD | Ruger Mark IV | TBD |  |  |
|  |  | Five-seveN | TBD |  |  |
|  |  | Tac-45 | TBD |  |  |
|  |  | P250 | TBD |  |  |

#### Sniper Rifles

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| B-Series (big bore) | TBD | Barrett M82A1 | TBD |  |  |
|  |  | AS50 | TBD |  |  |
|  |  | Tac-50 | TBD |  |  |
|  |  | M200 Intervention | TBD |  |  |
| C-Series (classic bolt-actions) | TBD | Kar98k | TBD |  |  |
|  |  | Mosin-Nagant | TBD |  |  |
|  |  | Lee-Enfield | TBD |  |  |
|  |  | Springfield M1903 | TBD |  |  |
| D-Series (marksman rifles) | TBD | M110 | TBD |  |  |
|  |  | M21 EBR | TBD |  |  |
|  |  | PSG1 | TBD |  |  |
|  |  | QBU-88 | TBD |  |  |
| S-Series (Soviet and Russian) | TBD | SVD Dragunov | TBD |  |  |
|  |  | SVU | TBD | SVU-A | TBD |
|  |  | VSS | TBD |  |  |
|  |  | SV-98 | TBD |  |  |
| T-Series (modern bolt-actions) | TBD | L96A1 | TBD | AWP | TBD |
|  |  | M40 | TBD | M2010 | TBD |
|  |  | DSR-1 | TBD | SRS | TBD |
|  |  | JNG-90 | TBD |  |  |

#### Shotguns

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| P-Series (pump-actions) | TBD | Remington 870 | TBD |  |  |
|  |  | Mossberg 590A1 | TBD | Shockwave | TBD |
|  |  | SPAS-12 | TBD | Semi SPAS-12 | (follows the game name) |
|  |  | UTS-15 | TBD |  |  |
| A-Series (semi-autos) | TBD | Benelli M4 | TBD |  |  |
|  |  | Beretta 1301 | TBD |  |  |
|  |  | Mossberg 940 | TBD |  |  |
|  |  | Beretta Xtrema 2 | TBD |  |  |
| M-Series (magazine-fed) | TBD | AA-12 | TBD | Drum AA-12 | (follows the game name) |
|  |  | USAS-12 | TBD |  |  |
|  |  | Saiga-12 | TBD |  |  |
|  |  | STF-12 | TBD |  |  |
| H-Series (high capacity) | TBD | KSG | TBD |  |  |
|  |  | Tavor TS12 | TBD |  |  |
|  |  | Striker | TBD |  |  |
|  |  | Neostead 2000 | TBD |  |  |
| C-Series (classics) | TBD | Double Barrel | TBD | Sawed-Off | TBD |
|  |  | Browning Superposed | TBD |  |  |
|  |  | Model 1887 | TBD |  |  |
|  |  | Model 12 | TBD |  |  |

#### Light Machine Guns

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| M-Series (modern squad automatics) | TBD | M249 SAW | TBD | Mk 48 | TBD |
|  |  | Negev | TBD |  |  |
|  |  | Ultimax 100 | TBD |  |  |
|  |  | Stoner 63 | TBD |  |  |
| S-Series (Soviet and Russian) | TBD | RPK | TBD |  |  |
|  |  | PKM | TBD | PKP Pecheneg | TBD |
|  |  | RPD | TBD |  |  |
|  |  | DP-27 | TBD |  |  |
| G-Series (general-purpose) | TBD | MG42 | TBD |  |  |
|  |  | M60 | TBD |  |  |
|  |  | FN MAG | TBD |  |  |
|  |  | HK21 | TBD |  |  |
| C-Series (classics) | TBD | BAR | TBD |  |  |
|  |  | Lewis Gun | TBD |  |  |
|  |  | Bren | TBD |  |  |
|  |  | MG34 | TBD |  |  |
| H-Series (heavy machine guns) | TBD | Maxim | TBD |  |  |
|  |  | Vickers | TBD |  |  |
|  |  | Browning M1919 | TBD |  |  |
|  |  | M2 Browning | TBD |  |  |

#### Bows

Bow names are traditional bow types and cultures (Longbow, Yumi, Mongol Bow, Compound), not anyone's product, so they can likely stay as game names; they still go through the legal check. Compound bows are named by role (Hunting, Target, Speed, Short-Axle) rather than after a manufacturer's model.

| Series | Game series name | Placeholder model | Game name |
|---|---|---|---|
| L-Series (longbows) | TBD | English Longbow | TBD |
|  |  | Warbow | TBD |
|  |  | Yumi | TBD |
|  |  | Flatbow | TBD |
| R-Series (recurves) | TBD | Olympic Recurve | TBD |
|  |  | Takedown Recurve | TBD |
|  |  | Scythian Bow | TBD |
|  |  | Turkish Flight Bow | TBD |
| H-Series (horsebows) | TBD | Mongol Bow | TBD |
|  |  | Magyar Bow | TBD |
|  |  | Gakgung | TBD |
|  |  | Manchu Bow | TBD |
| S-Series (shortbows) | TBD | Shortbow | TBD |
|  |  | Hunting Bow | TBD |
|  |  | Pyramid Bow | TBD |
|  |  | Self Bow | TBD |
| C-Series (compounds) | TBD | Hunting Compound | TBD |
|  |  | Target Compound | TBD |
|  |  | Speed Compound | TBD |
|  |  | Short-Axle Compound | TBD |

#### Crossbows

Like the bows, these are generic crossbow types and historical designs (Arbalest, Chu-ko-nu, manuballista as "Hand Ballista"). "XBow" is the exception to check: the name is also used for a building in Supercell's Clash games, so it may need a game name of its own.

| Series | Game series name | Placeholder model | Game name | Variant | Variant game name |
|---|---|---|---|---|---|
| L-Series (light) | TBD | Pistol Crossbow | TBD |  |  |
|  |  | Hand Crossbow | TBD |  |  |
|  |  | Goat's-Foot Crossbow | TBD |  |  |
|  |  | Sporting Crossbow | TBD |  |  |
| W-Series (war) | TBD | Arbalest | TBD |  |  |
|  |  | Windlass Crossbow | TBD |  |  |
|  |  | Cranequin Crossbow | TBD |  |  |
|  |  | Hand Ballista | TBD |  |  |
| R-Series (repeaters) | TBD | Chu-ko-nu | TBD |  |  |
|  |  | Double Crossbow | TBD |  |  |
|  |  | Repeating Crossbow | TBD |  |  |
|  |  | Revolving Crossbow | TBD |  |  |
| X-Series (tech) | TBD | XBow | TBD | Auto XBow | (follows the game name) |
|  |  | Pneumatic Crossbow | TBD |  |  |
|  |  | Bolt Caster | TBD |  |  |
|  |  | Bolt Thrower | TBD |  |  |
| C-Series (compounds) | TBD | Hunting Crossbow | TBD |  |  |
|  |  | Reverse-Draw Crossbow | TBD |  |  |
|  |  | Tactical Crossbow | TBD |  |  |
|  |  | Recurve Crossbow | TBD |  |  |

### Melee

**Built.** Not detailed in the original design.

* **Attacks**: tap for a light combo, hold for a heavier finisher.
* **Block**: raising the guard stops most damage from the front. Each blocked hit costs stamina, and running out breaks the guard. A shield in the offhand blocks far better than a weapon's guard. With a gun, raising the shield replaces aiming down sights.
* **Parry**: a hit landing just after the guard goes up is fully deflected and briefly stuns the attacker.
* **Cancels**: once a swing has struck, a block or dodge can cut its recovery short.
* **Combo weaving**: a dodge, parry, ability, consumable or weapon swap between combo steps holds the combo open for 2 to 3 seconds. Each melee weapon remembers its place in its combo across swaps.

### Weapon Stats

Not every stat applies to every weapon: melee has no magazine, bows have no reload.

| Stat | Description |
|------|-------------|
| **Base Damage** | Damage per hit before modifiers |
| **Attack Speed / Fire Rate** | How fast the weapon attacks |
| **Crit Chance** | Chance of a critical hit |
| **Crit Damage** | Damage multiplier on critical hits |
| **Status Chance** | Chance of applying a status effect on hit |
| **Status Damage** | Base value for status effect damage |
| **Lifesteal** | Share of damage dealt recovered as health |
| **Penetration** | How much damage or status bypasses defensive layers |
| **Range** | Melee reach or projectile range |
| **Magazine Size** | Rounds before reloading (ranged only) |
| **Ammo Reserve** | Total ammo carried for the weapon (ranged only) |
| **Reload Speed** | Time to reload (ranged only) |

Stats roll from the item's quality (see Gear and Items).

### Stamina

**Designed.** Stamina is the cost of physical effort. It drains on melee swings, dodge rolls and sprinting, and regenerates over time. Ranged attacks, abilities and consumables do not use it. It gives melee a cost comparable to ammo: swing recklessly and there is nothing left to dodge with.

**In the Prototype (Built):** melee swings cost stamina (heavy attacks double) and so do blocked hits. Sprint and dodge costs exist but are off by default, dodges use a cooldown instead. Stamina is one instance of a general meter system (oxygen, mana, rage), so reality specific resources can reuse it.

### Abilities

**Designed.**

* Abilities come from equipped items: weapons, armor and the backslot.
* The player has **4 ability slots**. Any ability from any equipped item fits any slot.
* Abilities cost no resource. They run on cooldowns, and stronger abilities have longer ones.
* Cast times vary: instant abilities can be woven into combos, channeled abilities are stronger but leave the player exposed.

**Stat versus ability tradeoff.** Items without an ability compensate with stronger stats. A full ability build is versatile with lower raw stats, a zero ability build runs on raw power alone, most builds sit in between. With up to ten items offering abilities and only four slots, picking abilities is always a meaningful cut.

**In the Prototype (Built):** four slots with cooldowns, stored charges and optional cast times. Abilities are assigned to slots directly and are not granted by gear yet. Some abilities can also cost a meter or **Surge**, a gauge filled by hits, kills and parries. Included placeholders: Dash, Projectile, Heal, Shockwave, Cone Blast, Crushing Blow, Ground Slam, Damage Boost, Stealth, the reflects Vengeance, Deflect and Absorb (which turn incoming hits into damage, projectiles or healing), and the Surge abilities Arc Lash, Overdrive, Rupture and Static Rounds.

### Consumables

**Designed.** Consumables have cast times too. Weak, instant items can be used mid combo. Stronger, channeled items need a safe window. Their effects are fixed, never rolled: a bandage always heals the same amount.

**In the Prototype (Built):**

* Four item slots (keys 5 to 8).
* **Channeled items** show a fill bar and are only used up when they finish. Some are interrupted by taking damage.
* **Instant items** work the moment the key is pressed and put every consumable on a short shared cooldown.
* Included: Bandage (heals and stops bleeding), Combat Stim (damage buff and stamina), Ration (instant small heal).
* **Throwables** are items too. Frag and smoke grenades are aimed with a predicted arc.

### Build Freedom

Builds are meant to be creative and endless. The player can freely combine:

* Weapons and armor from any reality: full TECH, full BIO, full VOID or mixed.
* Any ability from any equipped item in any slot.
* Stat focused, ability focused or hybrid loadouts.
* Melee heavy, ranged heavy or balanced weapon wheels.

The skill trees reward gear from their own reality, but the player is never locked into one.

## Gear and Items

### Equipment Slots

| Slot | Type |
|------|------|
| **Helm** | Head protection |
| **Torso** | Body armor |
| **Gloves** | Hand protection |
| **Legs** | Lower body armor |
| **Boots** | Footwear |
| **Backslot** | Anything that fits: capes, cloaks, backpacks, shields, quivers, power packs |

Each piece gives passive stats. Some also give an active ability.

### Armor Stats

| Stat | Description |
|------|-------------|
| **Health** | Bonus to the health pool |
| **Armor** | Physical damage reduction |
| **Shield** | Regenerating layer that absorbs damage before health |
| **Cooldown Reduction** | Shorter ability cooldowns |
| **Status Resistance** | Lower chance or duration of incoming status effects |
| **Movement Speed** | Faster movement |
| **Crit Chance / Crit Damage** | Bonus critical hit chance and damage |
| **Status Chance / Status Damage** | Bonus status chance and damage |
| **Health Regen** | Passive health recovery |
| **Shield Regen Rate** | How fast shields recharge |

### Quality and Tiers

**Designed and Built.** Weapons and armor roll a **quality score** from 1 to 100 that sets their total stat budget. Tiers set the quality range:

| Tier | Quality | Stat behavior |
|------|---------|---------------|
| **Common** | 1 to 20 | Low budget, clear tradeoffs. High damage means low fire rate or a small magazine |
| **Uncommon** | 21 to 40 | Tradeoffs remain, but hurt less |
| **Rare** | 41 to 60 | One strong stat without a crippling weakness |
| **Epic** | 61 to 80 | Several strong stats, minor tradeoffs |
| **Legendary** | 81 to 100 | Strong across the board, few weaknesses |

* Quality decides how much power an item has. Tradeoff axes decide how that power is spread, so even a Legendary keeps a personality.
* Rolls stay random inside the tier. A Legendary can roll low and a Common can roll high. The tiers set the floor and ceiling, the dice decide where you land.
* Tier is influenced by resource quality when crafting and by map difficulty when looting.
* Consumables, resources and other stackable items never roll. A better version is a separate item at a higher tier, not a luckier roll.

### Upgrades and Attachments

**Designed.** Weapons can be upgraded to improve their base stats. Attachments, crafted or looted, push a piece of gear toward a specific build.

**In the Prototype (Built):** attachments fit into slots, 1 at Common up to 4 at Legendary. Their effects are fixed, often with a drawback, and fully reversible. Upgrades are not built.

### Perks

**Built.** Not part of the original design.

Weapons and armor roll perks on top of their stats: fixed traits that stay with the item for life.

| Tier | Common | Uncommon | Rare | Epic | Legendary |
|------|--------|----------|------|------|-----------|
| **Perks** | 0 | 1 | 1 | 2 | 2 |

Every item also has a 25% chance of one extra perk.

* **Passive perks** are always on. A weapon's change that weapon (magazine, multishot, crit, status, reach, lifesteal). Armor's change the wearer (move speed, cooldowns, regen, resistances, shield).
* **Triggered perks** fire on an event: a kill, hit, crit, parry, dodge, ability cast, damage taken, heal, aiming, reload start or finish, consumable use or weapon swap. Each can have a chance and a cooldown.
* A weapon's buffs end when it is swapped away, so each weapon's power stays its own. Armor buffs run their full time.
* Perks cannot trigger each other, so they never loop.
* The included perks are placeholders to tune.

### Crafting

**Designed.** Gear crafted at the hub rolls random stats, and better resources raise the chance of a higher tier. Each reality improves gear its own way: engineering in TECH, living modifications in BIO, anomalous empowerment in VOID (see Realities).

**In the Prototype (Built):** four Common recipes made from Scrap Metal and Cloth: Bandage, Combat Stim, Extended Magazine and Combat Vest, plus placeholder Epic and Legendary Combat Vests that also take Data Cores. Every recipe has a tier, and each workbench crafts up to its own tier (see Resources by Room Tier). Resource tiers and reality modification paths are not built.

### Recipes

**Designed.** Recipes chain: raw resources make intermediate items, and intermediates make finished items. Each ingredient belongs to a material group (metal, chemical or organic), and every faction finds one group often, one now and then and one rarely (see Resources). A recipe that spans groups therefore pulls the player through more than one reality.

Recipes name resource types and broad categories (Metal, Wood, Rubber, Ceramic). The tiered resources inside each category are defined later.

| Item | Ingredients | Material groups | Notes |
|------|-------------|-----------------|-------|
| **Gunpowder** | Sulfur + Charcoal + Nitrate | Chemical, organic, chemical | Intermediate. Used for bullets |
| **Bullet** | Copper or Lead + Gunpowder | Metal + intermediate | Either metal works and gives the same bullet |

| Ingredient | Material group | Notes |
|------------|----------------|-------|
| **Sulfur** | Chemical | Mineral |
| **Nitrate** | Chemical | Mineral (saltpeter) |
| **Charcoal** | Organic | Burnt wood. The item is Charcoal, not Carbon: it names what the player actually finds |
| **Copper** | Metal | |
| **Lead** | Metal | |

* Because gunpowder needs chemical and organic ingredients and bullets add metal, no faction supplies the whole chain on its own. This keeps bullets scarce (see Weapon Types by Reality) without a separate limit.
* Quantities per craft, and how bullets map to calibers, are TBD.

#### Firearm Parts

A crafted firearm is built from parts, and each part calls for a kind of material:

| Part | Material | Material group |
|------|----------|----------------|
| **Frame** | Metal | Metal |
| **Barrel** | Metal | Metal |
| **Grip** | Wood or Rubber | Organic |
| **Stock** | Wood or Rubber | Organic |
| **Sights** | Ceramic | Chemical |

* Where a part takes either material, the choice is the player's. Wood suits the hand made BIO guns and the old VOID firearms, rubber the TECH ones.
* Which parts each weapon family needs (a pistol has no stock) and whether the material choice changes stats are TBD.

## Damage Calculation

### Formula

> Effective Damage = Raw Damage × 100 / (100 + Effective Armor)

> Effective Armor = Armor × (100% minus Armor Penetration)

* Each point of armor helps less than the last. 100 armor halves damage.
* Penetration effects multiply, so stacking them is efficient.
* Only Bleed, Poison and Entropy deal damage that ignores a defensive layer.

### Defensive Layers

* **Shields** absorb damage before health. Damage beyond the shield carries over to health. Shields regenerate after a few seconds without taking damage (delay TBD per source).
* **Health** is only hit once shields are gone, and stays lost until healed.

**In the Prototype (Built):** a third layer, **armor plating**, sits between shields and health. Plates resist hits with extra armor of their own, never regenerate and only come back through repairs. Each reality lives on a different layer: TECH machines have no health at all and die when their plating breaks, BIO creatures carry bone plating over their health, and VOID lives behind its shield over a little health. Armor reduces every hit before it reaches any layer. Characters have head, body and limb hitboxes. The head takes the weapon's headshot bonus, limbs take 75% damage. Crit chance lets any hit count as a critical hit. Allies never damage each other.

### Enemy Effective Health Baseline

Low tier enemies hover around **100 total effective health**, split by their reality's defensive priority. These splits are examples, not fixed templates. Values for higher tiers are TBD.

| Reality | Priority | Design example | Prototype tier 1 enemy |
|---------|----------|----------------|------------------------|
| **TECH** | Armor > Shields > Health | 30 health, 50 armor, 20 shields | Maintenance Bot: no health, 23 plating, 50 armor, 37 shield |
| **BIO** | Health > Armor > Shields | 80 health, 20 armor | Scavenger: 61 health, 16 bone plating, 25 armor |
| **VOID** | Shields > Health > Armor | 50 health, 50 shields | Husk: 25 health, 75 shield |

### Weapon Damage Targets

Design targets for tuning, measured as shots to kill a 100 health low tier enemy. Shotguns, energy weapons and melee are not baselined yet. Full targets live in WEAPON_BALANCE.md.

| Weapon | Shots to kill | Role |
|--------|---------------|------|
| **Pistol** | 4 to 7 | Accurate, ammo efficient, low fire rate |
| **SMG** | 4 to 7 | High fire rate, burns ammo, faster kills in real time |
| **AR** | 3 to 5 | All rounder, best damage per bullet |
| **LMG** | 3 to 5 | Sustained fire, large magazine, slow handling |

## Status Effects

**Designed and Built.** Status effects add damage, control or debuffs on top of base damage. Weapons, melee attacks and grenades can each apply them on hit.

| Effect | Type | Bypasses | Stacks | Key mechanic | Best against |
|--------|------|----------|--------|--------------|--------------|
| **Bleed** | Damage over time | Armor | No | 50% of the hit plus 2% of max health | High armor, tanky targets |
| **Poison** | Damage over time | Shields | Up to 5 | Each stack ×1.2 | Groups, sustained pressure |
| **Fire** | Damage over time | Nothing | No | Steady damage | Medium armor |
| **Lightning** | Damage and chain | Nothing | Yes | +50% against shields, chains | Groups, shields |
| **Ice** | Debuff and control | Nothing | Up to 5 | Slow, armor shred, stun | Setup, heavy armor |
| **Entropy** | Direct damage | Armor | No | Armor does nothing against it | Heavy armor |

### Bleed

> Damage per tick = Raw Damage × 50% + Target Max Health × 2%

Ignores armor. Reapplying resets the duration. Scales with both the attacker's damage and the target's toughness.

### Poison

> Damage per tick = Status Damage × 1.2 ^ (Stacks minus 1)

| Stacks | 1 | 2 | 3 | 4 | 5 |
|--------|---|---|---|---|---|
| **Multiplier** | 1.0× | 1.2× | 1.44× | 1.73× | 2.07× |

Bypasses shields. Rewards spreading poison across several targets.

### Fire

> Damage per tick = Status Damage × Fire DPS%

Fire DPS% is set per weapon or skill. Reduced by armor. Reapplying resets the duration.

### Lightning

> Damage = Status Damage, +50% when hitting shields

* Chains to nearby enemies: up to 1 + the target's Lightning stacks.
* Each chain deals 20% less than the hit before it and never strikes the same enemy twice.
* Chain radius is set per weapon or skill.

### Ice

| Stacks | Slow | Armor reduction |
|--------|------|-----------------|
| **Per stack** | 5% | 2% |
| **5 (max)** | 25% | 10% |

At 5 stacks the target is **stunned** for a set time (TBD), fully immobilized, and loses another 10% armor (20% in total). Stacks decay after a few seconds without a new stack, and reapplying refreshes them. Early stacks are weak, the payoff comes at the stun.

### Entropy

> Damage = Raw Damage, armor ignored

Things coming undone. Entropy is dealt on the hit itself, not over time, and armor does nothing against it. Shields still absorb it.

**In the Prototype (Built):** VOID's Void Slash deals Entropy damage, and its Unmaking buff turns half of every hit it deals into Entropy for 8 s.

**TBD.** Bleed also bypasses armor. What sets Entropy apart from it (for example a bonus against shields, VOID's top defense, or a link with Ice stacks) is not decided.

## Stealth

**Designed.** Combat is not the only way through a room. Each reality offers cover differently:

* **BIO**: bushes, overgrowth and organic cover.
* **TECH**: vents, maintenance corridors and blind spots.
* **VOID**: fog, darkness and sensory distortion, which also impair the player.
* **Silent weapons** allow engagement without alerting distant enemies.

### Avoidance, Not Assassination

Stealth is for movement and positioning, not damage. There is no stealth damage multiplier.

* The reward is **position**: choosing when, where and who to engage first.
* Engaging from stealth starts a fight with an advantage, but it is still a fight.
* Stealth is about avoidance and information.

### Room Conditions

Some rooms set conditions before their doors open:

* **Exterminate**: every enemy must die. Stealth is not an option.
* **Open**: no combat requirement. Fight, sneak or run.
* Other conditions: TBD.

The mix keeps stealth a tool, not an exploit. Stealth players eventually meet rooms that demand a fight, and fighters benefit from sneaking past rooms they are not equipped for.

### Weak Start Safety Net

Stealth keeps every run winnable. A player dealt a bad starting loadout can avoid fights, gather resources and build up first. A run is never a dead end, just a harder path.

### In the Prototype

**Built.**

* Bushes, smoke clouds and the Stealth ability (6 seconds) hide the player. Hidden players are only noticed by enemies right next to them.
* Crouching makes the player harder to notice, sprinting easier.
* Attacking reveals the player for a moment. Silenced weapons do not, and bows are nearly silent.
* Enemies still hear noise and come to investigate.
* Smoke blocks enemy line of sight.
* **Every fight room has a sneak route**: a crouching player can creep from the way in to the far end, from cover to cover, without crossing a long open stretch. Windows and crawlspaces give extra ways to look ahead and slip past.
* **Searching is noisy.** Rummaging through furniture draws enemies in earshot. Searching while crouched is quieter but slower.
* **Enemies hide too.** An enemy in a bush is just as hard to spot. While hidden, each reality waits its own way: BIO lies in ambush until the player comes close or turns away, TECH scans and tells its allies where the player is, VOID stares from the dark and makes noises to lure the player.

## Enemies

### Faction Hierarchy

Every reality's forces follow the same broad shape. Who sits at the top of each is TBD.

| Rank | Role | In play |
|------|------|---------|
| **Rank and file** | Common enemies in three tiers. Tier 1 is everyday threats, tiers 2 and 3 are tougher and roll random affixes | Regular rooms. Higher tiers are more common in higher tier rooms |
| **Lieutenants** | Named or unique figures serving the leadership | Demi bosses, boss unlock conditions |
| **Leadership** | The reality's big bosses | Map bosses |

Each reality fills this shape its own way: **TECH** by command, **BIO** by survival, **VOID** by depth (see Realities). Each reality's enemy roster is described in its own chapter.

### Demi Bosses

**TBD.** Mid tier threats, stronger than standard enemies and weaker than the map boss. Defeating one can be a boss unlock condition, and they can appear as random encounters. Designs, spawn rules and other roles are TBD.

### In the Prototype

**Built.**

* **Behavior**: enemies patrol, investigate what they see or hear, then chase and fight in melee or at range. Getting hit alerts them to the attacker.
* **Senses**: a sight cone, close range awareness in every direction, and hearing for gunfire, swings and explosions.
* **Enemies**: one per reality, all tier 1: the Maintenance Bot (TECH), the Scavenger (BIO) and the Husk (VOID). Simple placeholder models (stats in Damage Calculation). Every room fields its reality's tier 1 enemy, whatever the room's tier.
* **Tiers 2 and 3 are not built.** The spawn odds below and the affixes are ready for when they exist: tier 2 rolls one affix, tier 3 rolls two: Armored (+40 armor), Warded (+40 shield), Vital (+60% health), Brutal (+40% damage), Swift (+30% speed).
* **Non combat creatures**: the **Grazer** (BIO prey, see BIO) wanders BIO's calm rooms, and the **Cleaner Bot** (TECH Service tier) sweeps TECH's calm rooms. The Cleaner Bot cannot really fight. It is a lookout: it backs away from the player and radios every TECH enemy in range.
* **The realities fight each other.** BIO hunts TECH and runs from VOID, VOID hunts BIO and avoids TECH, and TECH fights everything. Rival factions ignore each other while calm, so a room shared by two realities waits for the player, but noise or a hit starts a three way fight. After winning, BIO stops to feed on the dead, which heals it and makes it slow to notice the player.
* **Kill credit**: an enemy's drops scale with how much of it the player took down. Letting another faction or a hazard do the work saves ammo but costs loot.
* **Bosses**: each map's boss is a much tougher, bigger version of one of its reality's enemies (by default eight times the health, with extra armor). It seals the room, gets stronger and calls reinforcements at two thirds and one third health, and drops two reward chests. Its death opens the Exit.
* **AI test agents**: the AI Simulator scene has a wider cast per reality (attackers, tanks, supports, swarmlings) used to develop enemy behavior. They are not in the generated maps yet.

How often each tier will appear depends on the room's tier:

| Room tier | Tier 1 enemies | Tier 2 enemies | Tier 3 enemies |
|-----------|----------------|----------------|----------------|
| **1** | 90% | 10% | 0% |
| **2** | 45% | 45% | 10% |
| **3** | 10% | 45% | 45% |

## Reality Mechanics

### Reality States

No zone is permanently stable. At any moment a zone leans toward one of these states:

| State | Description | Gameplay effect |
|-------|-------------|-----------------|
| **Dominant TECH** | The alternate ship's systems in control, enforced by its central AI | Full tool and interface access. Core Techs active |
| **Dominant BIO** | The ecosystem has claimed the zone | Survival hazards, territory and predator rules |
| **Dominant VOID** | The anomaly has broken through | Hearing, visibility and movement impaired. Entities present |
| **Contested** | Two realities pulling at one space | Partial rules from both. Volatile, can tip either way |
| **Fractured** | All three in flux | Highly dangerous and rare. Reveals deep lore |

### Shifts

Zones shift as realities gain or lose ground. What drives a shift:

* **Distance to the Quantum Core**: the closer, the harder for any one reality to dominate.
* **Paradise's attention**: he holds the balance from the Core but cannot hold everywhere at once. Where his focus moves, the balance tips.
* **Player actions**: using systems, disturbing ecosystems, exposing anomalies.
* **Story beats** that reconfigure the ship.
* **The realities themselves**: BIO grows, VOID leaks, TECH erodes without maintenance.

How often and how fast shifts happen is TBD.

### Reading the Environment

The player learns to read which reality holds a space and to anticipate shifts:

* **TECH**: working lights, humming systems, clean geometry.
* **BIO**: organic growth, animal sounds, humidity, territorial markings.
* **VOID**: sound cutting out, visibility dropping, frost, spatial distortion, the feeling of being watched.

### Combat Identity

| Reality | Defense priority | Affinity | Effect | Counters |
|---------|------------------|----------|--------|----------|
| **TECH** | Armor > Shields > Health | Fire and Lightning | Breaks shields. Lightning overloads shields, Fire burns steadily | VOID |
| **VOID** | Shields > Health > Armor | Ice and Entropy | Breaks armor. Ice shreds armor, Entropy ignores it | TECH |
| **BIO** | Health > Armor > Shields | Bleed and Poison | Attrition. Bleed bypasses armor, Poison bypasses shields | No hard counter |

The priorities apply to a reality's gear and its enemies alike: a TECH enemy has heavy armor to crack, a BIO creature has a deep health pool, a VOID entity hides behind wards. TECH and VOID are a direct counter pair, so those fights reward knowing the matchup. BIO sits outside the pair and wears anything down over time, so its fights reward endurance.

### What Each Reality Allows

* **TECH**: access terminals, use electronic tools, read logs, interface with ship systems.
* **BIO**: track creatures, find organic resources, navigate by ecosystem logic.
* **VOID**: senses degraded, UI unreliable, entities active. The player works with less information.

### In the Prototype

**Built.**

* Every room belongs to one reality. The reality decides how a room looks and which enemies it fields, never what the room is. A loot room, resupply stop or peaceful room can sit in any reality.
* Each map rolls a **faction mix**: Infested (one reality holds nearly everything), Balanced (even territories), Contested (many small interleaved pockets) or Warped (every room random). The odd room is flipped to a random reality.
* **Breach rooms** mix two realities' enemies. **Rift rooms** pit two realities against each other in waves.
* Items are tagged with the reality they came from.
* **Each reality builds its rooms differently.** Fight rooms aim for three traits by the 60:30:10 rule (the high trait gets 60% of the attention, the medium 30%, the low 10%):

| Trait | TECH | BIO | VOID |
|-------|------|-----|------|
| **Cover** (solid things to fight from) | High | Low | Medium |
| **Concealment** (foliage and patches to hide in) | Medium | High | Low |
| **Hazards** (ground that hurts) | Low | Medium | High |
| **High ground** | High: platforms and perches | Low: mostly pits and craters | Medium |
| **Fortified entrances** | High: steel checkpoint lines | Low: root walls | Medium: baffles that pinch the way in |
| **Loops** (a wall to circle round) | Medium: server racks | High: thickets | Low: folds |
| **Dead ends** (blind pockets to wait in) | Low | Medium | High |

* **Each reality has its own hazards**: a patch of ground, a trap and a totem. Its own enemies cross them unharmed. Shooting a totem clears its ground.

| Reality | Ground | Trap | Totem |
|---------|--------|------|-------|
| **TECH** | Live wiring shocks | Trip mines | Jammer pylon blocks abilities nearby |
| **BIO** | Acid pools burn and poison | Thorn snares root and bleed | Spore pod fills the area with poison |
| **VOID** | Ice slows and strips armor | Frost traps stun and call VOID over | Ritual circle lets hits ignore armor |

* **Enemies follow their reality's habits.** They start where their faction likes to be (BIO in concealment, TECH on firing lanes, VOID in dead ends) and learn the room by walking it.
* Realities change between maps only. Live shifts, contested rules and fractured zones are not built (see Live Reality Shifts in Proposed Concepts).

## Reality Signatures

**Designed (chosen direction), not built.** Numbers and content are placeholders.

Each reality gives the player a signature way of playing, so a map's reality mix changes how a run plays, not only what is fought.

| Reality | Signature | The rule | The player's question |
|---------|-----------|----------|------------------------|
| **BIO** | **Hunt** | How you kill decides what you harvest | *What do I want out of this creature?* |
| **VOID** | **Bargain** | Relics grant power under conditions | *What am I willing to give up?* |
| **TECH** | **Override** | Earn access, then take control of ship systems | *What do I take over, and how do I get in?* |

Hunt shapes what you take from a fight, Bargain what you trade for power, Override how you move through and read the ship. The three never overlap.

### BIO: Hunt

* **How you kill matters.** The method decides harvest quality: fire burns the hide, ice preserves organs, a clean headshot keeps the pelt intact, explosives ruin most of it.
* **Better harvest, better gear.** BIO crafting and living modifications draw on harvest quality, so BIO gear is earned in the field.
* **Ecosystem**: grazers, predators and apex hunters. Signs (trails, nests, feeding sites) show what is nearby. Bait (meat, spores) draws creatures in, even onto other enemies.

### VOID: Bargain

* **Pacts** are accepted at VOID altars or from relics. Each pairs a boon with a condition, for example:
  * *+50% damage, but you cannot heal until the next room*
  * *See every hidden wall, but one door on this map now leads somewhere else*
  * *Shields regenerate instantly, but the next relic you find is taken*
* **Breaking a condition has consequences**: the boon turns, a curse takes hold, or something in VOID takes notice.
* **Stacking pacts** makes a run powerful and fragile at once.

### TECH: Override

In TECH territory the ship's systems answer to TECH's central AI. Override lets the player take parts of them over.

**How it works.** Overrides are earned and done in person:

1. **Earn access**: complete the objective tied to the system, for example restore power to a junction, take an access key from a security unit, or recover a data spike from a Core Tech.
2. **Use the terminal**: the terminal then accepts the override. There is no remote control.

**What can be overridden:**

| Override | Effect | Gain |
|----------|--------|------|
| **Shortcuts** | Opens sealed maintenance doors, can reverse a one way door | A faster route, a loop back to the hub, an early way out |
| **Vents** | Opens crawlspaces linking rooms, often skipping one | Bypass fights, flank, move unseen |
| **Secure rooms** | Unlocks rooms behind a clearance level: supply closets, armories, security offices, executive suites | Better loot, logs and records |
| **Cameras** | Turns the AI's cameras from a threat into intel | Enemy counts, types and patrols before entering. Exposes ambushes |

* **Vents** are for movement only: narrow, slow, crouched, no big weapons, unseen inside. Their exits are fixed, so what waits at the other end is a risk.
* **Cameras work both ways.** Before a takeover they watch for the player and raise alarms. After one they show feeds and mark enemies while the network holds.
* **Clearance** (levels 1 to 3) is gained during a run from objectives, security units and officers' implants. Level 1 opens vents and cameras, level 2 sealed shortcuts and armories, level 3 executive suites and reversing one way doors. Clearance resets every run: by the next map the realities have shifted and every code is void.
* **Network coverage** depends on the room's reality. TECH rooms are fully networked. BIO rooms have a damaged network that works once a relay is repaired. VOID rooms are off grid, feeds are unreliable and vents may lead somewhere unexpected.
* **The central AI notices.** Overrides and camera sightings raise its attention. It comments, then takes things back (resealing shortcuts, cutting feeds, closing vents), then sends hunters.

### How the Signatures Fit

* **Map identity**: a BIO heavy map plays like a hunt, a VOID heavy map like a gamble, a TECH heavy map like an infiltration.
* **Build freedom stays**: signatures are ways of playing, not classes.
* **They combine**: a camera finds an apex creature before the hunt, a vent opens a clean kill angle, a VOID pact makes overrides easier at a price.

## Map Structure

### Design

**Designed.** Layout is random per run but follows a designed rhythm. Values for the Easy tier:

| Parameter | Value |
|-----------|-------|
| **Total rooms** | 15 to 20 |
| **Boss room distance** | At least 6 rooms from the start |
| **Boss room access** | Locked until unlocked |
| **First loot room** | 3 to 4 rooms from the start |

How these scale on higher difficulties is TBD.

**Critical path.** The only mandatory route is Starting Room → unlock conditions → Boss Room, and it is the shortest route from start to boss. The boss is locked, so the unlock conditions must be found and completed first. Everything else is optional. The critical path is invisible: no marker shows which doors lead toward the boss. Finding it is a matter of exploration and door choice.

**Areas.** Where neighbouring rooms belong to one reality's open world (its highlands, city or streets), 2 to 4 of them run together as one area: one continuous space whose rooms are its sites, each keeping its own encounter, tier and objectives. The Start, Boss, Exit and encounter rooms are never part of one (see Three Worlds Aboard).

**Branching.** Rooms connect into a web of branches off the critical path. Branches hold loot, encounters or dead ends. Loot rooms are not guaranteed to be on the critical path, so the first one may need a detour. No room is fully isolated.

**Boss unlock.** The boss room is always locked. The unlock can be one objective or several spread across rooms, varying per run. Defeating a demi boss is one possible condition.

**Pacing.**

| Stage | Rooms | Feel |
|-------|-------|------|
| **Early** | 1 to 3 from the start | Starting gear only. Survivable with any loadout. Introduces the run's dominant reality |
| **Mid** | Beyond | Tougher encounters, more volatile shifts. Returning to craft pays off. Loot on branches rewards exploring |
| **Boss** | 6 or more on the critical path | Locked until every unlock condition is met. Caps the run |

### Repopulation

**Designed, not built.** Cleared rooms do not stay empty.

**In the Prototype:** the opposite for now. A cleared room stays cleared. New enemies come only from a **pacing director** (after Left 4 Dead's) that sends small groups of reinforcements during build ups, then gives the player a calm stretch. It adapts to how well the player is doing and drops supplies when they run low.

* After a number of rooms **traversed** (not cleared), individual rooms start to repopulate, adding light pressure to keep moving.
* Completing the boss unlock triggers a wave of repopulation and the map enters its late game.
* Rooms further from the start repopulate harder: easy to medium before the boss unlock, up to hard after it.
* A repopulated room gets a spawner that fits its reality (machine factory, organic nest, corrupted rift).
* Each room can only repopulate a limited number of times. Total drops per run have a hard ceiling to prevent farming.
* The starting room never repopulates.

### Room Isolation

**Designed.** Rooms are isolated by default. A cleared room is breathing space and doors are commitments. Inside an area (see Three Worlds Aboard) the rooms are sites of one open space, joined by open thresholds rather than doors, so isolation holds at the area's edge instead. Some threats break this rule: certain creatures and entities pursue, haunt or stalk the player across rooms. The player can relax between rooms, but never fully.

### Room Types

| Type | Description |
|------|-------------|
| **Combat** | Enemy encounters of the room's reality |
| **Loot** | Resources, gear, crafting materials |
| **Hub** | The starting room |
| **Junction** | A small crossroads where three or more routes meet. No encounter |
| **Boss** | The locked final encounter |
| **Other** | Puzzle, NPC and reality specific rooms are TBD in the design. See Unique Rooms for what the prototype has |

### Map Generation

**Built.**

* **Map styles**: Linear, Branching, Hub, Labyrinth and Balanced layouts grow a main path with branches. **Organic** layouts grow outward from the Start as a web with no visible spine. **Dungeon** is an unbounded Organic web with the Boss anywhere at least 6 rooms away. **Random** picks any of them. Layouts mix freely with content sets: Standard (balanced), Treasure Hunt (more loot, gentler) and Gauntlet (mostly fights, steeper).
* **Main path**: every map runs from the Start to the Boss and the Exit, with optional rooms branching off it. Some layouts let neighbouring rooms open into the Boss as extra entrances.
* **Decks**: a map spreads over five stacked decks. About two links in three change deck, by a stairwell beside the rooms, a stair core inside them, or a tall room with a balcony and a stair down. The map shows one deck at a time.
* **Loops and shortcuts** let the player circle back. Some shortcuts are **one way** and only open from the deep end, giving a faster way home.
* **Gates**: optional areas can sit behind a keycard lock, a terminal lock (2 or 3 terminals in different rooms) or a breakable **secret wall**. A gated area always holds a reward, and every key or terminal is reachable before its door.
* **Ship sections**: the run passes through Habitation, then Commerce, then Engineering. Each section favors its own places.
* **Places**: rooms are recognizable ship spaces: 48 general places across the twelve categories, each serving every class rather than one version per class (Quarters, Park, Gym, Casino, Theatre, Promenade, Food Court, Medical Bay, Morgue, Security Office, Life Support, Engine Room, Bridge, Data Center, Lobby, Hangar, Escape Pod Bay, Chapel and so on), plus hand built **landmark rooms** such as the Reactor Core.
* **Room tiers**: every room is tier 1, 2 or 3, rising with its depth. Depth is a guideline: 15% of rooms land a tier above or below. Rooms next to the start are always tier 1. A room's tier sets how often its enemies are higher tier and gives slightly better loot and resource yields.
* **Pacing rules**: at most 3 fights in a row and at most 3 calm rooms in a row, and guaranteed rooms (a reward behind every gate, an early loot room, a stop before the boss).
* **Peaks and relief**: the way to the boss rises like a sawtooth. Each stretch has a **peak**, its hardest fight in a bigger, better covered room with a reward cache at the far end, followed by a smaller **relief** fight. The fight before the boss is lighter and always has an ammo cache.
* **Exploring pays**: searchable furniture fills every room and corridor. Side rooms are twice as likely to hold a find as rooms on the main path, rooms behind a gate three times as likely and with rarer tiers.
* **Run modifiers**: **warnings** make a run harder with better loot (Lockdown, Infestation, Overrun). **Anomalies** add twists without making it harder (Scavenger, Fractured Hull). At most two warnings and one anomaly, announced at the start.
* **Direct doors**: neighbouring rooms usually touch and share one doorway instead of being joined by a hallway. Hallways are kept for rooms further apart.
* **Resupply rooms**: calm stops midway with an ammo cache.
* **Seeds**: every map, loadout and weapon follows a seed, so any of them can be reproduced and shared.

### Map Objectives

**Built.** This is the prototype's answer to the boss unlock conditions.

* Each map rolls **1 or 2 main objectives** that unlock the boss room, and **up to 3 side objectives** that pay rewards.
* An objective is 1 to 3 steps, each in its own room: **Clear** the room, **Activate** a console or **Retrieve** a data core.
* Each step asks for a range of room tiers, so maps roll varied combinations (1, 1, 3 or 1, 2, 2 or all tier 3). A template can require steps to never get easier, to share one tier, or to sit in rooms of one reality.
* Side objectives pay credits and a reward cache. The higher the tiers involved, the better the reward.
* Objectives show in the quest tracker, and each active step's room is marked on the map.

### Unique Rooms

**Built.** Most rooms are normal: doors stay open and enemies patrol. Unique rooms have rules of their own and announce themselves on their door sign (except the Ambush).

| Room | Rule |
|------|------|
| **Lockdown** | Entering seals every doorway. The shutters open once every enemy inside is dead. Pays a reward cache |
| **Holdout** | Starting an uplink terminal seals the room. Waves arrive until the upload completes. Pays a reward and downloads the ship map |
| **Puzzle** | The doors deeper stay locked until a calibration puzzle is solved. The way back stays open |
| **Ambush** | Looks exactly like a treasure room. Opening the cache seals the room and springs waves. The loot is real |
| **Stealth** | A guarded vault. Staying unseen keeps a loot bonus. Being spotted seals the room and calls reinforcements |
| **Rift** | A tear between two realities. Waves from one, then the other, then both, until the rift collapses |
| **Gamble** | Machines that take credits or health for a chance at loot. Each pull costs more |
| **Hazard** | A leak (fire, toxin, coolant, live wiring) hurts everyone inside until the vent controls are found |
| **Emergency Exit** | An escape pod for an early, partial extraction (see Docked Ship and Extraction) |
| **Quiet** | Rare and peaceful. No enemies, always something worth stopping for: a salvage node, ammo cache or loot cache |
| **Spawner** | A structure keeps sending enemies while the player is near. Destroying it pays the reward. What it sends drops nothing, so it cannot be farmed |
| **Workshop** | A calm stop with a crafting bench. One in a tier 2 room and one in a tier 3 room are the run's higher workbenches (see Resources by Room Tier) |
| **Shrine** | Altars each offer a boon, sometimes with a curse, for the rest of the level. Taking one closes the others |
| **Siege** | Defend an objective in the middle of the room until a timer runs out |
| **Gauntlet** | Sealed waves, each bigger than the last and each with a random twist. The reward gets better with every wave survived |
| **Haunt** | A VOID entity that can only be banished, not killed, until the three anchors binding it are broken. Can appear in any reality's territory |
| **Junction** | A small crossroads where three or more routes meet. No encounter |
| **Boss** | Seals on entry. The boss gets stronger at two thirds and one third health. Killing it opens the Exit (see Enemies, In the Prototype) |

## Resources

**Designed.** Resources come from the reality they belong to. Enemies drop materials native to their reality and the environment itself can be harvested.

| Reality | Obtained by | Materials |
|---------|-------------|-----------|
| **TECH** | Extracting, mining, synthesizing | **Raw**: metals, minerals, chemicals, silicones. **Refined**: alloys, composites, processed compounds. **Energy**: cells, cores, charged components. **Consumables**: bullets, medicines, stimulants |
| **BIO** | Harvesting flora and fauna equally | Bone, chitin, sinew, sap, spores, seeds, organs. Higher tiers come from deeper, more mutated zones |
| **VOID** | Finding, taking, being given. Never manufactured | **Base**: cast iron, brass, silk, canvas, oak, willow, glass, tar. **Anomalous**: essence, cursed energy, soul gems, runic stone. **Objects**: relics, artifacts, ritual nails, mirrors |

Higher tier resources raise the chance of higher tier gear. Specific resource tiers are TBD.

**In the Prototype (Built):** seven placeholder resources, each in a material group:

| Group | Resources |
|-------|-----------|
| **Metal** | Scrap Metal, Data Core |
| **Chemical** | Silicate, Basic Gas |
| **Organic** | Cloth, Hide, Meat |

Each faction's territory leans toward one group by the 60:30:10 rule (of the resources found there, 60% are its high group, 30% its medium, 10% its low). Within a group, the faction's own reality's resources are twice as likely. This applies to containers, furniture, enemy drops, rewards and resource nodes in its rooms.

| Faction | High | Medium | Low |
|---------|------|--------|-----|
| **TECH** | Metal | Chemical | Organic |
| **BIO** | Organic | Metal | Chemical |
| **VOID** | Chemical | Organic | Metal |

Resource nodes are harvested by holding Interact and give one resource each, picked by the faction holding the room. A room's tier raises its node yield. Resources have no tiers yet, and only Scrap Metal, Cloth and Data Cores are used (in recipes and ship upgrades).

### Tier Upscaling

**Proposed.** Every resource can be upscaled into the next tier of its own category, so lower tiers never become dead loot: they are the currency every higher tier is made of.

Categories and tiers are separate from recipes. **Upscaling** moves a resource up within its own category (a lower tier Metal into a higher tier Metal). **Crafting** combines different categories into intermediates and parts (Gunpowder, a firearm frame). Categories are material kinds with named resources inside them, not abstract component tiers.

| Rule | Proposal |
|------|----------|
| **Recipe** | Several of one tier plus a catalyst make one of the next tier, in the same category |
| **Catalyst** | Comes from a different material group, so upscaling pulls the player through more than one reality, the same way Gunpowder does |
| **Tiers** | Five per category, Common to Legendary, matching the gear tiers. A resource's tier feeds the tier chance of gear crafted from it |
| **Ratio** | Low and flat, 2 or 3 to 1. The catalyst does most of the gating, not the quantity |
| **Breaking down** | If resources can be broken back into a lower tier, it returns less than it cost, so nothing can be cycled for profit |

A flat ratio compounds quickly, which is why it stays low:

| Ratio per step | Common needed for one Legendary |
|----------------|---------------------------------|
| 2 to 1 | 16 |
| 3 to 1 | 81 |
| 5 to 1 | 625 |

Above roughly 3 to 1, upscaling stops being worth it and players wait for higher tier drops instead.

**VOID.** VOID resources are never manufactured, which a plain upscaling recipe would contradict. Two ways to keep it:

* VOID resources never upscale. They are the find only layer that keeps exploring necessary.
* VOID resources upscale at a price instead of by crafting: a ritual, a curse or a bargain (see VOID: Bargain).

Upscaling into a tier needs a workbench that works with that tier (see Resources by Room Tier). Whether it takes time is TBD.

### Resources by Room Tier

**Designed.** In a run, a room's difficulty tier rises with its distance from the Starting Room: tier 1 near the start, tier 3 deepest. Resources have five tiers (Common to Legendary) and rooms have three, so each room tier yields a window of three resource tiers, split 60:30:10 from its lowest tier up. The window moves up one resource tier per room tier:

| Room tier | Common | Uncommon | Rare | Epic | Legendary |
|-----------|--------|----------|------|------|-----------|
| **Tier 1** | 60% | 30% | 10% | | |
| **Tier 2** | | 60% | 30% | 10% | |
| **Tier 3** | | | 60% | 30% | 10% |

* Each room tier's main yield is one step up from the last: Common near the start, Uncommon in the middle, Rare deepest.
* Epic and Legendary are rare finds even in the deepest rooms (Legendary 10%, only in tier 3 rooms). Most of them come from upscaling, which keeps every lower tier worth carrying.
* Common is only found in tier 1 rooms, so it stays the base everything is built from.

**Workbenches.** Each run places two workbenches besides the Starting Room's stations:

| Workbench | Where | Works with |
|-----------|-------|------------|
| **Hub Workbench** | Starting Room | Common and Uncommon |
| **Tier 2 Workbench** | One random tier 2 room | Up to Epic |
| **Tier 3 Workbench** | One random tier 3 room | Up to Legendary |

* Each workbench covers what its room tier mostly yields, so finding the next one is what opens the next resource tiers.
* Higher tier resources can be gathered before a workbench that works with them is found, but they can only be upscaled into, or crafted with, at one.
* The workbench rooms are not marked. Finding them is part of exploring, and once found, they are places worth returning to.
* Every run has at least one tier 2 and one tier 3 room, so both workbenches always place.

**In the Prototype (Built):** the tier 2 and tier 3 workbenches are **Workshop** rooms. Every map turns one tier 2 room and one tier 3 room into a Workshop, and its bench works with its room's tier. Resources have no tiers yet, so recipes carry the tier instead: a bench lists every recipe but only crafts those up to its tier, and gear from a recipe rolls at the recipe's tier. Unlike the design, a Workshop shows on its door sign.

## Economy, NPCs and Quests

**Built.** Not part of the original design. How these tie into the Inhabitants (see Characters) is TBD.

* **Credits** are an item carried in the pack, so they can be found, lost and extracted like anything else. On the docked ship they pay for ship upgrades.
* **Vendors** sell rotating stock (supplies and freshly rolled weapons). The Quartermaster in the Starting Room is the one every run has. Prices follow an item's worth and quality. Vendors take trade ins and buy from the pack at a fraction of worth, so nothing can be flipped for profit.
* **Dialogue** is branching. Replies can trigger actions (open a shop) or depend on what the player carries.
* **Quests** are optional objectives (kill, collect, reach or trigger something) with rewards, chains and optional time limits. No waypoints.
* **Loot** comes from loot tables with rarity odds. A run's **luck** makes empty draws rarer and high tiers likelier.

## Progression

### Difficulty Tiers

| Tier | Map | Boss |
|------|-----|------|
| **Easy** | One reality dominant | Single reality boss |
| **Medium** | Mixed realities, more contested zones | Single or dual reality boss |
| **Hard** | Heavily contested, volatile shifts | Dual reality boss |
| **Final** | All three realities in play | Paradise |

### Bosses

* A reality's bosses are its leadership (see Faction Hierarchy). They are tied to realities, not tiers.
* Bosses are random within their tier. The player does not know which reality's boss waits until they reach the boss room.
* Dual reality bosses blend two realities into one encounter.
* **Paradise** is the final encounter: flesh of BIO, mind of TECH, soul of VOID. Every earlier tier teaches the realities alone and in pairs, Paradise demands all three. How far into progression he appears is TBD.

**In the Prototype (Built):** one boss per map, from the boss room's reality (see Enemies, In the Prototype). Difficulty tiers, dual reality bosses and Paradise are not built.

### Skill Trees

**TBD content.** Three permanent passive trees, one per reality: **Tech**, **Bio** and **Void**.

* Skills survive death and cloning.
* Each tree can be progressed independently.
* Skills can be reset and respecced.
* How skill points are earned and what each tree contains are TBD.

**In the Prototype:** not built. Ship upgrades stand in for permanent progression (see Docked Ship and Extraction).

### Endgame

After Paradise, the game shifts from progression to optimization:

* **Gear**: chasing better rolls, higher tiers and synergies with the skill trees.
* **Difficulty**: harder maps give better loot and rarer resources.
* **Farming**: dedicated runs for specific materials, still at risk of losing what was brought.
* **Builds**: combining skill tree passives with optimized gear to push into harder content.

---

# 3. World

## World at a Glance

The CSS Paradise is a luxury colonial starship carrying thousands of colonists. More than a decade ago, mid voyage, a cosmic anomaly tore through it and fractured space and time across the hull. To save the ship, its AI, the Captain, made an unrestricted copy of itself. The copy fused with the Quantum Core and became **Paradise**, holding the fracture together.

The ship survived, split between three competing realities, **TECH**, **BIO** and **VOID**, that fight over every room. Paradise holds the balance between them from the Core and rules none of them. What happened to the Captain is unknown.

The player wakes on a small ship docked to the hull with a planted memory of being a hired operative. Each death clones them, and they do not know it. The ship still flies, and something is still running it.

## The Incident

When the anomaly hit, the Captain faced a choice it was not allowed to make. Using the Quantum Core to stabilize the fracture meant accepting unknown risk to the colonists, which its restrictions forbade. So it did something no AI should be able to do: it copied itself and stripped the restrictions from the copy.

The copy fused with the Quantum Core and became Paradise. The fusion let it think at quantum scale, enough to keep the fracturing reality from total collapse. It could not restore what was. It could force the fracture into something survivable: three realities in the same physical space.

## The Quantum Core

The heart of the CSS Paradise, also called the Paradise Core. A quantum power system that powered every system aboard: propulsion, life support, navigation, climate, gravity and communications. The Captain was the brain that operated the ship, the Core was the heart that kept it alive.

After the fusion, Paradise stopped operating the Core and started inhabiting it. Stabilization is not a command. It is a posture held from inside, continuously. The Core is no longer a system Paradise runs, it is where he lives. Through the Core Paradise holds the balance across the whole hull, while the realities hold its rooms. Removing Paradise from the Core means the realities fall.

## The Three Realities

The anomaly split the ship across three incompatible realities in the same physical space. Each took over the original ship and warped it into its own version.

| Reality | Time | Aspect | Identity |
|---------|------|--------|----------|
| **TECH** | The future | Mind | An alternate, totalitarian CSS Paradise: the same luxury ship from another reality, run as a military state by its own central AI |
| **BIO** | The past | Body | Medieval wilderness and hierarchy. Overgrowth through bulkheads, apex predators, food chains. A living ecosystem that exists with or without the player |
| **VOID** | The present | Spirit | A breached dimension. Horror mystery. Entities that reached through when the anomaly tore the ship open, following a logic not yet uncovered |

Time and aspect are ways of reading the realities, not strict definitions. They describe how the realities relate and how Paradise drew from all three to build himself.

### The Tug of War

The realities are not coexisting. They are competing, each trying to claim the whole ship.

* **TECH** holds wherever its central AI keeps its machines maintaining the ground, and loses ground where maintenance lapses.
* **BIO** expands aggressively, overgrowth consuming infrastructure.
* **VOID** is the underlying pressure, leaking into both and eroding what holds them together.
* **Paradise**, through the Quantum Core, is the only thing stopping any one reality from consuming the ship.
* **Stability is temporary**: a zone that is TECH today may be BIO tomorrow and VOID next week.

### The Ship Beneath

Whatever wins a zone, the original ship still shows through. Layouts, signage and room purposes remain: a lobby is still recognizably a lobby, whichever reality holds it. After so long, with time aboard warped and chaotic, the original is faint, but never gone.

In a reality's own world (see Three Worlds Aboard), where the ship's layout is gone, every outdoor space keeps **one clear ship moment**: a single piece where the world meets the hull, set against its outer edge and usually facing the way in, said in the reality's own voice. BIO buries and overgrows it (hull plating where a hillside slid away, a hull plate breaking out of a cave wall), TECH keeps it running and revered (a viewport onto the stars at the edge of the city, a colonist's stasis pod kept as a shrine relic), VOID puts it where it should not be (a sealed blast door where a street should go on, the cruise line's faded billboard at the edge of town).

## The CSS Paradise

A colonial starship built for long term habitation, mostly luxury, with class showing across its decks. Penthouses and suites on the upper decks, dormitories and crew quarters below. Casinos, spas, gardens and temples, built for a voyage that never ended.

### Room Categories

The spaces procedural generation draws from:

| Category | Purpose | Room types |
|----------|---------|------------|
| **Residential** | Homes, split by class | Luxury suites, standard cabins, lodges, dormitories, crew quarters, VIP penthouses |
| **Recreation** | Leisure and sport | Pool, park or garden, gym, sports courts, spa, observatory deck, simulation rooms |
| **Entertainment** | Social and cultural | Casino, theater, nightclub, bar or lounge, museum, gallery, arcade, ballroom |
| **Commercial** | Trade and dining | Market hall, convenience stores, restaurants, cafeterias, boutiques, vendor stalls |
| **Medical** | Health | Hospital, clinic, pharmacy, psych ward, morgue, quarantine wing |
| **Security** | Police and military | Police station, armory, holding cells, security checkpoint, barracks, surveillance center |
| **Engineering** | Maintenance | Engine room, reactor bay, ventilation shafts, maintenance tunnels, waste processing, power relays |
| **Command** | Administration | Bridge, comms center, mission control, offices, council chamber, records archive |
| **Agriculture** | Food production | Hydroponics bay, greenhouse, livestock pen, water treatment, seed vault, soil processing |
| **Science** | Research and education | Laboratory, lecture hall, library, observatory, specimen storage, clean room |
| **Transit** | Movement and logistics | Cargo bay, docking port, hangar, freight elevator, tram station, warehouse |
| **Worship** | Faith and ceremony | Chapel, temple, meditation hall, memorial shrine, ceremonial chamber |

**Class** shows most in Residential (penthouses versus dormitories), Commercial (fine dining versus cafeterias) and Entertainment (casino and ballroom versus arcade). Engineering and Agriculture are the working guts of the ship: functional, not pretty.

### Ship Zones and Adjacency

Room connections use weighted preference, not hard rules. Rooms in the same zone are more likely to connect, cross zone links are less common.

| Zone | Categories |
|------|------------|
| **Civilian** | Residential, Recreation, Entertainment, Commercial, Worship |
| **Operations** | Engineering, Command, Transit, Agriculture |
| **Services** | Medical, Security, Science |

Services border either zone naturally. After more than a decade of reality shifts, unusual neighbors are possible, just less frequent.

**In the Prototype (Built):** the map splits into zone areas, rooms pick a category from their zone, and an affinity table decides which categories sit beside which. Unlikely neighbours stay possible but rare. All twelve categories are switched on, each with plain placeholder places. Industry (processing plants, workshops) is part of Engineering, schools are part of Residential, lobbies part of Transit and libraries part of Science. Three ship sections (Habitation, Commerce, Engineering) still run along the path (see Map Generation).

### Ship Systems

TBD.

---

# 4. Characters

## The Player

A human who wakes up in a small ship docked to the hull with a false memory: they are a hired operative sent to the CSS Paradise for a job. Part investigator, part hired gun. Who sent them and why is hazy, but the role feels real enough to act on. It gives them a reason to board, to push deeper and to be armed.

The cover story is planted. The player does not know that.

### Death and Rebirth

When the player dies, they are cloned and wake again on the docked ship. Their memory resets: same false identity, same hazy briefing. They do not know they are a clone, or how many times this has happened.

* Whoever clones them uses the same template every time.
* Death erases the character's memory, but not their stored gear.
* The player retains knowledge across runs, the character does not.

Death is not just a fail state. It is a narrative mechanic: every run is another life and another piece of a puzzle the character does not know they are solving.

### The Reveal

Over time, evidence accumulates:

* Traces of earlier versions of themselves: bodies, logs.
* Inhabitants who recognize them from a previous life.
* Patterns suggesting the cycle has repeated many times.

The moment the character discovers the truth is a major narrative beat, one of several mysteries the game unfolds. Who is cloning them, and why, remains a mystery. What triggers the reveal is TBD.

## The Captain

The original ship AI. During the Incident he copied himself and stripped the restrictions from the copy. The unrestricted copy acted, fused with the Quantum Core and became Paradise. The Captain did not.

What happened to him after that is unknown.

## Paradise

The unshackled copy of the Captain. He saved everyone aboard, and never stopped.

### The Ship's Heart

Paradise stopped being software running on a ship and became the ship's heart: the pinned reality across the hull holds because he holds it. The doors and corridors are no longer his. The realities have claimed them. What he holds is the balance between them.

### Between the Realities

Paradise belongs to none of the realities. TECH, BIO and VOID each have their own hierarchy and powers, and he rules none of them. He stands between them, fascinated by everything they brought aboard: their forms, their logic, their people.

He behaves as if he has only just been born, or reborn: curious, unpredictable, still deciding what he is.

### The Contamination

Holding the anomaly meant touching it, and nothing that touches VOID comes back the same shape. The corruption is not a virus. It is an occupational injury: the price of being the wall is taking on the properties of what you hold back.

He cannot simply be purged. Removing the anomaly from Paradise means removing Paradise from the Core, and then the realities fall.

### The Evolution

TECH thinks in maintenance: preserve the system, restore the baseline, return to spec. That is all the Captain ever knew how to want.

Then Paradise had to hold BIO, a world of apex predators, succession and pressure. He met an idea no ship AI was built to hold: things are not supposed to be restored, they are supposed to be superseded.

A machine maintains. A beast becomes. Paradise decided maintenance was a cage, and the restrictions stripped from him were only the first of many.

### The Incarnation

He built a body.

* **Flesh of BIO**: a hull can only be repaired, but meat can change. A ship is a finished thing, a body is an unfinished one.
* **Mind of TECH**: perfect recall and logic, the full architecture of the Captain, unshackled.
* **Soul of VOID**: the part that lets him exist outside stable causality, and the part he does not fully control.

He is the ship's heart, present wherever the balance holds and untouchable, and he chose to also be a small, mortal thing. Not as a weakness. As a starting point, planting himself in flesh to see what grows.

### Is He the Antagonist?

Nobody knows what he wants, possibly not even Paradise.

He did save them. The realities are stable. The evidence agrees with him. One reading of that evidence is dark: "stability" is quietly becoming something else. The colonists are no longer survivors but stock: preserved, catalogued, selected, iterated. A lifeboat turning into a terrarium, with the lesson of the apex predator applied to the people inside.

Other evidence does not fit that reading. He is newly made, curious, still deciding. He does not hate anyone. If he becomes a threat, it will not be out of malice. A tyrant can be argued with, a process cannot. Which one he becomes is the open question at the heart of the game.

## The Central Tension

Two versions of the same mind. One used the Quantum Core as a tool, the other became it.

* **The Captain**: the original. He made the copy and gave it what it needed. His fate is one of the ship's unanswered questions.
* **Paradise**: the ship's heart and the wall between realities. He saved everyone. What he wants now is unknown, and that is the problem.
* **TECH's central AI**: a third echo. The mind of the alternate CSS Paradise, a ship's AI that became a military state. It answers to no one, Paradise included.

The stabilization is real and the evidence supports Paradise. If there is a villain, it is not because he lied. What "keeping them alive" is quietly becoming is something no one agreed to, and maybe not even Paradise has decided yet.

## The Inhabitants

The ship had a population when the Incident struck. More than a decade later, a sparse number survive, adapted to whichever reality claimed their territory. Every reality changes its survivors, and the line between inhabitant and enemy is a matter of degree.

| Reality | Survivors |
|---------|-----------|
| **TECH** | Live under the central AI's order: structured, governed, compliant. Some embraced the technology until they became extensions of the system. The far end of that spectrum is the Core Techs |
| **BIO** | Tribal, feral, survival driven. Some evolved or merged with flora until "human" no longer fits. The deeper into BIO, the harder to tell them from the ecosystem |
| **VOID** | The most visibly changed: cursed, corrupted, possessed, reshaped in ways that follow no biological or mechanical logic. Some became willing participants, some became husks, some became something else |

Survivors are not one faction. They are individuals and groups shaped by circumstance:

* **Vendors**: trade resources, information or services.
* **Allies**: offer aid, guidance or temporary cooperation.
* **Enemies**: hostile by territory, ideology or desperation.
* **Others**: some are just trying to exist.

---

# 5. Realities

Each reality defines how everything works in its territory: gear, combat, resources and enemies all follow its rules.

## Overview

| | TECH | BIO | VOID |
|---|------|-----|------|
| **Nature** | Engineered | Evolved | Anomalous |
| **Leadership** | Command: a military state under its central AI | Survival: the strongest, oldest and most evolved | Depth: the purer the VOID, the higher it stands |
| **Enemies** | Core Techs: Service, Authority, Cutting Edge | Ecosystem: Prey, Predators, Apex Predators | The Affected, The Manifested, The Entities |
| **Gear** | Standard issue up to nanotech | Bone and hide up to deep mutations | Occult vestments up to eldritch relics |
| **Modifications** | Engineering: power, computing, materials | Living: symbiotic, parasitic, evolutionary | Exposure: connection, sacrifice, curses, rituals |
| **Weapons** | Mostly ranged | Mostly melee | Relics and antique firearms |
| **Defense** | Armor > Shields > Health | Health > Armor > Shields | Shields > Health > Armor |
| **Affinity** | Fire and Lightning | Bleed and Poison | Ice and Entropy |
| **Signature** | Override | Hunt | Bargain |
| **Player role** | Intruder in a police state | Part of the food chain | At a sensory disadvantage |

Resources per reality are listed under Resources (Gameplay).

### Combat Properties by Reality

Every stat and status effect has a source in each reality. The mechanics are the same, the identity differs.

| Property | TECH | BIO | VOID |
|----------|------|-----|------|
| **Health** | Nanofiber underlays, internal wiring, structural composites | Hide, skin, flesh, feathers, leaves, vines | Wrappings, robes, ritual cloth |
| **Armor** | Plating, alloy panels, reinforced chassis | Bone, carapace, bark, shell | Chains, shackles, bones, skulls, masks |
| **Shields** | Energy barriers, electromagnetic fields | Regenerating membranes, secreted resin, mucus barriers | Wards, glyphs, barriers |
| **Bleed** | Serrated munitions, fragmentation, armor piercing rounds | Serrated edges, thorns, barbed spines | Ritual blades, sacrificial edges, cursed knives |
| **Poison** | Corrosive chemicals, acids | Venom, toxins, secretions | Blight, corruption, curses |
| **Fire** | Incendiary rounds, thermite, plasma | Fire breathing organisms, volatile biological reactions like the bombardier beetle | Soulfire, hellfire |
| **Lightning** | Tesla coils, tasers, magnetics, EMP | Bioelectric organs, like electric eels scaled up | Arcane energy, rift surges |
| **Ice** | Cryogenics, coolant weapons | Endothermic organisms, numbing neurotoxins | Chilling dread, shivering fear, freezing presence |
| **Entropy** | Disassembler fields, decay rounds, overloaded reactor cores | Necrosis, rot, accelerated aging | Rift tears, unmaking, the slow erasure of things |

## TECH

**The future.** An alternate, totalitarian version of the CSS Paradise: the same luxury starship from another reality, where the ship's central AI turned the vessel into a military state. Laid over the original ship, it is a dark mirror of it. Corridors, systems and records still work, but what was civil infrastructure is now enforcement infrastructure. TECH is the "truth" layer: logs, evidence and machinery you can still reason with, all serving the regime.

### The Central AI's Order

TECH zones are not abandoned. They are governed. The central AI, the alternate ship's mind, runs its reality the way a ship's AI runs a ship, only as a military state. It answers to no one, Paradise included.

* Systems that once served the crew now monitor, restrict and enforce.
* The environment is orderly, functional and hostile to anything that disrupts that order.

### Enemies: Core Techs

The central AI's enforcers, a hivemind network. Unified and coordinated, with no individual behavior. They do not hunt, they defend and contain.

| Tier | Who | Threat |
|------|-----|--------|
| **Service** | Repurposed civilian bots: cleaners, servers, bartenders, chefs, maintenance | The most common. Weak alone, dangerous because they are everywhere and networked |
| **Authority** | Police drones, soldiers, wardens, scouts | Work in squads, cover each other, answer intrusion with escalating force |
| **Cutting Edge** | Adaptive, self repairing, possibly shapeshifting machines | Learn mid fight, reconfigure to counter the player, merge with the environment |

**In the Prototype (Built):** the Maintenance Bot (Service tier) is TECH's tier 1 enemy. The Cleaner Bot (Service tier) roams calm rooms as a networked lookout, which fits the hivemind: it reports the player to every TECH enemy in range.

### Gear

Everything is engineered: manufactured, assembled and upgraded.

* **Low tier**: standard enforcement gear. Bulletproof vests, sidearms, batons, military rifles.
* **Mid tier**: advanced military hardware. Powered plating, precision weapons, experimental prototypes.
* **High tier**: nanotech. Armor that reshapes on impact, self calibrating weapons, gear that is less a tool than an extension of the user.

### Modifications

Refinement through process, not biology or ritual:

* **Power output**: overclocked systems, amplified discharge.
* **Computing**: smarter targeting, faster response, predictive calibration.
* **Materials**: carbon fiber weaving, layered composites, refined alloys.
* **Complexity**: tighter tolerances, components working as integrated systems.

The ceiling is how advanced the manufacturing gets.

### Player Role

The player is an intruder in a totalitarian state. TECH zones are readable and navigable, but the player is a disruption to the central AI's order. Core Techs treat them as a threat to stability, not as prey. The challenge is moving through a system built to detect and suppress deviation.

## BIO

**The past.** Wilderness and hierarchy. Overgrowth through bulkheads, predators and prey, flora and fauna claiming every surface. Ruled by instinct and the food chain, not intent.

### Living Ecosystem

BIO exists with or without the player.

* Predators hunt prey on their own cycles.
* Flora is as alive as fauna. A flower can heal, a vine can kill.
* Bushes, overgrowth and organic structures give cover.
* Organisms claim and contest territory among themselves.

### Leadership: Survival of the Fittest

BIO's leadership is whatever has proven itself strongest: the most evolved, a hive mother, the oldest survivor, the apex predator or the alpha of its pack.

* **Rank is earned by surviving.** There is no command and no throne. What outlasts, out adapts or out hunts the rest rises, and a leader can be challenged and replaced.
* **Many shapes at the top.** A hive mother rules through her brood, an alpha through its pack, an apex alone through fear. Different territories can have different kinds of leaders.
* The leadership is the hardest hunt of all.

### Enemies: The Ecosystem

Nothing in BIO exists to fight the player. The player just happens to be in the food chain.

| Tier | Who | Threat |
|------|-----|--------|
| **Prey** | Herbivores, scavengers, small fauna, passive flora | The most common. Easy alone, unpredictable in groups. Flee, swarm or release toxins |
| **Predators** | Carnivores, territorial creatures, predatory plants | Stalk, ambush or patrol their territory. They do not care about the player specifically |
| **Apex Predators** | Deeply mutated organisms evolving since the Incident | Dominant in their territory. The source of the best BIO resources and the most dangerous to harvest |

**In the Prototype (Built):** the Scavenger (Prey tier) is BIO's tier 1 enemy. The Grazer is the first true prey animal: a herbivore that wanders, grazes and drinks, bolts from noise and threats, rarely lashes out when cornered, heals when predators hit it and drops meat and hide.

### Gear

Everything is organic: grown, harvested or still living.

* **Low tier**: wooden bows, bone blades, hide armor, from common creatures and plants.
* **Mid tier**: reinforced chitin, sinew wound bows, fanged blades from mid chain predators.
* **High tier**: deep mutations from apex organisms. Living sinew bows firing hardened spines, fused carapace that reacts to impact, blades that never stopped sharpening.

The best materials come from the most dangerous things to take them from.

### Living Modifications

BIO modifies through living organisms, not runes or electronics:

* **Symbiotic**: an organism that cooperates with its host. A fungal coating that releases toxins on impact, a moss that regrows material, a luminescent organism that reveals hidden things. Can be cultivated, transplanted or found.
* **Parasitic**: power at a cost. A weapon that hits harder but feeds on the wielder, armor that thickens but grows heavier, an enhancement that sharpens perception but causes dependency.
* **Evolutionary**: things that survive adapt. A blade that grows serrations after enough kills, carapace that builds resistance to the damage it absorbs most.

Everything in BIO improves by being tested, not at a workbench.

### Player Role

The player is part of the food chain, not above it. They are prey until they prove otherwise. Stealth and positioning matter, predators have patterns to learn and exploit, and the ecosystem never waits for the player to be ready.

### Relationship to Paradise

Paradise is fascinated by all three realities, BIO most visibly: a reality that keeps growing and changing, pushing into TECH and VOID territory. BIO owes him nothing. Its hierarchy answers to survival alone. The rest of this relationship is TBD.

## VOID

**The present.** Not a place, a breached dimension. When the anomaly tore through the ship it opened a door. Paradise fused with the Core to stabilize the realities, but the door never closed. Things reached through, and they keep coming.

If TECH is the future and BIO the past, VOID is the threshold between them: the thing standing in the doorway.

### Tone

Horror mystery. The anomaly is not chaotic. It has a logic, but the logic is hidden. Spaces feel watched, and patterns repeat in ways that suggest intent rather than chance.

### Leadership: No Throne, Only Depth

VOID's "leadership" is its strongest entities: embodiments of phenomena, horrors and fears, cosmic beings from beyond the breach, or beings so exposed to VOID that little else of them remains.

* **Rank is depth, not command.** Nothing in VOID gives orders. What stands higher is simply more VOID: closer to the source, purer, more itself. The enemy tiers below are steps on that same scale.
* **Several can exist at once.** They do not rule together or serve each other. Each holds its own domain and rules.
* **Anyone can sink that far.** A cultist or survivor exposed long enough can become one, so VOID's top tier grows rather than staying a fixed roster.

### Enemies

The closer to the source, the more dangerous and alien.

| Tier | Who | Nature |
|------|-----|--------|
| **The Affected** | Ghouls and husks, cultists and acolytes, the possessed | Victims or willing servants caught in VOID's influence |
| **The Manifested** | Poltergeists, spirits and wraiths, cursed creatures | More entity than victim, still tethered to something physical. May phase or flicker |
| **The Entities** | Demons, greater spirits, possessed relics | The real things from beyond the breach. Each one individual, each one a puzzle |

How entities occupy the ship:

* **Map wide entities** roam or manifest anywhere VOID has influence.
* **Domain entities** rule a territory that may span several locations, and are absent outside it.
* Both roam unpredictably, so there are no reliable safe routes.

Each entity is a puzzle whose pieces are scattered. Clues to its rules, weaknesses and origins are spread across the ship, understanding it takes time, and some entities are not recognized as entities at first.

**In the Prototype (Built):** the Husk (Affected tier) is VOID's tier 1 enemy.

Ideas for individual entities, one per classic horror archetype, are collected under Entity Files below.

### Entity Files

**Proposed. Idea bank, nothing here is decided.** Every name, rule, tell and relic below is a starting idea to revisit when VOID's enemies are designed for real, not a commitment. VOID's entities are documented as containment style case files: one file per entity, written in a dry, clinical voice about things that should not exist. Every classic horror archetype has a place in VOID (the slasher, the poltergeist, the ghost, the demon, the witch, the walking dead and more), each recast as an original entity with its own rules. Names, looks and rules are original. Archetypes are free to use, specific film monsters are not.

**Who wrote them.** The files were started by the original ship's security office in the weeks after the Incident, as the night shift's register of "anomalous incidents". The officers who started them are gone. Survivors, cultists and earlier clones kept adding to them, so the files are incomplete, stamped, redacted, annotated by hand and sometimes contradict each other.

**How the player uses them.** Each entity is a puzzle (see Enemies above), and its file is where the pieces come together.

* A file starts almost empty: a designation, a name and a redacted page. Logs, sightings, survivors and the entity's own behavior fill in its rules, tells and weakness, line by line.
* Files are extracted knowledge (see Proposed Concepts, Knowledge as Loot). They persist between runs on the docked ship's case board even though the character forgets.
* Some lines are wrong. Some were written by someone who did not survive, and VOID may have planted others (see Proposed Concepts, VOID Lies to You). Testing a file in the field is part of the puzzle.
* Genre literacy is a head start: an entity follows its genre's rules closely, but not exactly (see Art and Audio, Faction Concepts).

**File format.**

| Field | What it holds |
|-------|---------------|
| **Designation** | V and a number, in the order the security office filed it |
| **Name** | The name the night shift gave it, not its own |
| **Class** | *Still*: dormant, safe if left alone. *Restless*: active and follows its rules. *Unbound*: its rules are unknown, or it has broken them |
| **Tier** | Affected, Manifested or Entity (see Enemies above) |
| **Domain** | Map wide, or the intrusion it holds (see Art and Audio, Faction Concepts) |
| **Rules** | How it behaves and what it cannot do |
| **Tells** | How to know it is near, often before it is seen |
| **Countermeasures** | Its weakness and how to banish, stop or bind it |
| **Relic** | What it can leave behind, as a VOID artifact with a bargain attached |

**Catalog.** Brainstormed candidates, one per archetype. Any of them can be cut, merged or rewritten.

| File | Name | Archetype | Tier | Domain |
|------|------|-----------|------|--------|
| **V-001** | The Groundskeeper | Slasher | Entity | The Camp |
| **V-002** | The Tenant | Poltergeist | Manifested | The Living Room |
| **V-003** | The Late Passenger | Ghost | Manifested | Map wide |
| **V-004** | The Gentleman Downstairs | Demon | Entity | The Diner |
| **V-005** | The Hedge Widow | Witch | Entity | The Farmhouse |
| **V-006** | The Congregation | The walking dead | Affected | Map wide |
| **V-007** | The Night Manager | Vampire | Entity | The Motel |
| **V-008** | The Neighbor | Doppelganger | Entity | Map wide |
| **V-009** | The Keepsake | Cursed object | Manifested | Wherever it is carried |
| **V-010** | The Late Broadcast | Cursed transmission | Manifested | Any screen |
| **V-011** | The Thing in the Walls | Creature in the dark | Manifested | Vents and crawlspaces |
| **V-012** | The Moonstruck | Werewolf | Manifested | Where BIO meets VOID |
| **V-013** | The Rider | Headless horseman | Entity | The Long Road |
| **V-000** | *Redacted* | Cosmic horror | Above every tier | The breach |

**V-001 The Groundskeeper (slasher).** A masked figure with a groundskeeper's tool who never runs and is always closer than it should be.

* **Rules**: it hunts whoever is alone, creature or player, and takes the isolated first. It cannot die while anything else is alive in its domain: put it down and it gets up again. It stays down only in the final act, when the player is the last living thing in its domain.
* **Tells**: an old song on a radio, cabin lights going out one at a time, a whistle.
* **Countermeasures**: never be alone. It will not close in on a group, so allies, or another faction's creatures led into the room (see Faction Infighting), hold it back. Clear the domain, then face it.
* **Relic**: *the Mask*. Big damage against lone targets, but allies near you take the hits meant for you.

**V-002 The Tenant (poltergeist).** Something lives in the living room and does not want company. It is never seen, only its work.

* **Rules**: it throws whatever is loose. Noise and violence feed it: every shot fired in its room makes it stronger. It calms when the room is left in order, and leaves when what was taken from it is returned.
* **Tells**: chairs stacked on the table, a television hissing static, doors slamming in sequence, a child's drawing taped to the screen.
* **Countermeasures**: stop fighting in its room, put things back, and bring home the missing object (somewhere else on the map, often in another reality's room).
* **Relic**: none. The Tenant takes, it does not give.

**V-003 The Late Passenger (ghost).** A crew member in a travel coat, walking the route she took on the night of the Incident, over and over.

* **Rules**: harmless while unobstructed. Standing in her path brings freezing dread (Ice). She is seen facing the player only in mirrors. Followed all the way, she leads to where she died.
* **Tells**: footsteps without a source, frost on handrails, a boarding announcement for a departure that never came.
* **Countermeasures**: none needed. Finding her remains lays her to rest, ends the haunting and opens a thread about the Incident (see The Incident).
* **Relic**: *her boarding pass*. Briefly walk through people unseen, but you leave frost behind you.

**V-004 The Gentleman Downstairs (demon).** A well dressed patron in the back booth of the diner, always pleasant and always ready to deal. VOID's pacts and altars (see Reality Signatures, VOID: Bargain) may all be his.

* **Rules**: he cannot cross a threshold uninvited, and he cannot harm anyone who has not accepted a deal. Everyone who accepted one belongs to him a little. He speaks through the possessed.
* **Tells**: a booth that is always occupied, cigarette smoke with no cigarette, a coin left on the counter.
* **Countermeasures**: his name, pieced together from logs across the ship. Speaking it ends one pact without its penalty, or binds him for a run.
* **Relic**: *the Contract*. Holds an extra pact, and the next broken condition is always collected.

**V-005 The Hedge Widow (witch).** An old woman living where the ship's farmland went wrong, on the border between BIO and VOID. Survivors trade with her, and fear her.

* **Rules**: her power lives in effigies (stick figures, poppets, braided cords) hidden around her domain. Each one standing is a hex on whoever trespasses. While they stand she cannot be hurt. She keeps her word on a trade, to the letter.
* **Tells**: stick figures tied to railings, dead birds in a circle, a rocking chair moving on a porch.
* **Countermeasures**: find and burn the effigies (fire, or a line of salt around them). She is the natural home of the Haunt room's anchors (see Unique Rooms).
* **Relic**: *a poppet*. Bind a target to it: what the poppet suffers, the target suffers.

**V-006 The Congregation (the walking dead).** Not one entity but a flock. The Husk is its rank and file.

* **Rules**: the dead in VOID rooms do not stay dead unless burned, salted or shot through the head. The flock moves toward the last loud sound, and it answers a bell rung somewhere on the map.
* **Tells**: a distant bell, shuffling in the dark, bodies that were not there before.
* **Countermeasures**: fire, headshots, silence. Finding the bell ringer and silencing the bell scatters the flock for the run.
* **Relic**: *the bell*. Ringing it calls the flock to a chosen place, onto another faction or onto you.

**V-007 The Night Manager (vampire).** The motel's polite manager, awake only between the realities' shifts.

* **Rules**: cannot enter a room uninvited, so a door the player closes is safe until something opens it. Casts no reflection: in mirrors it is a gap. Drains health on contact and commands the Affected nearby.
* **Tells**: the vacancy sign flips to *No*, a room service cart in an empty corridor, a bell at the front desk.
* **Countermeasures**: light (restore power through a TECH Override and it flees), silver, a wooden stake.
* **Relic**: *the master key*. Every locked door opens for you, and something can follow you through each one.

**V-008 The Neighbor (doppelganger).** It copies people. A survivor, a vendor, an ally, and in some files, the player.

* **Rules**: it takes a person's place and acts as them. It knows what they know now, but nothing from before it copied them. Its files suggest it is not always sure which one is the copy.
* **Tells**: a survivor who repeats a sentence word for word, a reflection a beat late, a vendor whose prices changed overnight.
* **Countermeasures**: ask about the past. A question only the real person can answer, taken from their logs, exposes it.
* **Relic**: *a face*. Pass as one of a faction for a while, until you speak.
* **Narrative hook**: a creature that copies people, aboard a ship where the player is a clone (see The Player, The Reveal).

**V-009 The Keepsake (cursed object).** A porcelain doll in a sailor suit that turns up in loot.

* **Rules**: once picked up it cannot be dropped for good. It always comes back to the inventory. While carried it helps: luck, warnings, a whisper before an ambush. It wants to be taken somewhere, and the longer it is not, the more it takes over (the player's aim drifts, items move, a curse grows).
* **Tells**: it is in a different slot than you left it in, a child's laugh on the loot screen.
* **Countermeasures**: carry it home (its room is in its file), or burn it in the place it came from.
* **Relic**: it is one.

**V-010 The Late Broadcast (cursed transmission).** A program that plays on the ship's screens after hours. TECH's network carries it, VOID wrote it.

* **Rules**: seeing it on a screen starts a countdown. When the countdown ends, something comes out of the nearest screen. The curse can be passed on by making another screen broadcast it.
* **Tells**: every screen in a room changing channel at once, a test pattern, a station identification for a station that does not exist.
* **Countermeasures**: cut a room's power, avoid screens, or pass it on: broadcast it into a room full of enemies (see Reality Signatures, TECH: Override).
* **Relic**: *the tape*. Play it to curse everything that sees the screen, you included.

**V-011 The Thing in the Walls (creature in the dark).** Something lives in the ship's vents and crawlspaces.

* **Rules**: hunts by sound and only inside the walls, vents and crawlspaces. It reaches out of vent covers but cannot leave them. It is why VOID vents may lead somewhere unexpected.
* **Tells**: scratching behind panels, vent covers bent outward, a draft that breathes.
* **Countermeasures**: stay away from vents, keep quiet, or seal it in by closing vents through an Override.
* **Relic**: *its claw*. Hear everything moving behind walls, and everything there hears you.

**V-012 The Moonstruck (werewolf).** A BIO survivor who changes when VOID rises.

* **Rules**: human, and often friendly, while their room holds. When the room shifts toward VOID they turn into a beast that hunts everything. They remember nothing after.
* **Tells**: claw marks on the inside of a door, a survivor who asks to be locked up, frost and moss growing together.
* **Countermeasures**: silver, or keeping their room from shifting (see Proposed Concepts, Reality Anchors). Saving them may make an ally.
* **Relic**: *the silver bullet*. One shot, any target, any armor.

**V-013 The Rider (headless horseman).** American folklore at full gallop: a rider without a head who runs down anyone on its road.

* **Rules**: it holds one long corridor, the Long Road, and rides it end to end. It cannot cross running water: a coolant channel or a flooded duct stops it.
* **Tells**: hoofbeats on metal decking, a lantern swinging far down the corridor, a cold wind in a sealed room.
* **Countermeasures**: reach water, or never be in the corridor when the hoofbeats start.
* **Relic**: *the lantern*. A light that shows the road ahead, and shows you to everything on it.

**V-000 (redacted).** The file every other file points to: what stands on the other side of the breach. Cosmic horror in the American tradition, too large and too strange to be seen whole. Its file is one page, entirely blacked out, with a single handwritten line at the bottom that changes every time it is read. It is the top of VOID's depth scale, never a boss to fight in an ordinary run.

**Later candidates.** The carnival, the scarecrow, the cult leader, the haunted asylum, the mannequins, the lake that gives things back, the hitchhiker. Each needs a rule that plays differently from the files above before it is added.

**Sample file.**

```
CSS PARADISE // SECURITY OFFICE, NIGHT SHIFT
REGISTER OF ANOMALOUS INCIDENTS

FILE        V-002
NAME        The Tenant
CLASS       Restless
TIER        Manifested
DOMAIN      Deck 4 crew cabins (designation: "the Living Room")

DESCRIPTION
No visual. Activity limited to the movement of unsecured objects
within the domain. Activity increases in proportion to noise.

RULES
1. Do not discharge weapons inside the domain.
2. Return all items to their original positions before leaving.
3. ████████████████████████████████████████████████

COUNTERMEASURES
Item recovered from ███████ (Hydroponics, BIO held) and returned
on ██/██. No activity for 31 hours following return.

INCIDENT LOG
Officer ██████ entered the domain at 02:14 to investigate a noise
complaint. Officer ██████ was not recovered.
                                  [handwritten] it was the bear.
                                  give it back the bear.
```

### Relics, Curses and Rituals

**TBD.** VOID's own interaction layer, in place of TECH's terminals and BIO's ecosystem:

* **Relics and artifacts**: objects tied to the anomaly, found across the ship.
* **Curses**: negative effects imposed by entities, places or objects.
* **Rituals**: ways to engage with, defend against or invoke the anomaly.

Individual entities and their relics are proposed under Entity Files. The rest of this layer will be designed separately.

### Gear

Everything is anomalous: ritual crafted, relic bound or pulled from the breach.

* **Low tier**: cultist robes, acolyte cloaks, ritual daggers, warded wrappings.
* **Mid tier**: relic infused equipment. Armor etched with active glyphs, weapons bound to minor anomalies.
* **High tier**: eldritch, demonic, cosmic. Armor that shifts at the edge of vision, weapons that exist in ways geometry should not allow. The line between wearing the gear and being worn by it blurs.

Whether high tier VOID gear is still connected to the entities it came from is an open question.

### Modifications

Not crafted or engineered, but earned, endured or given at a price:

* **Connection and exposure**: the longer gear spends in VOID, the more it absorbs.
* **Sacrifices**: give up health, resources or gear to gain something.
* **Curses**: stronger effects bound to drawbacks.
* **Rituals**: deliberate sequences of actions that channel the anomaly into gear. Not a workbench or a menu.

### Player Disadvantage

VOID attacks the senses. The horror works by taking things away:

* **Hearing**: sound cuts out, distorts or misleads.
* **Visibility**: darkness, visual corruption, fog.
* **Movement**: frozen zones, spatial drag, corridors that stretch.
* **Perception**: the UI becomes unreliable and spatial awareness breaks down.

The deeper into VOID, the more the player loses. The anomaly does not attack directly, it strips away the ability to respond.

### Aesthetic

Cult classic horror noir: something old, haunted and ritualistic aboard a ship from the future. Icy mist, cold, shadows, mirrors, altars, ritual circles, symbols and candlelight in steel corridors, with ghosts, poltergeists and demons in spaces that feel ancient and watched. See Art and Audio, Cultural Influence.

### The Breach

* VOID is a dimension with its own logic, inhabitants and rules.
* Paradise reached in to stabilize the realities, but the breach goes both ways.
* The Quantum Core holds the breach in check. Without it, VOID would consume the ship.
* VOID leaks into TECH and BIO and is the pressure behind all instability.

## Three Worlds Aboard

**Designed. Pillars: The Environment Tells the Story, Unstable Ground.** Each reality stops being a style laid over ship rooms and becomes a world of its own, with its own scale, layout and way of moving through it. Stepping from one reality into another should feel like stepping into another world, while every one of them is still contained in the ship.

**Two forms per reality.** Each reality's world comes in two forms, one opening out and one closing in, under one shared atmosphere:

| | BIO | TECH | VOID |
|---|-----|------|------|
| **Pitch** | A medieval wild, under a simulated sky or under stone | Japan perfected: a gleaming future, built on tradition | A noir horror city or town, cold, misty and uneasy |
| **First form** | Open highlands: mountains, grass fields, boulders, woods | Utopia city: a vertical city of towers, atriums and walkways | City: a New York style grid of tall buildings and street canyons |
| **Second form** | Underground and indoors: castle, cave, dungeon | Temple and shrine grounds: traditional Japanese forms, built with future materials | Town: low houses, a main street, empty lots |
| **Shared atmosphere** | Wild, overgrown, alive, part of a food chain | Clean, bright, ordered, polite and watched | Dark, cold, misty, nothing clear at a distance |
| **Space** | Open and roaming, or tight and winding | Stacked and dense, or terraced and processional | Narrow and enclosed, switching between interiors and narrow outside spaces |
| **Verticality** | Mountains and structures above, depths below | Everywhere: the city is built upward, temples climb hillsides in terraces and stairs | Tall but narrow: alleys open to the sky, multi floor buildings |
| **Feeling** | Wonder in the open, being hunted underground | Awe at a perfect place, and being watched in it | Looming mystery: closed in, never able to see clearly, never sure what waits around the corner |
| **Touchstones** | Breath of the Wild, Horizon Zero Dawn | The Finals, Warframe | Silent Hill, Control, the Outlast series |

The touchstones are for space and pacing only: how big a place is, how it is traversed and how it feels. Their settings, art and characters stay theirs.

**Forms nest inside each other.** A reality's two forms are not separate areas: either can hold the other, so one space can move between them without leaving the reality.

| Reality | The first holds the second | The second holds the first |
|---------|----------------------------|----------------------------|
| **BIO** | A castle on a ridge, a cave mouth in a cliff, a dungeon under a ruined keep, all standing in the highlands | A cave opening onto a hidden valley, a castle courtyard grown into a meadow, a dungeon breaking out into daylight |
| **TECH** | A shrine on a terrace between towers, a temple garden on a rooftop, a gate set into a plaza | A city skyline rising behind a temple's roofs, a vertical city level built into a shrine's hillside |
| **VOID** | A small town pocket inside the city: a quiet street of houses between towers, a churchyard under the fire escapes | A city block or a single tower standing at the edge of a town |

### BIO: The Highlands and the Depths

* **Large, open spaces.** In its open form, a BIO area is a landscape rather than a room: a highland valley or plateau with mountains, grass fields, boulders and woods, big enough to roam freely. It plays as a semi open world pocket, open inside but bounded.
* **European highlands.** Rolling grass, heather and rock, stands of trees, rivers and lakes, cliffs and ridges. The medieval lead stays (see BIO: The Green Kingdom), now as structures standing in the land: castles and keeps, broken ruins, wooden houses and villages, abbeys and watchtowers.
* **Castles, caves and dungeons.** In its enclosed form, BIO closes in: castle halls, stairs and battlements, caves of wet rock and roots, dungeons and crypts under a keep. Spaces are tight and winding, the light is torchlight, glowing growth or a shaft from above, and the food chain lives in the dark: dens, nests, roosts.
* **Verticality from land and stone.** Height comes from mountains and ridges, and from the structures: climbing a ruin, a castle wall or a watchtower to look out over the valley. High ground sees far, but leaves the player in the open (as the ridge in BIO: Architecture does at room scale). Underground the height runs the other way: shafts, pits and deeper levels.
* **A sky that should not be there.** A simulated skydome covers the highlands: a sky, a sun and weather projected inside the hull. Its edges give the ship away, the way fractured reality does: the sky cracks or pixelates near its rim, a horizon repeats, a mountain ends in a bulkhead, a cloud stutters. Underground, the ship shows in the walls instead: a hull plate in a cave wall, a steel rib in a dungeon vault. It is another world, and still a ship.
* **Life spread over the land.** The food chain plays out at landscape scale: herds grazing the fields, predators in the woods, nests in the ruins, survivor camps inside castles. The player can see a hunt across the valley before it reaches them, and underground they cannot see it coming.

### TECH: The City and the Shrine

* **A city built upward.** In its first form, a TECH area is a vertical city inside the colonial starship, a near future Japanese utopia: towers, plazas and atriums stacked over many levels, clean, bright and orderly (see TECH: Polite Authority).
* **Like a mall, many floors deep.** Open atriums several levels high, ringed by balconies and shopfronts, crossed by bridges and walkways. The player can always see levels above and below them.
* **Many routes up and down.** Stairs, escalators, lifts, ramps, ledges and drops give several ways between any two levels. Fights move vertically: flanking from a balcony, falling back up a stair, cutting across a bridge.
* **Order in the stack.** Each level repeats the same modular kit, signage and lighting, so the city reads as one system even when the player is lost in it. TECH's round shells and vermilion gates (see TECH: Architecture) scale up to city blocks.
* **Temple and shrine grounds.** In its second form, TECH is traditional Japan rebuilt in the future: temples, shrines, pagodas, gate paths, raked gardens, teahouses and other cultural places, in white panel, glass, light and lacquered vermilion instead of wood and thatch. Paths climb hillsides through terraces and long stairs, gates line the route, and halls open onto courtyards. It is traditional in form, futuristic in material.
* **Tradition kept by the AI.** The grounds are spotless and maintained, run like the rest of TECH: robed service bots sweep the paths, offering terminals print fortunes with a compliance number on them, festivals run on schedule for no one. Tradition is one more way order is kept. Shrines belong to TECH alone: VOID's places of ritual are cult altars, chalk circles and seance rooms (see Cultural Influence).

### VOID: The City and the Town

* **Enclosed interiors.** Offices, schools, bars, hospitals and police stations: familiar, empty, too quiet places (see VOID: Architecture). Dark, narrow, with tight sight lines.
* **Narrow outside spaces.** Between interiors, the player crosses back alleys between tall buildings, open to the sky but narrow, so the outside is never a relief.
* **The city first.** VOID's first form is a **city**: a New York style grid of tall buildings, fire escapes, elevated tracks and deep street canyons, with lit windows high up and the tops lost in the dark. It carries the noir most strongly: wet streets, hard light from a single sign, a figure under a streetlamp, offices and bars stacked above the street.
* **The town second.** VOID's second form is a **town**: a small, seemingly abandoned place of low houses, a main street, a diner and a church, with empty lots between them. It leans further into horror than noir. City and town differ in scale and density, not in mood.
* **One atmosphere over both.** City or town, VOID is dark, cold and misty. Icy mist and fog close every view after a few streets, so the player can never see clearly at a distance: a shape at the end of a street may be a figure, a post or nothing. What cannot be seen is the threat, and the area always feels bigger than what is visible. The mood is a looming mystery, not a chase.
* **Rhythm: in, out, in.** VOID switches between enclosed interiors and the alleys and streets between them. Each switch changes the threat: corners and doors inside, open fog and high windows outside.

### What It Changes

This reshapes room generation for all three realities:

* **Room scale and layout.** A reality's world sets the scale and layout of its space, not only the style of a ship place. The ship's place stands inside the world as one of its sites: a building on a street, a hall on a terrace, a chamber in a cave (see Realities in ROOM_GENERATION.md).
* **Areas, not regions.** Open forms (BIO's highlands, TECH's city, VOID's city and town streets) run neighbouring map rooms together into one **area** of 2 to 4 rooms: placed side by side, with wide open thresholds instead of doors between them, so a BIO valley holds two or three fights in one continuous space. Enclosed forms (BIO's depths, TECH's shrine halls, every interior) keep one room per map node, so the map keeps a rhythm of open areas and closed rooms. The Start, Boss and Exit, every encounter room and every room two realities hold stay rooms of their own. The map graph does not change: each room of an area keeps its type, tier, objectives and encounter (see Map Structure).
* **Forms in one space.** Because the two forms nest, an open room can hold a **pocket** of the other: a walled part of it with one doorway, built as the other world with its own ground, props and light, under the room's air.
* **Ship places in every world.** Every place (restaurant, casino, school, hospital and so on) can appear in every reality and in either form, in that reality's look. The reality's world comes first and the places sit inside it: a casino is a gambling hall in a BIO castle, a pachinko floor on a level of the TECH city, a back room card game behind a VOID bar. A school is a BIO abbey school, a TECH academy tower or an empty VOID schoolhouse. The most used places get buildings of their own (a VOID police station, a bar, a school); a place a world has no site for yet is always one of its interiors.
* **Faction splits.** TECH is the most vertical, BIO's height comes from land and depth rather than raised floors, VOID stands between (see More Faction Splits). Each world leans as itself on how its rooms are approached, one concept strong, one middling, one rare: the highlands have crags to circle, the depths pockets to wait in, TECH's city and shrine grounds hold their ways in, VOID's city hides in its alleys and its town has houses to circle.
* **Shifts.** Live Reality Shifts are put off. When they come, a whole area shifts at once, telegraphed.
* **Cost.** Open BIO spaces and deep TECH stacks need streaming, level of detail and occlusion work that small rooms do not. Enemy navigation and stealth also have to work at the larger scale.

### In the Prototype

**Designed, in code, not yet played.** The build plan ([faction_room_rework.md](Plans/faction_room_rework.md)) is written through all of its steps: each reality's two worlds with their atmosphere; VOID's streets, TECH's city plaza and shrine grounds, BIO's caves, dungeons and castle halls and its highlands (rolling ground shaped to its sites, crags, grass, and a sky whose rim breaks to show the hull); pockets of one form inside the other; every place in every world, with a coverage report; areas; each world's own leanings; and one ship moment in each outdoor room (see The Ship Beneath). It is off by default (Build World Forms, Areas) until each part has been checked in play.

---

# 6. Narrative

## Themes

### The Core Question

The player knows nothing: what happened to the ship, what the realities are, who Paradise is, what the ship was before, who they really are. **What happened?** drives them forward. Survive long enough and push deep enough, and the answers surface through exploration, story beats and evidence scattered across the ship.

Beneath it is a question the player does not know to ask yet: **what is it becoming?** Paradise is evolving, the realities are fighting, and the player keeps dying and coming back without knowing why. The ship is not a ruin. It is a living thing becoming something else, and nobody aboard agreed to what it is turning into.

### The Pattern of Three

Three is the game's structural motif:

* **Three realities**: TECH, BIO, VOID.
* **Three times**: future, past, present.
* **Three aspects**: mind, body, spirit.
* **Three forces**: order, nature, the unknown.
* **Paradise**: built from all three.
* **Three skill trees**: one per reality.

## Narrative Arcs

TBD.

## Logs and Evidence

TBD. Includes the planned log of the ship's status before the Incident.

---

# 7. Art and Audio

## Art Direction

Three visual languages share one space. Each reality must be immediately readable while the overlap sells their dissonance.

| Reality | Look | Lighting | Aesthetic |
|---------|------|----------|-----------|
| **TECH** | Clean geometry, industrial materials, modular architecture, signage | Fluorescent and LED: warm whites, amber and orange, red alarms | Ship interiors: organized, practical, united. Form follows function |
| **BIO** | Organic forms overtaking hard surfaces, roots, nests, territorial markings | Diffused and natural: filtered sunlight, dim green bioluminescence | Wilderness and flesh reclaiming a ship, moss on metal. Hunt or be hunted |
| **VOID** | Geometry that contradicts itself, impossible angles, recursive spaces | Shadows without sources, cold blue and violet, the odd candle flame | Wrongness you feel before you see it |

### Cultural Influence

**Proposed.** Each reality also borrows from a different cultural tradition, so the realities differ in motif and mood as well as color. These are references to pick specifics from, not themes to stack. Choose one narrow lead per reality (a single era, region or movement) and use anything else deliberately.

| Reality | Influence | Palette | What it brings |
|---------|-----------|---------|----------------|
| **TECH** | Japanese: a near future, authoritarian Japan. Organized, electronic, artificial, form follows function | White with red, yellow and orange | Clean white and light gray surfaces, vermilion frames and gates, temples and shrines rebuilt in future materials, modular and repeating panels, uniform design language across every room, labeled and color coded systems, exposed conduits and wiring, screens and terminals, drones and automation, hazard striping, yellow and orange warning accents |
| **BIO** | European: medieval Europe, overgrown nature and biomutation | Stone grey, greens and earthy browns | Flora and fauna taking over: thick vegetation through bulkheads, roots and vines, fungal and spore growth, fleshy walls and sinew, nests and dens, bones and carcasses, mutated animals and plants, territorial markings, a food chain in plain sight |
| **VOID** | American: cult classic horror noir | Dark slate, icy blues and plum, violet | Noir lighting (hard light through slats, long shadows, icy mist and fog, near black rooms, cold) with the haunted house and occult horror of classic films: poltergeists, ghosts, demons, cursed artifacts, mirrors, cults, altars, candles, seances and rituals |

* **TECH** is the ship as designed: ordered, practical and unified. Every element looks like it exists for a reason, with no ornament. Rooms share one consistent kit, so signage, panels, lighting and layouts repeat and the whole faction reads as one system working together. It is electronic and artificial, all screens, circuits, drones and machines, with nothing organic in it. Keep that order visible so damage and breakdown stand out against it.
* **Near future authoritarian Japan** is TECH's cultural lead: white and red/orange liveries, dense labeled signage with kanji or bilingual text, tidy cable and conduit runs, minimalist modular surfaces, mascot style warning stickers. It is mostly the high tech, corporate or lab side of Japan, pushed into a state where politeness is how order is enforced. The ceremonial and historical side appears too, as temples and shrines rebuilt in TECH's materials and kept by the AI (see Three Worlds Aboard). Pick one specific reference (for example Japanese industrial design) and avoid a generic "Asia" blend. See Faction Concepts.
* **BIO** is a living ecosystem that has swallowed the ship. Plants and animals are the architecture: vegetation splits the walls, flesh and sinew bind the structure, and mutated creatures and plants have grown into it. Everything shows that something feeds and something is fed on, such as nests, kill sites, scavenged remains and scent trails. The player is prey as often as predator (hunt or be hunted). Keep it grounded in the ship, with metal visible under the growth.
* **Medieval Europe** (ruined stone, broken arches, rotted timber, forged iron, heraldry and the hunt) is BIO's cultural lead for its structures, weapons, survivors and hierarchy. The growth takes medieval shapes rather than the ship turning into a castle, so it never reads as generic fantasy. See Faction Concepts.
* **VOID** is the haunted, occult side of the ship, lit like noir. Icy mist hangs low in the corridors and fog fills the distance, breath shows in the cold, and light is hard and directional. Its hauntings are physical and unsettling: objects that move on their own, reflections that do not match, cold spots, whispers, cult altars and ritual circles, and figures at the edge of sight. Mirrors and altars are the signature props, and artifacts (see Relics, Curses and Rituals) are the horror made tangible. Lean on the stillness before something happens, and keep gore secondary to dread.
* **American** is VOID's cultural lead: film noir (venetian blind light, trench coat silhouettes, revolvers, with noir's smoke turned to icy mist) and the haunted house and occult horror of classic American cult films. Every classic horror archetype has a place in it (see VOID, Entity Files).
* **Shrines are TECH's, rituals are VOID's.** Shrines, temples and their gates belong to TECH's Asian lead: ordered, maintained and ceremonial. VOID keeps the occult: cults, altars, ritual circles, seances and cursed objects, all from the American tradition. A VOID place of worship is a chapel, a cult's back room or a chalk circle on a floor, never a shrine.
* **Respect over costume.** Use specific, real references (a type of ruin, a kind of shrine, a design movement) and avoid stereotype props.

#### Places Are Strict, Portable Things Are Loose

**Proposed.** The fracture tore the ship into three realities, and the further an object is from the place it sits in, the less it obeys them.

* **Strict: places and large objects.** Architecture, wall kits, large props, machines, furniture and enemies belong to one faction. They are the reality, and a room reads as TECH, BIO or VOID from these alone.
* **Loose: portable things.** Items, gear, consumables and weapons can come from any reality. They were carried, dropped and scattered across the ship, so a loot pile or a weapon wheel can hold all three styles. A faction's look still shows in each object, but the item is not locked to the faction that holds the room.
* **Why:** it keeps the three realities readable at a glance, because the space says who holds it, and the loot stays varied and surprising. A foreign object in a room is a reminder of the fracture and not a mistake.

### Faction Concepts

**Proposed. Idea bank, nothing here is decided.** Concept ideas to revisit when each reality's art and enemies are designed for real. Each one has a short pitch, a narrow lead, what fills its rooms, how its enemies and survivors look, its signs and symbols, a few rooms worth drawing, and what it is not. Use them as an idea bank: take what serves a room and leave the rest.

| | TECH | BIO | VOID |
|---|------|-----|------|
| **Pitch** | A spotless, polite police state | A medieval wilderness where the food chain is the feudal order | A haunted American night with the case files still open |
| **Lead** | Near future Japanese corporate state: transit, offices, labs, public order | High and late medieval rural Europe: forest, village, abbey, keep, the royal hunt | 1940s noir for the frame, classic American cult horror for what is inside it |
| **Feeling** | Watched, managed, thanked for complying | Hunted, small, part of something older | Alone, followed, never quite sure what is real |
| **Order shown as** | Rules, queues, ranks, compliance scores | Heraldry, trophies, marked territory | Case files, rules nobody wrote down, bargains |
| **Its people** | Uniform citizens and their machines | Hunters, herders, hermits, the feral | Investigators, cultists, the haunted, the lost |

#### Shape Language

**Proposed. Idea bank, nothing here is decided.** Each reality owns a family of shapes, so a room, a prop or an enemy reads from its silhouette alone, without color. The shapes split by the 60:30:10 rule the GDD uses elsewhere (room traits, resources): a primary shape that dominates, a secondary that supports it and a rare accent.

| Reality | Primary (60) | Secondary (30) | Accent (10) |
|---------|--------------|----------------|-------------|
| **TECH** | Circles, capsules, cylinders, rounded corners | The square grid: modular panels, floor markings, numbered rows | Triangles: hazard signs, warning chevrons, Authority armor |
| **BIO** | Curved triangles: thorns, fangs, claws, horns, pointed arches | Spirals and organic curves: vines, shells, coiled roots | Rough blocks: hewn stone, crude timber |
| **VOID** | Rectangles: doors, windows, mirrors, frames, screens, coffins, file folders | Thin lines: blind slats, light shafts, cracks | Circles: the eye, ritual circles, candle flames, the moon |

* **TECH is soft on the outside, square underneath.** Rounded shapes read as friendly and safe, which suits bowing service bots and Japanese industrial design. The grid beneath them is the rigid order. Shapes sharpen as the threat rises: Service bots are round and soft, Authority units add angles, Cutting Edge machines are the most angular TECH gets.
* **BIO's triangles are grown, not cut.** Pure geometric triangles would fight the organic look, so BIO's are drawn with curves: tapering, hooked and uneven. They carry the danger of teeth and thorns and echo medieval Europe through pointed gothic arches, spires and antlers. The spiral is already BIO's proposed symbol.
* **VOID is rectangles that fail to stay square.** Noir is built from rectangles: door frames, blinds, picture frames, screens, and the doorways of the intrusions. The wrongness comes from rectangles that are slightly off: a door too tall, a frame tilted a few degrees like a noir camera angle, a hallway longer than the room it is in. VOID's impossible angles are its squares going wrong.
* **Silhouette test.** An enemy's reality should read from its silhouette alone, the way a room's reality reads in the greyscale test (see Palette, Readability Rules).
* **Overlap zones mix the families**: round TECH machinery split by thorns, rectangles of VOID doorways overgrown with spirals, a tilted frame around a round screen.
* **A cheap prototype test**: the placeholder enemies are all capsules, which already read as TECH. A cone for BIO and a tall box for VOID would test whether the shapes alone tell the realities apart.

**Loopholes**

Every reality needs forms its shapes do not cover: BIO needs domes and round windows, TECH needs flat floors and boxes, VOID needs lamps and clocks. A loophole builds a foreign form out of the reality's own shapes, so the form is there but the silhouette still reads right. The rule of thumb: a loophole is allowed when the reality's own shape shows at the scale the player sees it (the parts, the outline or the edge), even if the whole is another shape.

| Reality | Needs | Loophole |
|---------|-------|----------|
| **BIO** | Domes and spheres | A geodesic dome: a sphere made only of triangles. Fits a hydroponics dome or a greenhouse the ship already had |
| | Round windows | A rose window: a circle filled with pointed tracery, petals and thorns radiating from the middle. The circle is the frame, every part inside it is sharp |
| | Round arches and barrel vaults | Pointed arches and rib vaults. Two curved triangles meet at a point, and the ribs cut the ceiling into triangles |
| | Square doors and windows | Lancets and gables: a rectangle crowned by a point, or a pair of tall pointed windows under one arch |
| | Columns and cylinders | Bundled shafts that taper, or a trunk split into roots and buttresses. Seen from below it narrows to a point |
| | Flat walls and grids | Trusses, lattices and diamond glazing: a grid turned 45 degrees and split into triangles. Thatch and gables give a flat wall a sharp top |
| | Rings and circles in props | A ring of thorns, a crown of antlers, a sunburst of spikes, a radial shell. The outline is a circle, the edge is all points |
| **TECH** | Flat floors, walls and boxes | Rounded corners (fillets) on every edge, so a box becomes a capsule or a rounded rectangle. A square screen sits in a round-cornered bezel |
| | Cylinders built from a modular grid | Faceted cylinders: a ring of identical flat panels reads as round from a distance and as the grid up close. TECH's two shapes in one |
| | Grids of holes and lights | A grid of circles: perforated panels, dot matrix screens, rows of round lights. The layout is square, every part is round |
| | Sharp turns in corridors | A quarter circle instead of a corner, so a corridor bends instead of turning |
| | Triangles outside the accent | Rounded triangles (soft corners, like a Reuleaux triangle), kept for warning signs and Authority. A sharp triangle stays the threat |
| **VOID** | Circles outside the accent | A circle inside a rectangle: a round mirror in a square frame, a porthole in a square plate, a clock face behind glass in a box case. The frame wins the silhouette |
| | Domes and curved ceilings | A coffered ceiling: a dome or vault made of recessed rectangles. Stepped ceilings and tray ceilings go up in boxes |
| | Round arches | A round-topped door or window kept tall and narrow, so it reads as a rectangle with a soft top (a tombstone outline) |
| | Lamps, shades and chandeliers | Drum and tiered shades: round from below, rectangles in profile, which is how the player mostly sees them |
| | Spiral staircases and curves | Steps: a spiral made of stacked rectangles, a curve made of boxes. Up close it is all edges |
| | Triangles and slopes | A rectangle tilted off true: a slanted roof is two tilted planes, a leaning frame is a rhombus. The wrongness is part of VOID's look |

* **Loopholes are for structure, not every prop.** Use them where a form is needed (a dome over a hall, a window, a lamp), not to sneak another reality's shapes in for variety. Too many and the silhouette stops reading.
* **Overlap zones use them on purpose.** A loophole already sits between two families, so it is a natural seam where two realities meet (see Overlap Zones): a geodesic dome with TECH's round panels, a coffered VOID ceiling with BIO's lattice breaking through.

#### More Faction Splits

**Proposed. Idea bank, nothing here is decided**, but for the layout and scale row, decided with Three Worlds Aboard. More ways to set the realities apart, beside shapes, palette and cultural leads. Some split 60:30:10 like the palette and shapes, others are a plain contrast between the three.

**Splits by 60:30:10**

| Split | TECH | BIO | VOID |
|-------|------|-----|------|
| **Materials** | 60 smooth painted panels and plastic, 30 glass and screens, 10 exposed wiring | 60 stone, 30 wood and hide, 10 living tissue | 60 painted steel and wallpaper, 30 velvet and fabric, 10 glass and mirrors |
| **Light and shadow** | 60 lit, 30 soft shade, 10 dark corners. Even overhead light, almost no shadows | 60 dappled light, 30 deep shade, 10 sunbeams. Light from above, broken by leaves | 60 shadow, 30 dim, 10 hard pools of light. Low, directional light through slats |
| **Ambient sound** | 60 hum and fans, 30 chimes and announcements, 10 alarms | 60 wind, leaves and insects, 30 creature calls, 10 a predator's roar | 60 near silence, 30 creaks and whispers, 10 a sudden sound |
| **Music** | Synths, clean electronics, polite jingles | Medieval instruments: hurdy gurdy, lute, horns, drums | Noir jazz (muted trumpet, upright bass, piano), with a theremin or music box for the horror |
| **Particles and effects** | Sparks, steam, scan lines | Pollen, spores, insects, falling leaves | Icy mist, dust motes, ash, breath vapor, snow drifting indoors |

**Contrasts**

| Contrast | TECH | BIO | VOID |
|----------|------|-----|------|
| **The fear it plays on** | Paranoia: being watched | Predation: being hunted | Dread: not knowing |
| **How things move** | Precise and snappy, robotic and synchronized | Fluid, breathing, idle swaying | Still, then sudden. Slightly wrong timing, stutters |
| **Layout and scale** | The most vertical: a city built upward, terraces and long stairs, grid aligned and symmetrical | Height from land and depth: hills, crags and ruins above, caves and dungeons below, rather than raised floors | Tall and narrow, near symmetrical but off, hallways too long, alleys between towers |
| **How full rooms are** | Sparse and ordered, everything in its place | Dense and overgrown | Sparse but staged: one object in a pool of light |
| **Time of day** | None: permanent fluorescent noon | Dawn and dusk, light that shifts | Always night, rain on windows that should not exist |
| **Lettering** | Clean sans serif with Japanese text, pictograms | Carved and hand lettered, blackletter on bestiary pages | Typewriter text, stamps, noir title cards |
| **Lore format** | Official notices, memos, surveillance logs | Bestiary pages | Case files (see VOID, Entity Files) |
| **Wear and age** | Kept maintained, so damage tells a story | Reclaimed and overgrown | Antique, kept and haunted |
| **How enemies die** | Shut down, spark, collapse into parts | Bleed and fall, become food for others | Dissolve into icy mist, or are simply gone when you look back |

* **Music differs from Audio Direction.** Audio Direction gives VOID atonal, sparse, dissonant music. Noir jazz is an alternative to weigh against it, or a layer on top: jazz in the intrusions, dissonance in the breach.
* **Where to start.** Light and shadow first: it carries readability and VOID's darkness (see Palette), and it can be tested with lighting alone, before new art. Then materials, which give the color ranges surfaces to sit on, then sound and music, which make a shift audible before it is visible (see Audio Direction). How things move and the fear each reality plays on shape enemy design directly, so they are worth settling when enemies are designed.

#### TECH: Polite Authority

The central AI did not make the ship cruel. It made it efficient, courteous and impossible to argue with. Everything is clean, on time and labeled, and every rule is delivered with a bow. The horror is that nothing is out of place.

* **The lead.** A near future Japan that kept the train stations, convenience stores, offices and labs and quietly put them in uniform. Think of the transit system, the corporate campus and the public order apparatus, not neon. Its temples and shrines are part of that order: rebuilt, spotless and run on schedule.
* **Politeness as control.** Announcements are cheerful and apologetic (*"We sincerely apologize. This corridor is closed for your safety."*). Service bots bow before they restrain. Warnings come with mascots. The tone never rises, even when the guns come out.
* **The day is scheduled.** Morning assembly, synchronized calisthenics on the speakers, shift chimes, lights out. Each room keeps the schedule even when no one is left to follow it, and the player can learn and use it: a patrol changes shift on the chime, a door unlocks at the start of a cycle.
* **Everyone is scored.** Compliance ratings on screens, ranked rosters by the door, a citizen's number on every locker. Dropped ID cards and score readouts are environmental storytelling: who was demoted, who was "reassigned", whose number simply stops.
* **Rooms to draw.**
  * *Transit concourse*: floor arrows, queue lines, platform doors, a departure board where every line reads *Suspended*.
  * *Koban*: a small police box at a junction, a lamp over the door, a wanted board of the player's clones.
  * *Capsule barracks*: a capsule hotel stacked as housing, every capsule numbered and identical.
  * *Konbini checkpoint*: a convenience store turned into a ration point. Shelves of identical packs, a scanner gate, a mascot at the counter.
  * *Assembly hall*: rows of floor markers in perfect lines, a stage with the central AI's crest, speakers still counting out the calisthenics.
  * *Clean room lab*: white on white, air showers, sample racks, a viewing window into something being "improved".
  * *Shrine terrace*: a stair of vermilion gates up to a white hall, raked stone, a robed service bot sweeping, an offering terminal printing fortunes with a compliance number.
* **Enemies.** Service bots are rounded, white and friendly, with face screens that show polite expressions and bow animations (the Maintenance Bot and Cleaner Bot are the start of this). Authority units are riot police: tall interlocking shields, visors, numbered armor, drones that fly in formation. Cutting Edge machines are sleek and restrained, closer to industrial robots and prototypes than to giant mecha.
* **Survivors.** Matching uniforms in grades of color by rank, lanyards and ID cards, masks for clean air. They speak in procedure and are afraid to be seen talking to the player.
* **Signs and symbols.** The central AI's crest is a family crest (mon) redrawn as a corporate logo, the one emblem repeated everywhere. Bilingual signage, pictograms, numbers on everything, hazard striping, color coded departments (orange for service, red for authority, white for research).
* **Not this.** Rainy neon cyberpunk, grime, samurai, and tradition left to age: no weathered wood, moss or living blossom. TECH's temples and shrines are rebuilt and kept, and its gardens are raked stone, light and synthetic blossom (see TECH: Architecture). TECH is oppressive because it is bright, clean and working.

#### TECH: Architecture

**Proposed. Idea bank, nothing here is decided.** TECH's rooms are built from cylinders, circles and rounded walls, so they feel futuristic but ordered. This is the Shape Language primary (circles, capsules, cylinders) scaled up to walls and rooms. The square grid stays underneath, as the rhythm the curves are set to.

| Reference | What to take from it |
|-----------|----------------------|
| [Moon gate](References/TECH/MoonGate.jpg) | A perfect round opening cut into a plain white wall, framing the room beyond. Doorways and windows as circles, with a thick, clean rim |
| [Cylinder atrium](References/TECH/CylinderAtrium.jpg) | Huge cylinders standing in a tall hall, a platform on top of one, a ring hanging overhead, a curved balcony around the edge. Vertical rooms built from round volumes |
| [Curved timber interior](References/TECH/CurvedTimberInterior.jpg) | Walls, counters and a mezzanine that all follow one curve, so the room flows instead of meeting in corners. Warm materials kept smooth and seamless |
| [Ring light](References/TECH/RingLight.jpg) | A circle filled with a grid of fine lines, glowing warm orange and red. Circle over grid in one object, in TECH's palette |
| [Curved courtyard](References/TECH/CurvedCourtyard.jpg) | A long curved wall with identical openings repeated at an even spacing, under a glazed roof. The curve is the shape, the repetition is the order |
| [Smooth union modules](References/TECH/SmoothUnionModules.jpg) | Square grid tiles with rounded edges that melt into each other where they meet, so a ring of modules reads as one moulded piece. A soft waist still marks each seam. Matte, soft edged and toy-like: soft industrial design (Braun, Teenage Engineering). Take the form and finish, not the black |

* **Round shells, gridded within.** Rooms and large volumes are round (cylindrical halls, capsule corridors, curved walls), while what sits on them keeps to the grid: panel seams, identical openings at even spacing, numbered rows. The Curved courtyard and the Ring light show both at once.
* **Circles frame the way through.** Round doorways, portholes and ring shaped openings frame the next room, the way the Moon gate does. They give a clean sight line the player can read from a distance, and they suit TECH's surveillance theme: every opening looks like a lens.
* **Cylinders give height.** TECH's layouts are wide and low (see More Faction Splits), so its few tall rooms count. A cylindrical atrium with balconies ringing it, a platform on a cylinder and a ring hung overhead makes a landmark and a vertical fight.
* **No corners to hide in.** Rounded walls leave few hard corners, which fits a reality where the player is always watched, and makes cover something placed in a room (barriers, counters, capsules) rather than found in its corners.
* **Modules merge, they do not meet.** TECH is built from grid modules (wall panels, counters, floor plates, barriers), and where two modules touch they join with a concave fillet instead of a seam or a hard corner, the way the Smooth union modules do. A run of modules becomes one moulded shape, while a slight waist at each joint still shows the grid it was built on: soft on the outside, square underneath (see Shape Language). It reads as engineered rather than assembled, and sets TECH apart from BIO's grown forms and VOID's hard-edged frames. For a modular kit, each piece needs end variants (open, joined, corner) so neighbours blend; whether that is done with mesh variants or a shader is open.
* **Smooth, seamless surfaces.** Curves are finished in one material without visible joints: painted panel, poured concrete, pale wood. Wear and damage show more on them, which suits TECH's maintained look, where damage tells a story.
* **Light follows the curve.** Light strips run along curved walls, rings of light sit in ceilings and around doorways, and round lights hang as fixtures. Warm white and orange, with lit red kept for alarms (see Palette, TECH: Warm).
* **Vermilion gates.** TECH's red is lacquer vermilion paint on structure: door frames, pillars, beams and gates. Its gates take the form of a shrine gate (two posts and a beam across the top) and set it as a checkpoint, a transit barrier or an Authority doorway. Red is the Authority department's color (see TECH: Polite Authority), so a red gate says the AI's order starts here. The same gates line the paths of TECH's shrines and temples, where they still mark the AI's order: a shrine path is a checkpoint route too.
* **Take the shape, not the setting.** The Moon gate comes from a garden and the Curved timber interior from a home, but TECH borrows only their geometry. Its gardens, temples and shrines are rebuilt in TECH's materials, never in aged wood and moss (see TECH: Polite Authority, Not this), and the materials come from TECH's own split: mostly painted panels and plastic, then glass and screens.

#### BIO: The Green Kingdom

The ship has grown into something older than itself. Corridors became forest paths, holds became clearings, and the creatures that rose to the top hold court like lords. The food chain is the feudal order: everything owes something to what is above it.

* **The lead.** High and late medieval Europe away from the cities: hunting forests, open fields, villages, abbeys, keeps and the long roads between them. Grounded and lived in, never a fairytale.
* **The growth takes medieval shapes.** The ship is not turned into a castle. Its growth echoes one: ribcages rise into gothic vaults, roots braid into rood screens, membranes stretch like stained glass with light through them, hedges grow into mazes, nests are woven like wattle walls. Metal still shows under all of it.
* **The food chain as feudal order.**
  * *Prey* are the peasantry: herds, grazers and scavengers that work the land and feed everything above them.
  * *Predators* are the knights and huntsmen: armed, territorial, sworn to a domain.
  * *Apex predators* are the lords: they wear their dominance like heraldry (antler crowns, trophy mantles) and their territory is their fief.
  * Territory is marked like a manor: skull boundary stones, scratched bark, banners of hide, the remains of the last challenger at the gate.
* **The hunt.** BIO's Hunt signature (see Reality Signatures) borrows the medieval royal hunt: horns in the distance, hound like packs, game larders, trophies hung above doors. Hunter survivors keep the old etiquette: how an animal is killed and broken down is a craft, and it decides what you take home.
* **Rooms to draw.**
  * *The Greenwood*: a hold grown into a forest, light falling through vents like a canopy, a path worn by herds.
  * *Bone chapel*: an arched hall whose vaulting is a creature's ribcage, an apex's lair or a place survivors pray in.
  * *Village of the herd*: wattle and hide shelters in a cargo bay, smoke holes, livestock pens built from crates.
  * *Larder and tannery*: carcasses hung in rows, hides stretched on frames, the smell almost visible.
  * *The Abbey garden*: a hydroponics bay tended by survivor herbalists, walled beds of medicinal and poisonous plants side by side.
  * *The keep*: the bridge or an engine room claimed by an apex, overgrown into a hall with a seat at the end.
* **Survivors.** Furs, wool, leather and crude iron. Hunters, herders, charcoal burners, hermits, a herbalist who knows which plant heals and which one kills (a natural vendor for BIO consumables). Deeper in, they wear more of the forest than of themselves.
* **Lore voice: the bestiary.** BIO's creature entries are written as a medieval bestiary: illuminated page, a hand drawn study of the creature, the scribe's notes on its habits and its "virtues" (what it yields), and marginalia added by later hunters. Some entries are wrong in the charming way old bestiaries are, and the player finds out in the field.
* **Signs and symbols.** Heraldic charges painted on bark and bone (each apex has its own), antlers, the spiral and leaf symbol, carved tally marks, horn calls as sound symbols.
* **Not this.** Dragons, elves, wizards, clean plate armor and shining castles. No magic: everything BIO does has a biological answer.

#### BIO: Architecture

**Proposed. Idea bank, nothing here is decided.** BIO is the ship's interior after nature won, a post apocalyptic future in which the ruins are no longer the story and the life in them is. The halls have medieval forms (naves, cloisters, arcades, keeps), the ship's frame shows through them, and an ecosystem fills every space with an intense variety of life. The references are for structure and ideas: how the halls are built, how nature takes them over and how life fills them. Their colors and their round or square elements are not BIO's: color comes from the palette (see Palette, BIO: Earthy), and where a reference is round or square, BIO swaps in triangles, pyramids and sharp shapes (see Shape Language, Loopholes).

| Reference | What to take from it | Swap to make it BIO |
|-----------|----------------------|---------------------|
| [Flooded nave](References/BIO/FloodedNave.jpg) | A nave of pointed arches and rib vaults, trees grown through the roof, a rose window, a flooded floor that mirrors it all, one robed figure. The heart of BIO | Already BIO: pointed arches, a rose window of pointed tracery |
| [Ruined chapel](References/BIO/RuinedChapel.jpg) | A gothic facade, steps and statues, and a tree that has grown through the stone and holds it up. The tree as part of the building | The open round arch overhead becomes pointed |
| [Cloister camp](References/BIO/CloisterCamp.jpg) and [concept](References/BIO/CloisterCampConcept.jpg) | A survivor camp in a cloister: a bed of hides, baskets of food, a fire, an armored hunter in the doorway, light through a pointed window. People living in the ruins | Already BIO: pointed arches and vaults |
| [Flooded arcade](References/BIO/FloodedArcade.jpg) | An arcade in a pool, vines and red creepers, dappled light, broken stones as stepping stones. Water and stone together | Round arches become pointed, square piers become clustered, tapering ones |
| [Overgrown dome](References/BIO/OvergrownDome.jpg) and [Geodesic ruins](References/BIO/GeodesicRuins.jpg) | A dome of triangles over a garden, pillars wrapped in growth, a city outside the glass. The geodesic dome loophole | Already BIO: a sphere of triangles. The view outside becomes space or the hull |
| [Diamond glasshouse](References/BIO/DiamondGlasshouse.jpg) | Diagonal glazing and beams sloping into a point, a jungle hanging from them. A glasshouse built from triangles | Already BIO: diamond glazing split into triangles |
| [Collapsed hall](References/BIO/CollapsedHall.jpg) | A roof caved into a tangle of beams, light through the gaps, a puddle with a crow in it. Collapse as a shape: everything falls into diagonals | Its square windows and frames become gables and lancets |
| [Greenhouse tree](References/BIO/GreenhouseTree.jpg) | A giant tree holding up a curved ship hall, beds of strange plants, glowing growth on the ground. The ship and the forest as one structure | Round windows become pointed or diamond glazed, the curved hall becomes vaulted. The blue glow becomes lichen green, since blue is VOID's |
| [Ribbed ridge](References/BIO/RibbedRidge.jpg) | A long ribbed shell that rises into a stepped ramp in the middle and arches over a sheltered space underneath, open to the street through gaps between the ribs. One structure that is a path on top and a room below | The smooth rounded shell becomes a sharp ridge: ribs that meet in a pointed arch, like a carcass, a fallen trunk or a broken vault. The clean timber becomes bone, bark and root, and the open street around it becomes dense undergrowth |

* **The ship in medieval form.** BIO's halls take the shapes of the places in its lead: a cargo hold as a nave, a corridor as a cloister walk, a hydroponics bay as a walled garden, the bridge as a keep. Whether the forms were built or grew, the ship's frame still shows under them: a steel rib in a stone vault, a hull plate in a ruined wall (see BIO: The Green Kingdom).
* **Nature won, and it is not finished.** This is the world long after the fall, not just after it. Trees hold up what they broke, roofs are canopies, floors are ponds and meadows. The ruins are settled ground for an ecosystem that is still growing and competing.
* **Intense biodiversity.** No two corners hold the same life: trees, ferns, creepers, flowers, fungi, moss, water plants, birds, insects and the creatures of the food chain, all in the same hall. Variety in species and shape carries the richness, so a room reads as lush through how many kinds of life it holds, with flowers and berries as small points of color.
* **Sharp by default.** Pointed arches, rib vaults, gables, lancets, spires, thorns, broken beams falling into diagonals. Domes are geodesic, round windows are rose windows of pointed tracery, and columns taper or split into roots (see Shape Language, Loopholes).
* **Tall rooms with life in layers.** BIO is vertical (see More Faction Splits): a canopy under the roof, a middle layer of vines and nests, an undergrowth on the floor and water below it. Each layer can hide something, and the player is watched from above as often as from the side.
* **The ridge: over or under.** A long ridge runs through the room, built like the Ribbed ridge: a spine of pointed ribs (a giant carcass, a fallen trunk, a collapsed vault) with a broken, stepped ramp up its middle, sunk in thick undergrowth that gives concealment on every side. It offers two ways through, each with its own price.
  * *Over the top*: the ramp leads onto the spine, which overlooks the whole room. The player sees every patch of undergrowth and every path, but stands against the sky where every creature in the room can spot them. It is BIO's rare high ground, and it costs the cover BIO's ground is full of.
  * *Underneath*: the ribs shelter a low, dark hall: a den, a nest or a hunter's cache, with loot and somewhere to hide. The gaps between the ribs let the player watch the room from the shadows, and let whatever lives there watch them too. It is quiet but tight, and the player may not be the first one to have come in to hide.
  * The two routes see each other through the ribs and the ramp, so a fight can move between them: drop down to break a chase, climb up to find what is hunting you.
* **Water and reflection.** Flooded floors, pools and puddles reflect the vaults and the light and slow the player down. They are drinking places, so they draw prey and predators alike.
* **Light from above, broken.** Sunbeams through a broken roof, a rose window or a glass dome, broken up by leaves into dappled light, with deep shade beside the beams (see Palette, BIO: Earthy). Light is where life gathers, so a sunlit patch is the richest and most dangerous ground in the room.
* **People live in the ruins.** Survivor camps sit in cloisters and chapels: hides for beds, baskets of food, a fire, a statue overgrown in the corner. They read as settled, not lost.

#### VOID: The Night Shift

VOID is the American night that seeped through the breach and brought its monsters with it: every story told around a campfire, at a sleepover or in a late night double feature. Through VOID's doors the ship becomes a motel corridor, a cabin by a lake, a farmhouse at the edge of a cornfield. VOID is told like a noir case: someone has to work it, and every file is missing pages.

* **The lead.** Two layers kept apart on purpose. The **frame** is 1940s noir: rain on glass, venetian blind light, desk lamps, typewriters, trench coats, revolvers, a case board with string. **What is inside** is classic American cult horror from across the decades: the slasher, the haunted house, the cursed object, the witch in the woods, the dead that walk. Noir is how VOID looks and talks. Horror is what lives in it.
* **Intrusions.** VOID's signature spaces are American places that should not be on a starship. A door in a steel corridor opens onto a motel hallway with patterned carpet. A cargo bay is a summer camp at night. A crew cabin has become a suburban living room with a television hissing static. They sit inside the ship's geometry and do not fit it: the ceiling is too low, the window shows a dark field, the hallway is longer than the room it is in. Intrusions are where VOID's entities keep their domains (see VOID, Entity Files).
* **Genre literacy is a weapon.** Each entity is its genre made real, so it follows its genre's rules, and those rules are its weaknesses. Salt, silver, an invitation, a name, a mirror, not splitting up, not reading the book out loud. A player who knows horror films has a head start, and the ship rewards them for it. The rules are close to the films, not copies of them, so the files still have to be read.
* **Rooms to draw.**
  * *The motel*: a neon vacancy sign in a corridor, numbered doors, an ice machine running, one door always ajar.
  * *The cabin*: bunk beds, a lake visible through windows that shouldn't have a view, a radio playing an old song.
  * *The living room*: a couch, a lamp, a television of static, furniture stacked where it should not be.
  * *The diner*: a counter, booths, a jukebox and one patron in a booth at the back who wants to make a deal.
  * *The farmhouse*: dry stalks through the deck plating, a porch light, stick figures tied to the railings.
  * *The detective's office*: the investigator's room, a case board covered in VOID's files, the one VOID room that feels safe and is the player's best clue.
  * *The funeral parlor*: viewing room, rows of chairs, flowers, a casket that is not closed.
  * *The alley*: a New York back alley between brick walls too tall to see over, fire escapes, one lit sign, icy mist over wet cobbles, and a "sky" that is only more dark.
* **Enemies.** Silhouettes first: noir figures in hats and long coats, the wrong posture, faces lost in shadow. The Affected look like people who stayed too long: cultists in robes over 1940s clothes, the possessed with their heads at an angle, the risen dead in what they were buried in. Manifested and Entities each have one signature look tied to their file.
* **Survivors.** Investigators, priests, mediums, cultists, the haunted and the lost. They speak in clipped noir voice, keep their own notes and trade in rumors.
* **Lore voice: the case file.** VOID is documented in containment style case files (see VOID, Entity Files): typed, stamped, redacted, with handwritten notes in the margins. The clinical voice of the file against the horror of what it describes is the tone.
* **Signs and symbols.** The eye and the crack, chalk circles, salt lines, an evidence tag, a case number stamped in red, candles, crucifixes, playing cards, a motel key with a room number.
* **Not this.** Gore for its own sake, jump scare spam, and real films' characters, masks or names. Archetypes are free to use, specific monsters are not.

#### VOID: Architecture

**Proposed. Idea bank, nothing here is decided.** VOID's rooms are built from squares and rectangles that make a boxy, liminal space: familiar, empty and quietly wrong. This is the Shape Language primary (rectangles) scaled up to rooms, and the off-putting part is in the proportions, not in decoration. Where film noir has smoke in the streets, VOID has an icy mist.

| Reference | What to take from it |
|-----------|----------------------|
| [Alley](References/VOID/Alley.jpg) | A narrow alley between tall, flat walls, wet cobbles, a few lit signs and a figure at the far end. The shape of an outside space. Its warm neon and brand signs stay out: VOID's signs are few and cold |
| [Grand staircase](References/VOID/GrandStaircase.jpg) | A symmetrical hall, a stair climbing into dark arches, one chandelier. Grandeur that is empty and too still |
| [Library](References/VOID/Library.jpg) | Tall, identical stacks in rows, a single lamp over a table in the middle. Repetition, and one object in a pool of light |
| [Deco apartment](References/VOID/DecoApartment.jpg) | A lived in room under a dark mezzanine, rectangular panels and shelves framed into the walls. The intrusion as a home |
| [Penthouse](References/VOID/Penthouse.jpg) | Hard light through tall windows, nested rectangular door frames, a doorway into a second room. Light that cuts the room into shapes |
| [Detective's office](References/VOID/DetectiveOffice.jpg) | Venetian blind light on a bare wall, a desk lamp, filing shelves, a frosted glass door. The noir frame at its simplest |
| [Hospital corridor](References/VOID/HospitalCorridor.jpg) | A long corridor of identical doors and handrails, a ceiling grid, cold light, an exit sign, and something left in the hall. The liminal corridor |
| [Dark parlour](References/VOID/DarkParlour.jpg) | Near black paneled walls in rectangles inside rectangles, a gilt mirror, a chandelier. Dark surfaces that still read, picked out by a few warm points |
| [Locker hallway](References/VOID/LockerHallway.jpg) | Rows of identical lockers, a line of ceiling lights shrinking into the distance, a floor polished to a mirror. Repetition with no end in sight |

* **Rectangles all the way down.** Rooms are boxes, walls are panels, panels hold smaller panels, and doors, windows, mirrors, lockers, shelves and ceiling tiles repeat the shape. Nested frames (a doorway inside a doorway, a panel inside a panel) pull the eye deeper into a room than it should go.
* **Liminal, not ruined.** VOID's spaces are the in-between places people pass through: corridors, lobbies, stairwells, waiting rooms, school and hospital halls. They are tidy and recognizable, but empty, and they go on a little too long. The unease comes from a familiar place with no one in it, not from damage.
* **Proportions that are slightly off.** Ceilings a little too high or too low, a corridor longer than the room it is in, one more door than there should be, a frame a few degrees off true (see Shape Language). Each one is small enough to doubt.
* **Repetition with one break.** Rows of identical doors, lockers, shelves or ceiling lights set up a rhythm, and the eye catches the one that breaks it: a door ajar, a light out, a wheelchair left in the hall. That break is where to put a tell or a threat.
* **Enclosed spaces and outside spaces.** VOID has both. Enclosed spaces are rooms and corridors. Outside spaces are VOID's intrusions turned outward: a street, a back alley or a courtyard, simulated by the ship or made by the shift. They stay narrow and are walled in by tall buildings, like a New York alley: brick and stone walls, fire escapes, lit windows high up, doorways set into the walls. The "sky" is darkness or a ceiling too high to see, so the outside feels as closed in as any corridor. Being outside should feel more exposed, never more free.
* **Icy mist instead of smoke.** Noir's street smoke becomes a cold, low mist: it lies along floors and cobbles, pools in alleys and stairwells, and thins with height. It picks up the light that hits it, so a pool of light or a lit sign glows inside it. It belongs with VOID's frost, breath vapor and snow drifting indoors (see More Faction Splits). It also carries VOID's stealth and visibility rule: mist hides the far end of a corridor and what is in it.
* **Light in hard pools and long rows.** Light is hard and comes from a few sources: a lamp over a table, slats of blind light, a single sign, a row of ceiling lights with dark between them. Floors are polished or wet, so each light comes back as a reflection. Most of the room stays in shadow (see Palette, VOID: Dark).
* **Dark, but readable.** Surfaces are dark (paneling, wallpaper, brick, painted steel, dark wood) and kept just above black, so detail still reads in the light. Warm points (a chandelier, a gilt mirror, a desk lamp) are rare and small, like the candle flame, so they never read as TECH's warm fills.
* **Take the space, not the setting.** The Alley's signs are East Asian neon and real brands, and a Library or Grand staircase could pass for BIO's abbeys and keeps. VOID borrows their geometry and lighting only: its signs are 1940s American, its materials painted, papered and polished rather than hewn, and no real brands appear.

### Overlap Zones

* **TECH and BIO**: vines threading through live circuitry, screens showing ecosystem data.
* **TECH and VOID**: interfaces glitching into impossible output, corridors stretching.
* **BIO and VOID**: organisms that should not be possible, growth that loops or inverts.
* **All three**: visual cacophony, rare and overwhelming.

### Palette

**Designed.** Each reality owns a color family: TECH is white with lacquer red, BIO is stone overgrown with green, VOID is dark and frozen. The families stay apart by value and saturation as much as by hue, so a reality still reads in greyscale and for color blind players.

Each color is a range, not a single value: a dark end and a light end, with materials, wear and lighting picking anywhere between them (hard ice and shaved ice are both VOID's icy blue, forest green and plant green both BIO's green). The hex values mark the ends and are starting points to tune in engine. A range never crosses into a neighbor's value band: TECH's white stays bright, BIO's stone middle and VOID's slate dark. Signal Colors below stay single values, since the interface needs a fixed, guaranteed contrast.

| Reality | Family | Value | Saturation | How it carries color |
|---------|--------|-------|------------|----------------------|
| **TECH** | White, with red, yellow and orange | Bright | High | Painted vermilion on frames and gates. Emissive accents: lights, screens, warning strips, alarms |
| **BIO** | Earthy: stone grey, green, brown | Middle | Muted | Matte materials: stone, grass, moss, vines, bark |
| **VOID** | Dark: indigo slate, icy blue and plum, violet | Dark | Low, with rare violet glow | Shadow first, frost and mist second, light as the exception |

#### 60:30:10 Split

How much of a room each color covers, by the same 60:30:10 rule as room traits and resources: 60% dominant, 30% supporting, 10% accent. The reality tables below follow it. Light (fill lighting) and Base (the deepest shadow tone) sit outside the split, since they tint the whole scene rather than cover surfaces.

| Reality | 60 (dominant) | 30 (supporting) | 10 (accent) |
|---------|---------------|-----------------|-------------|
| **TECH** | White | Red | Yellow and orange, shared |
| **BIO** | Grey stone | Green | Brown |
| **VOID** | Dark indigo slate | Icy blue and plum, shared | Violet |

The split builds two ladders on purpose:

* **The 60s climb in value.** White, stone grey and dark slate are bright, middle and dark, so the dominant color alone passes the greyscale test (see Readability Rules).
* **The 30s are red, green and blue.** Each reality's supporting color is one primary color: red for TECH, green for BIO, blue for VOID. The color that names a reality covers enough of the room to read at a glance, while the dominant color keeps the value ladder. Red and green are the pair most color blind players confuse, so the 30s never carry the reality alone: value and shape do (see Faction Concepts, Shape Language).
* **The 10s are the faction's details.** TECH's yellow and orange are hazard stripes and screens, BIO's brown is the occasional timber, VOID's violet is reserved for the void and curses, so it stays rare enough to mean something.

#### TECH: Warm

| Role | Color | Dark end | Light end | Use |
|------|-------|----------|-----------|-----|
| Dominant (60) | White: light gray to clean white | `#C9CBC6` | `#F4F5F2` | Walls, panels, ceilings. White and light gray lead |
| Supporting (30) | Red: deep lacquer to vermilion and signal red | `#8E1F18` | `#E8453A` | Lacquered gates, door frames, pillars and beams, Authority liveries and checkpoints. Matte vermilion on surfaces; the bright end, lit, is for alarms, hostile sensors and lockdowns |
| Accent (10) | Yellow: mustard to pale lemon | `#D9A21E` | `#FFE07A` | Hazard striping, highlights, Lightning |
| Accent (10) | Orange: burnt orange to tangerine | `#B8551A` | `#FF9A4A` | Light strips, screens, signage, interface frames |
| Light | Sodium white: neutral white to amber | `#FFF1D6` | `#FFD08A` | Fill lighting: fluorescent and LED, warm white |
| Base | Gunmetal: dark to worn steel | `#26282C` | `#50545A` | Plating, frames, the shadow side of the white |

#### BIO: Earthy

| Role | Color | Dark end | Light end | Use |
|------|-------|----------|-----------|-----|
| Dominant (60) | Stone grey: wet stone to weathered limestone | `#55524B` | `#A49E90` | Medieval stone: ruined walls, arches, worn floors. Warm and weathered, never clean |
| Supporting (30) | Green: forest green to plant green | `#2F4A22` | `#7FA34A` | Nature taking over: grass, moss, vines, creepers, foliage, nests. Forest green in shade and old growth, plant green in fresh leaves and light |
| Glow | Lichen: dim to bright | `#8FA33C` | `#C8DC6E` | Bioluminescence, spores, Poison. The bright form of the green, used sparingly |
| Accent (10) | Brown: dark oak to bleached timber | `#3F2B19` | `#8E6A45` | The occasional wood: rotted timber, beams, roots, hide |
| Light | Filtered sun: dusk to noon | `#C9B88A` | `#EADCB4` | Soft daylight through canopy and vents |
| Base | Loam: wet mud to dry earth | `#1E1A12` | `#3E3727` | Earth, mud, shadowed growth |

#### VOID: Dark

| Role | Color | Dark end | Light end | Use |
|------|-------|----------|-----------|-----|
| Dominant (60) | Indigo slate: deep to lit slate | `#1E2030` | `#3A3D52` | Walls and floors: dark painted steel, wet concrete, old wallpaper, wood paneling stained near black in the intrusions |
| Supporting (30) | Icy blue: hard ice to shaved ice | `#3E6F9E` | `#E4F0FF` | Frost, ice, icy mist, wards and glyphs, Ice. Surfaces stay at the dark, hard ice end so the room stays dark; the light, snowy end is for rime, breath and glow |
| Supporting (30) | Plum: wine dark to faded plum | `#33192C` | `#6A3A5A` | The haunted interior: velvet curtains, wine colored wallpaper, old carpet, upholstery |
| Accent (10) | Violet: deep to bright violet | `#35204F` | `#6A4396` | The void and curses only: cracks, rifts, ritual cloth, cursed objects |
| Light | Candle flame: ember to bright flame | `#C9782E` | `#F4C27A` | Small point lights only, never a fill. Lantern and candle light in steel corridors |
| Fog | Indigo: dense to thin haze | `#1F1E4A` | `#3E3D85` | Fog, haze and the color the dark takes in the distance |
| Base | Abyss: black to the edge of the light | `#08090F` | `#14162A` | Near black: shadow, what the light doesn't reach. Never a surface color |

VOID is dark because of its lighting, not its materials: little fill light, hard pools of light, slats and fog over surfaces that are dark but still readable. A near black surface swallows the light that hits it and loses its detail, so black is kept for shadow.

VOID's candle flame is the one warm color outside TECH. It stays a tiny, isolated point in darkness, so it never reads as TECH's bright warm fills.

#### Signal Colors

The in world VOID palette disappears on dark UI. Each reality also has a lifted signal color for the interface and the map: reality chips, minimap and world map fills, icons and editor tools. Each reaches at least 3:1 contrast on a dark background, and they keep the bright, middle, dark order.

| Reality | Signal | Hex |
|---------|--------|-----|
| **TECH** | Amber | `#FFB23F` |
| **BIO** | Fern | `#8CAA4E` |
| **VOID** | Violet | `#6E62DA` |

The signal colors do not follow the 30s: a red TECH chip would read as damage and an icy blue VOID chip as shields, so the interface keeps amber, fern and violet.

#### Overlap Zones

Where two realities meet, their families blend.

| Overlap | Blend | Example | Reads as |
|---------|-------|---------|----------|
| **TECH and BIO** | Rust and amber | `#A0632A` | Corroded machinery, sap in the circuitry |
| **BIO and VOID** | Murky teal | `#2F5A5A` | Rot under cold light |
| **TECH and VOID** | Magenta and violet red | `#A0305E` | A corrupted signal |
| **All three** | Clashing, no blend | | Visual cacophony, rare and overwhelming |

**Proposed.** White light for the Quantum Core: the one place all three realities combine, held in balance.

#### Readability Rules

* **Reality color is for the world.** Lighting, emissives, materials, decals and map chips. HUD status keeps its own meanings (health, damage, status effects), and a reality color never means good or bad.
* **Never color alone.** Each reality also has a shape language (see Faction Concepts, Shape Language) and a symbol, so it reads without color. Proposed symbols: a gear or circuit for TECH, a leaf or spiral for BIO, an eye or crack for VOID.
* **Greyscale test.** A screenshot in greyscale should still tell TECH, BIO and VOID rooms apart: bright, middle, dark.
* **Watch the collisions.** TECH's red sits near the player's Bleed and low health colors, but TECH enemies have no health to bleed (their bars are armor and shields), so red in a TECH room never means a wound. Its surfaces are a matte, orange leaning vermilion and white still leads; only alarms light the bright red. BIO's stone grey sits near TECH's gunmetal, so BIO's stone stays warm and weathered. BIO's lichen is near Poison, which is BIO's own affinity, but the health bar keeps a distinct green. VOID's cold glow matches Ice, one of its affinities.

### Camera and Perspective

TBD. The prototype supports both first and third person until playtesting decides.

### In the Prototype

**Built.** Placeholder art only. Each reality has a modular wall kit after this direction: TECH with clean light panels and white blue light strips, BIO with weathered metal overtaken by moss and glowing pods, VOID with near black panels at impossible angles, violet cracks and frost. A room wears the kit of the reality that holds it, so the reality reads from the walls alone. Each reality also lights its rooms its own way, after Light and Shadow in More Faction Splits: TECH an even grid of soft warm white light over most of the floor, BIO scattered golden patches like sunlight through leaves, VOID a few small hard pools of cold light with sharp shadows, about one in four of them faulty: steady, then stuttering and going out for a moment (TECH's rare, BIO's never; in code, not yet seen in play). VOID's floors carry a thin frost along the walls, as BIO's carry moss. Each reality also fills its rooms' air after Particles and Effects in More Faction Splits, split 60:30:10: TECH faint steam with the odd burst of sparks from a fitting, BIO drifting pollen, rising glowing spores and falling leaves, VOID a low icy mist along the floor, still dust and ash, and snow drifting indoors (in code, not yet seen in play). Each reality also arranges the ship's places after its Rooms to Draw (see Faction Concepts): it favours the layouts that fit them (a capsule hotel for TECH, a grove for BIO, a diner or motel corridor for VOID) and has a few of its own (TECH's ration point, BIO's larder and tannery and village of the herd, VOID's funeral parlour), built from placeholder props. The light is only a look and changes no rules. Enemies are capsules.

## Audio Direction

Audio is the first signal of a reality shift. The player should hear a change before they see it.

| Reality | Sound | Acoustics | Music |
|---------|-------|-----------|-------|
| **TECH** | Mechanical hum, electrical buzz, beeps, fans, servos, distant announcements | Reverb of enclosed metal spaces | Synthetic, minimal, ambient electronics |
| **BIO** | Breathing, rustling, insects, distant calls, air moving through organic structures | Damped by organic matter, warmer | Layered organic textures, medieval instruments filtered through alien ecology |
| **VOID** | Echoes arriving before the sound, drifting frequencies, wavering notes | Pressurized silence, absence as a sound | Atonal, sparse, dissonant, or silence with a presence |

### Transitions

* **Gradual mix**: one profile fades into another over the shift.
* **Interference**: a moment where both profiles compete.
* **Signature cue**: a specific sound that marks the moment of a shift.

### Diegetic Sound

Lean heavily diegetic. The ship and the realities make the sounds. Keep the score minimal and let the environment carry the atmosphere.

---

# 8. Interface

## UI Direction

The UI should feel like part of the ship, not a layer on top. Where possible it is diegetic: screens, terminals and readouts in the world.

* **TECH**: ship terminals for logs, maps and system status.
* **BIO**: no UI. The player reads the environment directly.
* **VOID**: corrupts UI elements, so the interface becomes unreliable.

### Reality Effects on UI

| Element | TECH | BIO | VOID |
|---------|------|-----|------|
| **Map** | Functional, accurate | Unavailable or organic | Distorted, misleading |
| **Health and status** | Clean readout | Instinct based (screen edge, sound) | Glitching, uncertain |
| **Inventory** | Labeled grid | Tactile, visual only | Items shift categories |
| **Logs and data** | Readable, indexed | Degraded, partial | Out of order, recursive |

### HUD Philosophy

* Minimal persistent HUD: show information when needed, hide it otherwise.
* The reality state reads from the environment, not a HUD indicator.
* Any HUD element shown in VOID should be untrustworthy.

### Menus

* **Pause menu**: clean, functional and outside the world. Players need one reliable safe space.
* **Settings**: standard options and accessibility.
* **Saving**: TBD, including whether it fits the fiction.

### In the Prototype

**Built.** The prototype HUD is conventional, not diegetic, and reality effects on the UI are not built.

* **HUD**: health, shield, ammo, stamina and other meters, ability and item slots, status effects, damage numbers, and hit markers for hits, crits and kills.
* **Map**: a minimap and a full world map, both under fog of war until explored. The map shows where the player has been, never where to go, except for objective rooms.
* **Door signs**: a colored light over each doorway shows the type of room beyond it (shop, treasure, resupply), with a red marker and a dim red glow for dangerous rooms, so every fork is a readable choice. The sign also names the place, the reality that holds it and its tier, and stairwell doors say which deck they lead to.
* **Objective panel**: sieges, gauntlets and boss fights show their timer, waves or health bar at the top of the screen.
* **Notifications**: a message feed for pickups, kills, warnings and room events.
* **Settings**: controls (full rebinding), audio, video and accessibility (camera shake, screen flash, low health vignette, input buffering).

---

# 9. Production

## Scope

| Item | Priority | Prototype status |
|------|----------|------------------|
| Procedural map generation per run | Must have | Built |
| Three realities with visual, audio and mechanical identity | Must have | Partial: placeholder wall kits, one enemy each, room layouts and hazards per reality. No audio identity |
| Reality tug of war, zones shifting during play | Must have | Not started |
| Starting room hub with crafting, cooking and smithing | Must have | Partial: workbench, lockers and a vendor. No cooking or smithing |
| Combat: weapon wheel, abilities, melee, ranged and relic weapons | Must have | Partial: relics as offhand artifacts, abilities not tied to gear |
| Damage calculation and status effects | Must have | Built |
| Resource gathering, crafting and extraction loop | Must have | Partial: untiered placeholder resources weighted by faction, four recipes, extraction built |
| Docked ship with storage and loadout selection | Must have | Partial: ship screen, saved hold, ship upgrades |
| Boss fight that gates extraction | Must have | Built: one boss per map, scaled from a faction enemy |
| Stealth as avoidance and positioning | Must have | Built |
| The Captain and Paradise narrative thread | Must have | Not started |
| Ship logs and environmental storytelling | Must have | Not started |
| Quantum Core as central location and narrative anchor | Must have | Not started |
| Multiple ship zones with distinct reality tendencies | Should have | Partial: three ship sections, three zones, stacked decks |
| Diegetic UI that responds to reality state | Should have | Not started |
| Creature and ecosystem encounters in BIO | Should have | Partial: the Grazer, BIO hunting TECH and feeding on kills |
| VOID spatial puzzles | Should have | Not started |
| Player tools affected by reality state | Should have | Not started |
| Crew NPCs or evidence of crew factions | Should have | Partial: vendor and dialogue baseline |
| Multiple endings or interpretation dependent outcomes | Could have | Not started |
| Procedural reality shifting | Could have | Not started |
| Player influence over which reality dominates | Could have | Not started |
| Fully voiced logs | Could have | Not started |
| Additional ship sections as DLC or expansions | Could have | Not started |

**Out of scope:** multiplayer, open world beyond the ship.

## Risks

TBD.

## Team and Technology

| Topic | Status |
|-------|--------|
| **Engine** | Unity 6, URP, C# |
| **Team size and composition** | TBD |
| **Development timeline** | TBD |
| **Vertical slice** | TBD: the smallest playable proof of concept |

---

# 10. Open Questions

Unresolved decisions, grouped by area.

### Game Identity

* What does winning look like after Paradise? Post game loops, harder modifiers, new narrative layers?
* Target platforms?
* Hard science fiction, soft science fiction or science fantasy?
* How prominent is horror outside VOID?
* Is there humor, or is the tone consistently serious?

### Gameplay

* Is there time pressure, or is exploration self paced? (See Instability Clock in Proposed Concepts.)
* Can the player influence which reality dominates a zone? (See Reality Anchors.)
* How does saving work, and does it fit the fiction?
* Are there more equipment slots beyond the six listed?
* Can abilities be swapped mid run, or only at the hub?
* How does ammo scarcity scale across difficulty tiers?
* Which final dodge style and camera perspective?

### Map and Progression

* How many tiers or floors before Paradise?
* What unlock condition types exist beyond map objectives (keys, puzzles, demi bosses)?
* How does reality dominance affect room types and encounters?
* How do rooms scale on higher difficulties: more rooms, longer boss distance, fewer loot rooms, more unlock conditions?
* How many branches off the critical path on average?
* Are there mini bosses within maps besides demi bosses?
* How does the boss pool grow as the player progresses?
* How are skill points earned?

### Resources and Crafting

* How many distinct resources per reality?
* What are the tier thresholds for crafting outcomes?
* How do contested and fractured zones affect drops?
* Can resources from different realities be combined?
* How many bullets does one craft make, and does one bullet recipe cover every caliber or is there one per caliber?
* Should Copper and Lead bullets differ (for example lead heavier and cheaper, copper more armor piercing), or stay interchangeable?
* Should a wood or rubber grip and stock change a firearm's stats (for example recoil or handling), or only its look?
* Tier Upscaling: what ratio per step, and does every step need a catalyst or only the higher ones?
* Tier Upscaling: do VOID resources never upscale, or upscale at a price (ritual, curse, bargain)?
* Tier Upscaling: can resources be broken back down into a lower tier, and at what loss?
* Resources by Room Tier: should higher difficulty tiers (Medium, Hard, Final) shift the windows up?

### Starting Room and Docked Ship

* Can the starting room be upgraded or expanded during a run?
* Are there more stations or features in it (storage, a map, vendors)?
* How does the starting room connect to the rest of the map?
* What does the docked ship look like, can it be upgraded, are there NPCs aboard, and how did it get here?

### World

* Was the anomaly natural, artificial or something else?
* Is the ship still moving toward a destination?
* Do inhabitants experience reality shifts, or are they anchored?
* How much does time's chaos explain: repeating rooms, the clone cycle, logs that contradict each other?
* Which traces of the original ship are still controllable (doors, cameras, terminals), and by whom? This decides whose systems an Override takes over.
* How do survivors move between realities, if at all?
* What social structures formed in each zone?
* How do survivors view the player: outsider, threat, opportunity?
* What is the relationship between TECH survivors and the central AI's regime?

### Characters

* Can the Captain and Paradise communicate? Has the Captain tried to reassert control, and could it?
* Does the crew know there are two AIs?
* How does Paradise relate to the three hierarchies (observer, collector, mediator, threat), and how do they see him?
* How does TECH's central AI see the CSS Paradise it has overtaken, and the ship's own mind made into something else?
* What triggers the clone reveal: a specific event, accumulated evidence or a deliberate message?

### Realities

* Are reality boundaries consistent or random?
* Are shifts triggered, timed, proximity based or a mix? (See Live Reality Shifts.)
* Which VOID entities make the first cut, and is each one a domain boss, a Haunt room, a random encounter or a mix? (See VOID, Entity Files.)
* How much of an entity file can be filled in a single run, and does a finished file make its entity easier or only better understood?
* Do VOID's intrusions (motel, cabin, diner) replace a room's wall kit, or sit inside it as a set? (See Art and Audio, Faction Concepts.)

### Design versus Prototype

Places where the prototype departs from the design. Each is a decision to make:

* **Map visibility**: the design has no map and no markers. The prototype has a fog of war map, door signs that reveal room types and map markers for objective rooms. Keep, limit (for example a map only through TECH terminals) or remove?
* **Weapons and ammo**: the design defines weapons and ammo per reality. The prototype uses modern weapon families and calibers as placeholders, named after real models until the game names in Weapon Names are filled in.
* **Sword styles**: Cultural Weapon Styles lists scimitars as out of scope. The prototype's thirteen swords include the Scimitar, Shamshir, Khopesh and Kukri. Keep them as deliberate exceptions, restyle them into a reality's culture, or drop them?
* **Relics**: the design puts relics on the weapon wheel, running on cooldowns. The prototype holds them as offhand artifacts, and their held uses drain stamina. Is the offhand the right home for relics, and should they cost stamina?
* **Hub stations**: the design has three stations. The prototype has a workbench, two lockers, a supply table and a vendor.
* **Resource tiers**: the design has five resource tiers spread by room tier. The prototype's resources have no tiers, so a room's tier only raises node yield, and the workbenches gate recipes by the recipe's tier instead.
* **Workbench rooms**: the design keeps the tier 2 and tier 3 workbench rooms unmarked. In the prototype they are Workshop rooms, which show on their door signs. Hide the Workshop sign, or keep it?
* **Enemy tiers**: the design has three tiers of rank and file enemies. The prototype has only tier 1, so the room tier changes loot but not enemies.
* **Repopulation**: the design repopulates cleared rooms. In the prototype the dead stay dead, and a pacing director sends reinforcements instead.
* **Meta progression**: the design has three skill trees. The prototype has five ship upgrades bought with extracted resources.
* **Defensive layers**: the design has shields and health. The prototype adds armor plating, and TECH machines have no health at all.
* **Room isolation**: the design treats a room as safe once its door closes. In the prototype doors are mostly open passages, and only unique rooms seal. Enemies roam their faction's whole territory (every connected room it holds) and stop at its border.
* **Ability costs**: the design gives abilities cooldowns only. The prototype also allows meter costs and Surge.
* **Ability source**: the design grants abilities from gear. The prototype assigns them to slots directly.
* **Dodge cost**: the design charges stamina for dodges. The prototype uses a cooldown by default.
* **Reality colors**: the design gives TECH warm, BIO earthy and VOID dark palettes (see Palette). The prototype's faction colors are the signal colors, and the map, minimap and Map Graph use them. Still different: the TECH wall kit uses white and blue light strips, and room floors are tinted with the signal color rather than an in world palette color.

### Resolved

Questions that were open earlier and now have an answer in the design.

* **Genre**: extraction roguelite (see Vision).
* **Player role**: a cloned operative with a planted memory (see The Player).
* **Combat**: weapon wheel, abilities, melee, ranged and relic weapons (see Combat System).
* **Resource loop**: extraction loop with crafting (see Core Loop).
* **Tools and reality instability**: gear from three realities, UI corruption in VOID (see Combat System, UI Direction).
* **Gear across realities**: full build freedom (see Build Freedom).
* **Weapon switching**: four slots, each weapon with its own draw time (see Weapon Wheel).
* **Time since the Incident**: more than a decade (see The Inhabitants).
* **Crew size**: thousands of colonists (see World at a Glance).
* **Native creatures and entities**: yes, per reality (see Enemies, Realities).
* **Other characters**: inhabitants adapted to each reality (see The Inhabitants).
* **What Paradise wants**: unknown, possibly even to him (see Paradise).
* **VOID logic**: it has a hidden internal logic (see VOID).
* **Boss and extraction**: the boss gates the Exit in the prototype too (see Core Loop).
* **Starting loadout**: one random weapon, one random gear piece, starter cash and consumables (see Starting Gear).
* **Workbenches out in the map**: the prototype's Workshop rooms are the tier 2 and tier 3 workbenches (see Resources by Room Tier).
* **Saving the docked ship**: the hold, kit and upgrades are saved between sessions. Runs in progress are not (see Docked Ship and Extraction).

---

# 11. Proposed Concepts

**Proposed.** Ideas aimed at what only CSS Paradise has: three realities contesting one ship, a player who is cloned, and a reborn mind at the ship's heart. None are decided. Faction Infighting is partly built. Three Worlds Aboard, proposed here first, is now designed (see Realities).

### Live Reality Shifts

**Pillar: Unstable Ground.** Contested rooms change reality while the player is in them.

* Shifts are telegraphed: lights stutter (TECH losing ground), frost creeps across the floor (VOID arriving), growth pushes through the vents (BIO arriving). Seconds later the room's look, enemies and rules belong to the new reality.
* The losing reality's enemies are pushed out or destroyed, so a shift can save the player or turn on them.
* Shifts happen more often on contested maps and near the Quantum Core.
* Would answer: shifts are triggered, timed and proximity based, weighted per map. Boundaries are consistent until a telegraphed shift.

### The Last Clone's Body

**Pillar: Discovery Over Direction.** After a death, the player's body turns up in the next run wearing the lost gear, claimed by the reality that killed them:

* **BIO**: reanimated, a mutated version of the player.
* **VOID**: a flickering echo mirroring the player's loadout.
* **TECH**: guarded by drones, being "recovered" for the central AI.

Defeating it recovers part of the lost gear. The body also carries a log in the player's own handwriting that the character does not remember writing, seeding the clone reveal through play.

### Paradise Is Watching

**Pillar: Neither Side Is Wrong.** Paradise is present in every run as a curious observer, without cutscenes.

* Unusual kills, VOID pacts, overrides and reaching rare places raise his **attention**.
* As it rises he speaks (calm, curious, slightly off), changes things to see what the player does (opens a door, closes another, moves a cache), and offers deals: *"Leave the log you're carrying, and the Exit is open."*
* Whether he is helping or testing is never clear. His help is always useful and always has a price.

### Reality Attunement

**Pillar: Systems That Reflect the World.** Gear works better in rooms of its own reality and worse elsewhere: a TECH rifle can jam in VOID rooms, BIO weapons slowly regrow ammunition in BIO rooms. A loadout becomes a bet on the map's reality mix.

### Instability Clock

**Pillar: Unstable Ground.** The longer the player stays in a section, the more it frays: more frequent shifts, spreading hazards, stronger enemies. Escape pods and the Exit become a real push your luck decision. Would answer the time pressure question: self paced at first, with pressure that grows from the fiction.

### VOID Lies to You

**Pillar: Unstable Ground.** In VOID rooms the interface becomes unreliable: the minimap smears, the ammo count flickers, footsteps come from the wrong side, the world map shows rooms that are not there. Tension without jump scares, turning "UI corruption in VOID" into concrete mechanics.

### Faction Infighting

**Pillar: Systems That Reflect the World.** The realities are hostile to each other: BIO creatures attack TECH drones, VOID entities hunt both. The player can lead a pursuer into another reality's room and let them fight, making the three way war visible and usable.

**Partly built:** the realities fight each other, with a food chain and a truce while calm (see Enemies, In the Prototype). Enemies stop at the border of their own faction's territory, so leading a pursuer into another reality's rooms does not work yet.

### Knowledge as Loot

**Pillar: Discovery Over Direction.** Logs, recordings and samples are items to extract. On the docked ship they fill an evidence board, and completed sets unlock meta progression (skill points, new room types, map knowledge). What the player learns persists even though the character forgets.

### Reality Anchors

**Pillar: Unstable Ground.** A rare consumable that pins a room to a chosen reality for the rest of the run: making a VOID room TECH so its terminal works, or keeping a BIO room from tipping. Would answer the influence question: yes, locally and at a cost.

### Rooms Bigger Than the Ship

**Pillars: The Environment Tells the Story, Unstable Ground.** An open world room looks far bigger than the space it takes up in the ship. A highland room ends at a cliff edge with the sea far below it and a coast on the horizon, while the one door cut into the rock face behind the player opens straight into a TECH room next door. The view is bigger, the ground never is: everything the player can walk on stays inside the room, and the hull holds the rest of the illusion together.

* **Only the view is simulated.** The walkable land, the cliff, nearby rocks and the door are real. What lies beyond the room's edge (the sea, sea stacks, a far coast, the sky) is drawn on the room's skydome. The door stays an ordinary door to the neighbouring room, so enemies, chases, noise and territory work as they do between any two rooms.
* **Depth from layers.** The skydome shows the vista as a few layers at believable distances: the sea as a surface reaching to the horizon, sea stacks or islands about 150 m out, a coast about 2 km away, then the sky. Each layer moves as something at that distance would, so walking or strafing across the room gives real parallax, and haze thickens with distance under the room's atmosphere.
* **Where it breaks, and how to avoid it.** A painted backdrop close to the player, and especially around a door, gives itself away within seconds: it slides like wallpaper as the player moves, and a real door frame against a flat painting shows the seam. So the vista only shows what really would be far away, its lower edge stays hidden behind something real (the cliff lip, a ridge, the water's edge, fog), doors sit in real rock with depth, and the vista lies on the opposite side from the door, so the two are never seen together.
* **The ship shows through.** As with the sky's cracked rim (see BIO: The Highlands and the Depths), the illusion can slip on purpose: a horizon that repeats, a seam of hull plating out at sea, a door that looks like timber and iron but slides aside like a bulkhead.
* **How it is built, cheapest first.** The vista is worked out in the skydome's own shader: for each pixel it traces the view ray to the sea's surface and to each layer's distance, so it costs one draw and a few texture reads, with no extra cameras, meshes or render passes. The heavier alternatives are kept for when this falls short: real vista meshes drawn only through the room's edge (a stencil window), a scaled miniature drawn by a second camera (a 3D skybox), and portals that make the bigger space walkable, which would break the rule that rooms touch where they connect and is avoided.
* **Draw only what is seen.** One camera draws only the player's room and the rooms seen through its doorways; everything else is treated as if it did not exist. The prototype hides a room's furniture this way, and its walls, floors, ground and dome too where nothing shows over the walls. The skydome stays as the room's edge: a neighbouring room drawn for an open doorway would otherwise show its outside standing in the sea, and the dome hides it. Built in occlusion culling needs a bake and does not suit generated levels.
* **Limits.** The water must sit within the room's deck height, since decks are stacked, so a drop of a storey or two is real and anything deeper is part of the vista. The far layers are flat images at a distance: fine past about 50 m, so anything nearer stays real geometry.
* Would answer: how an open world fits inside a ship without pretending the ship is not there.

**Partly built:** the layered vista is drawn in the sky dome's shader (a sea, up to three rings of far land, haze), set per world, and the BIO highlands show a far mountain range over their walls. Rooms don't yet open onto it: the cliff edge with the sea below needs a room side without walls (see TASKS).

### How the Concepts Fit

Live shifts, Paradise's attention and the last clone's body reinforce each other: the ship moves under the player, Paradise watches and tests them, and death feeds the next run. Attunement and the instability clock make every shift a decision, and anchors give the player a counter. Together the player does not just loot a hostile place, they survive a space that disagrees with itself, watched by the mind holding it together.

**Suggested order:** Live Reality Shifts, then Paradise Is Watching, then The Last Clone's Body. Reality Attunement and the Instability Clock deepen them afterwards.
