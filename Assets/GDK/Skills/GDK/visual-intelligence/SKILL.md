---
name: gdk-visual-intelligence
description: Retrieve evidence-backed graphics, validate Gateway roles and review actual Play Mode captures
inputs: Visual brief, target context, existing Gateway template and role, scene
outputs: Candidate search, live validation receipt, capture and quality report
risk: low
---
# Visual Intelligence
Read PackageDocs/VisualIntelligence/README.md, Retrieval.md, QualityGate.md. Search with visual_search.py using UI/world/VFX context and explicit technical filters. Inspect actual visual evidence; use existing Gateway validator, exact GUID/local ID, and reject reference-only assets. For composition, consult phase 4 recipes. Capture representative real Play Mode states; run quality evaluation, inspect screenshots, resolve errors and review warnings. Rerun after changes. Never report a source mockup, a model prediction, or Editor frame timing as actual device validation. Keep generated evidence in Library; do not auto-apply candidates or approve visual quality without review. Do not send project imagery externally without explicit consent.

## Local Asset Intelligence V2
Read LocalAssetEngineV2.md. Prefer local_asset_v2.py search --query ... --include-v3 for cumulative catalog plus legacy V3 candidates; use get/compose for grounded proposals. For a live role handoff call gdk_asset_gateway.py prepare with exact key/template/role and execute the existing Unity validator. Do not confuse human metadata review with role approval. Local stdio MCP is optional, scope-restricted. Do not transmit previews to a remote AI client without permission. Persistent queue only processes user-selected scan scope.

### Local Asset Intelligence V3
Read LocalAssetEngineV3.md. Use specialized analysis, package and families graph, scope-constrained search with --include-v3. Graph relationships and model evidence are inferred; validate exact identity and role in Unity.
