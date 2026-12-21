# Feature Prioritization & Transformative Reuse

## Purpose
Help choose what to build next and look for value in existing systems before introducing new complexity.

## Prioritization lenses
Compare candidate features by:
- player value and fit with the core experience;
- support for design pillars;
- expected impact on a real player problem;
- cost and complexity;
- dependencies and production risk;
- timing and urgency;
- uncertainty and ease of testing;
- accessibility and maintenance impact.

Do not treat a numerical score as objective truth. Explain the trade-offs and assumptions behind the recommendation.

## Now, later, or remove
Classify work as:
- **Now:** directly supports the core experience or resolves a high-risk problem.
- **Later:** valuable but dependent on evidence, capacity, or another system.
- **Experiment:** uncertain and best tested cheaply.
- **Remove:** redundant, low-value, off-pillar, or harmful to clarity.

## Transformative reuse
Before inventing a new system, ask whether an existing mechanic, event, asset, UI pattern, feedback system, or progression rule can be:
- retuned;
- recombined;
- extended;
- given a new context;
- simplified;
- exposed through a different player-facing choice.

Reuse should create meaningful new value, not force an unsuitable system into a new role.

## GDK relevance
When working in GDK, inspect actual available systems, assets, packages, and skills before recommending new infrastructure. Verify APIs and constraints. Do not assume a system is reusable merely because a similarly named component exists.

## Output reminder
Provide a short ranked list with rationale, dependencies, risks, and the cheapest next validation step.
