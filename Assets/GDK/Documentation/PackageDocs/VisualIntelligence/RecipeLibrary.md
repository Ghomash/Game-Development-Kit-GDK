# Phase 4 — Design & recipe library

## Inventory and contracts

Recipes/recipes.json is the editor-ready canonical file generated from Tools/VisualIntelligence/visual_recipes.py. JSONL per kind provides convenient agent retrieval (not a parallel catalog). 45 shader presets, 42 two-layer VFX compositions, 25 UI layouts and 30 cross-package event scaffolds. Each recipe uses verified source identity (asset GUID, local ID, path, source/meta hash), or declared base-shader keyword with explicit properties. All recipes are authored starting points, not render-verified defaults or polished game UI.

| Record | Data and output |
|---|---|
| shader | material keyword/float/texture values, optional float animation, reset, notes; generated Material + Presentation prefab with empty SpriteRenderer for user to assign own world sprite |
| vfx | two exact prefab keys, relative delay, bounded duration, scale/offset; generated inactive particle wrappers and player |
| ui | normalized anchor rectangles and visual roles, explicitly named bindings, actual sprite sources, labels; generated portrait Canvas with safe area, preview font, buttons without handlers |
| cross | references one of each above, event ordering, separate world-VFX layer and optional world-renderer shader target; generated Material + UI/VFX scaffold |
| components.json | 28 actual source component candidates (source measurement, 9-slice hints, proposed role) |
| design_tokens.json | measured source palette samples plus **proposed** spacing/typography, not official vendor tokens |

The compositions target casual mobile presentation. Select role and art style intentionally. Do not equate name matching, source measurement, or an authored material setting with Unity compatibility.

## Build and validate

```powershell
python Tools/VisualIntelligence/visual_recipes.py build
python Tools/VisualIntelligence/visual_recipes.py validate
python Tools/VisualIntelligence/design_system.py
python Tools/VisualIntelligence/recipe_preview.py
```

Preview output is in Library/GDKVisualIntelligence/recipe_previews (25 offline mockups using actual source sprites and approximate 9-slicing); these are design sketches, *not Unity screenshots*. Runtime font, safe area, layout and alpha may differ. The cards use sample icons/labels; replace with actual game data.

**Unity menu:** Ghomash > GameKit > AI > Visual Intelligence > Recipe Builder. Choose ID then Build new recipe. Builds under Assets/GameKit/AI/VisualRecipes with a unique folder, never overwriting existing output. All generated files have a receipt. No vendor asset is changed; generated VFX clones disable custom MonoBehaviours for the scaffold and may not replicate scripted effects. UI controls are intentionally unbound and require project input/event system. A preview scene is closed in finally; check active scene/Console during pilot. No generated Unity assets are prepackaged because Unity has not been run here.

Unity CLI connected Editor code:
```csharp
Ghomash.GameKit.Editor.GameKitVisualRecipeBuilder.Build("cross.coin_collected");
```

Unity executable equivalent:
```powershell
$Unity = "C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe"
& $Unity -batchmode -projectPath (Get-Location).Path -executeMethod Ghomash.GameKit.Editor.GameKitVisualRecipeBuilder.BuildBatch -gdkRecipe cross.coin_collected -logFile "recipe-build.log"
```

## Explicit GameKit connection

Instantiate the generated Presentation prefab in the feature scene. Assign the actual data/handlers to the named UI slots, use the project's UI EventSystem, replace legacy font with target TMP/RTL as needed. Place VFX world layer at the actual event position and verify camera/sorting. For a shader-only recipe, assign a world Sprite to its placeholder SpriteRenderer. For a cross recipe, bind the actual target SpriteRenderer using VisualRecipePlayback.BindRenderer(renderer) (do not blindly assign to UI Image). Runtime animation creates a private material instance and restores the original on Stop/disable. VFX layers use stop/clear and timed deactivation; durations are design caps, not measured lifetime. Use a single owner per renderer; don't stack independent feedback controllers on the same target.

```csharp
// Only after the authoritative GameKit event succeeded:
presentation.BindRenderer(worldItemRenderer); // optional for shader, never a UI Image
presentation.Play();
// When returning to pool / leaving scene:
presentation.Stop();
```

Invoke Play via event code or context menu in Play Mode. DOTween/Feel are not mandatory dependencies of this scaffold; connect existing FeedbackCue/FeelService or DOTween at the owning game event if needed. No invented service APIs, no purchase or reward mutations in presentation code. Cross recipe event values are illustrative design hooks, not actual installed event IDs. Final shader animation value persists until Stop; caller owns object visibility/destruction after dissolve. For repeated triggers, Stop resets previous effects. UI progress bars and grids are visual placeholders (not sliders or data-driven list logic).

## Acceptance gate

1. Compile actual target Unity version; build one shader, VFX, UI and cross recipe in Edit Mode. Verify generated prefab/material and receipt, no vendor edits. Build same ID twice: outputs separate. Unsupported shader or missing source identity should fail, not substitute.
2. In Play Mode instantiate prefab, assign target Sprite, bind actual UI action/state, supply EventSystem/camera; call Play/Stop repeatedly and while disabling/pooling. Confirm material resets, no shared material mutation, effects are stopped.
3. Validate UI at portrait aspect ratios, safe area, text scale, localization/RTL, button behavior; actual landscape needs redesign or adaptation. Compare offline composition and live output. Verify scripted particles, lighting, sorting and geometry.
4. Profile Android and check reduced motion/accessibility as appropriate. No automatic quality gate, semantic retrieval/reranking or performance claim yet (later phases).
