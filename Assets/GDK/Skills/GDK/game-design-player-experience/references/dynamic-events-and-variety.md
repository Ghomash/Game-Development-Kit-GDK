# Dynamic Events, Variety & Replay Value

## Why variety matters
Variety is not random interruption. It changes the player's decisions, interpretation, route, or mastery expression while preserving the game's rules and readability.

## Event families
- Environmental variation: wind, rain, lighting, moving platforms, destructible cover.
- Encounter variation: enemy roles, wave composition, spawn locations with fair telegraphs.
- Objective variation: optional side objective, timed delivery, protect/escort, collect/activate.
- Resource variation: temporary scarcity or bonus opportunities with transparent rules.
- World-state variation: opened route, powered device, changed hazard, NPC reaction.
- Player-authored variation: loadout, route, build, cosmetic expression, solution choice.
- Social variation: cooperative role, asynchronous challenge, shared discovery.

## Event design contract
For each dynamic event define:
1. Why it exists and what decision it changes.
2. Trigger and preconditions.
3. Player-facing telegraph.
4. Duration and termination condition.
5. Counterplay and recovery.
6. Reward/consequence.
7. Interaction with other events.
8. Accessibility and performance budget.
9. Failure states and test.

## Replayability
Strong replay value can come from mastery, different viable strategies, optional discoveries, authored expression, narrative interpretation, cooperative play, or procedural variation. Do not equate replayability with grind, daily chores, or randomized reward spam.

## Procedural variation guardrails
- Preserve solvability and fairness.
- Avoid impossible combinations and soft locks.
- Keep critical path readable.
- Communicate rule changes.
- Seed and log randomness for reproducible debugging.
- Test edge cases, not only average cases.
