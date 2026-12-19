# GameKit Runtime — Game

## نقش ماژول

State، Session و Scene transition این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Game` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `GameSceneManager.cs` | `GameSceneManager` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Game |
| `GameSessionManager.cs` | `GameSessionManager`, `GameSessionState`, `SessionState` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Game |
| `GameStateManager.cs` | `GameState`, `GameStateManager` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Game |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `GameSceneManager.cs`

- `Load(string sceneName)` → `void`
### `GameSessionManager.cs`

- `StartLevel(string levelId)` → `bool`
- `StartLevel(LevelDefinition level)` → `bool`
- `Pause()` → `void`
- `Resume()` → `void`
- `Complete(int stars, long score)` → `bool`
- `Fail()` → `bool`
- `Retry()` → `bool`
- `EndSession()` → `void`
- `CaptureJson()` → `string`
- `RestoreJson(string json)` → `void`
### `GameStateManager.cs`

- `Initialize(GameKitRuntime runtime)` → `void`
- `SetState(GameState state)` → `void`
- `SetPaused(bool paused)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
