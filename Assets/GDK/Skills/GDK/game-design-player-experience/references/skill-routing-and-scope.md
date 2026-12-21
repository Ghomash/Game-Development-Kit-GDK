# Skill Routing & Scope Boundaries

## Purpose
Remind the AI to load only the knowledge relevant to the current design problem. A large skill library is useful only when the agent can select the right part without drowning the task in unrelated guidance.

## Route by intent
- Whole-game concept or major redesign: player promise, emotional identity, pillars, core loop, motivation, and scope.
- One mechanic feels weak: diagnose the mechanic first, then consult Game Feel and Experience Composition.
- Level feels confusing, boring, unfair, or impossible: level structure, player metrics, teaching sequence, navigation, gating, and soft-lock review.
- HUD/menu/input comprehension issue: UI/UX, information hierarchy, accessibility, and device context.
- Game is playable but quality is uncertain: playtesting and evidence protocol.
- Feature or GDD documentation requested: Design Specification Generation and documentation lifecycle.
- Performance problem caused by presentation: measure the bottleneck, then consider visual/audio alternatives.
- Unity/API implementation request: leave this design skill at the design boundary and consult the project's actual Unity/GDK implementation skills and APIs. Do not route to Godot or Unreal.

## Read the smallest useful set
Start with the closest reference. Add a second reference only when it addresses a distinct unresolved part of the task. Do not load every genre, psychology, feedback, or implementation guide for every request.

## Separate responsibilities
- Game Design skill: why the experience should work and what the player should perceive.
- Unity/GDK implementation skill: how this project implements the behavior with verified Unity APIs.
- Testing skill: how the behavior is verified.
- Asset skill: how visual/audio resources are created, imported, licensed, and validated.

## Existing project first
When working in an existing game, inspect the target Unity project and its pinned Unity version before recommending a new system. Prefer local evidence over assumptions based on a generic engine template.

## Report uncertainty
If the agent cannot inspect the editor, build, assets, or runtime, say what remains unverified. Do not describe a proposed design as implemented or tested.
