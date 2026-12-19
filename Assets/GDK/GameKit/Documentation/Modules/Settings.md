# GameKit Runtime — Settings (Stage 12: Audio, Feedback & Performance)

## نقش ماژول

`PlayerSettingsSystem` تنها مالک تنظیمات بازیکن است: Language، Volume/Mute دسته‌های Master/Music/SFX/Ambient، Haptics/Vibration، Reduced Motion و Notifications. این سرویس تنظیمات را به `AudioManager` و `LocalizationManager` اعمال می‌کند و ذخیره/بازیابی امن JSON را برای مشارکت در Save فراهم می‌کند.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Settings/PlayerSettingsSystem.cs` | `PlayerSettingsState`، `PlayerSettingsSystem` با Setterهای امن، `CaptureJson`، `ValidateSavedJson`، `RestoreJson`، `Changed` و شمارنده‌های تشخیصی |
| `Runtime/Audio/AudioManager.cs` | مصرف‌کننده‌ی `ApplySettings` و همگام‌سازی Volume/Mute |
| `Runtime/Localization/LocalizationManager.cs` | مصرف‌کننده‌ی زبان از طریق `SetLanguage` |

## قوانین و APIها

- **Setterها**: `SetLanguage`، `SetMasterVolume`، `SetMusicVolume`، `SetSfxVolume`، `SetAmbientVolume`، `SetMasterMuted`، `SetMusicMuted`، `SetSfxMuted`، `SetAmbientMuted`، `SetVibration`، `SetHaptics`، `SetReducedMotion`، `SetNotifications`.
- **Volume امن**: `SafeVolume` مقادیر NaN/Infinity را نادیده می‌گیرد (مقدار قبلی حفظ می‌شود) و مقادیر محدود اما خارج از بازه را به `[0,1]` Clamp می‌کند (`-1` به `0`، `2` به `1`).
- **Haptics**: `IsHapticsEnabled` برابر `vibration && hapticsEnabled` است. `SetHaptics(value)` هر دو فیلد `hapticsEnabled` و `vibration` را همگام می‌کند تا تنظیم قدیمی `vibration` نیز معتبر بماند.
- **ذخیره‌سازی**: `CaptureJson()` وضعیت فعلی را به JSON تبدیل می‌کند. کلید Save از طریق `SaveKey` (`player_settings`) و `IGameKitValidatedSaveParticipant` در دسترس سیستم Save است.
- **اعتبارسنجی**: `ValidateSavedJson(string json, out string error)` JSON خالی، Malformed، Null یا فیلدهای Volume خارج از `[0,1]`/NaN/Infinity را رد می‌کند و دلیل را در `error` می‌گذارد. JSON قدیمی که فقط بخشی از فیلدها را دارد با مقدارهای پیش‌فرض فیلدهای جدید (`masterVolume = 1`، `ambientVolume = 1`، `hapticsEnabled = true`، Muteها `false`) سازگار است.
- **بازیابی**: `RestoreJson(json)` در JSON نامعتبر/خالی/ناقص وضعیت زنده را تغییر نمی‌دهد، `RejectedSaveCount` را افزایش می‌دهد و `LastDiagnostic` را مقداردهی می‌کند. اگر JSON معتبر از نظر ساختار باشد اما Volume خارج از بازه/NaN داشته باشد، فیلدهای نامعتبر به Default (`1f`) Sanitize می‌شوند و `SanitizedSaveCount` افزایش می‌یابد. `SetLanguage`/`RestoreJson` زبان را به `LocalizationManager` و Volume/Mute را به `AudioManager` اعمال می‌کنند.
- **Eventها**: `Changed` پس از هر Mutation با جداسازی خطای هر Listener منتشر می‌شود تا Listener معیوب مانع سایر Listenerها یا اعمال تنظیمات نشود.

## وابستگی‌ها و رفتار در نبود سرویس

- `PlayerSettingsSystem` در Initialize تنظیمات را روی `LocalizationManager` و `AudioManager` (در صورت وجود) اعمال می‌کند؛ اگر این سرویس‌ها هنوز ساخته نشده باشند، `AudioManager.Initialize` هنگام ساخته‌شدن `ApplySettings` را از روی `PlayerSettingsSystem` موجود انجام می‌دهد.
- `HapticService` و `FeedbackManager` در زمان اجرا `IsHapticsEnabled`/`ReducedMotion` را از همین سرویس می‌خوانند؛ در نبود سرویس، پیش‌فرض‌های محافظه‌کارانه/فعال رفتار قبلی را حفظ می‌کنند.

## تست و محدودیت‌ها

- بررسی‌های Edit Mode (`RunStage12`) شامل **۶۲ بررسی موفق و ۰ ناموفق** در کل Stage 12 است؛ گزارش اصلی `Assets/GameKit/AI/Stage12_AudioFeedbackPerformanceReport.json` و آینه‌ی `Stage12_AudioFeedbackPoolingReport.json`.
- پوشش تنظیمات: مقادیر پیش‌فرض امن، Clamp و نادیده‌گرفتن NaN/Infinity، همگام‌سازی Haptics/Vibration، خواندن Save قدیمی با حفظ پیش‌فرض‌های جدید، Round-trip ذخیره/بازیابی، رد JSON خالی/Malformed/Out-of-range، حفظ وضعیت زنده در بازیابی نامعتبر، Sanitize و شمارش، ایزوله‌بودن Exception Listener `Changed` و Reduced Motion.
- **تست نشده / محدودیت‌ها:** اتصال واقعی به دیسک/Save Backend بازی و ذخیره‌سازی بین Sessionها در Play Mode تست نشده (فقط JSON و Validate/Restore در Edit Mode بررسی شده‌اند)؛ اعمال واقعی زبان روی متن‌های رندرشده در Play Mode مشاهده نشده و رفتار Notification/OS Permission روی دستگاه تست نشده است.
