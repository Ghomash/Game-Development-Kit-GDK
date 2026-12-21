# GameKit Runtime — Analytics (Stage 13: Analytics, Consent, Remote Config & LiveOps)

## نقش ماژول

`AnalyticsService` تنها سرویس Analytics پروژه است: رویدادهای نوع‌دار و نسخه‌دار را می‌گیرد، پیش از هر ارسال به Consent پایبند است، پارامترهای حساس را Redact می‌کند، رویدادها را در یک صف محدود و قابل Persist نگه می‌دارد و فقط از طریق `IAnalyticsProvider` به Provider خارجی می‌دهد. هیچ Event Bus دوم یا Analytics Manager موازی نسازید؛ Gameplay فقط با APIهای این سرویس کار کند. نبود Provider یا شبکه، Gameplay را متوقف نمی‌کند.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Analytics/AnalyticsService.cs` | `AnalyticsService`، `IAnalyticsProvider`، `IAnalyticsFlushProvider`، `IAnalyticsIdProvider`، `MockAnalyticsProvider`، `AnalyticsSessionTracker`، ثابت‌های `AnalyticsEvents` و `AnalyticsPropertyKeys`، مدل‌های ذخیره‌سازی Queue |
| `Runtime/Platform/ConsentAndContentServices.cs` | `ConsentSystem` و `ConsentPurpose` (`Analytics`، `Ads`، `Notifications`) که مرجع Consent برای Analytics و Ads است |
| `Editor/Stage13/Stage13Diagnostics.cs` | ساخت گزارش تشخیصی، Export قرمز‌شده و پنجره‌ی `Stage13AnalyticsDiagnosticsWindow` |
| `Assets/GameKit/AI/Stage13_DiagnosticsExport.json` | خروجی Export پنجره‌ی تشخیصی (پس از اجرا) |

## مدل رویداد نوع‌دار و نسخه‌دار

- `AnalyticsService.CurrentSchemaVersion = 1` و `AnalyticsPersistedState.schemaVersion` نسخه‌ی قرارداد ذخیره‌سازی صف است. فایل ذخیره با نسخه‌ی ناسازگار یا JSON خراب رد می‌شود و `LastError` ثبت می‌شود.
- نام رویدادها در `AnalyticsEvents` ثابت‌اند: `session_start`، `session_end`، `app_pause`، `app_resume`، `level_started`، `level_completed`، `level_failed`، `mission_claimed`، `achievement_unlocked`، `shop_purchase`، `ad_rewarded`، `ad_interstitial_shown`، `consent_updated`، `remote_config_fetched`، `tutorial_step`، `liveops_event_active`.
- کلیدهای پارامتر در `AnalyticsPropertyKeys` تعریف شده‌اند (`session_id`، `level_id`، `placement_id`، `result`، `error_code`، `duration_seconds`، `consent_purpose`، `consent_granted`، `count`، `source`).
- هر رویداد دارای `id`، `eventName`، `utcTime` (از `IGameClock` تزریق‌شده)، `sessionId`، تعداد `attempts`، `nextAttemptUtcTicks` و لیست پارامترهای sanitize‌شده است.
- **اعتبارسنجی و محدودسازی**: نام رویداد نباید خالی یا بلندتر از ۶۴ کاراکتر باشد؛ حداکثر ۱۶ پارامتر؛ کلید حداکثر ۴۰ کاراکتر؛ مقدار هر پارامتر حداکثر ۲۵۶ کاراکتر؛ نوع‌ها به `s`/`b`/`l`/`d` نرمال می‌شوند. با `SetEnforceCatalog(true)` فقط رویدادهای Catalog شناخته‌شده پذیرفته می‌شوند.
- **Redaction**: کلیدهای حاوی `email`، `phone`، `mobile`، `password`، `token`، `secret`، `userid`، `user_id`، `deviceid`، `device_id`، `name`، `address`، `iban`، `card` مقدارشان `[redacted]` می‌شود. `SetUserProperty` کلیدهای حساس را نادیده می‌گیرد. هیچ Password، Token، پرداخت، ایمیل خام یا محتوای تولیدی کاربر به‌صورت عمدی جمع‌آوری نمی‌شود.
- **Idempotency / Duplicate Suppression**: `bool TrackEvent(string eventId, string eventName, ...)` در صورت تکراری بودن `eventId` در پنجره‌ی حافظه‌ی ۲۵۶ شناسه‌ی اخیر، رویداد را حذف و `DuplicateSuppressedCount` را زیاد می‌کند. `eventId` خالی یا بلندتر از ۱۲۸ کاراکتر Invalid است. شناسه‌ی بدون `eventId` با `IAnalyticsIdProvider` (پیش‌فرض `GuidAnalyticsIdProvider`) تولید می‌شود. این پنجره در حافظه است و بین اجراها Persist نمی‌شود.

## APIهای اصلی

```csharp
AnalyticsService analytics = GameKitRuntime.Service<AnalyticsService>();
analytics.SetProvider(provider);                 // اختیاری؛ نبودش Gameplay را نمی‌شکند
analytics.SetClock(clock);                       // IGameClock برای تست قطعی
analytics.SetIdProvider(idProvider);             // IAnalyticsIdProvider
analytics.SetPersistence(true, optionalPath);    // پیش‌فرض: persistentDataPath/gamekit_analytics_queue.json
analytics.SetEnforceCatalog(true);

