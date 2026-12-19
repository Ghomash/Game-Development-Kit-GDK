# GameKit Runtime — Platform

## نقش ماژول

Cloud، Auth، Remote Config، Consent، Content، Notification و Interfaceهای پلتفرم این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Platform` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `CloudAndRemoteServices.cs` | `AuthenticationService`, `CloudSaveService`, `IAuthProvider`, `ICloudSaveProvider`, `IRemoteConfigProvider`, `RemoteConfigService` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Platform |
| `ConsentAndContentServices.cs` | `ConsentPurpose`, `ConsentState`, `ConsentSystem`, `ContentService`, `IContentProvider`, `ResourcesContentProvider` | سرویس Runtime و API قابل استفاده از Gameplay |
| `NotificationScheduler.cs` | `NotificationDefinition`, `NotificationScheduler` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Platform |
| `PlatformServices.cs` | `EditorNotificationService`, `IAdsService`, `IIapRestoreService`, `IIapService`, `INotificationService`, `PlatformServices` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Platform |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `CloudAndRemoteServices.cs`

- `Upload(string slotId, Action<bool> completed = null)` → `void`
- `Download(string slotId, Action<bool> completed = null)` → `void`
- `SignInGuest(Action<bool> completed)` → `void`
- `SignOut()` → `void`
- `Fetch(Action<bool> completed = null)` → `void`
- `GetString(string key, string fallback = "")` → `string`
- `GetInt(string key, int fallback = 0)` → `int`
- `GetFloat(string key, float fallback = 0f)` → `float`
- `GetBool(string key, bool fallback = false)` → `bool`
### `ConsentAndContentServices.cs`

- `HasConsent(ConsentPurpose purpose)` → `bool`
- `SetConsent(ConsentPurpose purpose, bool value)` → `void`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`
### `NotificationScheduler.cs`

- `Schedule(NotificationDefinition definition)` → `void`
- `Cancel(string id)` → `void`
- `CancelAll()` → `void`
### `PlatformServices.cs`

- `ShowRewarded(string placementId, Action<bool> completed)` → `void`
- `Purchase(string productId, Action<bool> completed)` → `void`
- `Schedule(string id, string title, string body, DateTime utcTime)` → `void`
- `Cancel(string id)` → `void`
- `CancelAll()` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
