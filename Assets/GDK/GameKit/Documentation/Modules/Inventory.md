# GameKit Runtime — Inventory

## نقش ماژول

تعریف آیتم، مقدار و موجودی ذخیره‌شونده این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Inventory` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `InventorySystem.cs` | `InventoryState`, `InventorySystem`, `ItemAmount`, `ItemDefinition` | سرویس Runtime و API قابل استفاده از Gameplay |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `InventorySystem.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
- `Get(string itemId)` → `int`
- `Has(string itemId, int amount = 1)` → `bool`
- `Add(string itemId, int amount = 1)` → `void`
- `Remove(string itemId, int amount = 1)` → `bool`
- `Set(string itemId, int amount)` → `void`
- `GetState()` → `InventoryState`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
