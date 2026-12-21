# GDK Task Manager – Phase 2: Attachment System

## Implemented
- Extended `TaskAttachment` with a stable attachment ID, Unity asset GUID, local file ID, resource type, role, edit permission, last-known path, and SHA-256 content hash.
- Added `TaskAttachmentResolver`:
  - Resolves scene objects through `GlobalObjectId`.
  - Resolves project assets through GUID + local file ID, including sub-assets.
  - Detects missing references, moved paths, and content changes.
  - Refreshes identity metadata after a user-requested rebind.
- Updated the Task Workspace attachment section:
  - Unity Object Picker (`ObjectField`) for Project assets and Scene objects.
  - Add current Unity Selection.
  - Drag & drop from Project and Hierarchy.
  - Attachment role selector: Editable / Reference / Context.
  - Explicit per-attachment edit permission.
  - Ping, Open, Remove, and status display.
- Added schema migration from version 6 to 7. Existing attachments are preserved and enriched when resolvable.
- Changed reference validation to report missing attachments without silently deleting them.

## Attachment semantics
- `Editable`: the resource is an intended change target.
- `Reference`: the resource provides supporting information.
- `Context`: the resource is supplied to understand the request.
- `ReadOnly` / `Editable` permission is a separate permission flag. A role does not itself grant write access.

## Notes
- Asset content hashes are calculated for file-backed assets. Scene objects are identified by `GlobalObjectId`; scene content hashing is not included.
- This phase implements attachment management only. AI context packaging and execution permissions are later phases.
- Unity Editor compilation and runtime validation must be performed in the target Unity project.

## Manual Unity verification checklist
1. Open the Task Manager window and select a task.
2. Use Browse / Select and choose a Project asset; verify it appears in Attachments.
3. Drag a Project asset from the Project window into the drop zone.
4. Drag a GameObject or Component from the Hierarchy into the drop zone.
5. Use Add Unity Selection with multiple selected assets.
6. Change Role and Allow edits; close and reopen Unity and verify values persist.
7. Rename/move an attached asset; verify it resolves by GUID and reports PathMoved.
8. Modify an attached file; verify it reports Changed since attachment.
9. Remove an attachment and verify the source asset remains untouched.
10. Load a V6 task-manager-data.json and verify schema migration preserves all cards and attachments.
