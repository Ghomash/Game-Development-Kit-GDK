# GameKit Runtime — Onboarding

## نقش ماژول

Tutorial داده‌محور، گراف مراحل، شرط‌ها، شاخه‌ها، Overlay راهنما و ذخیره‌ی نسخه‌دار پیشرفت در `GameKit/Runtime/Onboarding` قرار دارد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `TutorialSystem.cs` | `TutorialStepType`, `TutorialBranch`, `TutorialStep`, `TutorialState`, `TutorialTargetRegistry`, `TutorialValidator`, `TutorialGuidanceOverlay`, `TutorialSystem` | اجرای گراف Tutorial، اعتبارسنجی، Overlay و ذخیره/بازیابی |
| `TutorialDefinition.cs` | `TutorialDefinition` | Asset داده‌ی Tutorial با `startStepId`، `allowSkip`، `showOnce` و لیست مراحل |

## قرارداد داده و رفتار Runtime

- هر مرحله `id` پایدار دارد و نوع آن یکی از `Message`, `Highlight`, `WaitForEvent`, `WaitForAction`, `ExecuteAction`, `BlockInput`, `Complete` است.
- `conditionId` با `RegisterCondition(string, Func<bool>)` ثبت می‌شود؛ شرط ثبت‌نشده یا Exceptionدار به‌صورت `false` با Diagnostic مدیریت می‌شود.
- `optional = true` باید همراه `conditionId` باشد؛ اگر شرط برقرار نباشد مرحله با رویداد `StepConditionSkipped` رد می‌شود.
- `branches` به ترتیب ارزیابی می‌شوند؛ اولین شرط درست به `nextStepId` شاخه می‌رود و در نبود هیچ شاخه‌ی درست، `step.nextStepId` (یا مرحله‌ی بعدی لیست) اجرا می‌شود.
- اکشن‌های `WaitForAction` و `ExecuteAction` با `RegisterAction(actionId, Action)` ثبت می‌شوند و فقط با شناسه‌ی ثبت‌شده اجرا می‌گردند؛ کد متنی یا Reflection اجرا نمی‌شود.
- `TutorialTargetRegistry` هدف‌های UI را با شناسه‌ی پایدار ثبت می‌کند. هدف گم‌شده یا نابودشده Diagnostic می‌دهد و Tutorial بدون Highlight ادامه می‌دهد؛ مرحله‌ای که به هدف گم‌شده وابسته است ورودی را قفل نمی‌کند.
- روی `sceneUnloaded` رجیستری هدف‌ها پاک، Overlay مخفی و Input Block آزاد می‌شود. با `sceneLoaded` مرحله‌ی جاری دوباره resolve می‌شود (بدون اجرای دوباره‌ی اکشن).
- Exception در Handler رویدادها/شرط‌ها/اکشن‌ها مدیریت می‌شود و در مسیرهای بحرانی `Cancel()`/`CleanupOverlay()` ورودی و Overlay را آزاد می‌کند.
- `Pause()`/`Resume()` ورودی را آزاد و سپس وضعیت مرحله را بازمی‌گرداند؛ `Cancel()` توقف امن است؛ `Skip()` با محدودیت `allowSkip`/`skippable`; `Restart()` وضعیت را از ابتدا شروع می‌کند.
- پیشرفت با `TutorialSystem.Key` در SaveSystem ذخیره می‌شود (`CurrentSchemaVersion = 2`) و Saveهای قدیمی schema 0/1 مهاجرت می‌کنند. Tutorial تمام‌شده با `showOnce` دوباره شروع نمی‌شود.

## Overlay راهنما

`TutorialGuidanceOverlay` به‌صورت Runtime ساخته می‌شود و شامل Dim، کادر فوکوس، Pointer، حباب متن و Safe Area است:

- `ShowHighlight(target, text)` کادر/پوینتر/حباب را نمایش می‌دهد؛ `AccessibilityMode = true` رنگ کنتراست بالا، کادر ضخیم‌تر و متن بزرگ‌تر می‌دهد و Pulse حرکتی را غیرفعال می‌کند.
- `PointerEnabled` و `AnimationEnabled` قابل تنظیم‌اند؛ Pulse با DOTween فقط در Play Mode و در صورت فعال بودن ReducedMotion نبودن اجرا می‌شود و در `OnDisable`، `Cleanup`، `HideHighlight` و `OnDestroy` با `Kill` پاک می‌شود.
- `ConfigureCanvasForTarget` نوع Canvas (Overlay/ScreenSpaceCamera/WorldSpace)، Sorting Layer/Order، WorldCamera و CanvasScaler میزبان را دنبال می‌کند؛ Safe Area در `LateUpdate` با تغییر ابعاد صفحه بازمحاسبه می‌شود.
- `Cleanup()` تمام وضعیت‌ها من‌جمله Input Block، Dim، Pointer، Bubble و Tween را پاک می‌کند.

## Editor Authoring و Validation

- منوی `Ghomash/GDK/Gameplay Systems/Tutorial, Dialogue & Localization` یک EditorWindow با تب‌های Tutorials/Dialogues/Localization، لیست خوانای مراحل/نودها/شاخه‌ها، اعتبارسنجی تجمعی و Inspector اصلی برای ویرایش صریح ارائه می‌کند.
- `Ghomash/GDK/QA & Validation/Gameplay/Validate Tutorial, Dialogue & Localization` اعتبارسنجی همه‌ی Assetها (شامل کلیدهای لازم Localization) را اجرا و در `Assets/GameKit/AI/Stage10_AuthoringValidationReport.json` می‌نویسد.
- `Assets/Create/Ghomash/GameKit/Stage 10/Sample Tutorial Graph` و `Sample Branching Dialogue` نمونه‌ی قابل ویرایش می‌سازند. ابزارها هیچ ترجمه یا Asset موجودی را بی‌صدا بازنویسی نمی‌کنند.
- `TutorialValidator` تکراری‌بودن ID، نوع‌های ناقص، هدف/رویداد/اکشن گم‌شده، شرط optional بدون شرط، شاخه‌های نامعتبر/تکراری/گم‌شده و Cycleها را گزارش می‌کند.

## APIهای کلیدی

- `SetDefinition(TutorialDefinition)`, `StartIfNeeded()`, `Next()`, `Skip()`, `Pause()`, `Resume()`, `Restart()`, `Cancel()`
- `NotifyEvent(string)`, `NotifyAction(string)`, `RegisterCondition`, `RegisterAction`
- `HandleSceneUnloaded(Scene)`, `HandleSceneLoaded(Scene, LoadSceneMode)` (رفتار خودکار از طریق رویداد SceneManager نیز متصل است)
- `CaptureJson()`, `RestoreJson(string)`, `ValidateSavedJson(string, out string)`

## محدودیت‌ها و بررسی

- تست‌های Edit Mode در `Assets/GDK/GameKit/Editor/GameKitStage8To10Checks.cs` گراف، شرط/شاخه/اختیاری، پاک‌سازی روی Exception و Scene Unload، Save/Resume و Overlay configuration را پوشش می‌دهند (گزارش `Stage10_TutorialDialogueLocalizationReport.json`).
- چیدمان بصری نهایی Overlay، انیمیشن DOTween، تغییر واقعی Safe Area/Resolution و رندر واقعی متن در Play Mode/دستگاه باید بررسی شود؛ تست‌های Edit Mode فقط قرارداد و پاک‌سازی را تأیید می‌کنند.
