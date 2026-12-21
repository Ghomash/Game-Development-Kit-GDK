# Evidence-driven evaluation → fix tasks

Capture the actual build, scene or recording and version. Mark each finding as
observed, measured, inferred or untested; avoid inventing telemetry. Formulate the
player-facing problem, severity, affected path and hypothesis. Select one or two
changes and define comparison conditions and guardrails before implementation.

For Play Mode use reproducible setup, action, expected result and evidence.
Cover time-to-first-meaningful-action, clear goals, failure attribution, retries,
input compatibility and accessibility where applicable. Log only appropriate
minimal evidence; do not infer dopamine, enjoyment or retention from code.
For performance use actual measurements on target hardware. For design quality
use observation and direct player feedback.

Convert each finding to a Unity task with inspected files, dependencies,
acceptance checks, rollback and status. Re-run the same scenario after the fix;
record build/scene identity, actual results and unresolved bugs. A static review
is not a successful playtest.

Use Tools/GDKSkillRouter/task_template.json for implementation task records;
run validate_tasks.py on the completed JSON. A structural pass is not test evidence.
