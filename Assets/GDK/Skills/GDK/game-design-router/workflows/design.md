# Design intent → Unity implementation tasks

1. Clarify target player, input/platform, player promise, problem and desired behavior.
Define one immediate goal, success/failure/recovery rules and meaningful player choice.
Choose the smallest change that would improve the experience; use one falsifiable hypothesis.
2. Map each desired behavior to actual project code and data. Inspect AGENTS.md,
the current Unity version, assembly definitions, active scene, package manifests,
available templates and runtime services. Search the asset catalog or Visual
Intelligence where already installed. Record exact GUID/local ID, path, type,
dependencies and visual suitability for selected resources. Never assume an asset
or API exists from its name alone.
3. Produce an ordered task list: each task has an ID, design intent, inspected
evidence path, dependency, target scene/prefab/script, expected player-facing
behavior, acceptance conditions, status and rollback. Reuse existing services;
evaluate an alternative only when the existing implementation cannot meet the
requirement. Separate runtime behavior from editor construction. Preserve .meta GUIDs.
4. Plan → dry run → execute → validate. Obtain approval for destructive/unrequested
changes. Use the existing GDK tools where verified; prefer a small playable slice.
5. Check the normal path, invalid input, cancellation, failure, retry and save/reload
when relevant. Run compile and Edit/Play Mode checks if the editor is available.
Report actual observed results, limitations, and a short player playtest.

Use Tools/GDKSkillRouter/task_template.json for implementation task records;
run validate_tasks.py on the completed JSON. A structural pass is not test evidence.
