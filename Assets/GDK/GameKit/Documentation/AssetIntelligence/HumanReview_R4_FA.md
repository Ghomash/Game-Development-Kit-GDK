# GDK Asset Intelligence Studio — R4 / 1.3.0
## Human Review Studio
نسخه تجمعی R1 تا R4. روی پروژه GDK دارای کد Editor قبلی نصب شود؛ فایل‌های R1–R3 حذف نشوند. پوشه Assets را در ریشه پروژه ادغام کنید. فایل‌های meta پیشین ثابت مانده‌اند.

### مسیر استفاده
1. از منوی Ghomash > GDK > Assets > Knowledge > Asset Intelligence Studio ابزار را باز کنید.
2. Scope را انتخاب و Scan کنید. Explorer برای انتخاب دقیق Assetها و Preview برای تولید شواهد است. تحلیل Ollama همچنان فقط با فرمان دستی از AI Analysis انجام می‌شود.
3. Human Review: ستون چپ جستجو، انتخاب و فیلتر وضعیت ذخیره‌شده؛ ستون وسط Preview و ورق‌زدن فریم‌ها و مدل تحلیل؛ ستون راست مقدار خام پیشنهادی AI و مقدار اصلاح‌شده.
4. Override را فعال کنید؛ مقدار خالی صریح نیز معتبر است. Lock فیلد را از تغییر مستقیم و گروهی محافظت می‌کند؛ برای اصلاح دستی ابتدا Unlock کنید. فهرست‌ها یک مقدار در هر خط دارند.
5. Human only برای ثبت نظر انسانی بدون ارث‌بری AI است. برای تأیید باید توضیح و دسته معنایی داشته باشید؛ اگر حالت Human only فعال نیست، شواهد فعلی AI نیز الزامی است.
6. Save draft / Approve / Reject به‌صورت صریح ذخیره می‌کنند. تغییر بدون ذخیره روی تغییر Asset یا خروج از تب هشدار دارد؛ بستن یا reload دامنه Unity ممکن است پیش‌نویس ذخیره‌نشده را از بین ببرد.
7. Restore نسخه تاریخی را به پیش‌نویس تبدیل می‌کند؛ ذخیره آن یک revision جدید ایجاد می‌کند. هیچ‌گاه تأیید تاریخی خودکار احیا نمی‌شود.
8. Bulk edit فقط روی انتخاب Explorer، بدون پیش‌نویس ذخیره‌نشده، با تأیید کاربر انجام می‌شود؛ قفل‌ها رد می‌شوند. تغییر گروهی وضعیت را draft می‌کند. در ستون Preview برای همان Asset دو دکمه مستقیم وجود دارد: «Regenerate this asset's preview (current settings)» برای ساخت دوبارهٔ Preview با تنظیمات/پس‌زمینهٔ فعلی، و «Re-analyze this asset with AI (local Ollama)» برای تحلیل مجدد همان Asset با مدل محلی حتی اگر تحلیل فعلی موجود باشد. این دو عملیات انتخاب Explorer را تغییر نمی‌دهند، در صورت وجود پیش‌نویس ذخیره‌نشده یا اجرای صف دیگر غیرفعال‌اند و پس از پایان، شواهد Human Review به‌روزرسانی می‌شود؛ Preview قبلی تا انتشار موفق نسل جدید حفظ می‌شود.

### معماری داده
- HumanReviewRepository: ProjectSettings/GDK/AssetIntelligence/human_review.json (دقیقاً کنار discovery.json و ai_analysis.json؛ مسیر واقعی از DiscoveryStore.FilePath مشتق می‌شود). نسخه schema=1. ذخیره اتمیک، نسخه پشتیبان .bak، قفل موقت فایل و کنترل revision. تاریخچه انسانی محدود نشده، در سطح پروژه قابل نگهداری در Git است. فایل .lock داده نیست.
- HumanReviewRecord: exact objectKey، notes، manualOnly، status، revision، sourceHash، assetPath، analysisId، previewIdentity و overrideهای فیلد. AI اصلی هرگز توسط بازبینی تغییر نمی‌کند.
- ReviewResolver: Effective / Provenance / Status. اولویت override صریح > AI موروثی > مقدار خالی. approved فقط با شواهد فعلی معتبر است؛ دوباره‌تحلیل، تغییر Asset، تغییر preview یا تغییر Scope می‌تواند وضعیت needs review بسازد. فیلتر چپ وضعیت ذخیره‌شده است، نه ارزیابی زنده همه فریم‌های پروژه؛ وضعیت واقعی Asset متمرکز در Inspector و هنگام ذخیره ارزیابی می‌شود.
- ReviewEvidence: روی main thread یونیتی، بررسی Scope و GUID/local ID، hash وابستگی، رسید preview، checksum تصاویر و هویت نسل فریم‌ها. خروجی AI قدیمی R3 سازگار باقی می‌ماند اما شمار دقیق فریم‌های ارسال‌شده در آن قابل بازسازی نیست و با برچسب legacy نمایش داده می‌شود. از R4 فقط نام فریم‌های واقعی ارسال‌شده ثبت می‌شود و تغییر نسل در زمان درخواست نتیجه را نامعتبر می‌کند.
- Human-only approval مستقل از وجود AI است؛ اسکن تازه و شناسایی دقیق Asset الزامی است.
- پیش‌نمایش‌های نسل‌های قبلی طبق سیاست R2 ممکن است پاک شوند؛ تاریخچه انسانی حفظ می‌شود اما آرشیو تصویر تاریخی جداگانه نیست.
- Family/collection فیلد انسانی است؛ خوشه‌بندی خودکار، جستجوی معنایی و صادرات Agent Catalog مربوط به فاز بعدی است. نظرات کاربر خودکار به Ollama ارسال نمی‌شوند.

### تست پذیرش
از منوی Knowledge، Run Human Review Smoke Check را اجرا کنید. فایل موقت خارج از پروژه می‌سازد و پاک می‌کند. سپس در Unity واقعی: Sprite و Prefab را اسکن کنید؛ preview بسازید؛ تحلیل دستی انجام دهید؛ override و lock و notes را ذخیره/تأیید کنید؛ تحلیل مجدد انجام دهید؛ تأیید باید needs review شود و override بماند؛ bulk append روی دو Asset با یکی قفل‌شده، و Restore را آزمایش کنید. تغییر فایل منبع، حذف تصویر و تغییر Scope را نیز بررسی کنید. اجرای Unity و Ollama در محیط ساخت بسته ممکن نبود؛ این Smoke Check هنوز در Unity اجرا نشده است.
