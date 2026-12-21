# Level Experience, Navigation & Gating

## Purpose
Treat a level as a sequence of player experiences delivered through space, not merely a collection of rooms, platforms, enemies, or props.

## Start with player capabilities
Understand the real capabilities the player has at this point: movement reach, jump height and airtime, interaction distance, traversal abilities, camera limits, and relevant control constraints. Do not design critical gaps, routes, or interaction distances from intuition alone.

## Spatial structure
Consider:
- critical path: the route required to complete the level;
- likely/golden path: the route most players are expected to follow;
- optional branches: exploration, challenge, reward, lore, or alternate solutions;
- loops and shortcuts: routes that reconnect and create useful spatial understanding;
- landmarks: memorable visual or audio anchors that support orientation;
- safe spaces and recovery points: places to understand, plan, or recover.

## Teach, test, combine
Introduce a mechanic where failure is inexpensive. Let the player practice it in a readable context. Later, test it under moderate pressure, then combine it with known mechanics. Avoid introducing several new demands at once unless confusion is part of the intended experience.

## Pacing through space
Vary intensity through encounter, traversal, discovery, decision, and recovery beats. A sequence of constant peaks becomes exhausting; a sequence without meaningful escalation becomes flat. Use quiet spaces intentionally.

## Gates and dependencies
Keys, abilities, switches, one-way drops, and prerequisite objectives should create understandable goals. Check whether:
- the required item or ability is obtainable before the gate;
- the player can recognize what the gate requires;
- the route provides enough information to find the prerequisite;
- a one-way transition can permanently remove a required resource;
- optional branches rejoin in a comprehensible way;
- a missed interaction can be recovered from.

## Navigation language
Use consistent landmarks, lighting, framing, environmental composition, sound, and route affordances. Avoid relying exclusively on invisible walls or repeated UI arrows when spatial guidance can do the job.

## Soft-lock and reachability review
Ask whether every required destination remains reachable after plausible player choices. Consider missed keys, consumed items, dropped objects, one-way transitions, death/respawn, save/load, and sequence breaks. A route that works only under the designer's ideal playthrough is fragile.

## Output reminder
Describe the intended route and experience beats, the player's likely route, optional choices, required dependencies, possible confusion points, and soft-lock risks. Leave geometric implementation and engine-specific validation to the appropriate project tools.
