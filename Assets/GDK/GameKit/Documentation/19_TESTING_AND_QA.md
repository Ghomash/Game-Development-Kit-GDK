# ۱۹ — تست و تضمین کیفیت

## روش فعلی

تست‌ها اسکریپت‌های Editor هستند و از منوی `Ghomash/GameKit/Checks` اجرا می‌شوند. هر اجرا یک گزارش JSON در `Assets/GameKit/AI/` می‌نویسد.

| مرحله | دستور / منو | گزارش |
| --- | --- | --- |
| ۸ تا ۱۰ | `GameKitStage8To10Checks.RunAll()` | `Stage08` تا `Stage10` |
| ۱۱ تا ۱۴ | `GameKitStage11To14Checks.RunStage11()` تا `RunStage14()` | `Stage11` تا `Stage14` |
| ۱۵ | منوی `Stage 15 - Asset Intelligence` | `Stage15_AssetIntelligenceReport.json` |
| ۱۶ | منوی `Stage 16 - Game Builder` | `Stage16_GameBuilderReport.json` |
| ۱۷ | منوی `Stage 17 - Release Readiness` | `Stage17_ReleaseReadinessReport.json` |

## ترتیب درست اجرا

1. اجرای چک‌های ۸ تا ۱۴.
2. اجرای چک ۱۵ (فقط کاتالوگ موجود را می‌خواند؛ اسکن کامل انجام نمی‌دهد).
3. اجرای چک ۱۶ (فایل‌های موقت خود را در `Assets/GameKit/Generated/Stage16Check` پاک می‌کند).
4. اجرای چک ۱۷ (به گزارش‌های ۱۵ و ۱۶ نیاز دارد).

## محدودیت‌ها

- هنوز NUnit test assembly استاندارد برای GDK وجود ندارد؛ چک‌ها اسکریپت Editor هستند و به‌صورت دستی اجرا می‌شوند.
- CI پیکربندی نشده است.
- گزارش یک تست، فقط همان چیزی را نشان می‌دهد که تست واقعاً بررسی کرده است. Play Mode، Build و دستگاه واقعی پوشش داده نشده‌اند.
