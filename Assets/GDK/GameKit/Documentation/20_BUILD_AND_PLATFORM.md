# ۲۰ — Build و پلتفرم

## نسخه و پلتفرم مبنا

- Unity: `6000.6.4f1`
- Render Pipeline: URP
- Build Target: Android (minSdk 26 در ProjectSettings)
- Input: Both (Legacy + Input System) با `activeInputHandler: 2`
- ورودی Legacy در `GameKitDebugOverlay` فقط داخل `#if ENABLE_INPUT_SYSTEM ... #else` استفاده می‌شود؛ چک ۱۷ نبودِ استفاده‌ی بدون guard را بررسی می‌کند.

## ساخت Build

از منوی `Ghomash/GameKit` یک Build Profile بسازید و `Apply Selected Build Profile` و سپس `Build Selected Profile` را اجرا کنید.

## چیزهایی که هنوز تست نشده‌اند

- Build واقعی Android و APK/AAB
- نصب و اجرا روی دستگاه واقعی
- تست ظاهر RTL و اندازه‌ی صفحه‌های مختلف
- تست صدا و لرزش روی دستگاه

این موارد در گزارش `Stage17_ReleaseReadinessReport.json` با مقدار `androidDeviceTested: false` ثبت شده‌اند.
