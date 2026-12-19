# ۲۷ — چک‌لیست انتشار

## قبل از انتشار

- [ ] اجرای چک‌های مرحله ۸ تا ۱۴ و صفر بودن `failed`
- [ ] اجرای چک ۱۵ و بررسی `Stage15_AssetIntelligenceReport.json`
- [ ] اجرای چک ۱۶ و بررسی `Stage16_GameBuilderReport.json`
- [ ] اجرای چک ۱۷ و بررسی `Stage17_ReleaseReadinessReport.json`
- [ ] کامپایل بدون خطای Console در Unity `6000.6.4f1`
- [ ] تست Play Mode جریان اصلی بازی (خرید، مأموریت، ذخیره و بارگذاری)
- [ ] ساخت Build اندروید و تست روی دستگاه واقعی
- [ ] بررسی ظاهر RTL، اندازه‌ی صفحه‌ها و صدا روی دستگاه
- [ ] بررسی مجوز پلاگین‌های سوم و افزودن متن‌ها به بسته
- [ ] اتصال واقعی Providerهای Ads، IAP، Analytics و Cloud یا ثبت صریح حالت Interface
- [ ] حذف `Builds/`، `Backups/`، `.vs/` و csprojهای ریشه از بسته
- [ ] تطابق نسخه در `package.json`، `CHANGELOG.md` و README

## کارهایی که تا امروز انجام نشده‌اند

- Build واقعی Android
- تست دستگاه واقعی
- نصب SDK بومی Adivery در Gradle و AndroidManifest
- پیکربندی CI و تست NUnit
- publish، tag یا upload

این چک‌لیست فقط راهنماست. تیک زدن هر مورد باید با شاهد واقعی (گزارش، Log یا خروجی Build) همراه باشد.
