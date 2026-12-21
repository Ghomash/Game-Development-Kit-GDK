# GameKit Runtime — Progression

## نقش ماژول

این ماژول داده‌محور Missions و Achievements را با Objectiveهای typed، Eventهای Gameplay، Rewardهای Stage 7 و وضعیت Progression Stage 8 اجرا می‌کند. منطق Runtime به UI، Prefab یا سرویس‌های جدید Economy و Save وابسته نیست و از `GameKitRuntime`, `RewardGrantService`, `SaveSystem`, `CurrencySystem`, `InventorySystem`, `XpSystem` و `ProgressionSystem` موجود استفاده می‌کند.

## فایل‌های ماژول

| فایل | نقش |
|---|---|
| `ObjectiveModels.cs` | `ObjectiveDefinition`, `ObjectiveProgress`, `GameplayEvent`, `GameplayEvents`, enumها، state/progress DTOها و `ProgressionDefinitionValidator` |
| `MissionCatalog.cs` | ScriptableObject کاتالوگ مشترک Mission و Achievement برای Authoring |
| `MissionDefinition.cs` | تعریف Mission شامل schedule، prerequisite، repeat policy، objectives و rewardها |
| `AchievementDefinition.cs` | تعریف Achievement شامل objectives، tiers، `hasLegacyUnlock` و `grantRewardOnUnlock` |
| `MissionSystem.cs` | سرویس Runtime Mission، پردازش Event، schedule، activation، query و claim تراکنشی |
| `AchievementSystem.cs` | سرویس Runtime Achievement، unlock یک‌باره، tierها، query و claim تراکنشی |
| `Assets/GDK/GameKit/Editor/GameKitProgressionPreview.cs` | اعتبارسنجی Editor و پنجره Preview پیکربندی Objective و Reward |

## قرارداد Objective و Aggregation

- `ObjectiveType`: `Event`, `ReachLevel`, `UnlockContent`, `OwnItem`, `CompleteMission`.
- `ObjectiveAggregation`: `Sum` (جمع مقادیر)، `Max` (بیشترین مقدار) و `SetLatest` (جایگزینی با آخرین مقدار).
- هر Objective یک `id` پایدار، `target > 0` و فیلدهای مخصوص نوع خود دارد. برای Mission می‌توان چند Objective موازی/ترکیبی تعریف کرد؛ Mission فقط زمانی کامل می‌شود که همه Objectiveها کامل شوند.
- `ExternalValue` برای `ReachLevel` از `ProgressionSystem.Level`، برای `UnlockContent` از `ProgressionSystem.IsUnlocked`، برای `OwnItem` از `InventorySystem.Get` و برای `CompleteMission` از `MissionSystem.IsComplete` خوانده می‌شود.
- Eventها را می‌توان از `GameKitRuntime.Instance.Events.Publish(new GameplayEvent(...))` یا مستقیم با `MissionSystem.ReportEvent` / `AchievementSystem.ReportEvent` ارسال کرد.

## Schedule و زمان

- `MissionType.Permanent` بدون پنجره زمانی است.
- `MissionType.Daily` با کلید روز UTC (`yyyy-MM-dd`) ریست می‌شود.
- `MissionType.Weekly` با کلید ISO week مبتنی بر UTC (`yyyy-Www`) ریست می‌شود؛ مرز هفته دوشنبه 00:00 UTC است.
- `MissionType.LimitedTime` پنجره‌ی `startUtc` تا `endUtc` دارد و timestampها با `GameClockFormat.TryParseUtc` به UTC نرمال می‌شوند.
- همه‌ی سرویس‌ها از `IGameClock` تزریق‌شده استفاده می‌کنند (`FakeGameClock` برای تست). جابه‌جایی عقب ساعت با clamp روی `state.lastSeenUtcTicks` مانع تکرار ریست یا زنده‌شدن Mission منقضی می‌شود.
- سیاست Timezone صریح UTC است و به زمان Local دستگاه تکیه نمی‌شود؛ بنابراین Transitionهای DST و Offsetهای محلی به UTC نرمال می‌شوند.
- **محدودیت امنیتی:** زمان و تقویم سمت Client قابل دستکاری است. این Scheduleها برای Gameplay و تست قطعی طراحی شده‌اند و مرجع Server-side/Anti-cheat نیستند. برای محافظت واقعی به زمان معتبر Server نیاز است و بدون تأیید، وابستگی Backend اضافه نشده است.

