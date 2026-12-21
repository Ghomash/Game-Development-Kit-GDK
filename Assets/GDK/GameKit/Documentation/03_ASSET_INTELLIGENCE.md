# سیستم هوشمند Asset و Template

## اجزای پیاده‌سازی‌شده

- `AssetMetadata` برای توصیف هر Asset
- `AssetCatalog` برای ذخیره و جست‌وجوی Metadata
- `GameKitAssetCatalogBuilder` برای اسکن Assetهای پروژه از Unity Editor
- `TemplateDefinition` برای تعریف Template قابل استفاده‌ی مجدد
- `TemplateLibrary` برای جست‌وجوی Templateها
- `GameKitTemplateLibraryBuilder` برای ساخت مجموعه‌ی اولیه‌ی Templateها

## ساخت Catalog

از منوی `Ghomash/GDK/Assets/Index/Build Asset Catalog` استفاده کن. Builder مسیرهای `Assets` را اسکن می‌کند و برای Prefab، Material، Shader، Texture، Audio، Scene، Font و ScriptableObject رکورد تولید می‌کند.

برای هر رکورد موارد زیر ثبت می‌شود.

- شناسه‌ی پایدار و مسیر Asset
- نوع Asset
- Domain مانند `ui`، `vfx`، `audio`، `graphics` و `feedback`
- سبک احتمالی مانند `toon-casual` یا `pixel`
- پلتفرم و پشتیبانی 2D/3D
- قابل Pool بودن
- Tagهای Asset و Tokenهای نام فایل
- Use Case پیشنهادی

## جست‌وجو در Runtime

```csharp
ContentCatalogService catalogs = GameKitRuntime.Service<ContentCatalogService>();
List<AssetMetadata> results = catalogs.SearchAssets("combat explosion", 10);
```

در پروژه‌هایی که Catalog به‌عنوان Service ثبت نشده است، می‌توان آن را مستقیماً از `GameKitProjectDefinition.assetCatalog` یا Reference یک Resolver خواند.

## توضیحات و لیبل‌های دستی (Asset Reviews)

نقدها و توضیحات انسانی برای گرافیک‌ها در `Assets/GameKit/AI/AssetReviews.json` ذخیره می‌شوند. هر رکورد با کلید `objectKey` (GUID + Local File ID) و اثرانگشت محتوای فایل به Asset متصل است؛ بنابراین اسکن مجدد، تغییر نام یا جابه‌جایی، توضیح و لیبل‌ها را از بین نمی‌برد. برای Spriteهایی که از یک Texture برش خورده‌اند، توضیح ثبت‌شده روی فایل به همه‌ی Spriteها ارث می‌رسد.

از این توضیحات و لیبل‌ها در پنجره‌ی `Asset Library`، رتبه‌بندی جست‌وجوی `AI Gateway` و پیشنهاددهنده‌ی نقش‌ها (`Suggest For Role`) استفاده می‌شود.

- پنجره‌ی Asset Library: انتخاب Asset، دیدن Preview و ویرایش دستی Labels و Description.
- منوی `Ghomash/GDK/Visual Design/Graphics Reviews/Seed Missing Reviews`: ثبت توضیح و لیبل‌های مجموعه‌ی گرافیک‌های GDK (رابط کاربری مشترک، رونی‌ها، جواهرهای فروشگاه، کارت‌ها و افکت‌های Epic Toon FX).
- منوی `Ghomash/GDK/Visual Design/Graphics Reviews/Refresh Curated Reviews`: به‌روزرسانی همان مجموعه بدون دست‌زدن به سایر یادداشت‌های دستی.
- منوی `Ghomash/GDK/Visual Design/Graphics Reviews/Export Graphics Catalog`: ساخت `Assets/GameKit/AI/GraphicsCatalog.md`.
- منوی `Ghomash/GDK/QA & Validation/Assets/Verify Graphics Reviews`: بررسی زنده‌بودن همه‌ی بازبینی‌ها و آزمون جست‌وجوی Gateway با لیبل‌ها؛ خروجی در `Assets/GameKit/AI/GraphicsReviewsReport.md`.

## محدودیت فعلی

امتیازدهی چندمعیاره، استخراج Polygon و تحلیل وابستگی Shader در این مرحله Metadata پایه تولید می‌کند. این موارد در مرحله‌ی بعدی Asset Resolver تکمیل می‌شوند.
