# Task Manager Phase 4 – Event & Context Infrastructure

Package version: 7.4.0
Base: Phase 3 (conversation and task relationships)

## Implemented

- Project-scoped durable event queue at `.gdk/TaskManager/events/event-queue.json`.
- Task lifecycle bridge: task creation, update, move and delete events are captured from `TaskEventBus`.
- Conversation message events are enqueued after a successful transcript write.
- Attachment-added and attachment-refreshed events are enqueued.
- Queue event states: Pending, Processing, Completed, Failed.
- Processing events are reset to Pending after an editor restart, preventing stranded work.
- Explicit retry API for failed events.
- Processor registration contract (`IGdkTaskEventProcessor`) and dispatcher.
- Dispatcher intentionally leaves events pending when no processor is registered. Phase 4 does not make network or AI calls.
- Bounded Task Context Builder combines task metadata, board/list, labels, checklist, attachments, related/dependency tasks and recent conversation messages.
- Text context includes only text-like attachment content for attachments with Context or Editable role; binary resources are represented as metadata.
- Context preview window available from Task Conversation and the Task Manager menu.
- Event Queue window exposes event states and failed-event retry.

## Storage

```text
.gdk/TaskManager/
  events/
    event-queue.json
    event-queue.json.bak
  conversations/
    <task-id>.json
```

## Important behavior

- Creating a Task records an event; it does not authorize execution.
- Adding a conversation message records an event only after the conversation file is saved.
- Event delivery requires a registered processor. No processor means events remain pending.
- A processor must return `true` only after it has accepted/processed the event. Exceptions and negative acknowledgements are recorded as Failed.
- Context generation is read-only. It does not modify project assets and does not contact an AI provider.
- Context output is bounded (24,000 characters by default) and includes warnings for unresolved attachments or unreadable text files.

## Unity UI

- `Tools > Task Manager > Event Queue`
- In a Task Conversation window: `AI Context`

## Validation performed for this package

- ZIP integrity and entry listing.
- Source-level structural checks (balanced braces/preprocessor directives).
- Cross-reference checks for newly introduced APIs.

Unity compilation and Editor runtime tests must still be run in the target Unity version.
