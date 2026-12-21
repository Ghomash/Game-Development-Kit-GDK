# Task Manager Phase 5 – AI Integration

Package version: 7.5.0
Base: Phase 4 (Event & Context Infrastructure)

## Implemented

- `IGdkTaskAIProvider` provider contract for a native GDK AI Gateway adapter.
- Provider registry (`GdkTaskAIProviderRegistry`) so GDK can register its native provider without changing Task Manager.
- Bundled OpenAI-compatible Chat Completions HTTP provider.
- Endpoint, model, environment-variable name, auto-analysis toggles and context budget settings.
- API key is read from the named environment variable; it is not persisted in project files or EditorPrefs.
- Async event processor for TaskCreated, user ConversationMessageAdded, AttachmentAdded/Changed and ContextRefreshRequested.
- Task creation can trigger initial AI analysis.
- User messages can trigger AI responses.
- Assistant responses are saved into the Task's own Conversation.
- AI can return a structured analysis, clarifying questions, intent and an advisory draft plan.
- Draft plans are persisted at `.gdk/TaskManager/plans/<task-id>.json`.
- Conversation UI refreshes when a new message is saved and displays the latest AI draft plan.
- Manual Analyze action and AI Settings UI.
- Failed events are no longer retried automatically every polling interval; users must explicitly use Retry Failed in Event Queue.
- Dispatcher processes one asynchronous event at a time and acknowledges only after the provider callback completes.

## Configuration

Open `Tools > Task Manager > AI Settings` and configure:
- Chat Completions URL (full endpoint URL)
- Model
- API-key environment variable name (default `OPENAI_API_KEY`)
- Auto-analyze new Tasks
- Auto-analyze user messages
- Maximum context characters

Set the actual API key in the operating system environment under the configured variable name, then restart Unity so the Editor process can read it.

The bundled HTTP provider expects an OpenAI-compatible Chat Completions endpoint and JSON-mode response support. For a native GDK AI Gateway, implement `IGdkTaskAIProvider` and register it using `GdkTaskAIProviderRegistry.Register(provider)`. The exact native gateway adapter is intentionally not hard-coded because the Phase 4 TaskManager archive does not include the GDK AI Gateway source/API contract.

## Safety boundary

- AI responses and plans are advisory.
- No project files, Scenes, Prefabs or Scripts are modified by this phase.
- Plans are saved with status `Draft`.
- No approval or execution API is invoked; those belong to Phase 6.
- Context/attachment data is passed to the configured provider. Users should configure a trusted endpoint and avoid including secrets in Task attachments.

## Storage

```text
.gdk/TaskManager/
  events/event-queue.json
  conversations/<task-id>.json
  plans/<task-id>.json
```

## Unity UI

- `Tools > Task Manager > AI Settings`
- `Tools > Task Manager > Event Queue`
- Task Conversation toolbar: `AI Context`, `Analyze`, `AI Settings`
- AI-generated draft plan appears above the Conversation transcript.

## Validation performed

- ZIP integrity and package metadata.
- Source structural checks for all changed/new C# files.
- Cross-reference checks for provider registration, async dispatch, event filtering, conversation persistence and plan display.

Unity compilation, network integration and runtime tests must be run in the target Unity Editor with a configured endpoint.
