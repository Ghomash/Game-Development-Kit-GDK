# ۲۸ — ابزارهای Editor

## منوهای اضافه‌شده در مراحل ۱۵ تا ۱۷

| منو | کار |
| --- | --- |
| `Ghomash/GameKit/Checks/Stage 15 - Asset Intelligence` | اجرای چک‌های هوش Asset نسخه ۲ |
| `Ghomash/GameKit/Checks/Stage 16 - Game Builder` | اجرای چک‌های سازنده‌ی بازی |
| `Ghomash/GameKit/Checks/Stage 17 - Release Readiness` | اجرای چک‌های آمادگی انتشار |
| `Ghomash/GameKit/Stage 16/Open Game Builder Dashboard` | باز کردن داشبورد سازنده‌ی بازی |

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
- `Assets/GDK/GameKit/Editor/Stage16/GameBuilderCore.cs`
- `Assets/GDK/GameKit/Editor/Stage16/GameKitSafeGenerator.cs`
- `Assets/GDK/GameKit/Editor/Stage16/GameBuilderDashboardWindow.cs`
- `Assets/GDK/GameKit/Editor/Stage16/GameKitStage16Checks.cs`
- `Assets/GDK/GameKit/Editor/Stage17/GameKitStage17Checks.cs`

همه‌ی این فایل‌ها در اسمبلی Editor هستند؛ Runtime به `UnityEditor` وابسته نیست.
