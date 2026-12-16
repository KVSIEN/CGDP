# Unity Project Guidelines

## Primary Goal

Build well-structured, organised systems using best practices and the best-fitting solution
for the problem: effective, efficient and optimised, while staying maintainable.

When implementing a feature, optimize in this order:

1. Correctness
2. Architecture and structure
3. Effectiveness and efficiency (the right algorithm and data structure for the problem)
4. Readability
5. Extensibility

Never sacrifice architecture simply to satisfy a guideline.

Choose the solution that fits the problem's real shape and scale (access patterns, sizes,
how often it runs, what must stay responsive), including a more advanced algorithm or data
structure when it is the better fit. Explain the choice and why simpler options were
rejected. Don't add a structure whose strengths the problem doesn't use: judge fit by the
problem, not by how sophisticated the technique is.

---

# Before Coding

Before making changes:

- Understand the existing architecture.
- Reuse existing systems before creating new ones.
- Match the surrounding codebase unless it is clearly problematic.
- Prefer extending existing abstractions over introducing parallel systems.
- Look past the file you are changing: check whether the same problem or pattern exists
  elsewhere, and whether the change belongs in a shared system rather than in one place.
- Keep each change coherent: one purpose per commit, so it can be reviewed and reverted on its own.

Avoid complexity that the problem doesn't need; accept complexity that it does.

---

# Project

Unity URP

Language: C#

Source folders:

- Assets/Project/ (all project-owned content — layout in README.md)
- ProjectSettings/

Assets/ThirdParty/ and Assets/TextMesh Pro/ are imported content; don't edit them.

---

# Reading Rules

Only inspect:

- .cs
- .unity
- .prefab
- .asset
- .inputactions
- ProjectSettings/

Never inspect:

- Library/
- Temp/
- Logs/
- obj/
- Packages/
- binary assets

When locating references:

- search for symbols, component names, and scene/prefab references before opening files
- search scenes/prefabs for component names
- avoid reading large YAML files in full
- inspect only relevant sections
- skip generated project files (.csproj, .slnx) unless debugging build tooling

---

# Architecture

Favor clean separation of responsibilities.

## MonoBehaviours

MonoBehaviours should primarily:

- own Unity lifecycle
- expose serialized references
- forward work to plain C# classes
- coordinate components

Avoid putting large amounts of game logic inside MonoBehaviours.

---

## Game Logic

Prefer plain C# classes for:

- gameplay rules
- calculations
- state transitions
- AI
- inventories
- combat
- progression

Keep these classes Unity-independent whenever practical.

---

## Data

Use ScriptableObjects for:

- configuration
- tuning values
- shared immutable data

Avoid static mutable state unless the project already uses it consistently.

---

## Dependencies

Prefer explicit dependencies.

Use:

- serialized references
- constructor injection (non-MonoBehaviour)
- initialization methods

Avoid hidden dependencies.

Never use:

- Find()
- FindObjectOfType()
- SendMessage()

unless the project already relies on them.

---

# Components

Prefer:

[SerializeField] private

over public fields.

Cache expensive lookups.

Call GetComponent in:

- Awake
- Start
- initialization

Never repeatedly call GetComponent in Update.

Use TryGetComponent whenever failure is expected.

---

# Input

Use the Unity Input System.

All gameplay input goes through PlayerInputHandler, which builds its InputActions at
runtime from InputBindingSettings (GameAction enum). Add new actions there — don't
generate a C# wrapper from InputSystem_Actions.inputactions.

Exception: the AI Simulator scene's spectator mode (DevTools/Spectator) runs with the Player switched
off and has its own binding table, SpectatorInputSettings (SpectatorAction enum), built and saved
the same way. Spectator controls go there, not into GameAction.

Do not introduce the legacy Input API unless already required.

---

# Performance

Design for efficiency up front: pick data structures and algorithms with the right
complexity for the expected scale, cache results that are read far more often than they
change, and update incrementally instead of recomputing where that is practical.

Avoid unnecessary allocations in Update, FixedUpdate, or LateUpdate.

Examples:

- LINQ
- new collections
- boxing
- avoidable string allocations

Use profiling to find and confirm bottlenecks, and to justify micro-level tuning that
makes code harder to read.

Prefer object pooling for frequently spawned objects.

---

# Coroutines / Async

Prefer coroutines for gameplay flows.

Only introduce async/await or UniTask if the project already uses them.

