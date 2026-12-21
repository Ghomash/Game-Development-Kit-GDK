# Design Specification Generation

## Purpose
Turn a design idea into a clear, implementation-ready **design specification** without prescribing low-level code. The AI is responsible for figuring out technical implementation after inspecting the project, engine, existing systems, and constraints.

The specification describes intended behavior, player experience, rules, relationships, and acceptance conditions. It should not invent class names, APIs, exact code, or engine-specific architecture unless the user explicitly asks and the project has been inspected.

## Choose the right size
Do not create a full document for a small feature. Select the smallest useful specification:
- **Moment spec:** one interaction or short event.
- **Mechanic spec:** one mechanic and its rules.
- **Experience sequence spec:** a coordinated chain of feedback and emotional beats.
- **System spec:** a group of related mechanics, progression, or feedback rules.
- **Feature brief:** purpose, player value, scope, constraints, and acceptance conditions.

## Required sections

### 1. Intent
- Feature / mechanic name.
- Player problem or opportunity.
- Intended player experience and emotion.
- Genre and context.
- What is in scope and out of scope.

### 2. Player-facing behavior
- What the player can do or observe.
- Inputs or triggers, described at design level.
- Preconditions.
- What happens on success, failure, interruption, or invalid action.
- What the player can do next.

### 3. Rules and states
- Main states and meaningful transitions.
- Rules and conditions.
- Costs, rewards, limits, and consequences.
- Recovery, retry, undo, or cancellation behavior.
- Important edge cases.

Use a simple state list or state diagram when it makes behavior clearer. Do not invent unnecessary complexity.

### 4. Experience and feedback
- Intended emotional arc.
- Feedback sequence and role of each beat.
- Relevant Game Feel / Game Juice techniques.
- Visual, audio, camera, UI, haptic, and world-response ideas where appropriate.
- Priority and sensory hierarchy.
- Accessibility and comfort alternatives.
- What should remain quiet or unchanged.

### 5. Tuning considerations
List the variables that may need tuning and describe their design purpose. Use units only when they are meaningful and known. Mark unknown values as **to be tuned through prototype**, rather than inventing precise values.

Examples: response strength, timing window, combo decay, reward frequency, camera intensity, effect density, difficulty, and progression pace.

### 6. Dependencies and constraints
- Existing game systems or assets that may be relevant.
- Required information that must be inspected.
- Platform, performance, accessibility, and production constraints.
- Assumptions and unresolved questions.

For GDK/Unity work, verify actual project skills, APIs, assets, and package documentation before naming implementation dependencies.

### 7. Acceptance criteria
Write observable statements that can be checked in a playable build:
- The player can identify what triggered the event.
- The result is clear and consistent.
- The feedback does not obscure critical gameplay information.
- Repeated events remain readable and do not overwhelm the player.
- Failure and recovery paths behave as intended.
- Accessibility settings are respected where relevant.

### 8. Validation plan
- Smallest prototype needed.
- What to observe or ask players.
- What behavior or metric would support the design.
- What would indicate failure or need for revision.
- Known limitations of the test.

## Output template

```markdown
# [Feature / Mechanic] — Design Specification

## Intent
- Player problem:
- Intended experience:
- Genre/context:
- Scope:

## Player-facing behavior
- Player action / trigger:
- Preconditions:
- Success:
- Failure / interruption:
- Next player opportunity:

## Rules and states
- States:
- Transitions:
- Rules:
- Costs / rewards:
- Recovery:
- Edge cases:

## Experience composition
- Emotional arc:
- Sequence of beats:
- Game Feel / Game Juice:
- Feedback channels:
- Sensory priority:
- Accessibility / comfort:

## Tuning considerations
- Variable:
- Design purpose:
- Initial hypothesis or "to be tuned":

## Dependencies and constraints
- Verified dependencies:
- Items to inspect:
- Assumptions:
- Risks:

## Acceptance criteria
- [Observable criterion]

## Validation
- Prototype:
- Player observation:
- Success signal:
- Revision signal:
```

## Quality rules
- Be specific about player-visible behavior, not speculative about implementation internals.
- Separate requirements from suggestions.
- Label assumptions.
- Do not use fake precision.
- Do not turn every suggestion into a mandatory requirement.
- Keep the spec proportional to feature size.
- Make the result understandable to both a designer and an implementer.
