# GameKit Runtime — Audio

## نقش ماژول

پخش موسیقی و SFX با Cue و Fade مبتنی بر DOTween این فایل فقط مسئولیت‌ها و نقاط اتصال فایل‌های داخل `GameKit/Runtime/Audio` را توضیح می‌دهد.

## فایل‌های این ماژول

| فایل | کلاس‌ها | نقش قابل مشاهده |
|---|---|---|
| `AudioManager.cs` | `AudioCue`, `AudioManager` | تعریف داده، سرویس یا رفتار اجرایی مرتبط با Audio |

## قرارداد استفاده

- از سرویس با `GameKitRuntime.Service<T>()` استفاده کنید و نمونه‌ی جدید نسازید.
- Assetهای این ماژول را از Inspector یا منوهای `Create/Ghomash/GameKit` تنظیم کنید.
- منطق Gameplay باید به API عمومی و Eventهای مستند متصل شود و به فیلدهای private یا ساختار داخلی Save وابسته نشود.
- هر وضعیت دائمی باید از مسیر `IGameKitSaveParticipant` ذخیره شود.

## APIهای قابل مشاهده در فایل‌های این ماژول

### `AudioManager.cs`

- `PlayMusic(AudioClip clip, float fadeDuration = 0.25f)` → `void`
- `StopMusic(float fadeDuration = 0.25f)` → `void`
- `SetCatalog(AudioCatalog value)` → `void`
- `PlaySfx(string cueId)` → `void`
- `PlaySfx(AudioCue cue)` → `void`
- `SetMusicVolume(float value)` → `void`
- `SetSfxVolume(float value)` → `void`

## راهنمای تصمیم‌گیری برای هوش مصنوعی

اگر قابلیت در این ماژول وجود دارد، سرویس جدیدی با همان مسئولیت نسازید. ابتدا Asset، Service و Event موجود را پیدا کنید، سپس Gameplay را به آن متصل کنید. در صورت نیاز به قابلیت تازه، آن را با همان الگوی Namespace، Initialize، SaveKey و Eventهای این پکیج اضافه کنید.
