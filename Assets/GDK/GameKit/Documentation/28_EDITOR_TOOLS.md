# ۲۸ — ابزارهای Editor

## منوهای اضافه‌شده در مراحل ۱۵ و ۱۷

| منو | کار |
| --- | --- |
| `Ghomash/GDK/QA & Validation/Assets/Run Asset Intelligence Checks` | اجرای چک‌های هوش Asset نسخه ۲ |
| `Ghomash/GDK/QA & Validation/Release/Run Release Readiness Checks` | اجرای چک‌های آمادگی انتشار |

## پنجره‌ها و ابزارهای قبلی

- `GameKitAssetLibraryWindow`: مرور، جست‌وجو و انتخاب Asset
- `GameKitTemplateLibraryWindow`: مرور Templateها
- `GameKitExternalTemplateWindow`: Templateهای بیرونی
- `GameKitProjectWizard`: ساخت ساختار پروژه
- `GameKitProjectValidator`: بررسی ساختار و شناسه‌ها
- `GameKitAssetScanner`: اسکن Assetها و ساخت Catalog و Manifest (دستور `Scan All Assets` ممکن است روی پروژه‌ی بزرگ حدود یک دقیقه طول بکشد)

## فایل‌های جدید

- `Assets/GDK/GameKit/Editor/Stage15/AssetIntelligenceV2.cs`
- `Assets/GDK/GameKit/Editor/Stage15/GameKitStage15Checks.cs`
- `Assets/GDK/GameKit/Editor/Stage17/GameKitStage17Checks.cs`

همه‌ی این فایل‌ها در اسمبلی Editor هستند؛ Runtime به `UnityEditor` وابسته نیست.
