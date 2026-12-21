# Design Decision Engine

## Purpose
Help the AI remember relevant design possibilities and choose a suitable direction. This is a **qualitative reasoning guide**, not a rigid scoring algorithm, implementation recipe, or substitute for the AI's own judgment.

The AI should understand the player's problem first, then recall relevant techniques and explain why they fit. It should not mechanically apply every technique listed here.

## Decision sequence

### 1. Understand the intended experience
Identify:
- the player's current situation;
- what the player is trying to do;
- what the player should notice or understand;
- the intended feeling (for example: powerful, clever, curious, tense, safe, surprised, skillful, relieved);
- the genre, pace, camera, platform, and audience;
- what is currently weak or missing.

If the intended feeling conflicts with the genre or player promise, prioritize the player promise.

### 2. Name the actual design problem
Choose the closest description, or explain a different one:
- **Weak action:** the action itself lacks interest or meaningful choice.
- **Weak response:** the game reacts late, softly, or inconsistently.
- **Unclear result:** the player cannot tell what happened or why.
- **Low significance:** the player understands the event but does not care about it.
- **Flat emotion:** moments have similar intensity and no contrast.
- **Low anticipation:** an important event arrives without buildup.
- **Low satisfaction:** success has no clear confirmation or payoff.
- **Repetition:** the same action or presentation loses meaning.
- **Unfair challenge:** rules, danger, or failure cause are unclear.
- **Cognitive overload:** too many cues, choices, or demands compete.
- **Weak progression:** effort does not create visible capability, access, mastery, or expression.
- **Sensory fatigue:** effects, sound, motion, or UI are too intense or repetitive.

Do not mistake a presentation problem for a mechanics problem. More Game Juice cannot rescue an uninteresting core action.

### 3. Recall techniques by player need
Use the technique atlas and other references as memory prompts:
- **Power / impact:** anticipation, contact emphasis, hit stop, recoil, camera response, layered impact audio, material response.
- **Responsiveness / control:** input feedback, animation anticipation, buffering concepts, clear state transitions, immediate confirmation.
- **Speed / flow:** trails, camera framing, rhythmic audio, motion cues, readable obstacles, controlled time effects.
- **Discovery / curiosity:** environmental clues, progressive reveal, foreshadowing, spatial framing, sound cues, world-state reaction.
- **Achievement / mastery:** skill recognition, result recap, precision feedback, personal best, new capability, meaningful unlock.
- **Tension / danger:** telegraph, escalating cues, restricted information, pacing contrast, risk/reward choice, recovery beat.
- **Relief / safety:** clear completion, reduced sensory intensity, safe space, recovery, quiet audio/visual contrast.
- **Comedy / surprise:** timing, contrast, unexpected but understandable reaction, animation exaggeration, sound punctuation.
- **Clarity / learning:** staged introduction, contextual prompts, consistent visual language, immediate causal feedback.
- **Connection / cooperation:** complementary roles, shared goals, synchronized feedback, visible contribution.

### 4. Adapt to genre and context
The same technique can help one genre and harm another:
- Hit stop may strengthen a heavy action hit but disrupt a rhythm game or fast-flowing runner.
- Camera shake may add force in an action game but reduce comfort and precision in a platformer or racing game.
- Random rewards may add surprise to a low-stakes discovery loop but undermine trust in competitive or progression-heavy systems.
- Long reveal sequences may suit a major narrative discovery but interrupt a fast arcade loop.
- Strong UI celebration may suit a milestone but distract during active navigation.

Use genre playbooks as reminders, not rigid genre rules.

### 5. Choose a small coherent set
Prefer a few techniques that support the same player interpretation. Each chosen technique should have a clear role:
- prepare;
- direct attention;
- confirm;
- communicate consequence;
- amplify emotion;
- reward;
- transition to the next beat.

Avoid stacking techniques that all do the same job. If the event is already clear and satisfying, do not add more.

### 6. Explain the decision
For each recommendation briefly state:
- what player problem it addresses;
- why it fits the intended experience and genre;
- what the player should perceive;
- what it might damage or obscure;
- what alternative or lighter treatment could work.

### 7. Check the result
Ask whether the player can understand the event, feel its intended significance, and continue playing comfortably. Recommend a test if the answer is uncertain.

## Decision reminders
- Choose for meaning, not spectacle.
- A technique is optional, contextual, and replaceable.
- Game Juice amplifies a good action; it does not create depth by itself.
- Stronger is not always better; contrast often matters more than intensity.
- If the game needs calm, restraint is a design choice.
- Never claim a technique will create dopamine or guarantee fun.
