# GameKit Runtime — LiveOps

## نقش ماژول

Streak روزانه، درآمد دوره‌ای و Feature Flag این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/LiveOps` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `DailyStreakSystem.cs` | `DailyStreakDefinition`, `DailyStreakState`, `DailyStreakSystem` | سرویس Runtime و API قابل استفاده از Gameplay |
| `FeatureFlagSystem.cs` | `FeatureFlag`, `FeatureFlagSet`, `FeatureFlagSystem` | سرویس Runtime و API قابل استفاده از Gameplay |
| `IncomeSystem.cs` | `IncomeDefinition`, `IncomeState`, `IncomeSystem` | سرویس Runtime و API قابل استفاده از Gameplay |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `DailyStreakSystem.cs`

- `Claim()` → `bool`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`
### `FeatureFlagSystem.cs`

- `SetDefinition(FeatureFlagSet value)` → `void`
- `IsEnabled(string id, bool fallback = false)` → `bool`
### `IncomeSystem.cs`

- `ClaimDaily()` → `bool`
- `ClaimWeekly()` → `bool`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
