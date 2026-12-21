# Task Manager Phase 6 – Controlled Execution

Package version: 7.6.0
Base: Phase 5 (AI Integration)

## Implemented

- Separate execution-provider contract (`IGdkTaskExecutionProvider`) and registry.
- OpenAI-compatible patch-generation provider using the configured AI endpoint/model.
- AI proposes complete file contents; it never writes files.
- Persistent per-task execution proposals under `.gdk/TaskManager/execution/`.
- Per-patch path, operation, risk, rationale, expected result, before-content hash, approval, status, error and backup metadata.
- Inline before/after diff review.
- Individual patch approval checkboxes.
- Global confirmation before execution and an additional confirmation for each High-risk patch.
- Execution engine supports only Modify/Create operations for allowlisted text file types under `Assets/`.
- Only files attached to the Task with both `Role=Editable` and `Permission=Editable` can be modified.
- New files can only be created in the same folder as an Editable attachment.
- Path traversal, absolute paths, protected folders and unsupported file types are rejected.
- SHA-256 optimistic concurrency check prevents applying a stale modification proposal.
- Backups are stored under `.gdk/TaskManager/backups/<task>/<proposal>/`.
- Approval and backup metadata are persisted before file writes.
- Rollback restores a modified file or removes a created file only if the current content still matches the executed hash. This prevents overwriting subsequent user edits.
- AssetDatabase.Refresh runs after execution/rollback.
- Task Conversation window exposes the Controlled Execution workspace.

## User workflow

1. Attach the target source file to the Task.
2. Set both Attachment Role and Permission to Editable.
3. Create and review an AI Draft Plan in Task Conversation.
4. Open `Execution` from the Task Conversation toolbar.
5. Generate patches from the AI plan.
6. Review each file diff and risk label.
7. Explicitly approve only the patches to be applied.
8. Execute approved patches after the confirmation dialog.
9. Use Rollback Executed to reverse changes where the backup and executed hash checks pass.

## Safety boundary

- AI-generated content is treated as untrusted input.
- AI never directly writes files.
- No patch runs without explicit per-patch approval and an execution confirmation.
- High-risk patches require an additional confirmation.
- Automated edits are limited to text files under `Assets/`:
  `.cs`, `.json`, `.txt`, `.asmdef`, `.shader`, `.compute`, `.uss`, `.uxml`.
- Scenes, Prefabs, binary assets, `.meta`, packages, project settings and files outside `Assets/` are not modified.
- Modify targets must be attached with Role=Editable and Permission=Editable.
- Create targets must be in the same folder as an Editable attachment.
- Existing content is checked against SHA-256 before applying a modification.
- Rollback refuses to overwrite a file that changed after execution.

## Storage

```text
.gdk/TaskManager/
  execution/<task-id>.json
  backups/<task-id>/<proposal-id>/<patch-id>.before
```

## Unity UI

- `Task Conversation > Execution`
- `Tools > Task Manager > Controlled Execution` (opens the first active task; preferred entry point is the task-specific Conversation toolbar).

## Limitations and validation

- The AI patch provider expects an OpenAI-compatible Chat Completions endpoint with JSON mode.
- A native GDK Gateway execution adapter can be registered through `IGdkTaskExecutionProvider`.
- Source structure and package ZIP are statically checked. Unity compilation and live AI/file-operation tests must be run in the target Editor before using this on a production project.
