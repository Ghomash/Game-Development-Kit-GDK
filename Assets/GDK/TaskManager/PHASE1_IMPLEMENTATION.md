# Task Manager Phase 1 — Task Core & Repository

## Scope
This increment establishes a repository API over the existing V6 `TaskBoard` / `TaskList` / `TaskCard` graph. It intentionally does not replace the existing Kanban UI, templates, history, queries, or Unity attachment model.

## Included
- `TaskRepository`: board/task read operations and board/list/task create, update, archive, delete, and move operations.
- Repository mutations use the existing `TaskHistory`, `TaskDataManager`, `TaskActivityService`, and `TaskEventBus` infrastructure.
- Task Manager data is now stored under `<project>/.gdk/TaskManager/task-manager-data.json`.
- On first load, existing data at `Assets/Editor/TaskManagerData.json` (or its backup) is read and migrated to the new location without deleting the legacy file.
- Data schema version is advanced to 6. The serialized task graph remains backward-compatible.
- Save uses a temporary file and attempts an atomic replace while retaining a backup.
- Validation checks empty/duplicate entity IDs, empty titles, self-dependencies, and unresolved dependencies.

## Compatibility
Existing `TaskDataManager.Data`, `TaskDataManager.Save()`, `TaskDataManager.MarkChanged(...)`, `TaskEventBus`, `TaskHistory`, and current EditorWindow UI remain available.

## Manual verification in Unity
1. Open the project with this package installed and open **Window > Task Manager**.
2. Confirm existing boards and cards appear.
3. Create a task, edit its title, move it to another list, archive it, and restore it.
4. Save, close Unity, reopen the project, and confirm the task graph is retained.
5. Confirm `<project>/.gdk/TaskManager/task-manager-data.json` exists.
6. If upgrading an older installation, confirm the previous `Assets/Editor/TaskManagerData.json` remains untouched and the new file is created.
7. Call `TaskRepository.Validate()` from an Editor debug context to inspect data integrity.

## Not included in Phase 1
Attachment UX, per-task conversations, event queue/AI dispatch, risk policy, approvals, execution plans, and execution engine remain later phases.
