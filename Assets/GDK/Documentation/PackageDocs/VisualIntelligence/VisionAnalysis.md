# Phase 3 — Visual analysis

## Three evidence streams (do not merge blindly)

1. **Pixel measurement** from local source PNG: actual size; approximate 256px thumbnail alpha-visible bbox/fraction, quantized palette fractions and mean saturation. Measurements are deterministic, not visual captions. The VFX texture stream is separate and cannot describe the complete prefab.
2. **Assistant sample observations**: 40 inspected contact-sheet tiles (pages sprite_006 and sprite_007), with source hash, tile number, captions and uncertainty, in the optional evidence archive. These are genuine visual observations at contact-sheet resolution, not an Ollama run or human review.
3. **Provider VLM**: optional JSON-only model observations on exact source sprite/reference or successful Phase 2 Unity capture. Choose Ollama local or Chat Completions-compatible vision endpoint. No external API required by default. A remote endpoint requires explicit --allow-remote and HTTPS; images leave the machine. Check license/privacy before enabling it. Model name is configurable (use an installed vision-capable Qwen-VL model or another VLM; no fixed tag assumed).

## Commands from GDK root

```powershell
python Tools/VisualIntelligence/visual_vision.py measure
python Tools/VisualIntelligence/visual_vision.py plan --limit 1872
python Tools/VisualIntelligence/visual_vision.py analyze --provider ollama --endpoint http://127.0.0.1:11434 --model YOUR_INSTALLED_VISION_MODEL --package gui_kit --kind sprite --limit 10
```

With a local OpenAI-compatible server (server must accept vision input and JSON output):
```powershell
python Tools/VisualIntelligence/visual_vision.py analyze --provider openai-compatible --endpoint http://127.0.0.1:1234/v1 --model YOUR_INSTALLED_VISION_MODEL --package gui_kit --kind sprite --limit 10
```

For authenticated HTTPS endpoints, use --api-key-env GDK_VISION_API_KEY --allow-remote; set the secret in the environment, never command text or files. No API billing is initiated by the offline commands. No real provider model was installed/run in the development workspace. Both request paths are tested with a loopback HTTP stub, which only validates payload/schema, not model capability.

Run --package epic_toon_fx --kind vfx_prefab --evidence unity, or --package allin1 --evidence unity, only after using the updated Phase 2 extractor. Offset/limit apply after package/kind filters (not only successful evidence); --max-frames 1..8 controls image payload. A model sees frame timing/parameter metadata and the frame images, not full asset source. One coherent view sampled per record; no claim that unobserved frames or other angles are covered. Use bounded limits first, then larger batches. Force refresh with --force.

## Freshness and output

- All outputs are in Library/GDKVisualIntelligence/vision/. Pixel and model data are separate from the authoritative catalog and Gateway.
- measure writes pixel_measurements.jsonl + summary; plan reports ready/skipped, no model calls. analyze writes immutable-by-fingerprint observation JSON and last_run.json. Cached success is reused if model/provider, prompt, source hash, evidence and image hashes match. Force replaces only the matching observation. HTTP transient failures bounded retry; validation failure does not fabricate a record. No unsupported model/tool function call is executed.
- Updated Phase 2 captures source file and meta hashes plus hashes of locally accessible Unity dependency files (including pipeline asset dependencies). Old receipts lacking fingerprints are ineligible; re-extract. Package-cache-only dependencies, editor state, pipeline behavior and runtime changes are **not independently verified** offline.
- Model fields are validated for schema, size and enums; prohibited technical claims are excluded by prompt, but this is not a guarantee of factual correctness. All model observations remain unreviewed. Motion is forcibly unknown unless multiple timed E4 particle frames exist. Suggested roles are hypotheses, never new Unity metadata. Actual renderer settings/duration/loop/particle count remain Unity facts where recorded.
- Model cache identity uses configured model label/endpoint; if model weights behind the same alias change, use --force or a versioned model name.
- Full semantic coverage will require the user's model and Unity capture. Source-only VFX textures are not automatically passed off as complete prefab visual analysis.

## Verification

Run the tests and pilot in this order: offline measurements, plan, 10 sprites with local provider, visually check each JSON against original images, then updated Unity capture pilot, then analyze VFX and shaders. Check invalid responses fail, rerun with identical inputs to test cache. Test remote use only with permission.
