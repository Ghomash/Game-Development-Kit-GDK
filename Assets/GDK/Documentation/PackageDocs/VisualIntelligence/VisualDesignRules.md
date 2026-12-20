# Visual selection & design rules (Phase 1)

## Vocabulary and routing

| Intent | Candidate family | Gate before use |
|---|---|---|
| Reward feedback | GUI reward icon/panel + Epic Toon FX sparkle/confetti + AllIn1 shine | visible icon, appropriate scale, one-shot or explicit stop, confirmed shader |
| Damage feedback | AllIn1 hit flash + small impact | no persistent flashing; reset on reuse |
| Selection | Outline or contrasting panel | UI masks/Atlas UV and sprite padding |
| Disabled / locked | Greyscale + label or lock icon | distinguish status without color alone |
| World collectible | world-oriented sprite or prefab | not a GUI button, not reference screenshot |
| Purchase success | GUI confirmation + modest VFX | transaction remains GameKit service responsibility |
| Environmental effect | looping ambient particles | lifetime, bounds, sorting and pooling |
| Scene transition | fade/dissolve or animation | no destructive action from shader, verify clean reset |

These are design rules, not validated recipes. Do not copy entire vendor prefabs into a feature blindly; instantiate/variant in the owning feature and keep vendor content unchanged.

## GUI roles

Primary action clearly distinguished by size, contrast and position; secondary action quieter; destructive action uses label and visual cue; disabled state remains readable. Distinguish icon-only assets, cards/panels, 9-sliced backgrounds, decorative overlays, font atlases, and reference screenshots. Preserve aspect ratio. Evaluate readable text, hit area, layout anchors, Safe Area, portrait/landscape, RTL, and clipping in target device. Derive palette/spacing/typography from the chosen asset family and target design, not an arbitrary global token value. Pixel colors in catalog describe the source image, not guaranteed final render.

## VFX roles

Scale effect intensity to event importance: micro (tap), small (pickup), medium (ability), large (level-up), major (victory). Choose color, motion direction and time from actual preview; folder or name does not prove a motion. Preserve gameplay readout, avoid persistent occlusion and set intentional sorting. Loop only when lifecycle owns stop/pool reset. Verify on device with Frame Debugger/Profiler; particle max configured is not cost.

## Shader gates

Use supported variant for active pipeline and target renderer; inspect shader keywords and properties. Prefer minimal keyword set; test potential conflicts, masking, Sprite Atlas UV, alpha blending, color space and visual readability. Glow requires scene context/Bloom to establish halo. Avoid stacking unrelated effects and sharing a mutable material across distinct objects. Declared range is not a safe range. Reset properties and tweens after disable/pool. Performance is unknown until profiled.

## Composition policy

Start with visual purpose and target device, then select a consistent art family, choose technically valid candidates, inspect source or Unity previews, compose actual scene, and validate. Use visual evidence and explain any uncertainty. No automatic visual scoring or embedding engine exists in Phase 1/2.
