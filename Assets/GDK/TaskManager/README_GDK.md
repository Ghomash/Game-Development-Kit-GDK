# TaskManager — مستندات پکیج

## شناسنامه

- نام Unity Package: `net.ghomash.taskmanager`
- نسخه: `7.1.0`
- حداقل Unity اعلام‌شده: `2020.3`
- اسمبلی Editor: `PeakRally.TaskManager.Editor`
- Namespace غالب: `PeakRallyTaskManagerV6`
- محل اجرا: فقط Unity Editor
- هدف: برنامه‌ریزی وظایف، Kanban، پروژه، Template، History، Attachment، Validation، جست‌وجو و JSON Import/Export

## معماری داده

`TaskManagerData` ریشه‌ی داده است و Boardها، Listها، Cardها، Templateها، Labelها، Workspace Profileها، Saved Filterها، Milestoneها و Activityها را نگه می‌دارد. `TaskDataManager` تنها مسیر رسمی Load/Save/Import/Export و Migration است. فایل ذخیره با JSON و نوشتن موقت ذخیره می‌شود.

مدل‌های اصلی در `TaskData.cs` قرار دارند:

- Enumها: `TaskPriority`، `TaskType`، `BoardSortMode`، `TaskCardDisplayMode`، `TaskViewDensity`، `TaskStatusKind` و `TaskMilestoneKind`
- مدل‌ها: `TaskLabel`، `ChecklistItem`، `TaskAttachment`، `CommentEntry`، `TaskCard`، `TaskList`، `TaskBoard`، `TaskManagerData`، `TaskTemplate`، `TaskWorkspaceProfile`، `TaskSavedFilter`، `TaskMilestone` و `TaskActivityEntry`

## قابلیت‌ها

| حوزه | کلاس‌ها/فایل‌ها | توضیح |
|---|---|---|
| برد و کارت | `TaskManagerWindow`, `TaskCardView`, `CardDragManipulator` | Board، List، Card، Drag/Drop، Favorite و ویرایش سریع |
| ذخیره‌سازی | `TaskDataManager`, `TaskManagerPackageTools` | Load/Save، Export/Import JSON، Validate و Migration |
| History | `TaskHistory` | Undo/Redo مبتنی بر Snapshot JSON |
| رخداد | `TaskEvents`, `TaskEventBus` | انتشار تغییر Board، List، Card و داده |
| Query | `TaskQueries`, `TaskSearchService` | فیلتر، جست‌وجوی متن، Due Today، Overdue و Query ساده |
| Template | `TaskTemplateService`, `TaskTemplatesWindow` | ساخت، Duplicate، حذف و اعمال قالب کارت/پروژه |
| Workspace | `TaskWorkspaceService`, `TaskWorkspaceSetupWindow` | ساخت Board و Profile پروژه |
| برنامه‌ریزی | `TaskPlanningWindows` | Milestone، Preset فیلتر، Timeline، Calendar و Dependency Graph |
| Unity Integration | `TaskUnityIntegration`, `TaskSceneOverlay` | ساخت وظیفه از Selection، Console Error و نمایش Marker در Scene |
| گزارش | `DashboardWindow`, `TaskViewsWindows` | Dashboard، Project Health، Performance و Export CSV/Markdown |
| ابزار سریع | `QuickCaptureWindow`, `TaskCommandPalette`, `FloatingMiniViewWindow` | Capture سریع، Command Palette و Focus View |
| کیفیت | `TodoScanner`, `TaskManagerPackageTools.ValidateData` | تبدیل TODOهای کد به Task و اعتبارسنجی Graph داده |

## ورودی‌های کاربر

### پنجره‌ها و منوها

- `Window/Task Manager` پنجره‌ی اصلی Board.
- `Tools/Task Manager/Search Tasks` جست‌وجوی وظایف.
- `Tools/Task Manager/Command Palette` فرمان‌های سریع.
- `Tools/Task Manager/Quick Capture` ثبت سریع.
- `Tools/Task Manager/Views/Board`, `Dashboard`, `Timeline`, `List`, `Dependencies`, `Calendar`, `Templates`, `Workspace Setup`, `Focus`.
- `Tools/Task Manager/Settings` تنظیمات شخصی UI، Layout و Behavior.
- `Tools/Task Manager/Validate Data`, `Export JSON`, `Import JSON`, `Open Data Folder`.
- `Tools/Task Manager/Unity/Create Task from Selection` و مسیرهای Bug، Feature، Art، QA و Console Error.

### میانبرهای اصلی

- `Ctrl+Alt+N` ساخت Task جدید
- `Ctrl+Alt+K` Quick Capture
- `Ctrl+Alt+F` Focus Search
- `Ctrl+Alt+Z` Undo
- `Ctrl+Alt+Shift+Z` Redo
- `Ctrl+Alt+S` Save
- `Ctrl+Alt+Delete` حذف Selection

## جریان ساخت Task از Unity

1. یک Asset، GameObject، Script یا Console Error را انتخاب کنید.
2. یکی از منوهای `Tools/Task Manager/Unity` را اجرا کنید.
3. `TaskUnityIntegration` نوع Task، عنوان، مسیر Asset، نام Scene و اطلاعات Context را ایجاد می‌کند.
4. Task در Board فعال ذخیره و در Activity ثبت می‌شود.

## قرارداد داده و توسعه

- برای تغییر داده، از `TaskDataManager.MarkDirty/MarkChanged` استفاده کنید تا Save و Event درست اجرا شود.
- تغییر مستقیم فایل JSON یا ساخت Board خارج از Serviceها می‌تواند History و Migration را خراب کند.
- قبل از Export یا تحویل پروژه، `Validate Data` را اجرا کنید.
- Attachment می‌تواند Asset یا Scene Object باشد و مسیر آن با `AssetDatabase` resolve می‌شود.
- پنجره‌های UI از `UnityEditor.UIElements` و `EditorWindow` استفاده می‌کنند و در Build Runtime قابل استفاده نیستند.

## نکات ادغام

این پکیج به GameKit Runtime وابسته نیست. آن را به‌عنوان ابزار تولید و مدیریت پروژه در Editor در نظر بگیرید. اگر Gameplay به داده‌ی Task نیاز دارد، از Export/Import یا یک Adapter جدا استفاده کنید و Namespace ابزار را داخل Runtime مرجع ندهید.


## Phase 2 – Attachment System

See `PHASE2_IMPLEMENTATION.md` for attachment identity, Project/Hierarchy selection, drag-and-drop, roles, permissions, change detection, and the Unity verification checklist. Data schema is now version 7; existing references are migrated non-destructively.


## Phase 3 additions

See `PHASE3_IMPLEMENTATION.md` for durable per-task conversations, task references, relationship management, schema migration to v8, and Unity Editor UI entry points.


## Phase 4 – Event & Context Infrastructure (v7.4.0)

See `PHASE4_IMPLEMENTATION.md`. Adds a durable project-scoped event queue, task/conversation/attachment event capture, a processor registration contract, bounded AI context preparation, a context preview, and an event queue monitor. No AI provider is called in this phase.


## Phase 5 – AI Integration (v7.5.0)

See `PHASE5_IMPLEMENTATION.md`. Adds an asynchronous AI provider contract, an OpenAI-compatible HTTP provider, event-driven Task analysis, assistant replies in each Task conversation, and persisted advisory draft plans. No project execution is performed in this phase.


## Phase 6 – Controlled Execution (v7.6.0)

See `PHASE6_IMPLEMENTATION.md`. Adds AI-generated file patch proposals, diff review, per-patch approval, restricted text-file execution, backups, stale-file detection and guarded rollback. AI does not write files directly.
