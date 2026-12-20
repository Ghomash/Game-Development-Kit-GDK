# GDK Local Asset Intelligence V2
Requires Visual Intelligence V3 Phases 1–6. This upgrade contains the V1 engine and updated Unity scripts. It does not replace the GameKit asset manifest, role validator, recipe builder or Quality Gate.

## Install / pilot (Windows project root)
1. Back up or commit local changes before extracting. Merge AGENTS.md, README and existing Skill if locally edited.
2. Run `python -m pip install -r Tools/VisualIntelligence/requirements.txt`; start local Ollama and verify `ollama list` contains qwen3-vl:4b-instruct.
3. In Unity 6000.6.4f1 use **Ghomash > GameKit > AI > Visual Intelligence > Local Asset Analyzer**. Select explicit folders/exclusions; choose 100 first, offset 0. Package rules are folder|name|type (unknown remains unknown). Generate selected previews; Analyze selected previews starts V2 Python. Do not use -nographics. Only trusted assets should be preview-instantiated.
4. Use **Asset Knowledge Dashboard** (same menu) for persistent job IDs, status, work/recover, pause, resume, retry, cancel, reprioritize, search, preview, review and export. Resume sets queued; then Work. Pause/cancel take effect **between assets**; an in-flight call can finish. Unity reload can lose process handle but not the DB job. Do not launch redundant workers; a cross-process SQLite lock serializes Ollama workers.
5. Increase offset for further preview batches (or limit for full scope). Cached preview receipts are reused when hashes and renderer profile match. Scan history is preserved so later scans of other folders do not discard prior discoveries. The scan step remains synchronous/cancelable. An opt-in **Auto rescan & analyze on asset import** toggle watches project asset imports while the Local Asset Analyzer window is open; it rescans only configured folders using preview cache and stops on a limited/failed scan. It is off by default, does not persist across domain reload, and should not be used concurrently with CLI workers. It is not a background OS service.

## Global catalog and scopes
V2 uses `Library/GDKVisualIntelligence/local_assets/catalog_v2.sqlite3`, independent of V1 assets.sqlite3. It imports fresh V1 analysis records once without deleting them, imports current scan and immutable scan history, and retains observations across package scans. New failed/stale records do not become eligible. Missing/deleted/moved sources are filtered by hash checks; batch rescan refreshes actual Unity identity. No deletion of old analysis history occurs. A search defaults to all known local assets; --include / --exclude narrow search. Enqueue only reads the last explicitly selected scope from Unity; exclusions always win. Selection of folders is not authorization to send assets outside the machine. The Library directory is a Unity cache and may be erased; back up the DB and preview/evidence directory when preserving a knowledge base, with editors/workers closed.

## CLI (project root)
    python Tools/VisualIntelligence/local_asset_v2.py register
    python Tools/VisualIntelligence/local_asset_v2.py plan
    python Tools/VisualIntelligence/local_asset_v2.py enqueue --blind adaptive
    python Tools/VisualIntelligence/local_asset_v2.py work --job JOB_ID
    python Tools/VisualIntelligence/local_asset_v2.py status
    python Tools/VisualIntelligence/local_asset_v2.py pause --job JOB_ID
    python Tools/VisualIntelligence/local_asset_v2.py resume --job JOB_ID
    python Tools/VisualIntelligence/local_asset_v2.py retry --job JOB_ID
    python Tools/VisualIntelligence/local_asset_v2.py cancel --job JOB_ID
    python Tools/VisualIntelligence/local_asset_v2.py prioritize --job JOB_ID --key GUID:LOCAL_ID --priority 20
    python Tools/VisualIntelligence/local_asset_v2.py search --query "سکه طلایی" --category icon
    python Tools/VisualIntelligence/local_asset_v2.py search --query "reward coin" --include-v3
    python Tools/VisualIntelligence/local_asset_v2.py get --key GUID:LOCAL_ID
    python Tools/VisualIntelligence/local_asset_v2.py search --reference PATH_TO_IMAGE
    python Tools/VisualIntelligence/local_asset_v2.py similar --key GUID:LOCAL_ID
    python Tools/VisualIntelligence/local_asset_v2.py relationships
    python Tools/VisualIntelligence/local_asset_v2.py compose --query "fantasy reward" --roles ui,icon,prop,vfx
    python Tools/VisualIntelligence/local_asset_v2.py export
    python Tools/VisualIntelligence/local_asset_v2.py review --key GUID:LOCAL_ID --verdict approve --reviewer NAME --patch PATCH_JSON
The patch is a JSON object of observation fields only, e.g. {"tags":["coin","currency"]}. Human corrections are stored separately and bound to item hash. Approval additionally binds to model observation hash; reanalysis with changed output requires reapproval. Reject is excluded from retrieval; inspection remains possible. Approval is not technical role validation.
`analyze` enqueues and runs in one command. --limit at enqueue limits selected items; --limit at work limits processed tasks. Repeat work for interrupted jobs. Use --force for reanalysis, --blind never/adaptive/always; adaptive calls independent image-only pass for uncertainty/low confidence. The model sees name, folder, package and exact technical metadata as context, not ground truth. If category/subject disagree, preserve both and mark review; image-only pass becomes effective observation, not verified truth. Preview quality flags (magenta/flat) are heuristic. Time sampling uses same-view frames for motion, default one frame for simple assets, up to 6 for timed media. Shader default-material sphere preview and imported animation same-file rig preview are new; standalone .anim without a compatible rig intentionally fails rather than fabricating. Actual pipeline rendering, animation compatibility and scripted effects must be checked in Unity.

