# GameKit Runtime — Save

## نقش ماژول

Save Slot، AutoSave و Migration این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Save` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `AutoSaveSystem.cs` | `AutoSaveSystem` | سرویس Runtime و API قابل استفاده از Gameplay |
| `SaveMigration.cs` | `IGameKitSaveMigration`, `SaveMigrationRegistry` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Save |
| `SaveSystem.cs` | `SaveChunk`, `SaveEnvelope`, `SaveSystem` | سرویس Runtime و API قابل استفاده از Gameplay |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `AutoSaveSystem.cs`

- `Save()` → `void`
### `SaveMigration.cs`

- `Register(IGameKitSaveMigration migration)` → `void`
- `Apply(SaveEnvelope envelope, int targetVersion)` → `void`
### `SaveSystem.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
- `SetActiveSlot(int slot)` → `void`
- `Save()` → `void`
- `SaveSlot(int slot)` → `void`
- `Load()` → `bool`
- `LoadSlot(int slot)` → `bool`
- `HasSave(int slot)` → `bool`
- `DeleteSlot(int slot)` → `void`
- `GetPath(int slot)` → `string`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
