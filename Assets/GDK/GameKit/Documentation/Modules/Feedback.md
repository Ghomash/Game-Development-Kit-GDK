# GameKit Runtime — Feedback

## نقش ماژول

ترکیب صدا، VFX، لرزش، Shake و Animation Target این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Feedback` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `FeedbackCue.cs` | `FeedbackCue`, `FeedbackLibrary`, `HapticType` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Feedback |
| `FeedbackManager.cs` | `FeedbackManager` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Feedback |
| `FeedbackProfile.cs` | `FeedbackProfile`, `FeedbackType` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Feedback |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `FeedbackCue.cs`

- `Find(string id)` → `FeedbackCue`
- `Find(FeedbackType type)` → `FeedbackCue`
### `FeedbackManager.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
- `SetLibrary(FeedbackLibrary value)` → `void`
- `Play(FeedbackType type, Vector3 worldPosition)` → `void`
- `Play(string cueId, Vector3 worldPosition, Transform target = null)` → `void`
- `Play(FeedbackCue cue, Vector3 worldPosition, Transform target = null)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
