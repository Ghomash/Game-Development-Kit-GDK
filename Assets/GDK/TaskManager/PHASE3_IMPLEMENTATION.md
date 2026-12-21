# Task Manager – Phase 3: Conversation & Task Relationships

## Delivered

- A durable, independent conversation transcript for each task.
- Stable `conversationId` on `TaskCard`; schema upgraded from 7 to 8.
- Conversation data stored separately under `.gdk/TaskManager/conversations/<taskId>.json`.
- Atomic transcript writes with a backup file.
- User messages with timestamps and optional references to other tasks.
- Dedicated Unity Editor conversation window opened from the selected task details.
- Task picker for message references and task relationships.
- Related-task and DependsOn relationships using the existing `relatedTaskIds` and `dependencyTaskIds` fields.
- Dependency cycle detection before adding a `DependsOn` edge.
- Existing task board JSON remains the canonical store for task relationships.

## UI

Select a task in Task Manager and open **AI Conversation & Task Links → Open Conversation**.

Inside the conversation window:
- Read the task's transcript.
- Send a message.
- Optionally reference another task in a message.
- Add or remove `Related` and `DependsOn` links.
- Open a referenced or linked task.

## Storage

```text
.gdk/TaskManager/
  task-manager-data.json
  conversations/
    <taskId>.json
    <taskId>.json.bak
```

Conversation transcripts are not embedded into the main board JSON. This avoids making every board save rewrite all chat history.

## Compatibility and migration

- `TaskManagerData.dataVersion` is now 8.
- Existing tasks receive a conversation ID during migration.
- New tasks receive a conversation ID lazily when their conversation is first opened.
- Existing `relatedTaskIds` and `dependencyTaskIds` remain the canonical relationship fields.
- No task attachment or original Unity asset is copied or deleted.

## Validation performed

- ZIP archive integrity checked.
- Added C# files checked for balanced braces and preprocessor directives.
- Schema migration and call sites inspected.
- This package has **not** been compiled or run inside Unity in this environment. Validate with the target Unity version before replacing the working package.

## Notes

The conversation repository is a persistence/UI foundation. It does not yet call an AI provider; AI event dispatch and Context Builder are planned for Phase 4 and Phase 5.
