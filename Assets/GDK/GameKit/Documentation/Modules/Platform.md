# GameKit Runtime — Platform (Stage 13: Consent، Remote Config و سرویس‌های پلتفرم)

## نقش ماژول

پوشه‌ی `Runtime/Platform` قراردادهای مستقل از Provider برای Remote Config، Consent، محتوا، Cloud/Auth و سرویس‌های پلتفرم را نگه می‌دارد. در Stage 13، تمرکز اصلی روی `RemoteConfigService` نوع‌دار با Schema/Validation/Cache/TTL/Active‌سازی مشخص و `ConsentSystem` است. هیچ Backend یا SDK خارجی در این ماژول داخل نشده و همه‌چیز از طریق Interface قابل Mock است.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Platform/CloudAndRemoteServices.cs` | `IRemoteConfigProvider`، `RemoteConfigSchema`/`RemoteConfigEntry` (در فایل جدا)، `RemoteConfigValidator`، `RemoteConfigValidation`، `RemoteConfigService`، `MockRemoteConfigProvider`، `CloudSaveService`، `AuthenticationService` |
| `Runtime/Platform/RemoteConfigSchema.cs` | Asset اسکیما با `schemaVersion = 1`، `entries` و `Find(key)` |
| `Runtime/Platform/RuntimeConfigOverride.cs` | Override محلی/داخلی نوع‌دار (`Set`، `TryGet*`، `Remove`، `Clear`) برای پیش‌نمایش و تست |
| `Runtime/Platform/ConsentAndContentServices.cs` | `ConsentPurpose`، `ConsentState`، `ConsentSystem`، `ContentService`، `IContentProvider`، `ResourcesContentProvider` |
| `Runtime/Platform/NotificationScheduler.cs` | `NotificationDefinition`، `NotificationScheduler` |
| `Runtime/Platform/PlatformServices.cs` | `IAdsService` (سازگاری قدیمی)، `IIapService`، `IIapRestoreService`، `INotificationService`، `PlatformServices` (`AdProvider` جدید برای Stage 14) |
| `Editor/Stage13/Stage13Diagnostics.cs` | پنجره‌ی `Ghomash/GDK/Gameplay Systems/Analytics & Remote Config Diagnostics` و Export گزارش قرمز‌شده |

## Remote Config نوع‌دار

### Schema و Validation

- هر ورودی `RemoteConfigEntry` شامل `key`، `type` (`String`/`Int`/`Float`/`Bool`)، `defaultValue`، بازه‌ی `minValue`/`maxValue`، `allowedValues`، `activation` (`Immediate`/`NextSession`) و `ttlSeconds` است. مقدار پیش‌فرض همیشه در Build/Asset همراه کلاینت است تا نبود شبکه/Gameserver بازی را نشکند.
- `RemoteConfigValidator.Validate(schema)` خطاهای `missing_schema`، `missing_entries`، `null_entry`، `invalid_key` (خالی یا دارای فاصله‌ی اضافی)، `duplicate_key`، `invalid_ttl` (منفی)، `invalid_range` (`min > max`)، `invalid_default` و `null_allowed_value` را برمی‌گرداند.
- `RemoteConfigValidation.TryNormalize(entry, raw, out normalized, out error)`:
  - `String`: حداکثر ۲۵۶ کاراکتر (بدون Trim خودکار).
  - `Int`: با `CultureInfo.InvariantCulture` پارس و در بازه‌ی `minValue..maxValue` بررسی می‌شود.
  - `Float`: عدد متناهی (NaN/Infinity رد) و در بازه‌ی مجاز.
  - `Bool`: `true`/`false` یا `1`/`0`.
  - در صورت وجود `allowedValues`، مقدار نرمال‌شده باید دقیقاً یکی از آن‌ها باشد.
- Remote Config نمی‌تواند کد اجرا کند، Script دانلود کند یا اعتبارسنجی Economy/Reward را دور بزند؛ فقط مقادیر Primitive نوع‌دار با Default امن برمی‌گرداند.

### `RemoteConfigService`

```csharp
RemoteConfigService remote = GameKitRuntime.Service<RemoteConfigService>();
remote.SetSchema(schema);        // RemoteConfigSchema
remote.SetClock(clock);          // IGameClock
remote.Provider = mockProvider;  // IRemoteConfigProvider
remote.Fetch(ok => { /* true/false */ });
remote.BeginSession();           // فعال‌سازی مقادیر NextSession

