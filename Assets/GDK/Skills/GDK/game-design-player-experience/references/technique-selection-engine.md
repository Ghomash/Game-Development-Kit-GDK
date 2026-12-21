# Technique Selection Engine

This is the decision procedure that prevents the skill from becoming a bag of tricks.

## Diagnose first
| Symptom | Likely layer | First response |
|---|---|---|
| Action feels weak | input/action/game feel | check latency, acceleration, animation timing, hit confirmation |
| Player doesn't know what happened | feedback/readability | clarify state change and causal cue |
| Player knows result but doesn't care | meaning/motivation | connect outcome to goal, mastery, choice, or world |
| Loop feels repetitive | mechanics/variation | add decisions, modifiers, spatial variation, or mastery—not random noise |
| Rewards feel empty | reward meaning | improve utility, access, knowledge, expression, or recognition |
| Game feels exhausting | pacing/sensory load | add contrast and quiet intervals; reduce simultaneous stimuli |
| Challenge feels unfair | rules/telegraph/recovery | expose cause, counterplay, timing, and recovery |

## Match technique to need
| Player need | Techniques | Avoid when |
|---|---|---|
| Understand cause/effect | clear state feedback, anticipation, contextual UI | repeated action is already obvious |
| Feel control | input buffering, coyote time, acceleration tuning | genre intentionally uses weight/inertia |
| Feel impact | hit stop, recoil, impact frame, particles, sound layers | precision/rhythm would be disrupted |
| Feel mastery | personal best, precision grade, skill challenge | player is still learning basics |
| Feel curiosity | foreshadowing, environmental clues, progressive reveal | essential information becomes obscure |
| Feel anticipation | telegraph, charge-up, musical build | urgency conflicts with intended tone |
| Feel accomplishment | milestone, result summary, earned unlock | every trivial action is celebrated |
| Feel agency | reward/route choice, multiple solutions | choices are cosmetic or misleading |
| Feel relief | safe room, recovery beat, checkpoint | tension is intentionally sustained briefly |

## Candidate scoring (heuristic, not scientific)
Rate each candidate 1–5 for experience fit, readability, differentiation, cost fit, and accessibility fit. Subtract 1–5 for distraction, fatigue, unfairness, or exploit risk. This is prioritization, not a measure of fun or dopamine. Reject poor experience-fit techniques even if visually impressive.

## Feedback budget
Use one dominant cue for ordinary events; two coordinated cues for meaningful events; a layered combination for rare/high-impact events; an unmistakable non-decorative cue for critical information. Never let camera, VFX, audio, and UI compete.

## Recipe format
Event / Player meaning / Intended feeling / Current problem / Chosen techniques / Sequence and timing / Intensity / Channels / Priority / Cooldown and stacking / Accessibility / Risks / Acceptance test.

## Examples
- Ordinary collectible: short pickup animation + subtle sound + immediate counter update. Optional small particles only if the scene is clear. No strong shake or full-screen flash.
- Rare key discovery: brief anticipation, object reveal, distinct audio identity, inventory update, world/door response. Keep it skippable; never fabricate rarity.