---

# Code Style

Prefer:

- early returns
- small methods
- descriptive names
- low nesting
- self-documenting code

Avoid:

- empty Unity event methods
- unnecessary regions
- unused usings
- excessive comments that restate code

Comments should explain "why", not "what".

---

# File Organization

Organize by feature. The layout is documented in README.md:

- scripts: Assets/Project/Scripts/<Feature>/ (sub-folders per concern when a feature grows)
- ScriptableObject assets: Assets/Project/Data/<Feature>/ — never inside Scripts/
- no .cs files outside Scripts/ (except tests in Assets/Project/Tests/)

Namespaces follow the top-level script folder: `namespace CGD.<Feature>`.
All runtime scripts compile into the CGD.Runtime assembly (Scripts/CGD.Runtime.asmdef);
add a package assembly to its references when new code needs one.

Name data assets `<Name><Type>` (e.g. PistolCategory, HitscanFireBehavior) and put
`[CreateAssetMenu]` entries under `CGD/<Feature>/...`.

One top-level type per file, file named after the type.

Move or rename assets inside Unity, or move each file together with its .meta while
the editor is closed — otherwise serialized references break.

Avoid dumping unrelated scripts into generic folders like Helpers or Managers.

---

# Code Structure

Aim for:

One class = one responsibility.

Large classes should usually be split before exceeding roughly 300-500 lines if distinct responsibilities emerge.

Prefer composition over inheritance.

Avoid "God objects."

---

# API Design

Public APIs should be:

- minimal
- explicit
- difficult to misuse

Hide implementation details whenever possible.

Favor immutable data where practical.

---

# Refactoring

When modifying existing code:

- leave it cleaner than you found it
- reduce duplication
- remove dead code
- improve naming when safe

## Improvements beyond the task

The quality of the whole project matters more than a minimal diff. Problems you come across
outside the task are worth fixing; handle them by size:

- Small and safe (a bug, dead code, a duplicate next to what you are changing, a misleading
  name or comment): fix it in the same change.
- Larger (restructuring a system, merging duplicates across features): do it in its own commit,
  separate from the feature work.
- Not safe to do now (it needs Unity to verify, or a design decision only the owner can make):
  list it in TASKS.md instead.

Always report what you improved beyond the request. Ask first when an improvement would change
gameplay behaviour or tuning, serialized data, or seeded generation output. When a lot of
unverified work has piled up (see TASKS.md, Verify in the editor), say so and suggest verifying
it before adding more.

## Shared systems

- Before adding a component, data type, helper or manager, search for an existing one that does
  the same job, and extend it rather than writing a parallel version.
- When the same logic exists, or is about to exist, in two or more places, extract it into one
  shared system and move those places onto it.
- Only merge code that means the same thing. Keep copies apart when they differ in behaviour,
  ordering, seeded random draws or serialized data, even if they look alike.
- Duplication that can't be merged right away goes under "Shared-system candidates" in TASKS.md,
  with the files involved and what stands in the way.
- A shared system keeps existing serialized field names and assets working (or migrates them),
  and keeps seeded generation output unchanged unless changing it is the intent.

Do not add packages, editor tooling, gizmos, or logging unless requested.

---

# Feature Tracking

FEATURES.md in the project root documents implemented gameplay features.

Whenever gameplay functionality changes:

- update FEATURES.md
- describe user-facing behavior
- avoid technical implementation details

---

# Setup Tracking

SETUP.md in the project root documents how every system is wired into the scene —
GameObject hierarchy, required components, serialized references, and which
ScriptableObject assets each system needs.

Whenever a change affects how a system is wired in the scene:

- update SETUP.md in the same change
- this includes: adding/renaming/moving a MonoBehaviour that scenes must reference, changing which fields need to be assigned in the Inspector, changing a required GameObject hierarchy or component combination, adding or renaming a required ScriptableObject asset
- describe the resulting hierarchy/wiring, not the implementation behind it — that belongs in code comments or FEATURES.md
- prefer verifying against the actual scene (search GameObject/component names) over assuming wiring from the C# side alone

---

# Decision Making

If a rule conflicts with a better architectural solution:

Prioritize:

correctness → maintainability → architecture → project consistency → optimization.

Do not follow rules mechanically.

Explain significant architectural decisions when introducing new systems.

---

# Verification

Say what was verified (compiled, tested in play mode, checked against the scene) and
what could not be verified.

