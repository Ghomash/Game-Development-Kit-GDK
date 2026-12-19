# GameKit Runtime — Economy

## نقش ماژول

ارز، Energy و XP این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Economy` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `CurrencySystem.cs` | `CurrencyAmount`, `CurrencyDefinition`, `CurrencyState`, `CurrencySystem` | سرویس Runtime و API قابل استفاده از Gameplay |
| `EnergySystem.cs` | `EnergyState`, `EnergySystem` | سرویس Runtime و API قابل استفاده از Gameplay |
| `XpSystem.cs` | `XpState`, `XpSystem` | سرویس Runtime و API قابل استفاده از Gameplay |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `CurrencySystem.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
- `Get(string id)` → `long`
- `Set(string id, long amount)` → `void`
- `Add(string id, long amount)` → `void`
- `CanSpend(string id, long amount)` → `bool`
- `Spend(string id, long amount)` → `bool`
- `GetState()` → `CurrencyState`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`
### `EnergySystem.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
- `TrySpend(int amount)` → `bool`
- `Add(int amount)` → `void`
- `TimeToNextRecharge()` → `TimeSpan`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`
### `XpSystem.cs`

- `AddXp(int amount)` → `void`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