bool shopOn = remote.GetBool("shop_enabled");
int coins = remote.GetInt("daily_gift_coins");
float bonus = remote.GetFloat("welcome_bonus");
string msg = remote.GetString("welcome_message");
RemoteConfigSource source = remote.GetSource("shop_enabled");
List<RemoteConfigSnapshotEntry> snapshot = remote.GetSnapshot();
```

- **Fetch**: اگر `Provider == null` باشد Fetch با خطا شکست می‌خورد (`LastFetchSucceeded=false`، `LastError` پر می‌شود) و Callback با `false` صدا زده می‌شود. درخواست هم‌زمان هنگام `IsFetching=true` رد می‌شود. خطای Provider یا Exception گرفته می‌شود و بازی متوقف نمی‌شود. در Fetch موفق، `LastFetchUtcTicks` و `LastFetchSucceeded` به‌روز می‌شوند و رویداد `Fetched(bool)` و `SessionActivated` (بعد از فعال‌سازی) منتشر می‌شوند.
- **اعمال مقادیر**: برای هر کلید Schema، مقدار از Provider خوانده می‌شود؛ کلید غایب یا مقدار نامعتبر/خارج از بازه/خارج از `allowedValues` **رد** و در `Errors` و `LastError` ثبت می‌شود و مقدار قبلی/Default حفظ می‌شود. مقدار `NextSession` با `pending=true` در Cache می‌ماند و تا `BeginSession()` فعال نمی‌شود. `Immediate` بلافاصله فعال است.
- **اولویت خواندن**: (۱) `RuntimeConfigOverride` محلی اگر وجود داشته و برای همان Entry معتبر باشد (Source = `LocalOverride`)، در غیر این صورت خطا ثبت و نادیده گرفته می‌شود؛ (۲) Cache غیرمنتظر (Pending=false) و منقضی‌نشده (Source = `Remote`)؛ (۳) اگر Cache منقضی باشد، مقدار `Default` با `expired=true` برمی‌گردد؛ (۴) پیش‌فرض Asset. اگر Schema وجود داشته باشد ولی کلید در آن نباشد، Fallback برگردانده می‌شود؛ اگر Schema اصلاً ست نشده باشد، Fallback قدیمی روی Override محلی → Provider مستقیم → Fallback کار می‌کند.
- **TTL/Expiry**: `ttlSeconds <= 0` یعنی بدون انقضا؛ در غیر این صورت اگر `now - fetchedUtcTicks > ttlSeconds` باشد مقدار منقضی است و `GetSnapshot` مقدار `expired=true` و مقدار `Default` را برمی‌گرداند. `BeginSession()` مقادیر Pending را فعال می‌کند.
- **Snapshot**: `GetSnapshot()` برای هر کلید `key`، `value` فعال، `source`، `expired`، `pendingValue` (در صورت Pending بودن) و `fetchedUtcTicks` را می‌دهد. پنجره‌ی Diagnostics همین Snapshot را با Redact کردن کلیدهای حساس نمایش می‌دهد.

### Persistence

- `RemoteConfigPersistedState` شامل `schemaVersion = RemoteConfigService.CurrentSchemaVersion` (۱) و لیست `values` (کلید، مقدار، زمان Fetch، Pending و زمان Pending) است.
- `CaptureJson()`، `ValidateSavedJson(json, out error)` و `RestoreJson(json)`:
  - JSON خالی/خراب، `schemaVersion` ناسازگار، نبود `values`، کلید خالی، مقدار `null`/بلندتر از ۲۵۶ کاراکتر و کلید تکراری رد می‌شوند. `RestoreJson` نامعتبر State را تغییر نمی‌دهد و `LastError`/`Errors` را پر می‌کند.
  - `RestoreJson` معتبر Cache را جایگزین و `BeginSession()` را اجرا می‌کند.

### Provider و Override محلی

- `IRemoteConfigProvider` فقط `Fetch(Action<bool>)` و `TryGetString/Int/Float/Bool(string, out ...)` دارد. `MockRemoteConfigProvider` برای تست `FetchSucceeds`، `FetchCalls`، `OnFetch` و Setterهای نوع‌دار دارد. هیچ Provider شبکه‌ای واقعی در پروژه وجود ندارد.
- `RuntimeConfigOverride` یک سرویس Runtime است که Overrideهای محلی را در حافظه نگه می‌دارد (`Set`, `TryGet*`, `Remove`, `Clear`)؛ برای Preview در Editor یا تست‌ها مناسب است، Persist نمی‌شود و بالاترین اولویت را روی Remote Config دارد. این Overrideها فقط در کلاینت محلی‌اند و جای Remote Config واقعی را نمی‌گیرند.

## Consent، Content و سرویس‌های دیگر

- `ConsentPurpose`: `Ads`، `Analytics`، `Notifications`. `ConsentSystem` با کلید ذخیره‌سازی `consent` (`SaveKey`) و `ConsentChanged` (فقط در تغییر واقعی) و متدهای `HasConsent`، `SetConsent`، `ResetConsent`، `CaptureJson`/`RestoreJson` کار می‌کند. `ConsentSystem.SetConsent` رویداد `consent_updated` را از طریق `AnalyticsService` ثبت می‌کند. Ads Flow پیش از نمایش هر Ad با `requireConsent=true` (پیش‌فرض) Consent `Ads` را Fail-Closed بررسی می‌کند؛ `AnalyticsService` نیز برای ارسال به Provider به `ConsentPurpose.Analytics` نیاز دارد.
- `ContentService` با `IContentProvider` پیش‌فرض `ResourcesContentProvider` (بارگذاری از `Resources.Load`) کار می‌کند.
- `CloudSaveService`/`AuthenticationService` روی `ICloudSaveProvider`/`IAuthProvider` و `PlatformServices` روی `IAdsService` (سازگاری)، `IAdProvider` (جدید Stage 14)، `IIapService`/`IIapRestoreService` و `INotificationService` قرار دارند؛ پیاده‌سازی واقعی Backend/Store/Notification در مخزن نیست.
- `NotificationScheduler` تعریف اعلان را با `Schedule`/`Cancel`/`CancelAll` مدیریت می‌کند و به `INotificationService` واگذار می‌کند.

## Authoring و Diagnostics

- Asset اسکیمای Remote Config پروژه: `Assets/GameKit/Project/Data/Stages8_14/RemoteConfig.asset` با کلیدهای `shop_enabled` (Bool)، `daily_gift_coins` (Int، بازه‌ی ۰..۱۰۰۰، پیش‌فرض ۵۰)، `welcome_bonus` (Float، بازه‌ی ۰..۱۰، پیش‌فرض ۱٫۵، `NextSession`)، `welcome_message` (String با `allowedValues`: `hi`, `welcome`, `hello`).
- پنجره‌ی `Ghomash/GDK/Gameplay Systems/Analytics & Remote Config Diagnostics` منبع هر مقدار، زمان Fetch، خطاهای Validation، Pending/Expired و مقادیر فعال را نشان می‌دهد و می‌تواند گزارش قرمز‌شده را در `Assets/GameKit/AI/Stage13_DiagnosticsExport.json` ذخیره کند.

## پوشش تست و محدودیت‌ها

- `RunStage13()` در Edit Mode پوشش می‌دهد: وجود و اعتبارسنجی Schema پیش‌فرض، خطاهای Validator، مقدار پیش‌فرض پیش از Fetch، شکست Fetch، اعمال موفق مقادیر Immediate، رد مقدار خارج از بازه، Pending ماندن `NextSession` و فعال شدن در `BeginSession`، اولویت Override محلی و رد Override نامعتبر، انقضای TTL و بازگشت به Default، اعتبارسنجی ذخیره‌سازی/بازیابی نسخه‌دار و Diagnostics/Export قرمز‌شده.
- **محدودیت‌ها:** هیچ Backend واقعی Remote Config یا Cloud/Auth فراخوانی نشده و فقط `MockRemoteConfigProvider` استفاده شده است. تست‌ها Edit Mode هستند و Fetch واقعی شبکه، Play Mode، هم‌زمانی چندنخی، زمان واقعی TTL بین Sessionها، Android/iOS و امنیت ذخیره‌سازی روی دستگاه بررسی نشده‌اند. ذخیره‌سازی Remote Config به‌صورت JSON محلی است (نه رمزنگاری‌شده) و نباید Secret در آن قرار گیرد.
