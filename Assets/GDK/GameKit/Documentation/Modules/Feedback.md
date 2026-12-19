# GameKit Runtime — Feedback (Stage 12: Audio, Feedback & Performance)

## نقش ماژول

این ماژول رویدادهای بازخورد قابل‌استفاده‌ی مجدد را استاندارد می‌کند: صدا از طریق `AudioManager`، افکت از `VfxService`/`ObjectPoolService`، Feel Preset از `FeelService`، Shake دوربین و انیمیشن Scale/Ane Target با DOTween، و Haptics از طریق Abstraction پلتفرمی. `FeedbackManager` تنها نقطه‌ی ارسال بازخورد است و باید از بازخورد بازگشتی (Recursion) محافظت کند.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Feedback/FeedbackCue.cs` | Asset تعریف بازخورد: `id`، `type`، `sound` (AudioCue)، `effectPrefab`/`effectLifetime`/`useVfxService`، `cameraShake`/`shakeDuration`/`shakeStrength`/`shakeVibrato`، `animateTarget`/`targetScale`/`targetAnimationDuration`، `haptic`، `feelPreset` |
| `Runtime/Feedback/FeedbackLibrary.cs` | مجموعه‌ی Cueها با `Find(id)`، `Find(FeedbackType)`، `FindWithFallback(FeedbackType)` و `FeedbackCueValidator` |
| `Runtime/Feedback/FeedbackProfile.cs` | تعریف قدیمی سازگار (`FeedbackProfile`) و `FeedbackType` شامل `Click, Success, Error, Hit, Collect, Open, LevelUp, Custom, Failure, Reward, Warning, Damage` |
| `Runtime/Feedback/FeedbackManager.cs` | Dispatcher مرکزی، Fallback کتابخانه، Guard بازگشت، Reduced Motion، Spawn افکت از Pool با Generation، Haptics، Shake/Scale با Tween، پاک‌سازی در Disable/Destroy/SceneUnload و شمارنده‌های تشخیصی |
| `Runtime/Feedback/FeelSystem.cs` | `FeelService`: اجرای `FeelPreset` روی Transform با احترام به Reduced Motion و پاک‌سازی `OnDisable`/`OnDestroy` |
| `Runtime/Feedback/HapticService.cs` | `IHapticProvider`، `DefaultHapticProvider`، `HapticService`؛ Fallback امن و بدون Exception روی پلتفرم‌های پشتیبانی‌نشده/نبود Provider/Provider خطادار |
| `Runtime/Feedback/FeedbackLibrary.cs` / `HapticService.cs` | اعتبارسنجی Cueها (`FeedbackCueValidator`) و Cueهای صوتی (`AudioCueValidator`) |

## قوانین FeedbackManager

- **ورودی‌ها**: `Play(FeedbackType type, Vector3 worldPosition)`، `Play(string cueId, Vector3 worldPosition, Transform target = null)`، `Play(FeedbackCue cue, Vector3 worldPosition, Transform target = null)`.
- **Fallback نوع**: `FindWithFallback` ابتدا نوع دقیق را می‌جوید؛ `Failure`/`Warning`/`Damage` به `Error`، `Error` به `Failure`، `Reward` به `Success` و `Success` به `Reward` برمی‌گردد. اگر Cueی در `FeedbackLibrary` نبود، مسیر قدیمی `FeedbackProfile` (فیلدهای Inspector) بدون شکستن API قدیمی پشتیبانی می‌شود.
- **Cue گمشده**: `id` ناشناخته یا Cue خالی `MissingCueCount` را افزایش می‌دهد و Exception نمی‌دهد. `Play(FeedbackType)` نیز در نبود Cue/Profile متناظر همین شمارنده را به‌روز می‌کند.
- **حفاظت بازگشتی**: در حین اجرای یک Cue، فراخوانی تودرتوی `Play` (مثلاً از Listener رویداد `GameKitEvents.FeedbackRequested`) سرکوب و در `SuppressedRecursiveCalls` ثبت می‌شود؛ پس از پایان اجرا Guard آزاد می‌شود.
- **Reduced Motion**: اگر `PlayerSettingsSystem.ReducedMotion` فعال باشد Feel Preset، Camera Shake و Target Animation اجرا نمی‌شوند و `ReducedMotionSkips` افزایش می‌یابد. `FeelService` نیز جداگانه همین تنظیم را رعایت می‌کند.
- **Haptics**: اگر `IsHapticsEnabled` (ترکیب `vibration` و `hapticsEnabled`) خاموش باشد، هیچ فراخوانی به Provider انجام نمی‌شود. در نبود `HapticService`، `DefaultHapticProvider` با `IsSupported` بررسی می‌شود و روی پلتفرم‌های غیرموبایل No-op است. در همان فریم Haptic تکراری سرکوب می‌شود.
- **افکت‌های Pooled**: `SpawnEffect` ابتدا `VfxService` را امتحان می‌کند؛ در غیر این صورت از `ObjectPoolService` با `GetSpawnVersion` و Coroutine بازگردانی امن `ReleaseIfCurrent` استفاده می‌کند (یا در نبود Pool نمونه‌ی مستقیم با Lifetime). خطاها در `FeedbackErrorCount`/`LastDiagnostic` ثبت می‌شوند.
- **Tweenها و پاک‌سازی**: Shake دوربین و Scale Target با DOTween ساخته می‌شوند. `FeedbackManager` Transformهای Target را ردیابی می‌کند و در `OnDisable`، `OnDestroy` و هندلر `SceneManager.sceneUnloaded`، Tweenها را `Kill` و Scale اصلی را بازگردانی می‌کند؛ `TargetAnimationCount` و `SceneCleanupCount` قابل مشاهده‌اند. `FeelService` هم در Disable/Destroy تمام Sequenceها را متوقف می‌کند.
- **Event و خطا**: پس از ارسال Cue، `GameKitEvents.RaiseFeedbackRequested(idOrType)` با جداسازی خطای هر Listener اجرا می‌شود. خطای درونی هر Cue در `FeedbackErrorCount` ثبت می‌شود و Guard در `finally` آزاد می‌شود.
- **همگام‌سازی Library**: `SetLibrary(FeedbackLibrary value)` برای تزریق در تست یا بارگذاری داینامیک؛ در صحنه‌ی دمو Library از Asset پروژه ارجاع داده شده است.

## Authoring و Validation

- Assetهای Cue در `Assets/GameKit/Feedback/Cues/` شامل `ui_button_click`، `success`، `ui_error`، `reward`، `warning` و `damage` هستند و `Assets/GameKit/Project/Data/FeedbackLibrary.asset` آن‌ها را نگه می‌دارد. `GameProject.asset` به Library ارجاع دارد.
- `FeedbackCueValidator.Validate(library)` کدهای `missing_library`، `null_cue`، `invalid_cue_id`، `duplicate_cue_id`، `invalid_feedback_type`، `missing_sound`، `invalid_effect_lifetime`، `invalid_shake_duration`، `invalid_shake_strength`، `invalid_shake_vibrato`، `invalid_target_scale`، `invalid_target_animation` و `invalid_haptic_type` را گزارش می‌کند.
- ابزارهای Stage 12 (`Ghomash/GameKit/Stage 12/...`) Library/Catalog را همراه با Cross-Referenceها بررسی و گزارش `Assets/GameKit/AI/Stage12_AuthoringValidationReport.json` را می‌نویسند (در آخرین اجرا: ۵ AudioCue، ۶ FeedbackCue و ۰ مورد).

## دموی Stage 12

صحنه‌ی `Assets/GameKit/Scenes/Stage12AudioFeedbackDemo.unity` دکمه‌های `TriggerClick`، `TriggerSuccess`، `TriggerFailure`، `TriggerReward`، `TriggerWarning`، `TriggerDamage`، کنترل Music/Ambient/Loop SFX، Mute/Volume، Reduced Motion، Haptics و Pool Burst را دارد و از `Stage12AudioFeedbackDemoController` استفاده می‌کند. این صحنه در Build Settings و SceneRegistry ثبت شده است.

## تست و محدودیت‌ها

- بررسی‌های Edit Mode (`RunStage12`) شامل **۶۲ بررسی موفق و ۰ ناموفق** است؛ گزارش اصلی `Assets/GameKit/AI/Stage12_AudioFeedbackPerformanceReport.json` و آینه‌ی `Stage12_AudioFeedbackPoolingReport.json`.
- پوشش Feedback: Fallback کتابخانه برای همه‌ی نوع‌های جدید، اعتبارسنجی Cue/Catalog، Cue گمشده، Reduced Motion روی FeedbackManager و FeelService، Guard بازگشتی، ایزوله‌بودن Exception Listener رویداد، احترام به Haptics خاموش، Providerهای پشتیبانی‌شده/پشتیبانی‌نشده/null/خطادار، و پاک‌شدن Tween و بازگشت Scale/دوربین در Disable، Destroy و هندلر Scene Unload.
- **تست نشده / محدودیت‌ها:** لرزش فیزیکی دستگاه Android و Haptics واقعی تست نشده؛ ظاهر بصری Feel/VFX/Shake و کیفیت انیمیشن در Play Mode مشاهده نشده؛ Unload واقعی صحنه در Play Mode اجرا نشده و هندلر `HandleSceneUnloaded` در Edit Mode مستقیماً فراخوانی شده است؛ افکت‌های واقعی VFX در صحنه رندر/بازبینی نشده‌اند. محدودیت‌های صوتی در `Audio.md` و محدودیت‌های Pool در `Pooling.md` آمده است.
