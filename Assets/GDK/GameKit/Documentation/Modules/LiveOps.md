# GameKit Runtime — LiveOps و محتوای زمان‌بندی‌شده (Stage 13)

## نقش ماژول

پوشه‌ی `Runtime/LiveOps` زمان‌بندی رویدادهای UTC، Feature Flagهای قطعی، Daily Streak و Income را با ساعت تزریق‌پذیر مدیریت می‌کند. زمان کلاینت فقط برای تصمیم‌های UX/زمان‌بندی است و مرجع ضدتقلب (Anti-Cheat) نیست؛ سرور یا اعتبارسنجی Economy باید تصمیم نهایی را در صورت نیاز بگیرد. LiveOps هیچ Rule یا کد اجرایی از Remote دریافت نمی‌کند؛ داده‌ی رویداد در Asset جدا از Runtime نگه داشته می‌شود.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/LiveOps/LiveOpsService.cs` | `LiveOpsEventDefinition`، `LiveOpsValidator`، `LiveOpsState`، `LiveOpsService` (`IGameKitValidatedSaveParticipant`) |
| `Runtime/LiveOps/LiveOpsScheduleDefinition.cs` | Asset زمان‌بندی `[CreateAssetMenu(menuName = "Ghomash/GameKit/LiveOps Schedule")]` |
| `Runtime/LiveOps/FeatureFlagSystem.cs` | `FeatureFlag`، `FeatureFlagSystem`، `FeatureFlagValidator` |
| `Runtime/LiveOps/FeatureFlagSet.cs` | Asset مجموعه‌ی Flag (`FeatureFlagSet`) |
| `Runtime/LiveOps/DailyStreakSystem.cs` | `DailyStreakDefinition`، `DailyStreakState`، `DailyStreakSystem` |
| `Runtime/LiveOps/IncomeSystem.cs` | `IncomeDefinition`، `IncomeState`، `IncomeSystem` |
| `Runtime/Core/GameClock.cs` | `IGameClock`، `SystemGameClock`، `FakeGameClock` و `GameClockFormat` (DayKey/ISOWeekKey) |
| `Assets/GameKit/Project/Data/Stages8_14/LiveOps.asset` | Asset پیش‌فرض `LiveOps` با رویداد `winter_event` |
| `Assets/GameKit/Project/Data/FeatureFlags.asset` | Asset پیش‌فرض Feature Flagها (`new_shop`، `beta_mode`) |

## LiveOps Scheduling

- تعریف رویداد: `id`، `titleKey`، `startUtc` و `endUtc` به‌صورت رشته‌ی UTC (مثل `2026-12-01T00:00:00Z`)، `enabled` و `contentIds`.
- `LiveOpsValidator.Validate(schedule)` خطاهای `missing_schedule`، `null_event`، `invalid_event_id`، `duplicate_event_id`، `invalid_start`، `invalid_end`، `invalid_window` (`end <= start`)، `empty_content` و `duplicate_content` را برمی‌گرداند.
- `LiveOpsService` با `SetSchedule(LiveOpsScheduleDefinition)` و `SetClock(IGameClock)` کار می‌کند و در `Initialize` نیز `Evaluate()` را اجرا می‌کند. رویداد وقتی فعال است که `enabled` باشد و `startUtc <= nowUtc < endUtc` (بازه‌ی نیمه‌باز). مرزهای Daylight Saving با UTC ثابت و بدون تبدیل محلی مدیریت می‌شوند.
- **محافظ Clock Rollback**: `EffectiveUtcTicks` بزرگ‌ترین زمان دیده‌شده تا حالا (`state.lastSeenUtcTicks`) را نگه می‌دارد. اگر ساعت سیستم به عقب برگردد، `ClockRollbackDetected = true` می‌شود و زمان مؤثر روی `lastSeenUtcTicks` قفل می‌ماند تا رویداد منقضی‌شده دوباره فعال نشود. `Evaluate()`/`IsEventActive(id)` این بررسی را انجام می‌دهند.
- رویدادهای فعال در `ActiveEvents` (`IReadOnlyList<LiveOpsEventDefinition>`) و رویداد `ActiveEventsChanged` قابل مشاهده‌اند. `Find(id)` تعریف رویداد را بدون توجه به فعال بودن برمی‌گرداند.
- **Persistence**: `LiveOpsState` شامل `schemaVersion = LiveOpsService.CurrentSchemaVersion` (۱) و `lastSeenUtcTicks` است. `CaptureJson()`، `ValidateSavedJson(json, out error)` و `RestoreJson(json)` نسخه‌ی ناسازگار، JSON خراب، ورودی خالی یا Timestamp منفی را رد می‌کنند؛ داده‌ی نامعتبر جایگزین State فعلی نمی‌شود و فقط Warning ثبت می‌شود. `RestoreJson` پس از بازیابی `Evaluate()` را با محافظ یکنواخت زمان اجرا می‌کند.
- **محدودیت مرجع زمان**: چون زمان کلاینت قابل دستکاری است، `LiveOpsService` ضدتقلب نیست؛ فقط از فعال شدن دوباره‌ی محتوای منقضی به‌خاطر عقب رفتن ساعت جلوگیری می‌کند. برای پاداش‌های حساس، اعتبارسنجی سمت سرور لازم است.

## Feature Flags قطعی

- هر `FeatureFlag` شامل `id`، `enabled` و `rolloutPercent` (`[0,100]`) است.
- `FeatureFlagSystem` با `SetDefinition(FeatureFlagSet)`، `SetRolloutSeed(int)` و `Recalculate()` کار می‌کند. `IsRolloutEnabled(flag, seed)` با Hash پایدار FNV-1a روی `id + "|" + seed` یک Bucket در بازه‌ی `0..99` می‌سازد؛ `100%` همیشه روشن، `0%` همیشه خاموش و درصدهای میانی برای همان Seed/ID همیشه یکسان‌اند. `IsEnabled(id, fallback = false)` و `Snapshot()` وضعیت را برمی‌گردانند.
- `FeatureFlagValidator` خطاهای `missing_flags`، `null_flag`، `invalid_flag_id`، `duplicate_flag_id` و `invalid_rollout` (خارج از ۰ تا ۱۰۰) را گزارش می‌کند.

## Daily Streak و Income با ساعت تزریقی

- `DailyStreakSystem`: تعریف `DailyStreakDefinition` (`rewards`، `loopAfterLastDay`). `CanClaim` روز UTC (`GameClockFormat.DayKey`) را با `lastClaimDate` مقایسه می‌کند؛ `Claim()` پاداش روز را از طریق `RewardGrantService` با Transaction ID قطعی `daily_streak:<day>:<index>` می‌دهد و روز را جلو می‌برد (و در صورت `loopAfterLastDay` پس از آخرین روز به صفر برمی‌گردد). `CurrentDay` و `Clock` قابل مشاهده‌اند.
- `IncomeSystem`: تعریف `IncomeDefinition` (`dailyCurrencyId`/`dailyAmount`، `weeklyCurrencyId`/`weeklyAmount`). `CanClaimDaily`/`ClaimDaily` بر اساس روز UTC و `CanClaimWeekly`/`ClaimWeekly` بر اساس هفته‌ی ISO (`GameClockFormat.IsoWeekKey`) عمل می‌کنند و مستقیم به `CurrencySystem` واریز می‌کنند.
- هر دو سرویس `SetClock(IGameClock)` دارند و برای تست‌های قطعی از `FakeGameClock` استفاده می‌شود.

## API خلاصه

```csharp
LiveOpsService liveOps = GameKitRuntime.Service<LiveOpsService>();
liveOps.SetClock(clock);
liveOps.SetSchedule(schedule);
liveOps.Evaluate();
bool active = liveOps.IsEventActive("winter_event");
string saved = liveOps.CaptureJson();
liveOps.ValidateSavedJson(saved, out string error);
liveOps.RestoreJson(saved);