analytics.TrackEvent(AnalyticsEvents.LevelStarted, new Dictionary<string, object> { { "level_id", "1" } });
bool accepted = analytics.TrackEvent("order-123", AnalyticsEvents.ShopPurchase, parameters);
analytics.TrackLevelStarted("1");
analytics.TrackLevelCompleted("1", 3, 1200, 45.0);
analytics.TrackLevelFailed("1", "timeout");
analytics.TrackPurchase("gem_pack", "coin", 100);
analytics.TrackAdRewarded("rewarded_ad", true);
analytics.TrackAdInterstitial("interstitial_ad");
analytics.TrackConsent(ConsentPurpose.Analytics, true);

bool flushed = analytics.TryFlush(ignoreBackoff: true); // عدم پرتاب Exception
string redacted = analytics.ExportRedacted();           // فقط نام رویدادها، بدون Payload
```

`MockAnalyticsProvider` برای تست‌ها `SentEvents`، `Sent`، `TrackCalls`، `FailNextTrack`، `FailFlush`، `FlushCalls` و `OnTrack` را دارد.

## Consent و رفتار حریم خصوصی

- ارسال به Provider فقط وقتی انجام می‌شود که `ConsentSystem` وجود داشته باشد و `HasConsent(ConsentPurpose.Analytics)` برابر `true` باشد (`CanSendToProvider`).
- اگر `ConsentSystem` در صحنه نباشد (صحنه‌های قدیمی)، رویدادها فقط در بافر محلی محدود نگه داشته می‌شوند و هیچ‌گاه به Provider ارسال نمی‌شوند؛ در این حالت `CanRecordLocally` نیز برای رویدادهای پیش از Consent مسدود است.
- `ConsentSystem.SetConsent` فقط در تغییر واقعی رویداد `ConsentChanged` را یک‌بار منتشر می‌کند و رویداد `consent_updated` را از طریق Analytics ثبت می‌کند. اگر Consent آنالیتیکس خاموش باشد، ثبت این رویداد هم توسط گیت Consent مسدود می‌شود و فقط شمارنده‌ی `BlockedByConsentCount` بالا می‌رود.
- داده‌ی حساس ذخیره‌شده در صف نیز با همان Redaction پاک‌سازی می‌شود؛ یعنی Payload ارسال‌شده به Provider حاوی مقدار خام کلیدهای حساس نیست.

## صف، Retry/Backoff، Offline و Persistence

- صف پیش‌فرض حداکثر ۲۵۶ رویداد (`maxQueueSize`) و حداکثر ۱۳۱۰۷۲ بایت فایل (`maxPersistedBytes`) دارد. سرریز در حالت عادی رویداد جدید را Drop می‌کند (`DroppedQueueOverflowCount`)؛ رویداد `isCritical` در صورت پر بودن صف قدیمی‌ترین رویداد را بیرون می‌کند.
- در حالت Consent معتبر و وجود Provider، رویداد بلافاصله تحویل می‌شود. اگر Provider Exception پرتاب کند، رویداد در صف می‌ماند، `attempts` زیاد می‌شود و `nextAttemptUtcTicks = now + retryBaseSeconds * 2^(attempts-1)` (سقف توان ۸) تنظیم می‌شود و `FailedSendCount`/`LastError` به‌روز می‌شود.
- `TryFlush(false)` به Backoff احترام می‌گذارد؛ `TryFlush(true)` (پیش‌فرض) Backoff را برای Flush دستی نادیده می‌گیرد. `Flush()` علاوه بر آن `localEvents` را پاک می‌کند. خطای `IAnalyticsFlushProvider.Flush` بدون پرتاب Exception گزارش می‌شود.
- Persistence به‌صورت پیش‌فرض روشن است (`persistQueue = true`) و نوشتن فایل به‌صورت نوشتن فایل موقت و جایگزینی انجام می‌شود. `LoadQueueFromDisk()` فایل بزرگ‌تر از سقف، JSON خراب یا نسخه‌ی ناسازگار را نادیده می‌گیرد و در `LastError` گزارش می‌دهد.
- در خاتمه‌ی اجباری/کرش، تضمینی برای Flush نهایی وجود ندارد؛ طراحی Best-Effort است: رویدادهای تأیید‌نشده در صورت Persist روشن در اجرای بعدی قابل بازیابی‌اند و رویدادهای ارسال‌شده از صف حذف شده‌اند.

## Session Tracking

- `AnalyticsSessionTracker` در `Initialize` یک `SessionId` از `AnalyticsService` می‌گیرد و `session_start` را با `session_id` ثبت می‌کند.
- `OnApplicationPause(true/false)` و `OnApplicationFocus(false/true)` به `HandlePause` نگاشت می‌شوند: `app_pause` و `app_resume` فقط یک‌بار در هر تغییر وضعیت منتشر می‌شوند و فراخوانی‌های تکراری یا Focus از دست‌رفته در حین Pause نادیده گرفته می‌شوند. Duration با `IGameClock` محاسبه می‌شود و در صورت Rollback ساعت منفی نمی‌شود.
- `OnDestroy` رویداد `session_end` را Best-Effort ثبت می‌کند؛ کرش یا Kill شدن اجباری ممکن است `session_end` را از بین ببرد و این تضمین نمی‌شود. هیچ Device Fingerprint یا شناسه‌ی سخت‌افزاری جمع‌آوری نمی‌شود؛ `SessionId` یک GUID تصادفی در هر اجرا است.

## Diagnostics / Dashboard

- منوی Editor: `Ghomash/GDK/Gameplay Systems/Analytics & Remote Config Diagnostics` پنجره‌ی `Stage13AnalyticsDiagnosticsWindow` را باز می‌کند (Refresh دستی و Export).
- پنجره وضعیت Provider Analytics و Remote Config، Consentهای سه‌گانه، تعداد صف/رویدادهای محلی/ارسال/خطا/سرریز/مسدودشده با Consent/تکراری‌ها را نمایش می‌دهد؛ فقط نام، زمان و `attempts` رویدادهای صف را نشان می‌دهد و Payload را نمایش نمی‌دهد.
- بخش Remote Config شامل Provider، زمان آخرین Fetch، وضعیت Fetch، خطاهای Validation، و برای هر کلید مقدار فعال، Source (`Default`/`LocalOverride`/`Cache`/`Remote` در Snapshot؛ در عمل Snapshot از `Default`/`LocalOverride`/`Remote` استفاده می‌کند)، Expired و مقدار Pending است. بخش LiveOps آخرین زمان UTC، هشدار Clock Rollback و رویدادهای فعال، و بخش Feature Flags پرچم‌های فعال/غیرفعال را نشان می‌دهد.
- `Export Redacted Diagnostics` گزارش `Stage13DiagnosticsReport` را در `Assets/GameKit/AI/Stage13_DiagnosticsExport.json` می‌نویسد: Payloadهای Analytics حذف می‌شوند (فقط نام رویداد/زمان/تلاش)، کلیدهای حساس Remote Config با `[redacted]` جایگزین می‌شوند و خطاهای حاوی مقدار خام Config با Redaction نوشته می‌شوند. این گزارش هیچ Secret یا Payload حساسی ندارد.
- `Stage13Diagnostics.BuildReport()` برای استفاده‌ی برنامه‌ای/تستی نیز در دسترس است و می‌توان سرویس‌ها را مستقیم به آن پاس داد.

## Authoring و Validation

- Schema پیش‌فرض Remote Config در `Assets/GameKit/Project/Data/Stages8_14/RemoteConfig.asset` است و `RemoteConfigValidator.Validate` آن را بدون خطا می‌بیند. جزئیات در `Modules/Platform.md`.
- رویدادهای Analytics Asset جداگانه‌ای ندارند و قرارداد آن‌ها در کد (`AnalyticsEvents`) است؛ برای رویدادهای سفارشی در صورت نیاز `SetEnforceCatalog(false)` یا افزودن به کاتالوگ کد لازم است.
- تست‌های Edit Mode در `Assets/GDK/GameKit/Editor/GameKitStage11To14Checks.cs` (`RunStage13`) و گزارش در `Assets/GameKit/AI/Stage13_AnalyticsRemoteConfigLiveOpsReport.json` هستند.

## پوشش تست و محدودیت‌ها

- تست‌های Edit Mode پوشش می‌دهند: مسدود بودن پیش از Consent، یک‌بار بودن رویداد `ConsentChanged`، تحویل پس از Consent، Redaction پارامتر حساس، حذف نام نامعتبر و نام Catalog‌نشده، Idempotency با `eventId`، خطای Provider و Backoff/Flush، صف روی دیسک و بارگذاری مجدد، فایل خراب، `IAnalyticsIdProvider` قطعی، چرخه‌ی Session (`session_start`/`app_pause`/`app_resume`/`session_end`) با Handlerهای مستقیم، و Diagnostics/Export قرمز‌شده.
- **محدودیت‌ها:** هیچ Backend خارجی Analytics فراخوانی نشده و فقط `MockAnalyticsProvider` استفاده شده است؛ Play Mode، Application Pause/Focus واقعی، کرش/Kill واقعی، چند‌نخی بودن، Android/iOS و رفتار واقعی شبکه تست نشده است. پنجره‌ی Diagnostics در Edit Mode ساخته و منطق Build/Export آن تست شده، اما تعامل گرافیکی پنجره در Play Mode/دستگاه بررسی نشده است.
