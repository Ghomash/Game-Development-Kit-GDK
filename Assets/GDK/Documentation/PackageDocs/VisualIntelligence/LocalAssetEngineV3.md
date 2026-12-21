# Local Asset Intelligence 3.0
Upgrade overlay for Local Asset Intelligence V2 and Visual Intelligence V3 phases 1–6. Python entry remains `Tools/VisualIntelligence/local_asset_v2.py` for compatibility. No Unity runtime changes or automatic scene mutations.

## Install
Back up project and `Library/GDKVisualIntelligence/local_assets` (it contains SQLite and previews). Extract the ZIP at the project root, merging paths. Keep existing Visual Intelligence V3 files. Install Python dependencies from requirements.txt. Python 3.9+ required; Ollama local model `qwen3-vl:4b-instruct` must be installed. Existing V2 observations remain searchable; use regenerate/analysis to upgrade them to the new schema. Existing queued jobs without the specialist flag continue using the legacy route.

## Workflow
1. Unity: **Ghomash > GameKit > AI > Visual Intelligence > Local Asset Analyzer**. Select included/excluded folders, specify package mapping as `Assets/path|Package name|package_type`, and choose batch limit/offset. Generate previews (graphics-enabled Edit Mode), then Analyze.
2. V3 renders additional model angles; chooses nonblank, scored, view-diverse frames (same-view time sequence for particles/animation). The model receives square, neutral, padded, aspect-preserving previews; raw evidence stays unchanged. Standard images and measured quality receipts are stored with raw frame SHA-256. Warnings are heuristics, not proof; intentionally pink/small/flat art can be flagged.
3. Main structured caption/classification is followed by a type/category-specific JSON schema and prompt. Separate specialist fields are searchable and retained in records. On specialist failure the primary result is retained with a warning and retried on a later analysis. `--no-specialist` opts out. Qwen's visual guesses never become technical facts. UI/vfx/texture/material/animation/shader plus icon/character/creature/environment/tileset/weapon/default routes are supported. Standalone animation still needs a rig; custom VFX/Shader behavior not proven.
4. **Asset Knowledge Dashboard**: filter by folder, package, style, category, review; paged thumbnail grid/list, select a row, ping main source in Unity, prepare tag edits and explicitly save review. Switch on Include Visual Intelligence V3 for text search across both catalogs. Package knowledge and inferred families are clickable; selected relationships output contains edge annotations. Review and exact sub-asset ID remain distinct from Gateway approval.

## CLI (project root)
```sh
python Tools/VisualIntelligence/local_asset_v2.py analyze --model qwen3-vl:4b-instruct --specialist --max-frames 6
python Tools/VisualIntelligence/local_asset_v2.py search --query "gold coin" --include-v3 --top 24
python Tools/VisualIntelligence/local_asset_v2.py search --include Assets/MyArt --category icon --offset 24 --top 24
python Tools/VisualIntelligence/local_asset_v2.py packages --include Assets/MyArt
python Tools/VisualIntelligence/local_asset_v2.py groups
python Tools/VisualIntelligence/local_asset_v2.py graph --key GUID:LOCAL_ID
python Tools/VisualIntelligence/local_asset_v2.py knowledge
python Tools/VisualIntelligence/local_asset_v2.py export
```
Knowledge is a deterministic aggregation of registered assets and non-rejected fresh observations, not an AI claim about an entire package. Coverage, folder distribution, category/style/theme/tag histograms, likely uses, representatives and evidence are included. Unknown packages use folder-scoped identities. Groups are inferred via name, subject, style and visual similarity across packages plus existing exact-preview and variant heuristics. Dependency edges refer to files, not necessarily exact subobjects. Candidate comparisons are bounded and transitive groups may overmerge; all relationship edges remain unverified. Scoped graphs are refreshed on demand and persisted as SQL node/edge tables and JSON snapshots in `Library/GDKVisualIntelligence/local_assets/knowledge/`; back up that folder. Freshness checked before graph construction. No automatic deletion or modification of assets. Export contains graph edges that can reference package/group nodes; use knowledge snapshot for full node data.

V3 federation uses matching GUID/local ID, path and source/meta hashes, preserves both source records and uses rank fusion. Category/style/width filters require matching fresh local evidence for V3 assets; unclassified V3 assets are excluded by such filters. V3-only rows remain candidates; recipes remain separate identities. Combined retrieval uses existing V3 lexical ranking, not the optional V3 embedding index. Missing V3 data falls back with explicit warning. MCP supports scoped package_knowledge, asset_families, get_relationships and existing get/search tools. Gateway constraints remain unchanged.

## Validation / limitations
Python unit tests use fixtures/mocked Ollama. Unity compile, real previews, real Qwen and actual MCP client integration require testing on the target machine. No guarantee of semantic classification accuracy, complete package coverage, or graph correctness. No model weights included. No persistent incremental watcher redesign; standardization and graph rebuild remain bounded by existing scan workflow. No external service calls by analyzer.

Standard images use aspect-preserving scaling (nearest-neighbor for tiny inputs), not super-resolution. Preview quality is measured and flagged; automatic re-render of every unsuitable preview is not implemented. The browser's relationship view is an edge list; it is not a force-directed graph canvas. Package knowledge is an evidence-based aggregate and style/theme cohorts are suggested complementary sets, not validated design sets.
