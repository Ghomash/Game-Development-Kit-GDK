> Legacy V1 reference. For current workflow use [LocalAssetEngineV2.md](LocalAssetEngineV2.md).

# GDK Local Asset Intelligence Engine (v1)
Additive tool for installed local Ollama and qwen3-vl:4b-instruct. It reuses isolated rendering from the V3 extractor; no dependency on Asset Inventory APIs. Requires prior V3 phases 1–6. Do not copy the Library outputs into Assets or bind any VLM suggestion without existing Gateway validation.

## Install / run
1. Extract overlay into project root after V3; compare modified AGENTS.md / README / extractor against local changes. Unity 6000.6.4f1, graphics-enabled Edit Mode. Install Python dependencies: `python -m pip install -r Tools/VisualIntelligence/requirements.txt`.
2. Start local Ollama; verify `ollama list` shows qwen3-vl:4b-instruct.
3. Open Ghomash > GameKit > AI > Visual Intelligence > Local Asset Analyzer. Select Project folders, click Add selected Project folders to include/exclude. One existing Assets folder per line, recursive; exclusion always wins. No default included folder. Package rules use folder|name|type (longest matching root wins). Known GDK package rules are suggested when folders exist; customize them. Unmapped types remain unknown, folder-derived names are marked inferred. Package rules are context, not verified Asset Store metadata.
4. Choose limit (default 100 pilot; raise for a full selected folder). Generate selected previews; cancelable progress, cached if source/dependencies/pipeline/preview hashes match. Sprites use exact imported subobject IDs; when sprites exist the containing raw texture is not scanned separately. Texture, material sphere, static model prefab, UI prefab, and sampled particle prefab are supported. Standalone shaders, animation clips, audio and nonvisual assets are skipped in this version. Scripted effects/unsupported previews can fail; inspect receipts. Edit Mode prefab rendering is not a gameplay test; only scan trusted project assets. Excluded assets may be indirect rendering dependencies of included prefabs, but are not analyzed independently.
5. Click Analyze selected previews with Ollama (background Python process; no shell), or run CLI from project root. With default Python executable not on PATH, enter the full interpreter path. Only 127.0.0.1:11434 by default. No external upload support. Check `ollama_run.log`, `last_analysis.json`. To cancel a long run, use Ctrl+C in the CLI; valid completed records are committed after each asset. Repeat to resume with cache. Do not scan or change scope while a CLI process is active. The Editor does not persist the worker handle across domain reloads; use CLI for very long runs.
6. Search/export through CLI:
    python Tools/VisualIntelligence/local_asset_engine.py plan
    python Tools/VisualIntelligence/local_asset_engine.py analyze --model qwen3-vl:4b-instruct
    python Tools/VisualIntelligence/local_asset_engine.py search --query "gold coin reward" --category icon --top 10
    python Tools/VisualIntelligence/local_asset_engine.py search --query "shop" --package "GUI Kit Casual Game"
    python Tools/VisualIntelligence/local_asset_engine.py get --key GUID:LOCAL_ID
    python Tools/VisualIntelligence/local_asset_engine.py groups
    python Tools/VisualIntelligence/local_asset_engine.py export
Use --include and --exclude repeatedly to narrow the last scan without broadening it. --limit limits processed entries including cached entries. --force reanalyzes; --max-frames 1-6, --resolution 128-1024, --port for loopback. Default 3 selected frames at max dimension 640.
Unity batch executeMethod Ghomash.GameKit.Editor.GameKitVisualExtractor.RunLocalBatch -gdkLocalInclude "Assets/Some Package;Assets/Other" -gdkLocalExclude "Assets/Some Package/Demo" -gdkLocalLimit 100 -gdkLocalRulesFile PATH_TO_OPTIONAL_TEXT_RULES. Do not use -nographics. Existing V3 extractor remains available unchanged except partial-class declaration.

## Output
Library/GDKVisualIntelligence/local_assets/
- scan.json (selected scope, exact GUID/local ID, Unity facts, source/meta/dependency and preview SHA256, per-item status)
- previews/ (isolated editor renders and receipts)
- assets.sqlite3 (persistent model observations, cache keyed by input, model digest, prompt/schema, frames and resolution)
- assets.jsonl + groups.json + export_metadata.json (current exported selection; rerun export after scan/change; automatic after analyze)
- last_analysis.json / ollama_run.log (progress, failures)
Model request includes file_name, asset_name, folder_path, folder_segments, full path, package name/type/root and reason, asset type, dimensions, components and preview view/time. Model gets a JSON Schema and controlled category/subcategory vocabulary; schema, tag constraints, caption length and category compatibility are checked. Metadata-based hypotheses go into context_inferences, visual caption is separate, possible uses and confidence are unreviewed. Static view forces motion unknown. Model errors are not indexed. Source, meta and available dependency/preview hashes are checked before using records; Unity virtual package dependencies and runtime compatibility require live verification. Grouping by folder/package/category/style and inferred name family is distinct from verified relationships. Name-family inference can be wrong, not a proof of matching variants. Search is ranked English lexical/facet search, not an image embedding or MCP service. Prior phase 5 search remains separate. Exact identity returned is a candidate, not an approved role.
The default model uses local installed Ollama; cloud model names/remote flags are rejected. Verify Ollama itself is configured locally. No credentials or external endpoint required.

## Tests and scope of delivery
Run `python -m unittest discover -s Tools/VisualIntelligence -v`. The new tests use temporary assets and a fake loopback Ollama server to verify metadata and images sent, schema, cache, scope/exclusion, stale detection, search, groups and export. Unity Editor C# compilation, actual rendering and qwen3-vl inference are not tested in the development environment. The first 100-asset pilot should be reviewed manually; no accuracy claim. This first version provides folder scope, engine and CLI search; visual similarity indexing, full specialized prompt suite, editable review UI and MCP are future extensions.
