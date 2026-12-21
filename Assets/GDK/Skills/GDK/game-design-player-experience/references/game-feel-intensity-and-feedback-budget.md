# Game Feel Intensity & Feedback Budget

## Purpose
Help the AI choose a proportionate amount of Game Feel and Game Juice. The goal is not maximum stimulation; it is readable, satisfying response that fits the event and the game's sensory identity.

## First test the action without juice
Before adding effects, ask:
- Does the input register when expected?
- Is the action itself understandable?
- Can the player tell whether it succeeded?
- Does the underlying mechanic feel good without presentation effects?
- Is the event tied to a real state change?

If the action is weak, late, inconsistent, or confusing, address the mechanic or feedback logic first. Do not hide a broken action beneath particles, shake, sound, or screen flash.

## Event tiers
Think in relative tiers rather than fixed universal values:

- **Subtle / routine:** ordinary movement, footfall, small UI response, common pickup. Usually one clear cue or a quiet combination.
- **Noticeable / meaningful:** regular hit, landing, successful interaction, objective progress. A small coordinated group of cues may help.
- **Major / exceptional:** critical hit, major discovery, boss event, death, level completion. Stronger composition may be justified, with clear priority and recovery.

Tier names and boundaries should fit the game. A quiet puzzle game and a chaotic action game should not share the same sensory scale.

## Feedback budget
- Start with a small number of channels and add only what improves readability or emotional meaning.
- Give every channel a distinct job: preparation, attention, confirmation, consequence, or payoff.
- Avoid multiple channels shouting the same message.
- Reserve strong camera movement, time interruption, flashes, and loud audio for events that deserve them.
- Aggregate or soften repeated events so rapid actions do not become overwhelming.
- Preserve the dominant gameplay cue when many events occur together.

## Timing and responsiveness
Game Juice should not make direct control feel unresponsive. Consider the relationship between animation, hit-stop, input buffering, UI motion, camera response, and simulation time. A presentation pause must not accidentally lose player input or leave timers and effects in inconsistent states.

## Visual integrity
Decorative deformation, squash and stretch, trails, flashes, and impact effects should not misrepresent collision, hitboxes, or authoritative game state. Keep gameplay-relevant geometry and visual embellishment conceptually distinct.

## Accessibility and comfort
Important outcomes must remain understandable with reduced motion, reduced flashing, camera shake disabled, haptics disabled, or sound muted. Offer appropriate controls for sensory intensity. Do not rely on color, sound, or camera motion as the sole carrier of critical information.

## Repetition and overlap
Consider what happens when the same event fires repeatedly or several effects overlap. The intended hierarchy should survive rapid combos, multiple simultaneous hits, scene changes, pause/resume, and interrupted animations.

## Review questions
- Is the event tier proportionate?
- Does each cue add information or feeling?
- Does the action still feel good without decorative effects?
- Can the player retain control?
- Does the result remain readable with accessibility reductions?
- Does the presentation remain stable under repetition and overlap?
