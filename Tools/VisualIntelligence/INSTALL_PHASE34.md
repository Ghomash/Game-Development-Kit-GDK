# Install Phase 3 & 4 overlay

Requires GDK Visual Intelligence V3 Phase 1–2 and the same base sources (commit 8ffcdbd1 + V2 docs catalog). Extract this archive into the real GDK project root. Compare local edits to AGENTS.md, VisualIntelligence/README.md and GameKitVisualExtractor.cs before replacing them. Do not copy this sparse development workspace as a full Unity project. Existing Runtime/Graphics folder metadata from base repository should stay unchanged. New script and document .meta files are included.

The optional Evidence archive has regenerated pixel measurements, 40 assistant atlas observations, source-only planned availability, and 25 UI mockups + overview. Extract into the root; generated files land in Library/GDKVisualIntelligence. It is not a set of runtime Unity assets.

1. Install the existing Pillow requirement. Validate catalog and recipes from project root:
   python Tools/VisualIntelligence/visual_catalog.py validate
   python Tools/VisualIntelligence/visual_recipes.py validate
   python -m unittest discover -s Tools/VisualIntelligence -v
2. Read VisionAnalysis.md and RecipeLibrary.md in Assets/GDK/Documentation/PackageDocs/VisualIntelligence.
3. For Vision run measure/plan locally, then connect a chosen installed vision model (no real VLM call in this development environment). For prefab/Shader run the updated Phase 2 extractor first; old records without file fingerprint are ineligible.
4. Open actual Unity project; let compile. Use the Recipe Builder menu or executeMethod. Build samples and verify as documented. Generated output is under Assets/GameKit/AI/VisualRecipes; no generated prefab is included because the Editor was unavailable.
5. Link generated visuals to actual GameKit game events and validate repeated feedback, reset, UI bindings, target render pipeline and mobile behavior. Do not use prototype labels, effects or material presets unreviewed in release.

The new runtime presentation helpers are additive only, no modifications to existing GameKit runtime systems or vendor assets. No GitHub push performed. Model provider adapter tested against fake loopback service only; actual local model integration and Unity compilation/Play Mode remain to be tested.
