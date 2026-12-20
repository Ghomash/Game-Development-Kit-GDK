# Install GDK Visual Intelligence V3 — phase 1 & 2

Baseline: GDK commit 8ffcdbd1 plus the V2 PackageDocs and visual CSV files. This is an overlay, not a Unity package or full repository. Back up or branch local changes. Extract archive into the root of your GDK project, compare any locally modified AGENTS.md or three PackageDocs before replacing them. Keep all bundled .meta files for new assets. No vendor asset/plugin files, scenes, packages, ProjectSettings or Runtime code are replaced.

The archive contains the previous V2 CSV dependencies and the new catalogs, scripts, docs, and tests. The separate atlas archive can be extracted into the project root and contains only generated source evidence under Library/GDKVisualIntelligence/atlas_source. The same data can be regenerated locally.

1. Run `python Tools/VisualIntelligence/visual_catalog.py validate` from project root. If source file hashes differ, rebuild from a refreshed V2 manifest/CSV; stale IDs must be confirmed in Unity.
2. Install Pillow if regenerating contact sheets (`python -m pip install -r Tools/VisualIntelligence/requirements.txt`).
3. Open the complete GDK Unity project. Allow scripts to compile. Use the menu Ghomash > GameKit > AI > Visual Intelligence > Extract Pilot.
4. Inspect the result and PNGs before running all assets. See the exact CLI invocation and acceptance checklist in Assets/GDK/Documentation/PackageDocs/VisualIntelligence/Extraction.md.
5. For actual Unity output run `python Tools/VisualIntelligence/visual_atlas.py unity`.

The Editor extractor was authored and statically reviewed, but this workspace has no Unity installation or complete imported project; no Unity compilation, particle rendering, shader test, responsive UI test or device benchmark is claimed. The offline source atlas is real source imagery, not runtime rendering.
