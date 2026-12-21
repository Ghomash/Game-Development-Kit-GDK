# GDK Design Handoff

This skill primarily designs player experience. It does not pretend to be a Unity implementation skill.

## Before handoff
1. Read the current repository `AGENTS.md`.
2. Read the relevant existing GDK skills, especially feedback and quality-gate workflows.
3. Inspect the actual Runtime/Editor APIs, templates, scenes, package docs, and assets.
4. Confirm whether the desired behavior already exists.
5. Create a Plan with exact files/systems/assets to inspect or change.
6. DryRun and show expected changes before execution.
7. Execute only approved changes.
8. Validate compile/import, behavior in Play Mode, repeated interactions, scene reset, and target-device performance.

## Known GDK context (verify against current checkout)
- Unity baseline noted by project instructions: 6000.6.4f1.
- Reusable core: `Assets/GDK/GameKit/`.
- Generated content: `Assets/GameKit/`.
- Skills: `Assets/GDK/Skills/`.
- Runtime and Editor assemblies must remain separated.
- Preserve existing `.meta` GUIDs.
- Existing feedback concepts noted in project instructions: `FeedbackManager`, `FeedbackCue`, `FeelService`, DOTween, Feel.
- Do not assume a system is production-ready merely because a class exists.
- Do not make Asset Inventory a required dependency without checking current integration and API compatibility.

## Design-to-implementation handoff table
| Design decision | Required implementation evidence |
|---|---|
| Pickup feedback | confirmed pickup event, counter state, no duplicate trigger, spam test |
| Purchase feedback | authoritative transaction result, success/failure states, currency/inventory update |
| Heavy hit | damage-confirmed event, target reaction, priority over decorative cues |
| Level-up | authoritative XP threshold, unlock/state update, skip/continue behavior |
| Hazard telegraph | warning timing, active window, counterplay, accessibility cue |
| Reward choice | distinct options, persistence, invalid/duplicate selection handling |

## Reporting status
Use exactly these distinctions:
- Proposed: design recommendation only.
- Planned: accepted implementation plan.
- Applied: files changed in project.
- Imported/Compiled: Unity import/compile passed.
- Play Mode tested: behavior actually executed and observed.
- Player tested: tested with people from the intended audience.
Never promote a lower status to a higher one.
