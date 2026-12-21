# Game feel & juice → event-driven GDK tasks

Identify one existing interaction and its actual outcome. Confirm responsiveness,
readability and fairness before effects. State the target feeling and baseline.
Define an event-feedback matrix: accepted/rejected event, authoritative state change,
feedback channels, timing, priority, intensity, overlap and cancellation behavior,
and reduced-motion/audio/haptic alternatives. Do not suggest reward effects for
failed actions. Limit simultaneous effects and avoid constant camera disruption.

Inspect existing feedback, audio, haptic and pooling components, DOTween and Feel
only if present. For each channel identify a verified API, scene/prefab and asset
reference; use Visual Intelligence or the current asset search workflow when
available. Avoid adding parallel AudioManager or feedback services.

Deliver a prioritized task list with exact inspected file references; separate
gameplay truth from visual effects. Bind feedback to real events rather than
button presses alone. Prevent double subscriptions, orphan tweens and pooled effects,
and clear state on pause, disable and scene reload. Test spam and concurrent events.
Compare baseline vs changed build for responsiveness, comprehension and audiovisual
coherence. Profile measured frame time on the intended device where possible.
Record what was tested and what remains a hypothesis, not a proven improvement.

Use Tools/GDKSkillRouter/task_template.json for implementation task records;
run validate_tasks.py on the completed JSON. A structural pass is not test evidence.
