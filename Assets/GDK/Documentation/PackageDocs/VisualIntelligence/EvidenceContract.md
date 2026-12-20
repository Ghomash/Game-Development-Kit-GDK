# Visual evidence contract

## Catalog schema (version 3)

Common fields: package, package_version (nullable), source_revision, path, guid, object_key, kind, source_sha256, meta_sha256, visual_evidence, render_status. V2 catalog rows additionally include local_id (string avoids 64-bit JSON precision loss), name, family/subfamily, inferred semantic tags, controlled heuristic role/motion tags and suggested role, dimension/loop hints, dependency paths/components inherited from V2, existing review, pixel statistics and production_candidate. Source SHA256 is direct file content, not a transitive dependency hash. A path/GUID match alone does not confirm the local ID.

Shader rows use a synthetic key GUID:KEYWORD; properties list name, type, default_source and declared range where parsed; sweep values are 25/50/75% of the declared numeric range, **not safe or optimal application values**. Unmapped modifiers are default-only. Parent keyword suggestions are explicit best-effort, not a complete compatibility matrix.

## Evidence distinctions

| Level | Allowed claim |
|---|---|
| E0 | Name/path/source code inference only; not observed effect |
| E1 | Vendor documentation claim, verify version |
| E2 | Source texture pixels or material/parser metadata; no runtime claim |
| E3 | Editor preview screenshot of a specific sprite, UI prefab or shader configuration |
| E4 | Editor simulation sampled in time; not gameplay playback |
| E5 | Play Mode/device validation with test receipt; **not produced by this extractor** |

Evidence is per observation rather than a blanket score. Static source pixels cannot prove compatibility, motion, role, or style suitability. Vision semantic tags are inferred until independently reviewed. A screenshot cannot prove correct rendering in a game scene. Mark missing values unknown, never zero or false by default.

## Editor records

Each object gets its own directory (colon replaced by underscore) and `record.json` with key, source path, kind, Unity version, pipeline, dependency hash (including pipeline asset hash), catalog hash, profile, status (success/partial/failed), evidence and message. Each frame has relative file, view, time in seconds, parameter/value, particle count and approximate non-background fraction; the heuristic is not image quality scoring. A successful record requires at least one nonblank-looking frame; magenta, clipping, style, texture mismatch and compatibility still require visual review. A failed/partial result is not reused as a success.

The tool resumes by dependency hash, profile, Unity version, pipeline, catalog hash and frame existence. Rerun with force for changes in external graphics configuration, camera behavior or suspected corruption. Frame bytes are not hashed; current cache does not detect a corrupt-but-present PNG. Source validation is independent; regenerate after changes to CSV or assets. Runtime results are separate so a source refresh cannot silently promote claims. Review before sharing visual evidence; asset licenses may restrict redistribution.

## Limitations

Static UI disables unrelated MonoBehaviours on a clone and uses world-space canvas; complex UI/particle scripts, layout variants, fonts and dynamic states may differ from Play Mode. VFX uses fixed seeds, static camera views, sampled particle simulation up to 8 seconds; scripted emitters, external sub-emitters/trails and renderer bounds may require real scene testing. Shader sweeps use synthetic geometry and deterministic noise, no guaranteed texture-specific appearance, animated timeline, post-processing, lighting or device performance. No claim of URP compatibility unless actual run and visual review pass.
