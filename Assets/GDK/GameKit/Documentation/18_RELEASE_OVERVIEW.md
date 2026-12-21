# ۱۸ — نمای کلی نسخه ۱٫۳

نسخه ۱٫۳ کیت GDK در شاخه پاک‌سازی‌شده مراحل ۱۵ و ۱۷ را نگه می‌دارد:

- **مرحله ۱۵ — هوش Asset نسخه ۲:** جست‌وجوی هوشمند با دلیل امتیاز، تشخیص گروه‌های تکراری بر اساس اثر انگشت محتوا، و گزارش تحلیلی از کاتالوگ فعلی. اسکنر اصلی و `AssetScanReport.json` بدون تغییر باقی مانده‌اند.
- **مرحله ۱۷ — QA و انتشار:** بررسی‌های آمادگی انتشار، مستندات انتشار باقی‌مانده، به‌روزرسانی نسخه‌ی بسته و CHANGELOG.

## وضعیت واقعی

- بررسی‌ها Edit Mode هستند و گزارش آن‌ها در `Assets/GameKit/AI/` نوشته می‌شود.
- Build اندروید، تست دستگاه واقعی، Play Mode و بررسی ظاهر و صدا در این نسخه انجام نشده است.
- تبلیغات و خرید درون‌برنامه‌ای همچنان Interface هستند؛ SDK بومی Adivery در Gradle و AndroidManifest اضافه نشده است.
- هیچ publish، tag یا upload انجام نشده است.

## فایل‌های مرتبط

- `19_TESTING_AND_QA.md`، `20_BUILD_AND_PLATFORM.md`، `21_ASSET_INTELLIGENCE_V2.md` و `26_PACKAGING_AND_VERSIONING.md` تا `28_EDITOR_TOOLS.md`
- گزارش‌ها: `Stage15_AssetIntelligenceReport.json`، `Stage17_ReleaseReadinessReport.json`
