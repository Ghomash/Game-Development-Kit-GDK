# Feel و DOTween

## اجزای پیاده‌سازی‌شده

- `FeelPreset` برای تعریف زنجیره‌ی Feedback به‌صورت داده‌محور
- `FeelStep` با عملیات Delay، Scale Punch، Position Punch، Rotation Punch، Scale To، Move To، Rotate To، Fade و Color To برای Sprite
- `FeelService` برای اجرای Sequence، توقف امن و پشتیبانی از Unscaled Time
- اتصال اختیاری به Playerهای Feel از طریق متد `PlayFeedbacks`
- اتصال `FeedbackCue` به Feel Preset
- اتصال `FeedbackManager` به Feel و VFX Service

## روش استفاده

برای ساخت Presetهای پایه از منوی `Ghomash/GDK/Visual Design/Feedback/Create Standard Feel Presets` استفاده کن. Presetهای Button، Collect، Damage، Purchase و Panel ساخته می‌شوند.

از مسیر `Create/Ghomash/GameKit/Feel Preset` یک Preset بساز. Stepها را به ترتیب رویداد اضافه کن و آن را در `FeedbackCue.feelPreset` قرار بده. برای استفاده از Feel v5، Component مربوط به `MMF_Player` را در `FeelService.externalFeelPlayer` قرار بده. GDK از طریق `SendMessage` به متد استاندارد `PlayFeedbacks` متصل می‌شود و به Assembly داخلی Feel وابسته نمی‌ماند.

هر اجرای جدید روی همان Target، Sequence قبلی را Kill می‌کند. از `FeelService.Stop` برای توقف دستی استفاده کن.
