# GameKit Runtime — UI

## نقش ماژول

Viewهای واکنشی و Navigation/Screen Flow این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/UI` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `CurrencyView.cs` | `CurrencyView` | کامپوننت‌های اتصال به UI یا ابزار تست |
| `FeedbackButton.cs` | `FeedbackButton` | کامپوننت‌های اتصال به UI یا ابزار تست |
| `FeedbackRelay.cs` | `FeedbackRelay` | کامپوننت‌های اتصال به UI یا ابزار تست |
| `UIFlowManager.cs` | `UIFlowManager`, `UIScreen` | کامپوننت‌های اتصال به UI یا ابزار تست |
| `InventoryItemView.cs` | `InventoryItemView` | کامپوننت‌های اتصال به UI یا ابزار تست |
| `ProgressView.cs` | `ProgressView` | کامپوننت‌های اتصال به UI یا ابزار تست |
| `ShopItemView.cs` | `ShopItemView` | کامپوننت‌های اتصال به UI یا ابزار تست |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `CurrencyView.cs`

- `Refresh()` → `void`
### `FeedbackButton.cs`

- `PlayError()` → `void`
### `FeedbackRelay.cs`

- `Play()` → `void`
- `PlayAt(Vector3 position)` → `void`
### `UIFlowManager.cs`

- `Open()` → `void`
- `Close()` → `void`
- `Initialize(GameKitRuntime runtime)` → `void`
- `Show(UIScreen screen, bool addToHistory = true)` → `void`
- `Back()` → `void`
- `CloseCurrent()` → `void`
### `InventoryItemView.cs`

- `Refresh()` → `void`
### `ShopItemView.cs`

- `Refresh()` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
