# Phase 5–6 overlay install
Requires Phase 1–4 and the same GDK base (8ffcdbd1 + prior overlays). Unzip into the actual project root, compare README.md and AGENTS.md with local edits first. New files are additive and include Unity .meta files. No vendor or existing Gateway runtime files are replaced.
Install Pillow per requirements.txt. Run:
    python -m unittest discover -s Tools/VisualIntelligence -v
    python Tools/VisualIntelligence/visual_search.py build
Read Retrieval.md and QualityGate.md. In real Unity, let scripts compile, validate search in Edit Mode and capture real Play Mode scenes with visible Game View. Optional evidence archive contains offline benchmark, sample results, mockup metrics, and test log; not a runtime test. Neither Unity nor actual local embedding/VLM models were available for this build; synthetic receipt tests and loopback providers are not substitutes.
