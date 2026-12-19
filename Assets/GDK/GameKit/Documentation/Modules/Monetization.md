# GameKit Runtime — Monetization

## نقش ماژول

تعریف IAP و Ad و جریان‌های خرید/تبلیغ این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Monetization` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `MonetizationDefinitions.cs` | `AdPlacementDefinition`, `AdsFlowService`, `IapProductDefinition`, `IapStoreService` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Monetization |
| `RewardedAdOffer.cs` | `MonetizationFlow`, `RewardedAdOffer` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Monetization |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `MonetizationDefinitions.cs`

- `InitializeStore(System.Action<bool> completed = null)` → `void`
- `Purchase(IapProductDefinition product)` → `void`
- `IsOwned(IapProductDefinition product)` → `bool`
- `RestorePurchases(System.Action<bool> completed = null)` → `void`
- `Show(AdPlacementDefinition placement, System.Action<bool> completed = null)` → `void`
### `RewardedAdOffer.cs`

- `ShowRewarded(RewardedAdOffer offer, Action<bool> completed = null)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
