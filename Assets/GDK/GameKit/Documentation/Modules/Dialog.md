# GameKit Runtime — Dialog

## نقش ماژول

گراف دیالوگ شاخه‌دار، انتخاب‌ها، شرط‌ها، دستورهای ثبت‌شده، Validator و ذخیره/ادامه در `GameKit/Runtime/Dialog` قرار دارد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `DialogSystem.cs` | `DialogLine`, `DialogChoice`, `DialogNode`, `DialogValidator`, `DialogSystem` | اجرای دیالوگ، شرط/دستور، اعتبارسنجی و ذخیره/بازیابی |
| `DialogDefinition.cs` | `DialogDefinition` | Asset دیالوگ شامل `startNodeId`، `nodes` و پشتیبانی سازگار از `lines` قدیمی |

## قرارداد داده

- هر گراف `id` پایدار، `startNodeId` و لیست `nodes` دارد؛ هر Node می‌تواند `speakerKey`، `textKey`، `nextId`، `choices`، `conditionId`، `commandId` و `allowRevisit` داشته باشد.
- هر Choice دارای `id` یکتا در همان Node، `textKey`، `nextId`، `conditionId` و `commandId` است.
- کلیدهای متنی Localization Key هستند و نباید متن ترجمه‌شده به‌عنوان ID استفاده شود.
- `DialogValidator` موارد `duplicate_node_id`، `missing_next`، `missing_choice_next`، `unreachable_node`، `dialog_cycle` (مگر با `allowRevisit`) و موارد ناقص را گزارش می‌کند.

## رفتار Runtime

- `RegisterCondition(conditionId, Func<bool>)` و `RegisterCommand(commandId, Action<DialogSystem, string>)` تنها راه اتصال منطق بازی هستند؛ نام متد اختیاری/Reflection اجرا نمی‌شود.
- شرط ثبت‌نشده یا Exceptionدار `false` در نظر گرفته می‌شود و Diagnostic می‌دهد.
- `AvailableChoices` فقط انتخاب‌های مجاز شرط‌ها را نشان می‌دهد؛ `Choose(choiceId)` انتخاب نامعتبر را رد می‌کند.
- `Next()` تا زمانی که انتخاب موجود است پیش نمی‌رود؛ `Skip()` دیالوگ را fast-forward/تمام می‌کند و `Close()` پایان امن است.
- Save با `DialogSystem.Key` انجام می‌شود؛ `CaptureJson`/`RestoreJson`/`ValidateSavedJson` وضعیت Node جاری را حفظ می‌کنند و دستور انتخاب‌شده را دوباره اجرا نمی‌کنند. Schema ناسازگار رد می‌شود.
- دیالوگ `lines` قدیمی همچنان سازگار است.

## Editor Authoring و Validation

- تب Dialogues در پنجره‌ی `Ghomash/GameKit/Stage 10/Tutorial, Dialogue & Localization Authoring` گراف خوانا (Nodeها، Choiceها، شرط/دستور/مقصد) را نمایش می‌دهد و ویرایش را به Inspector استاندارد می‌سپارد.
- دکمه/منوی `Validate All` علاوه بر Validator دیالوگ، وجود کلیدهای Localization مربوط به متن Node/Choice را در جدول‌ها بررسی می‌کند.
- `Assets/Create/Ghomash/GameKit/Stage 10/Sample Branching Dialogue` نمونه‌ی شاخه‌دار قابل ویرایش می‌سازد. Asset موجود بازنویسی نمی‌شود.

## APIهای کلیدی

- `SetDialogs(IEnumerable<DialogDefinition>)`, `Play(DialogDefinition)`, `Next()`, `Choose(string)`, `Skip()`, `Close()`
- `RegisterCondition`, `UnregisterCondition`, `RegisterCommand`, `UnregisterCommand`
- `CaptureJson()`, `RestoreJson(string)`, `ValidateSavedJson(string, out string)`

## محدودیت‌ها و بررسی

- تست‌های Edit Mode در `Assets/GDK/GameKit/Editor/GameKitStage8To10Checks.cs` اعتبارسنجی گراف، شاخه‌بندی، شرط‌ها، فرمان‌ها، Skip و Save/Resume را پوشش می‌دهند.
- Presenter/Prefab دیالوگ و نمایش بصری تایپ‌رایت/انیمیشن در Play Mode باید جداگانه بررسی شود؛ Runtime فقط داده و جریان را مدیریت می‌کند.