## Hybrid retrieval
Multilingual lexical aliases (shared with V3), FTS5 when available, metadata facets, optional local Ollama text embeddings, measured RGB histogram/dHash, optional CLIP image embeddings. Scores are ranking signals, not probabilities. Only already-indexed matching model/digest vectors are used; unembedded/stale records have no vector component. Unified --include-v3 combines source ranks via reciprocal rank fusion, deduplicates identity, preserves V3 recipes and excludes V3 references by default. Local visual category/style filters are not assumed for V3. V3 retrieval remains usable separately. Results require live Gateway validation. FTS and descriptors simplify search; no approximate-nearest-neighbor vector index or large-scale throughput claim.
    python Tools/VisualIntelligence/local_asset_v2.py embed --embedding-model YOUR_INSTALLED_OLLAMA_EMBED_MODEL
    python Tools/VisualIntelligence/local_asset_v2.py search --query "economic success reward" --embedding-model YOUR_INSTALLED_OLLAMA_EMBED_MODEL
Optional actual image embeddings: install compatible torch and open_clip_torch separately, and furnish a **trusted** local OpenCLIP checkpoint for the architecture; no model downloads by the tool. PyTorch checkpoints from unknown sources may be unsafe. Default CPU, choose --clip-device cuda only if available.
    python Tools/VisualIntelligence/local_asset_v2.py image-embed --clip-weights PATH_TO_LOCAL_CHECKPOINT --clip-architecture ViT-B-32
    python Tools/VisualIntelligence/local_asset_v2.py search --reference PATH_TO_IMAGE --clip-weights PATH_TO_LOCAL_CHECKPOINT --clip-architecture ViT-B-32
Pixel descriptor search works without CLIP. Optional CLIP integration was tested with an injected fake encoder only, not a real checkpoint. Relationships include same family, name-based color/state/size variants, identical preview hash, dependency-file edges, and bounded same-folder visual/complementary suggestions. All inferred relations are labeled; preview duplicates do not prove equal Unity assets. Asset Set Composer proposes slots and gives style/theme/package matching bonuses, not automated GameObject placement.
Outputs: global_assets.jsonl, global_relationships.json, global_export_metadata.json (fresh scoped candidates; call export after reviews). V1 outputs remain legacy.

## Agent interface
Run `python Tools/VisualIntelligence/gdk_asset_gateway.py serve` as a local stdio MCP server. Example generic configuration:
    {"mcpServers":{"gdk-visual":{"command":"python","args":["ABSOLUTE_PROJECT_PATH/Tools/VisualIntelligence/gdk_asset_gateway.py","serve","--root","ABSOLUTE_PROJECT_PATH"]}}}
Use the configuration format required by the actual MCP client. --include / --exclude restrict server asset scope; restricted mode disables V3/recipe/job listings to prevent scope expansion. Nine read-oriented tools: search, get, get_preview, similar, relationships, compose, recipes, workflow and status. get_preview returns the image to the requesting client; do not call it with cloud-connected AI without permission to send project imagery. MCP server cannot mutate scenes, run arbitrary commands, initiate analysis or approve an asset. JSON-RPC stdio tested with fixture and local process, not Freebuff/OpenCode clients.
After selecting exact key, explicitly prepare live validation:
    python Tools/VisualIntelligence/gdk_asset_gateway.py prepare --key GUID:LOCAL_ID --template ID --role ID
This writes compatible V3 last_search.json only for exact matching existing Gateway manifest identity, supported kind and non-rejected local record. Then Unity **Validate Last Search** (or existing ValidateBatch), inspect receipt, use real Gateway plan/apply and Play Mode Quality Gate. No role is marked valid by Python.

## Pilot and validation
    python -m unittest discover -s Tools/VisualIntelligence -v
    python Tools/VisualIntelligence/local_asset_v2.py benchmark-template --limit 150
Copy benchmark_labels_template.json; fill human ground truth subject/category/query and optional hallucination true/false. Model prediction is separate; don't copy it as truth. Unfilled rows excluded.
    python Tools/VisualIntelligence/local_asset_v2.py benchmark --labels PATH_TO_FILLED_LABELS.json
Reports category accuracy, subject token-overlap proxy, hit@5, schema-valid count, human-annotated hallucination rate and mean successful processing seconds. No real model accuracy or runtime performance claimed. Unity C# compile, actual Qwen/Ollama, CLIP checkpoint, end-to-end Gateway role validation, mobile and third-party MCP clients require local verification. See bundled test report. Current code uses one local Ollama worker, not a GPU resource scheduler; automatic rescans require the explicitly enabled Editor watch and do not persist across reload.
