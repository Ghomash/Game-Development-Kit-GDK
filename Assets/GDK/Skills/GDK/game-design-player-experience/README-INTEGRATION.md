# GDK Advanced Game Designer — Patch v2.0.0

## Target
`Assets/GDK/Skills/GDK/game-design-player-experience/`

This patch adds a new skill folder. It does not overwrite existing skills or modify Runtime, Editor, scenes, prefabs, packages, or project settings.

## Install
1. Create a Git branch/backup.
2. Extract archive at Unity project root (archive paths are already rooted at `Assets/GDK/Skills/GDK/`).
3. Let Unity generate `.meta` files for new assets and commit those generated files. Do not regenerate existing project GUIDs.
4. Read root `AGENTS.md`.
5. Read and cross-check existing `feel-feedback`, `quality-gate`, `scene-prefab-workflow`, `unityskills-governance`, and relevant asset/template skills.
6. Explicitly add this skill to the agent's skill-selection instructions if the agent does not discover GDK skills automatically. Do not assume a universal loader exists.
7. Any later Unity implementation must follow Plan → DryRun → Execute → Validation.

## Validation scope
The package contains design guidance, a technique-selection procedure, schemas, rubric, checklists, and example feedback specs. It has not been imported into Unity, registered with an AI agent, or tested on a live build. A design proposal is not an implemented feature; a successful compile is not proof of fun.

## Suggested first evaluation
Use a pickup/combo/puzzle loop as a live design task. Ask the agent to state the player promise, diagnose one weak moment, choose at most three techniques with trade-offs, create feedback specs from the schema, propose a small playtest with welfare guardrails, and distinguish design proposal from verified GDK implementation. Do not feed fixed example outputs to the agent.

## Version 2.1.0 changes
- Added a qualitative Design Decision Engine.
- Added an Experience Composition Engine covering technique interaction and Game Juice.
- Added a Design Specification Generation guide.
- Clarified that the skill is descriptive/reminder-oriented and the AI determines implementation details.
- The examples directory remains intentionally absent.

Version 2.1.0 — Advanced Game Designer, design/psychology priority.


## Version 2.2.0 additions
This version adds independently authored descriptive analysis lenses for emotional identity and pillars, core-loop motivation, flow and cognitive load, fairness and failure, player motivation, FTUE, memory and open goals, feature adoption and friction, creative exploration/red-team review, uncertainty-driven prototyping, and feature prioritization/reuse.

These are reminder documents, not implementation recipes. The AI remains responsible for implementation decisions after inspecting the actual project.

The external repository was reviewed as a discovery source. Its skill files and text were not copied. See `EXTERNAL-REVIEW-AND-LICENSE-NOTE.md`.


## Version 2.3.0 additions
This version adds seven independently authored references inspired by useful areas in the awesome-gamedev-agent-skills repository:
- selective skill routing and responsibility boundaries;
- Game Feel intensity tiers and feedback budgeting;
- level experience, navigation, gates, and soft-lock review;
- UI/UX information hierarchy and device-aware navigation;
- evidence-based playtesting and replay after fixes;
- concise design-document lifecycle and decision records;
- performance-aware presentation.

The knowledge remains descriptive/reminder-oriented. It does not import the source repository's engine-specific implementation instructions or code. See `EXTERNAL-REVIEW-AND-LICENSE-NOTE-2.md`.


## Version 2.3.1 — Unity-only scope
This package targets the Unity-based GDK repository only. No Godot or Unreal skill files were present in v2.3.0, so there were no such files to delete. This revision removes the engine-agnostic positioning and explicitly constrains project handoffs and implementation routing to Unity/GDK.
