# Asset Scanner و AI Gateway

## اجرای اسکن

از منوی `Ghomash/GDK/Assets/Index/Scan All Assets` استفاده کنید. اسکنر مسیرهای داخل `Assets` را بررسی می‌کند و برای Assetهای پشتیبانی‌شده موارد زیر را ثبت می‌کند.

- نوع Asset و مسیر و GUID
- حجم فایل و پسوند
- کاربرد، دامنه، سبک و برچسب‌ها
- وابستگی‌های مستقیم
- Componentهای Prefab
- Animation Clipها
- ParticleSystem و VFX
- ابعاد Texture و Preview
- Thumbnail در `Assets/GameKit/AI/Thumbnails`
- وضعیت استفاده‌شدن در پروژه
- کاندیدای تکراری و بلااستفاده
- منبع و دسته‌بندی License

گزارش کامل در `Assets/GameKit/AI/AssetScanReport.json` و Catalog قابل استفاده Runtime در `Assets/GameKit/AI/AssetCatalog.asset` ذخیره می‌شود.

## ابزارهای AI Gateway

ابزارها از مسیر `Ghomash/GameKit/AI/Gateway` در دسترس هستند.

| ابزار | خروجی |
|---|---|
| Scan Project | اسکن پروژه و ساخت Catalog و Report |
| Search Assets | جستجو و رتبه‌بندی Asset بر اساس Intent، Domain، Style و Tag |
| Inspect Asset | تحلیل یک Asset و وابستگی‌های آن |
| Search Templates | جستجوی Templateهای ثبت‌شده |
| Inspect Packages | بازسازی اطلاعات پکیج‌های شناخته‌شده |
| Validate Dependencies | بررسی Catalog و وابستگی‌های محتوایی |
| Validate Active Scene | بررسی FeedbackManager و FeelService در Scene فعال |
| Build AI Manifest | ساخت Manifest قابل بازیابی برای AI |

آخرین نتیجه هر عملیات در `Assets/GameKit/AI/LastAiGatewayResult.json` قرار می‌گیرد.

## قرارداد خروجی

خروجی تمام عملیات دارای `status`، `tool`، `message`، `assets`، `templates`، `dependencies` و `validation` است. این ساختار برای اتصال به ابزار خارجی AI و MCP قابل استفاده است.

## محدودیت اجرایی

Thumbnailهای AssetPreview ممکن است در اولین اجرا هنوز آماده نباشند. اجرای دوباره اسکن پس از تکمیل Import، Preview کامل‌تری تولید می‌کند. تشخیص License بر اساس مسیر و پوشه انجام می‌شود و برای پروژه تجاری باید Metadata منبع هر پکیج به‌صورت دستی تأیید شود.
