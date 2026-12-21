# GameKit Runtime — Audio (Stage 12: Audio, Feedback & Performance)

## نقش ماژول

این ماژول پخش موسیقی، Ambient و SFX را با Cueهای داده‌محور، Voice Pool محدود، Fade/Crossfade مبتنی بر DOTween، اولویت و Cooldown مدیریت می‌کند. `AudioManager` تنها سرویس صوتی پروژه است؛ سرویس موازی نسازید و منطق پخش را داخل Gameplay تکرار نکنید.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Audio/AudioManager.cs` | سرویس اصلی: Pool صداهای SFX غیرمکانی/مکانی، Pool دوگانه‌ی Music برای Crossfade، Ambient با Fade، Suppression تکراری/Cooldown، Mute/Volume، همگام‌سازی با `PlayerSettingsSystem` و `GameStateManager`، Pause/Focus/Application Pause، تشخیص خطا و Eventهای امن |
| `Runtime/Audio/AudioCue.cs` | تعریف داده‌ی Cue: `id`، `clip`، بازه‌ی Volume/Pitch، `bus`، `priority`، `spatialBlend`، `loop`، `cooldownSeconds`، `suppressDuplicates`، `outputGroup` اختیاری (AudioMixerGroup) |
| `Runtime/Content/AudioCatalog.cs` | مجموعه‌ی Cueها با `Find(id)` |
| `Runtime/Feedback/HapticService.cs` | (`AudioCueValidator`) اعتبارسنجی Catalog/Cueها بدون تغییر Asset |
| `Runtime/Audio/Stage12AudioFeedbackDemoController.cs` | کنترلر دموی ایزوله برای مسیرهای صوتی/فیدبک/Pool |

## قوانین AudioManager

- **دسته‌ها**: موسیقی (`PlayMusic`/`StopMusic`)، Ambient (`SetAmbient`/`StopAmbient`) و SFX (`PlaySfx`/`PlaySfxAt`/`StopSfx`/`StopAllSfx`). Cue با `bus`های `sfx`، `ui`، `voice` روی Voice Pool پخش می‌شود؛ `bus` از نوع `music`/`ambient`/`master` یا ناشناخته در مسیر SFX رد و شمرده می‌شود (`UnsupportedBusCount`/`SuppressedSfxCount`).
- **Voice Pool محدود**: به‌صورت پیش‌فرض `maxVoices = 16` Voice غیرمکانی و `maxSpatialVoices = 8` Voice مکانی؛ `AudioSource`ها یک‌بار ساخته و بازاستفاده می‌شوند. `VoiceCapacity` و `CreatedSourceCount` برای بررسی مصرف منبع قابل مشاهده‌اند.
- **اولویت و اشباع**: عدد کوچک‌تر `priority` مهم‌تر است (قرارداد Unity). اگر Voice آزاد یا منقضی باشد استفاده می‌شود؛ در غیر این صورت Cue جدید فقط وقتی Voice با کم‌اهمیت‌ترین اولویت را تصاحب می‌کند که `priority` آن اکیداً بهتر باشد. در غیر این صورت پخش سرکوب و در `SuppressedSfxCount` ثبت می‌شود.
- **تکرار/Cooldown**: اگر `cooldownSeconds > 0` باشد پخش مجدد همان `id` تا پایان Cooldown سرکوب می‌شود؛ `suppressDuplicates` پخش‌های هم‌فریم/بسیار نزدیک (کمتر از ۰٫۰۴ ثانیه) را سرکوب می‌کند. زمان با `Time.unscaledTime` محاسبه می‌شود تا در Pause هم قابل اتکا باشد.
- **Looping**: `AudioCue.loop` روی Voice اعمال می‌شود و Voiceهای Loop منقضی نمی‌شوند؛ `StopSfx(cueId/AudioCue)` یا `StopAllSfx()` آن‌ها را متوقف و Reset می‌کند.
- **Music/Crossfade**: دو `AudioSource` موسیقی برای Crossfade نگه داشته می‌شود. `PlayMusic(clip, fadeDuration)` Fade-out قبلی و Fade-in جدید را با DOTween انجام می‌دهد؛ در Edit Mode یا `fadeDuration <= 0` مسیر فوری بدون Tween اجرا می‌شود. `StopMusic` نیز Fade-out با Token و پاک‌سازی `DOKill` دارد.
- **Ambient**: `SetAmbient(cue, fadeDuration)` با `cue == null` یعنی Fade-out/توقف؛ Cue بدون Clip شمرده می‌شود (`MissingClipCount`).
- **تنظیمات**: `ApplySettings(PlayerSettingsState)` مقادیر Volume/Mute را از `PlayerSettingsSystem` می‌گیرد؛ Volumeها با `SanitizeVolume` محدود به `[0,1]` و مقادیر NaN/Infinity به `1` تبدیل می‌شوند. تغییر Volume موسیقی رویداد `MusicVolumeChanged` را منتشر می‌کند. `SetMasterVolume`/`SetMusicVolume`/`SetSfxVolume`/`SetAmbientVolume`/`SetMuted` برای کنترل مستقیم نیز موجودند.
- **AudioMixer اختیاری**: فیلدهای `mixer` و نام پارامترهای `masterMixerParameter`/`musicMixerParameter`/`sfxMixerParameter`/`ambientMixerParameter` اختیاری‌اند. اگر Mixer یا پارامتر موجود نباشد، `AudioManager` روی Volume خود `AudioSource`ها Fallback می‌کند و `InvalidMixerParameterCount`/`LastDiagnostic` را به‌روز می‌دهد. هیچ `.mixer` اجباری در پروژه ساخته نشده است. `outputGroup` نامعتبر Cue (گروه بدون Mixer) نادیده گرفته و در `InvalidMixerGroupCount` ثبت می‌شود.
- **خطاهای ورودی**: `PlaySfx(null)`، Cue بدون Clip، نبود Catalog یا `id` ناشناخته با شمارنده‌های `MissingCueCount`/`MissingClipCount` و `LastDiagnostic` گزارش می‌شوند و Exception به Gameplay پرتاب نمی‌کنند. خطای `AudioSource.Play` هم در `PlaybackErrorCount` ثبت می‌شود.
- **Pause/Focus/Background**: `OnApplicationPause` فقط وقتی `pauseAudioInBackground` فعال باشد `AudioListener.pause` را تغییر می‌دهد؛ `SetManagerPaused` از `GameStateManager` (Pause کاربر، Application Pause و Focus Loss) همگام می‌شود. `OnAudioConfigurationChanged` با `deviceWasChanged` صداهای فعال را متوقف و `AudioDeviceResetCount` را افزایش می‌دهد. `OnDisable`/`OnDestroy` Tweenها و Voiceها را پاک‌سازی می‌کنند.
- **Eventها**: `SfxPlayed`، `SfxSuppressed`، `MusicStarted`، `MusicVolumeChanged`، `AmbientStarted`. همه‌ی Eventها با جداسازی خطای هر Listener منتشر می‌شوند تا Listener معیوب سایر سیستم‌ها را متوقف نکند.

## APIهای عمومی کلیدی

- `PlayMusic(AudioClip clip, float fadeDuration = 0.25f)` / `StopMusic(float fadeDuration = 0.25f)`
- `SetAmbient(AudioCue cue, float fadeDuration = 0.4f)` / `StopAmbient(float fadeDuration = 0.3f)`
- `PlaySfx(string cueId)` / `PlaySfx(AudioCue cue)` / `PlaySfxAt(string cueId, Vector3 position)` / `PlaySfxAt(AudioCue cue, Vector3 position)`
- `StopSfx(string cueId)` / `StopSfx(AudioCue cue)` / `StopAllSfx()`
- `SetCatalog(AudioCatalog value)` / `RegisterCue(AudioCue cue)`
- `ApplySettings(PlayerSettingsState settings)` / `SetMasterVolume` / `SetMusicVolume` / `SetSfxVolume` / `SetAmbientVolume` / `SetMuted`
- `SetManagerPaused(bool paused)`
- تشخیص: `ActiveVoiceCount`، `VoiceCapacity`، `CreatedSourceCount`، `TotalPlayedSfxCount`، `SuppressedSfxCount`، `MissingCueCount`، `MissingClipCount`، `PlaybackErrorCount`، `InvalidMixerGroupCount`، `InvalidMixerParameterCount`، `UnsupportedBusCount`، `AudioDeviceResetCount`، `LastDiagnostic`

## Authoring، Validation و دموی Stage 12

- Assetهای Catalog/Cue در `Assets/GameKit/Audio/Cues/` و `Assets/GameKit/Project/Data/AudioCatalog.asset` قرار دارند (از جمله `ui_click`، `ui_error`، `success`، `ambient_nature` و `ui_loop`).
- `AudioCueValidator.Validate(catalog)` کدهای `duplicate_cue_id`، `invalid_cue_id`، `missing_clip`، `invalid_volume`/`invalid_volume_range`، `invalid_pitch_range`، `invalid_cooldown`، `invalid_spatial_blend`، `invalid_priority`، `unknown_bus` و `null_cue` را تشخیص می‌دهد.
- منوهای Editor: `Ghomash/GDK/Gameplay Systems/Audio & Feedback/Setup Assets`، `Validate Audio & Feedback` و `Build Audio & Feedback Demo Scene` (در `Editor/Stage12/Stage12AudioFeedbackAuthoringTools.cs` و `Stage12DemoBuilder.cs`). گزارش اعتبارسنجی در `Assets/GameKit/AI/Stage12_AuthoringValidationReport.json` نوشته می‌شود.
- دمو: `Assets/GameKit/Scenes/Stage12AudioFeedbackDemo.unity` با Scene ID `stage12audiofeedbackdemo` در `SceneRegistry` و Build Settings ثبت شده است. دکمه‌ها Cueهای Click/Success/Failure/Reward/Warning/Damage، Music/Ambient/Loop، Mute/Volume، Reduced Motion/Haptics و Pool Burst را اجرا می‌کنند.

## تست و محدودیت‌ها

- بررسی‌های Edit Mode در `Assets/GDK/GameKit/Editor/GameKitStage11To14Checks.cs` (`RunStage12`) شامل **۶۲ بررسی موفق و ۰ ناموفق** است؛ گزارش اصلی `Assets/GameKit/AI/Stage12_AudioFeedbackPerformanceReport.json` و آینه‌ی سازگاری `Stage12_AudioFeedbackPoolingReport.json` است.
- پوشش صوتی: اعتبارسنجی Cue/Catalog، همگام‌سازی Volume/Mute با Voice فعال، Cooldown/تکرار، Mute، Loop/Stop، ظرفیت Pool و Suppression، تصاحب Voice با اولویت بالاتر، Spatial Blend/Position، نبود Clip/Cue و `bus` نامعتبر، Fallback نبود AudioMixer/MixerGroup، Eventهای Music/Ambient، Smoke تست ۴۰۰ پخش با بازاستفاده‌ی Voiceها، Pause/Resume/Focus/Application Pause و پاک‌سازی.
- **تست نشده / محدودیت‌ها:** پخش واقعی صدا شنیده نشده، کیفیت AudioMixer یا `.mixer` واقعی در پروژه وجود ندارد و بررسی نشده، خروجی بلندگو/هدفون/دستگاه Android تست نشده و Callbackهای واقعی OS Focus/Pause و Audio Device Reset در Play Mode اجرا نشده‌اند (Handlerها در Edit Mode مستقیماً فراخوانی شدند). صحنه‌ی دمو در Play Mode اجرا/مشاهده نشده است.
