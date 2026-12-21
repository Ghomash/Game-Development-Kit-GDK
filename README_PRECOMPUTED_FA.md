# GDK — پایگاه دانش آماده گرافیک‌ها

این بسته حاصل مشاهده مستقیم تصاویر منبع در نسخه در دسترس GDK (پایه Git: 8ffcdbd به همراه فایل‌های موجود در workspace) است. داده‌ها از Ollama دریافت نشده‌اند. تحلیل فایل منبع با رندر زنده Unity یکسان نیست.

## نصب
محتوای ZIP را در ریشه پروژه GDK (کنار Assets و Tools) استخراج کنید. فایل‌های جدید اضافه می‌شوند و فایل‌های پایتون اصلی جایگزین نمی‌شوند. این بسته تصاویر خریداری‌شده را بازنشر نمی‌کند.

بدون نصب Unity یا Ollama، برای جست‌وجوی داده‌های آماده فقط Python 3 لازم است:
```powershell
python Tools/VisualIntelligence/precomputed_search.py --query "gold coin" --package gui_kit --kind sprite --observed-only --limit 8
python Tools/VisualIntelligence/precomputed_search.py --query "lightning" --package epic_toon_fx --kind texture --observed-only
python Tools/VisualIntelligence/precomputed_search.py --query "قفل آبی" --package gui_kit --kind sprite
```
برای نمونه صفحات رابط، گزینه --include-reference را فعال کنید. --group و --key به ترتیب گروه و شناسه Unity را دقیق فیلتر می‌کنند.

## اتصال اختیاری به Visual Intelligence V3
```powershell
python Tools/VisualIntelligence/integrate_precomputed.py --check
python Tools/VisualIntelligence/integrate_precomputed.py
python Tools/VisualIntelligence/visual_search.py search --query "gold coin" --package gui_kit --kind sprite --limit 10
```
اسکریپت تنها در صورت تطبیق ساختار V3 تغییر محدود اعمال می‌کند و نسخه قبلی visual_search.py را با پسوند .py.precomputed-backup نگه می‌دارد. اتصال موتور V3 برای رکوردهای موجود در کاتالوگ آن است؛ جست‌وجوی مستقل همه رکوردهای آماده را پوشش می‌دهد. اگر موتور قدیمی‌تر یا جدیدتر سازگار نبود، جست‌وجوی مستقل همچنان قابل استفاده است. داده‌ها به عنوان رکوردهای رسمی تأییدشده در بانک SQLite مربوط به Ollama تزریق نمی‌شوند و تأیید Gateway دور زده نشده است. در صورت استفاده از embedding قبلی V3، شاخص embedding را با تنظیمات قبلی بازسازی کنید.

## پوشش
- ۱۱۳۲ مسیر تصویر: ۱۱۲۷ تصویر قابل مشاهده و بررسی، ۵ فایل PSD فقط اشاره‌گر LFS.
- ۳۲۳۶ شناسه مجزای Unity: ۲۰۱۰ رکورد دارای شواهد تصویری مستقیم (برخی Texture و Sprite یک فایل هستند)، ۷۲ رکورد زیر-اسپریت با اندازه‌گیری crop بدون کپشن مستقل، ۱۱۵۴ رکورد فنی/استنباطی بدون رندر.
- ۴۰۲۲ گروه شامل ۲۸۱۷ گروه چندعضوی؛ ۲۷۲۵۱ رابطه. گروه‌بندی تقریبی از دسته، موتیف، پوشه، خانواده نام و هش دقیق فایل.
- سه پکیج واقعی: GUI Kit Casual Game، Epic Toon FX و All In 1 Sprite Shader.
- ۸ مدل FBX فقط اشاره‌گر LFS؛ ۵ PSD نیز قابل خواندن نیستند. مسیرهای غایب در Manifest از جمله Feel و Camera Filter Pack بررسی تصویری نشده‌اند.

## اعتبار و محدودیت
تصاویر منبع و رنگ‌های نمونه‌برداری‌شده به معنای رندر واقعی Prefab، Material، Shader یا انیمیشن نیستند. داده‌های فنی از Manifest آمده‌اند؛ قبل از استفاده در بازی اعتبارسنجی زنده لازم است. طبقه‌بندی معنایی ترکیبی از کپشن مشاهده‌شده و قواعد استنباطی است و ممکن است دارای موارد مرزی باشد. هیچ مدل یا افکتی با تصویر ساختگی برچسب نخورده است. شناسه‌های شیء، مسیر، هش منبع و متا بررسی شده‌اند. از دسته‌ها به عنوان پیشنهاد جست‌وجو استفاده کنید، نه گواه قابلیت فنی. 
برای اجرای دوباره آزمون: python Tools/VisualIntelligence/test_precomputed_knowledge.py
برای بازسازی داده‌ها بعد از تغییر پروژه: Pillow لازم است؛ سپس python Tools/VisualIntelligence/build_precomputed_knowledge.py
راهنمای مخصوص عامل هوش مصنوعی در فایل AI_USAGE.md قرار دارد.