## حالت‌ها، فعال‌سازی و تکرار

- `MissionStateKind`: `Locked`, `Active`, `InProgress`, `Completed`, `Claimed`, `Expired`.
- Mission با `prerequisites` تا کامل‌نشدن پیش‌نیازها `Locked` می‌ماند و در حالت Locked هیچ Eventی برای آن Progress ثبت نمی‌کند.
- `autoActivate=false` نیازمند فراخوانی صریح `Activate(id)` است؛ `Activate` وضعیت، زمان، prerequisite و claim/completion را بررسی می‌کند و خطا را در `LastActivationError` گزارش می‌دهد.
- Missionهای LimitedTime بیرون پنجره فعال نمی‌شوند؛ قبل از شروع `Locked`، بعد از پایان `Expired` و درون پنجره فقط در صورت `autoActivate=true` یا `Activate` وارد `Active` می‌شوند.
- تکرار فقط با `repeatPolicy` صریح فعال می‌شود. `RepeatAfterClaim` پس از claim و پایان `repeatCooldownSeconds` به Cycle بعد می‌رود؛ اگر Cooldown صفر باشد بلافاصله Cycle جدید شروع می‌شود. Transaction ID هر Cycle شامل `periodKey` و `cycle` است.
- رویدادهای `GameplayEvent` با `uniqueId` یکتا به‌صورت Idempotent پردازش می‌شوند؛ شناسه‌های پردازش‌شده در Save نگهداری می‌شوند، Eventهای قبل از بارگذاری Definitionها صف می‌شوند و Event تکراری پس از Restart نادیده گرفته می‌شود. Eventهای بدون `uniqueId` Idempotency ندارند و باید شناسه پایدار داشته باشند.
- ورود به `Completed` و انتشار Eventهای `mission.completed` و `achievement.unlocked` برای هر Mission/Achievement/Cycle فقط یک بار انجام می‌شود.

## Achievement

- Achievementها از همان Objectiveها استفاده می‌کنند. `Unlock` مستقیم فقط برای Achievementهای قدیمی بدون Objective با `hasLegacyUnlock=true` مجاز است؛ Achievementهای شرطی فقط با تکمیل Objectiveها باز می‌شوند.
- Timestamp باز شدن با `IGameClock` ذخیره می‌شود و Event `achievement.unlocked` فقط یک بار منتشر می‌شود.
- باز شدن Achievement و Claim پاداش آن جدا هستند مگر `grantRewardOnUnlock=true`. در حالت جدا، `Claim` پاداش پایه و Rewardهای Tierهای رسیده را می‌دهد و Claim دوم رد می‌شود. در حالت `grantRewardOnUnlock` پاداش هنگام Unlock (یک بار) داده می‌شود و Claim مجدد رد می‌شود.
- `tiers` بر اساس `threshold` مرتب و یکتا هستند و Reward هر Tier از `Reward`های موجود استفاده می‌کند.

## Claim و Reward

- Claimها با `RewardGrantService` و Transaction IDهای پایدار (`mission:<id>:<periodKey>:<cycle>` و `achievement:<id>[:tier:<i>]` / `:<i>`) اجرا می‌شوند.
- پاداش‌های پشتیبانی‌شده همان DTOهای موجود هستند: `Currency`, `Item`, `Xp`, `Energy`؛ ترکیب چند Reward به‌صورت Batch تراکنشی Grant می‌شود.
- ابتدا RewardGrant انجام می‌شود و فقط پس از موفقیت، `claimed` ثبت و Save می‌شود. در شکست Grant یا شکست Save پس از Grant، وضعیت Claim به حالت قابل Retrieve برمی‌گردد، Event موفقیت منتشر نمی‌شود و خطا در `LastClaimError` / `LastRewardError` گزارش می‌شود. تلاش مجدد به‌دلیل Idempotency سرویس Grant، پاداش را تکرار نمی‌کند.

## APIهای Query برای UI

