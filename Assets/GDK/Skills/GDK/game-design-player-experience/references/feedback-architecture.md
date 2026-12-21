# Feedback Architecture

## Intention → action → response → interpretation
A complete feedback loop answers: Did the game receive input? Was action valid? What changed? Why? What can player do next? Button-press acknowledgement is not action success; transaction cues wait for confirmed outcome.

## Event spec
Event ID and meaning; trigger/preconditions; success/failure/blocked outcomes; primary and supporting cues; visual/audio/haptic/UI/camera/world channels; onset/duration/cooldown/priority; concurrency/stacking/interruption; accessibility alternatives; performance fallback; acceptance tests.

## Priority
Critical: danger/essential instruction/irreversible result. High: major damage/objective completion/important unlock. Medium: ordinary interaction/progress. Low: decorative/ambient. Critical cues must not be masked.

## Channels
Visual uses shape, motion, position, iconography, text, contrast; never color alone. Audio uses distinct identity, priority, spatial cues and captions. Haptics are optional/platform-aware. UI updates authoritative state. Camera is restrained. World response makes consequences visible.

## Spam control
Aggregate counters, coalesce events, cap voices/particles, scale intensity with significance, avoid delayed feedback that breaks causality.

## Accessibility
Reduced motion/flash, independent audio, captions or visual equivalents, haptic toggle, contrast and UI scaling. Important warnings must be understandable without sound or color.

## Purchase example
Button press acknowledges input. Pending state prevents duplicate transaction. Success updates currency/inventory from authoritative result. Failure explains reason and next action. Test spam-click, double response, failure, reload, persistence.
