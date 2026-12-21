# GDK Visual Intelligence V3 — Phases 1–6

**Start here for visual tasks.** This is an evidence sidecar to the existing GameKit Asset Intelligence, not a second AssetCatalog, runtime dependency, or replacement for Gateway ranking.

## Data flow

1. Gateway/AssetManifest supplies exact GUID + local ID. Existing V2 CSV records snapshot that inventory.
2. `Tools/VisualIntelligence/visual_catalog.py build` validates GUIDs against source and emits JSONL, one record per identity. It does not import Unity or run a visual model.
3. `visual_atlas.py source` reads source PNGs and creates indexed contact sheets with identity mapping. A source pixel preview is not a Unity render.
4. `GameKitVisualExtractor.Run` resolves every identity using AssetDatabase, renders isolated previews and stores per-item evidence in `Library/GDKVisualIntelligence/unity/`.
5. `visual_atlas.py unity` assembles successful previews into indexed sheets. Check the original per-object record and frame before selection.
6. Phase 3: see [VisionAnalysis.md](VisionAnalysis.md). Local source measurements and optional VLM observations are recorded separately. Updated exporter hashes verify local source/dependency freshness.
7. Phase 4: see [RecipeLibrary.md](RecipeLibrary.md). Authored recipes have source-verified references and an Editor builder; live Unity compilation/playback remains untested.
8. Phase 5: [Retrieval.md](Retrieval.md) explains multilingual retrieval, palette matching, optional text embeddings and live Gateway validation.
9. Phase 6: [QualityGate.md](QualityGate.md) explains actual Play Mode captures, evidence checks, advisory review and iteration. Unity execution is pending.

10. Local Asset Intelligence V2: [LocalAssetEngineV2.md](LocalAssetEngineV2.md) — cumulative catalog, persistent jobs, adaptive analysis, hybrid search, reviews and local MCP. [V1 reference](LocalAssetEngine.md).

## Files

| File | Meaning |
|---|---|
| epic_toon_fx.jsonl | 695 prefab records inherited from V2, source GUID/hash verified; visual descriptions inferred |
| gui_kit.jsonl | 867 sprite, 177 prefab, 64 preview-reference records from V2; pixel stats inherited, not live render |
| shader_effects.jsonl | 69 declared keywords of the **base shader**, not 69 independent effects; modifiers are included |
| shader_properties.jsonl | All parsed base-shader properties, defaults and declared ranges |
| shader_variants.jsonl | Seven top-level shader variants, declared keywords and untested support status |
| summary.json | Source counts and provenance; never a runtime success report |
| EvidenceContract.md | Record schema, validity rules, evidence and caching |
| VisualDesignRules.md | Design vocabulary, selection, compatibility and validation rules |
| Extraction.md | CLI/menu usage and acceptance checks |
| VisionAnalysis.md | Phase 3 evidence, model adapter and CLI |
| RecipeLibrary.md | Phase 4 design system and recipe builder |
| Recipes/ | 142 authored recipes, 28 components and proposed tokens |

Package commercial version is unknown; source revision and hashes are recorded instead. All inherited local IDs must be confirmed in Unity. Editor previews use local output outside Assets to avoid importing thousands of generated PNGs. Keep source catalogs and their .meta files under Git; never commit generated Library output by default.

## Agent workflow

- Search by inferred role and visual tags, then inspect the indexed sheet for visual selection. A preview-reference image or font atlas is not a production sprite.
- Resolve the candidate by its original `guid:local_id`, not filename or image tile number. Use the existing Gateway role checker before binding it.
- Read `record.json` in the relevant preview directory; reject failed/partial/stale results rather than guessing.
- Choose actual target context (UI, world sprite, VFX), design and budget. If the graphics device is unavailable or a prefab needs a custom script, report this and ask for a targeted Unity run.
- For shader effects, `guid:KEYWORD` is a synthetic **effect identifier**, not a Unity object key; resolve the shader by GUID, the keyword by declaration and test a material instance.
- Never silently substitute a UI button sprite for a world collectible merely because the name matches.

## Local Asset Intelligence V3
See [LocalAssetEngineV3.md](LocalAssetEngineV3.md) for smart previews, specialist schemas, package knowledge, inferred asset families, dashboard and federated retrieval.
