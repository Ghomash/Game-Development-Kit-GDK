# Playtest Evidence & Replay Protocol

## Purpose
Turn design validation into observable evidence. A successful build, a passing unit test, or a designer's intuition does not by itself prove that the player experience works.

## Define a player journey
Choose a short route with:
- starting state;
- player intent;
- real input;
- expected visible and game-state result;
- alternate or failure path;
- restart or recovery behavior.

Prefer one clear before → action → after assertion over vague claims such as "the mechanic works".

## Test with real interaction
Where tools permit, use the actual supported inputs: keyboard, mouse, controller, or touch. Wait until the game is genuinely interactive. Do not mutate internal state or bypass the intended interaction merely to make a test pass.

## Observe multiple evidence types
- screenshots or recordings of opening, active play, and outcome;
- actual game-state changes;
- input response and control behavior;
- console, runtime, and request errors where relevant;
- layout clipping, overlap, missing cues, or blocked controls;
- failure, retry, and restart behavior;
- performance and accessibility observations.

A screenshot alone may miss a state error; a state assertion alone may miss unreadable presentation. Compare them.

## Test variations
Where relevant, test:
- a normal successful route;
- a failure or alternate route;
- repeated input and rapid repeated events;
- restart in the same session;
- pause/resume and scene transition;
- smaller viewport and alternate aspect ratio;
- controller or touch interaction;
- reduced motion, muted sound, or other accessibility settings.

## Evidence language
Report separately:
- **Observed:** directly seen during the test.
- **Asserted:** checked by a test or state condition.
- **Player-reported:** stated by a playtester.
- **Inferred:** plausible interpretation of observations.
- **Not tested:** no evidence gathered.

Include reproduction steps and the exact build or version tested where available.

## Replay after changes
When a defect is corrected, replay the same route to check the fix, then run a fresh route to catch regressions. Do not assume a local fix preserves restart, save data, or other paths.

## Human playtesting
Automated checks can verify deterministic outcomes and detect some usability issues, but cannot reliably establish whether a game is enjoyable, emotionally effective, fair, or memorable. Ask players non-leading questions and observe what they do, not only what they say.

## Output reminder
State what was tested, how it was tested, what evidence exists, what remains unverified, and what the next test should answer.
