# Runtime Audit v1.2

## Corrections applied

- A delivered pea is consumed by a target and cannot score against multiple targets.
- Saved pea count now drives the score and star calculations.
- Spawn count is independent from the active pea list.
- Failed runs close the replay recording.
- Construction metrics are passed into the runtime score calculation.
- Star ratings are calculated from time, length, pieces and survival.
- One-way wall colliders are linked to PlatformEffector2D.
- All 30 levels receive explicit spawn and target layouts.

## Static verification

All GDK C# files have balanced braces and the package includes the generated scene tool, validation tool and runtime systems.

Unity Editor compilation and device builds still require execution in Unity 2022.1 because the current environment does not contain the Unity Editor.
