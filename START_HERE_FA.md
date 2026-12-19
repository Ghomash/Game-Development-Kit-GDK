# بستهٔ کامل Assets پروژهٔ GDK

این بسته آرشیو پایهٔ GDK و آخرین پچ تجمعی را یکجا دارد. شاخه‌های Assets، ابزارهای Python و راهنمای مراحل مختلف همراه بسته هستند. Packages و ProjectSettings پروژهٔ میزبان در آرشیو پایه وجود نداشتند.

## نصب روی Unity 6000.6.4f1

۱. از پروژهٔ میزبان یک کپی بگیرید. اگر GDK قبلاً در پروژه موجود است، پوشه‌های متناظر را با فایل‌های بسته ادغام کنید و فایل‌های meta را حفظ کنید. اگر پروژهٔ میزبان تازه است، وابستگی‌های پروژهٔ اصلی را در Package Manager نصب کنید. GDK در asmdefهای خود به Input System و TextMeshPro ارجاع دارد و افزونه‌های همراه ممکن است وابستگی‌های دیگری داشته باشند.
۲. اگر Asset Inventory 3.6.0 را از بستهٔ آفلاین داخل Assets/GDK/ThirdParty/Packages وارد می‌کنید، ابزار Tools/gdk_inventory_compat.py را طبق README_Asset_Inventory_Unity66_FA.md اجرا کنید.
۳. در Unity، از Ghomash > GameKit > Templates به‌ترتیب Build and Verify Asset Templates و Build Gem Shop Trial را اجرا کنید. صحنه‌ها در Assets/GameKit/AI/Templates و Assets/GameKit/AI/ShopTemplates ساخته می‌شوند.
۴. صحنه‌های باز را ذخیره کنید و Run Template Play Mode Checks را اجرا کنید. گزارش‌های TemplateVerificationReport.json و TemplatePlayModeReport.json در Assets/GameKit/AI نوشته می‌شوند.
۵. برای آزمایش پکیج گرافیکی تازه، از Imported Graphics Trial در همان منو استفاده کنید.

پسوند خراب newline+00 در نام فایل‌های Sirenix اصلاح شد تا مسیرها قابل استخراج در ویندوز باشند. ArchivePathCorrections.json مسیرهای اصلاح‌شده را ثبت می‌کند. داده‌های فایل‌های پایه با همان محتوا ادغام شدند، مگر فایل‌هایی که در پچ تجمعی جایگزین شده‌اند.

بسته به پروژهٔ میزبان Unity نیاز دارد. تست کامپایل و Play Mode روی 6000.6.4f1 هنوز انجام نشده است.
