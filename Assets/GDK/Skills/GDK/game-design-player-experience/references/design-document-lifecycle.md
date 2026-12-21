# Design Document Lifecycle

## Purpose
Keep design documentation useful, concise, and aligned with the actual game. Documentation that nobody updates can become more misleading than having no document.

## Look before writing
Inspect existing design files, feature notes, project conventions, prior decisions, and relevant implementation evidence. Preserve the project's established folder structure, naming, language, and format unless restructuring is requested.

Do not create a new GDD merely because a feature is being implemented. Create or update documentation when the user asks for it, when an existing design document needs maintenance, or when a meaningful design decision must be recorded.

## Keep the GDD navigable
A compact high-level document can describe:
- player promise and design pillars;
- core loop and major systems;
- genre, audience, platform, and constraints;
- feature index and current status;
- links to short feature-specific specifications.

Detailed feature behavior belongs in focused notes rather than a single enormous GDD.

## Feature notes
Keep each note proportional to the feature. Include intent, player-facing behavior, rules, experience/feedback, dependencies, open questions, and acceptance criteria as needed. Avoid repeating information already maintained elsewhere.

## Record decisions
For significant choices, preserve:
- decision;
- context/problem;
- alternatives considered;
- rationale and trade-offs;
- consequences;
- status (proposed, accepted, superseded).

## Sync after change
When a feature is redesigned, tuned, implemented, or removed, update the relevant note so it remains consistent with the game. Distinguish intended design from observed implementation. Do not invent values to make the document look complete.

## Keep numbers honest
If a documented value is meant to match implementation, verify it against the actual project before updating it. If the value is only a design target or hypothesis, label it accordingly.

## Output reminder
Prefer a small targeted update to an existing document over creating parallel documentation systems.
