# Expanded Technique Catalog — 60 Practical Techniques

Use these as a searchable toolbox. For every choice, explain the player problem, trigger, intended perception, trade-off, accessibility option, and test. Do not apply a technique merely because it exists.

## Control, movement, and responsiveness
1. Input latency budget — measure physical input to visible response; optimize before adding polish.
2. Input buffering — retain a valid early input for a designed window; avoid buffering unintended actions.
3. Coyote time — brief grace after leaving a ledge; tune to movement speed and jump arc.
4. Jump forgiveness — support variable jump height or forgiving input windows where genre-appropriate.
5. Acceleration curve — tune ramp-up to express weight or agility.
6. Deceleration/friction — communicate momentum while preserving predictable stopping.
7. Turn anticipation — orient pose/camera before a sharp change without delaying control.
8. Landing recovery — communicate weight; avoid excessive lockout.
9. Aim assist — compensate for input limitations while preserving player agency.
10. Animation cancel windows — align animation freedom with combat balance and readability.

## Animation and physicality
11. Anticipation — prepare the eye for an important action.
12. Follow-through — carry motion beyond the primary pose.
13. Overlap — let secondary parts settle at different times.
14. Squash and stretch — convey elasticity, force, or impact.
15. Overshoot and settle — create a responsive finish.
16. Recoil — communicate direction and magnitude of force.
17. Secondary motion — add life to hair, cloth, accessories, or props.
18. Pose silhouette — keep intent readable at gameplay scale.
19. Animation blending — prevent abrupt state changes and foot sliding.
20. Procedural motion — generate motion where it improves responsiveness or variation.

## Impact, camera, and time
21. Hit stop — brief pause on confirmed impact; too much makes controls feel sluggish.
22. Impact frame — accentuate contact with a readable pose/frame.
23. Screen shake — small controlled displacement; offer toggle/reduction.
24. Camera impulse — short event-driven camera response.
25. Camera anticipation — subtly lead player movement or incoming action.
26. Camera damping — reduce jitter while preserving responsiveness.
27. Slow motion — reserve for rare, meaningful beats; preserve player control and skip option.
28. Time dilation — alter local/global time for a clear mechanic; avoid confusing physics.
29. Motion blur — communicate speed only if it does not reduce readability.
30. Framing punch — brief composition change to focus attention without hiding threats.

## Visual and material feedback
31. Particle burst — punctuate collection/impact/completion; cap count and lifetime.
32. Motion trail — communicate direction and speed.
33. Shader flash — confirm a state change; avoid repeated full-white flashing.
34. Outline/highlight — communicate targetability or selection consistently.
35. Glow — draw attention to meaningful interactables; avoid making everything glow.
36. Dissolve/reveal — communicate spawn, discovery, or transition.
37. Material response — distinguish wood, metal, stone, shield, and other surfaces.
38. Decal/impact mark — leave persistent evidence of action where useful.
39. Environmental reaction — make world objects respond to player actions.
40. Layered parallax — communicate depth and movement without confusing collision space.

## Audio and music
41. Transient/body/tail layering — give impacts definition and weight.
42. Surface-aware sound — align sound with material and action.
43. Pitch/variant variation — reduce repetition while preventing volume spikes.
44. Voice limiting — prevent sound spam during rapid events.
45. Priority mixing — keep critical cues audible.
46. Ducking — create space for important events or dialogue.
47. Spatial audio — communicate source and direction.
48. Musical punctuation — mark milestones or transitions.
49. Adaptive layers — reflect state/intensity with controlled transitions.
50. Strategic silence — create contrast and let the next cue matter.

## UI, reward, and tactile
51. Animated counter — show a state update clearly.
52. Pickup-to-HUD travel — visually connect world pickup to inventory result.
53. Combo meter — show chain state and decay transparently.
54. Progress reveal — expose progress at meaningful milestones, not every frame.
55. Reward choice reveal — show distinct options and consequences before selection.
56. Contextual prompt — appear only when relevant and actionable.
57. Haptic punctuation — short optional pulse for meaningful events.
58. Captioned sound cue — provide visual equivalent for important audio.
59. Result recap — summarize score, mastery, and next opportunity.
60. Quick retry — remove avoidable downtime after failure.

## Anti-patterns
Constant screen shake, full-screen flashes for ordinary actions, every object glowing, repeated loud reward sounds, unskippable reward animations, fake near-misses, and feedback that hides hazards are not polish; they are design defects.
