# GameKit Runtime — Core

## نقش ماژول

Runtime مرکزی، Bootstrap، قرارداد سرویس و Diagnostics این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Core` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `GameKitBootstrap.cs` | `GameKitBootstrap` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Core |
| `GameKitDiagnostics.cs` | `GameKitDiagnostics` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Core |
| `GameKitEvents.cs` | `GameKitEvents` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Core |
| `GameKitRuntime.cs` | `GameKitRuntime` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Core |
| `IGameKitService.cs` | `GameKitServiceBehaviour`, `IGameKitSaveParticipant`, `IGameKitService` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Core |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `GameKitDiagnostics.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
### `GameKitEvents.cs`

- `RaiseCurrencyChanged(string id, long oldValue, long newValue)` → `void`
- `RaiseInventoryChanged(string id, int oldValue, int newValue)` → `void`
- `RaiseMissionProgressed(string id, float oldValue, float newValue)` → `void`
- `RaiseAchievementUnlocked(string id)` → `void`
- `RaiseFeedbackRequested(string id)` → `void`
### `GameKitRuntime.cs`

- `Ensure()` → `GameKitRuntime`
- `InitializeSceneServices()` → `void`
- `InitializeService(MonoBehaviour behaviour)` → `void`
- `Register(object service)` → `void`
### `IGameKitService.cs`

- `Initialize(GameKitRuntime runtime)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