FeatureFlagSystem flags = GameKitRuntime.Service<FeatureFlagSystem>();
flags.SetRolloutSeed(12345);
flags.SetDefinition(flagSet);
bool enabled = flags.IsEnabled("new_shop");

DailyStreakSystem streak = GameKitRuntime.Service<DailyStreakSystem>();
streak.SetClock(clock);
if (streak.CanClaim) streak.Claim();

IncomeSystem income = GameKitRuntime.Service<IncomeSystem>();
income.SetClock(clock);
income.ClaimDaily();
income.ClaimWeekly();
```

## Authoring و Validation

- رویدادهای LiveOps در Asset `LiveOpsScheduleDefinition` نگه داشته می‌شوند؛ Asset پیش‌فرض پروژه `Assets/GameKit/Project/Data/Stages8_14/LiveOps.asset` است و توسط `GameKitStage8To14Setup` ساخته/تأیید می‌شود. Validation در Edit Mode با `LiveOpsValidator.Validate` انجام می‌شود.
- Feature Flagها در `FeatureFlags.asset` (`Assets/GameKit/Project/Data/FeatureFlags.asset`) هستند و با `FeatureFlagValidator.Validate` بررسی می‌شوند.
- تست‌های Edit Mode در `GameKitStage11To14Checks.RunStage13()` (بخش LiveOps/Flags/Streak/Income) قرار دارند.

## پوشش تست و محدودیت‌ها

- Edit Mode تأیید می‌کند: اعتبارسنجی Asset پیش‌فرض و خطاهای Validator، فعال بودن رویداد در بازه‌ی UTC، تشخیص Clock Rollback و عدم فعال شدن دوباره‌ی رویداد منقضی، انقضای رویداد بعد از پنجره، اعتبارسنجی/بازیابی State، قطعی بودن Flagها برای Seed یکسان، مرزهای ۰٪/۱۰۰٪، خطاهای Validator پرچم‌ها و Claimهای Streak/Income با `FakeGameClock`.
- **محدودیت‌ها:** هیچ Backend زمان‌بندی/LiveOps واقعی، Server Time، تحلیل DST محلی یا Play Mode با تغییر واقعی ساعت سیستم تست نشده است؛ تغییرات ساعت فقط با `FakeGameClock` و فراخوانی مستقیم `Evaluate`/handlerها در Edit Mode بررسی شده‌اند. Audit Trail سمت سرور و ضدتقلب بودن زمان کلاینت تضمین نمی‌شود.
