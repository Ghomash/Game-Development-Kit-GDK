# سیستم Audio

## قابلیت‌های پیاده‌سازی‌شده

- ساخت خودکار AudioSourceهای Music و SFX در صورت خالی‌بودن Referenceها
- پخش SFX با Volume و Pitch تصادفی
- پشتیبانی از AudioMixerGroup و Bus
- پشتیبانی از پخش 2D و پخش سه‌بعدی در مختصات جهان
- رویدادهای `SfxPlayed` و `MusicStarted`
- رویداد `MusicVolumeChanged` و متد `StopAllSfx` برای توقف SFXهای دوبعدی و سه‌بعدی
- جست‌وجوی AudioCue بر اساس ID یا Tag
- Fade موسیقی با DOTween
- کنترل Volume از PlayerSettings

## AudioCue

هر Cue باید ID پایدار، Clip، Volume، Pitch و در صورت نیاز بازه‌ی Random Volume، بازه‌ی Random Pitch، Spatial Blend، Priority، Bus و Mixer Group داشته باشد.

## API نمونه

```csharp
AudioManager audio = GameKitRuntime.Service<AudioManager>();
audio.PlaySfx("ui_button_click");
audio.PlaySfxAt("explosion", transform.position);
audio.PlayMusic(backgroundClip);
```

AudioManager از `PlayOneShot` برای SFX استفاده می‌کند تا چند صدای هم‌زمان روی یک منبع قطع نشوند. برای پخش سه‌بعدی، منبع موقت در مختصات جهان ایجاد و پس از پایان Clip حذف می‌شود.
