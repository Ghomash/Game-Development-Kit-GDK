# Phase 5 — Intelligent retrieval
The local index rebuilds from source-verified catalog, exact manifest keys and validated recipes; stale records are excluded. Source pixel evidence and unreviewed model observations are separate. Search returns candidates, never writes Gateway selection or project assets.

From project root:
    python Tools/VisualIntelligence/visual_search.py build
    python Tools/VisualIntelligence/visual_search.py search --query "سکه طلایی دریافت پاداش" --context ui --kind sprite --limit 8
    python Tools/VisualIntelligence/visual_search.py search --query "blue button" --kind sprite --color blue --require-color
    python Tools/VisualIntelligence/visual_search.py search --query "water ripple" --context vfx --loop any
    python Tools/VisualIntelligence/visual_search.py search --query "reward popup" --kind recipe_ui
Add --reference PATH to compare measured source palettes, not geometry or image embeddings. Optional --platform, --dimension, --loop reject unknown technical capabilities. --include-reference permits reference-only images; they cannot be bound. --context world allows content-domain sprites, not GUI assets. English/Persian keyword synonyms are limited, not a translation model.
Optional semantic text embeddings (choose an installed model):
    python Tools/VisualIntelligence/visual_search.py embed --model YOUR_EMBEDDING_MODEL
    python Tools/VisualIntelligence/visual_search.py search --query "protective magical effect" --model YOUR_EMBEDDING_MODEL
Ollama default loopback; OpenAI-compatible /embeddings with --provider openai-compatible --endpoint BASE_URL. External HTTPS requires explicit --allow-remote. Text metadata may leave the device. Cache is keyed by model, provider, index fingerprint and record text hash. No bundled model or real provider run.
Supply --template ID --role ID together (use existing Gateway role IDs). Then Unity Edit Mode menu Ghomash/GDK/QA & Validation/Assets/Validate Last Visual Search, or executeMethod Ghomash.GameKit.Editor.GameKitVisualSearchValidator.ValidateBatch. See Library/GDKVisualIntelligence/retrieval/last_search.json and last_validation.json. Only gateway_role_pass proves live Gateway role/identity eligibility; identity_pass_only does not. Search output hash binds the receipt. Shader keyword and recipe IDs are not Unity object IDs. Existing Gateway must still do actual binding and project validation.
Benchmark is a known-item smoke check, not measured general semantic relevance. Ranking score is relative, not probability; inspect source/render evidence.
