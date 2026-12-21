# Experience Composition Engine

## Purpose
Remind the AI to design a **coherent sequence of player experience**, rather than selecting isolated effects. This includes Game Feel and Game Juice: the coordinated use of animation, visual effects, audio, camera, UI, haptics, timing, and world response to make an action readable and emotionally satisfying.

This is a conceptual composition guide. The AI decides implementation details after examining the actual game and available systems.

## The experience sequence

A useful starting structure for an important event is:

1. **Context / Readiness** — the player understands what is possible or what is at stake.
2. **Anticipation** — the game prepares attention for the event.
3. **Action / Contact** — the player's input or the world event occurs.
4. **Confirmation** — the game clearly communicates what happened.
5. **Consequence** — the world, target, score, resource, or objective visibly changes.
6. **Payoff** — the player receives an emotional, informational, mechanical, or progression reward.
7. **Release / Transition** — intensity falls or the next decision becomes clear.

Not every event needs all seven stages. A routine pickup may need only confirmation and a small payoff. A boss defeat or major discovery may deserve a longer sequence.

## Roles of techniques in a composition

- **Anticipation:** prepares the player and builds expectation.
- **Attention direction:** guides the eye/ear toward the important event.
- **Action response:** makes control feel immediate and connected.
- **Impact emphasis:** communicates force, weight, or importance.
- **State confirmation:** tells the player what actually changed.
- **Consequence reveal:** makes the result visible in the game world or UI.
- **Reward punctuation:** marks a meaningful success.
- **Emotional release:** provides contrast after tension or effort.

A technique should have a role. Avoid adding multiple effects with identical roles.

## Game Juice: coordinated channels

Game Juice is not simply "more particles". It is the tasteful amplification of an already understandable action.

Potential channels:
- **Animation:** anticipation, overshoot, recoil, squash and stretch, follow-through, secondary motion.
- **VFX:** particles, trails, impact frames, shader response, glow, decals, environmental reaction.
- **Audio:** transient/body/tail layers, pitch variation, material-aware sound, spatial audio, musical punctuation, silence.
- **Camera:** framing, impulse, shake, zoom, follow-through, controlled slow motion.
- **UI:** counters, combo display, progress reveal, contextual indicators, result recap.
- **Haptics:** optional and platform-appropriate tactile punctuation.
- **World response:** props, lights, surfaces, enemies, doors, or environment reacting to the event.

Choose channels according to the game's sensory language and accessibility needs. A strong event can be communicated through a few well-coordinated channels; every channel does not need to fire every time.

## Composition patterns

### A. Heavy impact
Anticipation or readable attack wind-up → clear contact → target recoil / hit confirmation → restrained hit stop or camera impulse if suitable → layered impact audio → visible damage or state change → short recovery.

Use when: weight, force, and successful contact matter.
Avoid when: constant interruptions would damage flow, precision, or rhythm.

### B. Fast movement / traversal
Readable movement cue → responsive animation → trail or environmental speed cue → camera framing that preserves route visibility → rhythmic audio → clear landing/arrival response.

Use when: speed and control are central.
Avoid: motion effects that obscure hazards or induce discomfort.

### C. Discovery
Foreshadowing or clue → attention cue → reveal → distinctive audio/visual identity → clear item/objective information → world or progression consequence → player regains control.

Use when: curiosity and significance matter.
Avoid: long unskippable reveals for routine discoveries.

### D. Combo / chain
First action confirmed → continuation window made legible → escalating but controlled feedback as chain grows → clear decay/break warning → satisfying chain completion → result or reward summary.

Use when: rhythm, skill expression, and maintaining a sequence matter.
Avoid: escalating effects so aggressively that they obscure the next action.

### E. Milestone / level-up
Milestone confirmed → brief celebration → explain what changed → reveal new capability/choice → optional continuation.
The reward should matter mechanically, expressively, narratively, or as recognition—not only visually.

### F. Failure / damage
Threat or failure cue → clear confirmation of loss/damage → explain cause when useful → preserve player orientation → recovery or next action.
Avoid humiliating, noisy, or needlessly prolonged failure feedback.

## Intensity and contrast
- Reserve the strongest effects for genuinely important events.
- Use quiet moments to make peak moments stand out.
- Avoid constant camera shake, full-screen flashes, loudness escalation, and particle saturation.
- Repetition should be varied carefully; preserve the identity of the event while avoiding mechanical sameness.
- Effects must not hide enemies, hazards, objectives, or important UI.

## Composition review questions
- Does the sequence communicate cause and effect?
- Is the most important cue dominant?
- Do the channels reinforce one another or compete?
- Does the sequence respect the game's pace?
- Is the payoff proportionate to the event?
- Can the player keep control or skip non-interactive presentation?
- Is there an accessible alternative for important information?
- Does the effect remain readable when many events happen together?