- `MissionSystem.Definitions`, `Find(id)`, `GetProgress(id)`, `GetState(id)`, `IsComplete(id)`, `CanClaim(id)`, `Activate(id)`, `Claim(id)`.
- `AchievementSystem.Definitions`, `Find(id)`, `GetProgress(id)`, `IsUnlocked(id)`, `Unlock(id)` (فقط legacy)، `Claim(id)`.
- Eventهای قابل اتصال به UI: `MissionSystem.StateChanged`, `Progressed`, `Completed`, `Claimed` و `AchievementSystem.Progressed`, `TierReached`, `Unlocked`, `Claimed`؛ همچنین Eventهای Bus با شناسه‌های `GameplayEvents.MissionCompleted` و `GameplayEvents.AchievementUnlocked`.
- UI فقط باید به همین APIها و Eventها متصل شود و به فیلدهای داخلی Save وابسته نباشد.

## Save و Migration

- هر دو سرویس `IGameKitValidatedSaveParticipant` با Schema version `2` هستند و در `SaveSystem` دو فاز Validate/Restore می‌شوند. Restore عوارض جانبی (Save، Unlock، Event) ندارد.
- Saveهای قدیمی بدون `schemaVersion` یا نسخه‌های پایین‌تر پشتیبانی و migrate می‌شوند: Missionهای قدیمی با `claimed` به `Claimed`، Missionهای دارای `value` بدون state به `InProgress`/`Claimed` و Achievementهای قدیمی با `claimed` به `Unlocked`+`Claimed` تبدیل می‌شوند.
- داده‌های نامعتبر (شناسه تکراری، مقدار منفی، state ناشناخته، نسخه ناشناخته، Event ID تکراری، claimed بدون unlocked در schema فعلی) رد می‌شوند و Restore روی State فعلی اثری ندارد.
- برای ذخیره‌سازی از `SaveSystem.Save()` / `SaveSlot(slot)` و برای بارگذاری از `Load()` / `LoadSlot(slot)` استفاده کنید؛ سرویس Save جدیدی نسازید.

## Editor Validation و Preview

- منوی `Ghomash/GDK/QA & Validation/Gameplay/Validate Mission Catalog`: کاتالوگ `Assets/GameKit/Project/Data/Stages8_14/MissionCatalog.asset` را با `ProgressionDefinitionValidator` اعتبارسنجی می‌کند و خطاها را در Console و پنجره Preview نشان می‌دهد.
- منوی `Ghomash/GDK/Gameplay Systems/Progression/Preview Objectives & Rewards`: پنجره `GameKitProgressionPreviewWindow` را باز می‌کند و Mission/Achievementها، Objectiveها (نوع، aggregation، target، پارامترها)، Schedule، Prerequisite، Tierها، Rewardها و Validation Issueها را نمایش می‌دهد.
- APIهای قابل استفاده در تست/ابزار: `GameKitProgressionPreview.Validate(catalog)` و `GameKitProgressionPreview.BuildPreview(catalog)`.
- Validator در Runtime قرار دارد تا هم Editor و هم تست‌های Edit Mode از یک منطق استفاده کنند؛ Runtime هیچ ارجاعی به `UnityEditor` ندارد.

## تست و تأیید

- تست‌های Edit Mode در `Assets/GDK/GameKit/Editor/Stage09/` قرار دارند و با `Ghomash.GameKit.Editor.GameKitStage8To10Checks.RunStage09()` (یا `RunAll()` برای Stage 8 و 10 نیز) اجرا می‌شوند.
- پوشش تست: اعتبارسنجی و Preview، کاتالوگ Authoringشده، همه‌ی نوع‌های Objective و هر سه Aggregation، تشکیل Mission ترکیبی، Locked/Activation/LimitedTime/Repeat، مرزهای Daily/Weekly/UTC/DST/جابه‌جایی عقب ساعت، صف Event و Idempotency بیش از 256 Event و Replay پس از Restart، Unlock/Claim/Tier Achievement، خطای Reward و Save و Recovery، ترکیب Currency/Item/XP، Save/Load/Validation/Migration، ادغام Stage 7/8 و Regression.
- گزارش‌ها: `Assets/GameKit/AI/Stage09_MissionsAchievementsReport.json` (گزارش رسمی) و `Assets/GameKit/AI/Stage09_MissionAchievementReport.json` (آینه‌ی سازگاری برای ارجاع تاریخی Stage 17).
- این تست‌ها Edit Mode هستند و Play Mode، UI واقعی، Device یا Server Time را تأیید نمی‌کنند.
