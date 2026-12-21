# GDK Asset Intelligence Studio — Release 1 v1.0.0

مبنای توسعه: commit `f43c3977f9d76a85176ea5e4e974450fa59dc1f4`، Unity 6000.6.4f1.

## نصب و اجرای آزمایشی
1. از پروژه نسخه پشتیبان یا commit بگیرید. پوشه Assets داخل ZIP را در ریشه پروژه Unity ادغام کنید؛ فایل‌های فعلی را حذف نکنید.
2. منتظر پایان Import و Compile در Unity بمانید. Console را بررسی کنید.
3. از منوی `Ghomash > GDK > Assets > Knowledge > Asset Intelligence Studio` پنجره را باز کنید.
4. در Scope پوشه‌ها را به‌صورت صریح Include یا Exclude کنید. پروفایل جدید قابل تعریف است. Scope خالی اسکن نمی‌شود.
5. Scan selected folders را بزنید؛ Explorer نتایج را با فیلتر نوع و نقش، جست‌وجو، حالت Grid/List و جزئیات فنی نشان می‌دهد.
6. رکوردهای موردنظر را انتخاب کنید. Selection / Issues شناسه‌ها و خطاها را نشان می‌دهد. انتخاب‌ها هنوز Preview یا مدل را اجرا نمی‌کنند.
7. برای تست اختیاری، منوی `Run Discovery Smoke Check` را در Edit Mode اجرا کنید. فقط یک پوشه موقت با نام یکتا ایجاد می‌شود؛ در پایان حذف می‌شود. نتیجه PASS یا خطا در Console گزارش می‌شود.

## ممیزی مبنا و تصمیم ادغام
- GameKitAssetScanner.InspectAsset هم Metadata و هم Thumbnail تولید می‌کند. برای اسکن صرفاً فنی استفاده نشده است. متد موجود ObjectKeyOf برای GUID:local ID استفاده شده است.
- GameKitLocalAssetIntelligence.CaptureSelected اسکن و پیش‌نمایش را در یک مرحله انجام می‌دهد و تنها دسته‌های بصری مشخص را ثبت می‌کند. در Release 2 لازم است نقطه ورود انتخاب دقیق ObjectKey اضافه شود؛ فراخوانی CaptureSelected با یک پوشه برای انتخاب یک دارایی مناسب نیست.
- GameKitVisualExtractor دارای پیاده‌سازی‌های رندر فعلی برای Sprite، Texture، مدل، Material، VFX و UI است؛ در Release 2 پس از ممیزی ایمنی و آزمون واقعی قابل استفاده مجدد هستند.
- GameKitLocalAssetDashboard و local_asset_v2.py ابزارهای دانش و جست‌وجوی فعلی هستند. هیچ‌کدام تغییر نکرده‌اند. ادغام آینده باید از بانک دانش موجود استفاده کند و از ایجاد دو بانک تحلیل رقابتی جلوگیری کند.
- فایل‌های جدید در اسمبلی Editor فعلی قرار دارند؛ هیچ نیاز جدیدی به Odin، SQLite خارجی، Asset Inventory یا Ollama برای Discovery نیست.

## سیاست اسکن و داده
- فقط مسیرهای Unity داخل Assets که زیر Include هستند و زیر Exclude نیستند بررسی می‌شوند. پوشه‌های Assets/GDKGenerated و Assets/GameKit/AI همواره مستثنا هستند.
- مسیرهای دیگر صرفاً ممکن است در فهرست ارجاع وابستگی مستقیم ظاهر شوند؛ اسکنر آن‌ها را برای تحلیل مستقل وارد نمی‌کند. این محدودسازی یک سیاست مسیر منطقی Unity است، نه sandbox فایل سیستم.
- اطلاعات فنی از Unity API؛ نقش‌های Prefab از کامپوننت‌ها، نه استنباط مدل. نوع اصلی از نقش‌ها متمایز است.
- همه آبجکت‌های قابل آدرس‌دهی بازگشتی فایل اصلی و Sub-Assetهای بازگردانده‌شده توسط LoadAllAssetsAtPath، به‌جز Componentها، ثبت می‌شوند. فایل بدون Unity object در Issues گزارش می‌شود.
- فایل‌های دارای چند Sub-Asset یک حجم فایل مشترک دارند. حجم رکوردها را نباید برای محاسبه حجم پروژه جمع زد.
- رکوردهای قبلی حذف نمی‌شوند؛ وضعیت out_of_scope، missing، scan_error یا not_discovered دریافت می‌کنند.
- اسکن بر اساس snapshot است. با تغییر AssetDatabase در حین اجرا یا لغو، نتیجه جدید ذخیره نمی‌شود. پس از بازکردن مجدد Unity، برای ثبت انتخاب عملیاتی اسکن مجدد لازم است؛ کش مسیرهای بدون تغییر استفاده می‌شود.
- وضعیت کامل در `ProjectSettings/GDK/AssetIntelligence/discovery.json` ذخیره می‌شود. این داخل پروژه است اما خارج Assets تا Import و Build ناخواسته ایجاد نکند. نسخه پشتیبان .bak در ذخیره بعدی ساخته می‌شود.
- Cache از GUID، مسیر، dependency hash و حجم فایل استفاده می‌کند. Move باعث بررسی دوباره می‌شود ولی هویت حفظ می‌شود. Force full inspection برای دور زدن کش وجود دارد.
- Preview و AI Metadata در این نسخه ساخته نمی‌شوند. Grid تنها آیکون نوع را نمایش می‌دهد.

## قرارداد پیشنهادی برای ماژول بعدی
`DiscoveryRecord.objectKey` کلید دقیق GUID:local ID است. `selectedKeys` ورودی صریح کاربر برای تولید Preview در آینده است. عامل بعدی باید فقط کلیدهای انتخابی، در Scope معتبر و snapshot به‌روز را resolve کند و ابتدا dependency hash فعلی را با رکورد مقایسه کند. در صورت عدم تطابق باید درخواست اسکن مجدد کند. رکوردهای inactive و تاریخی مجوز پردازش نیستند.

## وضعیت تست
- تست Smoke Check داخل Unity آماده است، اما در محیط تولید بسته Unity Editor نصب نبود و اجرا نشده است.
- بررسی syntax فایل‌های C# با tree-sitter انجام شده است؛ این بررسی جایگزین کامپایل Unity یا تست Editor نیست.
- پیش از استفاده در پروژه اصلی، smoke check و سناریوهای تجربی زیر را در نسخه Unity هدف اجرا کنید: Sprite Sheet با چند Sprite، Texture، Prefab چندنقشی، AudioClip، حذف/انتقال فایل، Scope با ریشه‌های هم‌پوشان، Cancel وسط اسکن، بازکردن مجدد Editor، خطای ذخیره.
- اسکن از Edit Mode مجاز است. عملیات Unity روی Thread اصلی انجام می‌شوند. یک فایل بزرگ ممکن است بیش از بودجه زمانی یک frame زمان بگیرد؛ کار به ازای فایل تقسیم شده، نه به ازای هر آبجکت.
- این بسته Release 1 است؛ Preview، Ollama، Human Review و گروه‌بندی در نسخه‌های بعدی خواهند آمد.
