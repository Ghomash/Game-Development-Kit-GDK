# ۱۹ — تست و تضمین کیفیت

## روش فعلی

تست‌ها اسکریپت‌های Editor هستند و از منوی `Ghomash/GameKit/Checks` (یا `unity command script eval`) اجرا می‌شوند. هر اجرا یک گزارش JSON در `Assets/GameKit/AI/` می‌نویسد.

| مرحله | دستور / منو | گزارش |
| --- | --- | --- |
| ۸ تا ۱۰ | `GameKitStage8To10Checks.RunAll()` | `Stage08` تا `Stage10` |
| ۱۱ تا ۱۴ | `GameKitStage11To14Checks.RunStage11()` تا `RunStage14()` | `Stage11` تا `Stage14` |
| ۱۲ | `GameKitStage11To14Checks.RunStage12()` | `Stage12_AudioFeedbackPerformanceReport.json` (آینه‌ی `Stage12_AudioFeedbackPoolingReport.json`) |
| ۱۵ | منوی `Stage 15 - Asset Intelligence` | `Stage15_AssetIntelligenceReport.json` |
| ۱۶ | منوی `Stage 16 - Game Builder` | `Stage16_GameBuilderReport.json` |
| ۱۷ | منوی `Stage 17 - Release Readiness` | `Stage17_ReleaseReadinessReport.json` |

## پوشش Stage 12

`RunStage12` در Edit Mode شامل **۶۲ بررسی موفق و ۰ ناموفق** است (اجرای `2026-12-19T18:25:54Z`) و Audio/Feedback/Settings/Pooling را پوشش می‌دهد: اعتبارسنجی Cue/Catalog، ذخیره/بازیابی و Bounds/NaN تنظیمات، Fallback نبود Clip/Cue/Mixer، Pool صدا و اولویت/سرکوب، Music/Ambient/Loop، Pause/Resume/Focus/Application Pause، Haptics (پشتیبانی‌شده/نشده/null/خطادار/خاموش)، Reduced Motion و Guard بازگشتی، Fallback کتابخانه‌ی Feedback، پاک‌سازی Tween در Disable/Destroy/هندلر Scene Unload، Pool Lifecycle/Generation/Double Release/Overflow/Clear/Owner Teardown، Smoke تست قطعی (۱۰۰۰ چرخه‌ی Pool و ۴۰۰ پخش صوتی) و اعتبارسنجی Assetهای پروژه.

**محدودیت‌ها:** پخش واقعی صدا شنیده نشده، `.mixer` واقعی وجود ندارد/تست نشده، لرزش فیزیکی دستگاه و ظاهر بصری Feel/VFX/Shake بررسی نشده، Play Mode و Build واقعی اجرا نشده و Callbackهای OS/Scene Unload/Audio Device Reset فقط در Edit Mode با فراخوانی مستقیم Handler تست شده‌اند. جزئیات در `Modules/Audio.md`، `Modules/Feedback.md`، `Modules/Pooling.md` و `Modules/Settings.md` آمده است.

## ترتیب درست اجرا

1. اجرای چک‌های ۸ تا ۱۴ (از جمله `RunStage12`).
2. اجرای چک ۱۵ (فقط کاتالوگ موجود را می‌خواند؛ اسکن کامل انجام نمی‌دهد).
3. اجرای چک ۱۶ (فایل‌های موقت خود را در `Assets/GameKit/Generated/Stage16Check` پاک می‌کند).
4. اجرای چک ۱۷ (به گزارش‌های مراحل قبلی از جمله `Stage12_AudioFeedbackPerformanceReport.json` نیاز دارد).

## محدودیت‌ها

- هنوز NUnit test assembly استاندارد برای GDK وجود ندارد؛ چک‌ها اسکریپت Editor هستند و به‌صورت دستی اجرا می‌شوند.
- CI پیکربندی نشده است.
- گزارش یک تست، فقط همان چیزی را نشان می‌دهد که تست واقعاً بررسی کرده است. Play Mode، Build و دستگاه واقعی پوشش داده نشده‌اند.
