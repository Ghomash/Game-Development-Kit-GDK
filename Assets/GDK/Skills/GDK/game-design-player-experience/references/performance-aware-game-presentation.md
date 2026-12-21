# Performance-Aware Game Presentation

## Purpose
Remind the designer that visual and audio ambition must fit the target platform and the actual performance characteristics of the game.

## Measure before cutting
Do not assume that particles, shaders, audio voices, animation, UI, or draw calls are the bottleneck. Use profiling and project evidence to identify whether the workload is CPU-bound, GPU-bound, memory-bound, bandwidth-bound, or affected by garbage collection, loading, or synchronization.

## Preserve the player-facing intent
When presentation is too expensive, identify what the player must still perceive:
- impact and timing;
- direction and speed;
- material or state change;
- danger and priority;
- reward significance;
- environmental mood.

Then consider cheaper ways to preserve that information and feeling.

## Common design trade-offs
- Reduce simultaneous particles or shorten their lifetime while preserving the key burst.
- Reuse or simplify repeated visual elements where appropriate.
- Use level-of-detail or distance-based presentation for non-critical effects.
- Limit overlapping audio voices and prioritize important cues.
- Avoid expensive full-screen effects when a localized cue communicates the same event.
- Keep critical UI and feedback responsive when decorative effects are reduced.

## Device and scalability fit
Consider the weakest supported target, screen resolution, aspect ratio, thermal limits, input latency, audio hardware, and accessibility settings. A visual treatment that works on a desktop monitor may be unreadable or expensive on a mobile device.

## Do not optimize away meaning
A performance change is successful only if it preserves the intended player-facing information and feel while improving measured performance.

## Output reminder
State the measured bottleneck if known, the experience that must be preserved, the trade-off, and the evidence required to confirm the improvement.
