# GDK Advanced Game Designer — Router 2.4 (Unity)

این نسخه بر روی پچ Unity-only 2.3.1 ساخته شده است. هر ۴۵ فایل نسخهٔ قبلی با محتوای اصلی حفظ شده‌اند. به دلیل خطای اتصال GitHub در محیط تولید، دو مخزن خارجی داخل این ZIP تعبیه نشده‌اند؛ نصب‌کننده آنها را روی سیستم کاربر دریافت و بررسی می‌کند. تا پیش از موفقیت نصب، Router وضعیت missing را برمی‌گرداند و تنها از منابع داخلی استفاده می‌کند.

## نصب روی Windows (PowerShell)

۱. از پروژه نسخه پشتیبان/commit تهیه کنید. ZIP را در روت پروژه Unity (همان محل Assets و AGENTS.md) باز کنید. اگر فایل‌های skill اصلی نسخهٔ جدیدتری دارند، نسخه قبلی را بازنویسی نکنید؛ فقط پوشهٔ جدید game-design-router و Tools/GDKSkillRouter را کپی کنید.

۲. Python 3.9+ و Git نصب باشند (Git فقط برای حالت دانلود لازم است). از روت پروژه:

```powershell
python Tools/GDKSkillRouter/import_sources.py --download
python Tools/GDKSkillRouter/activate_router.py
python Tools/GDKSkillRouter/router.py route "Game juice and feedback"
```

یا اگر مخزن‌ها را به شکل ZIP یا checkout کامل دریافت کرده‌اید:

```powershell
python Tools/GDKSkillRouter/import_sources.py --awesome "C:\Downloads\awesome-gamedev-agent-skills-main.zip" --bundle "C:\Downloads\game-design-skills-bundle-master.zip"
python Tools/GDKSkillRouter/activate_router.py
```

نصب‌کننده ابتدا هر دو منبع را کامل آماده می‌کند، وجود SKILL.md و مسیرهای امن را کنترل کرده و از بازنویسی Snapshot متفاوت امتناع می‌کند. تمام فایل‌های معمولی و منابع فرعی به همان صورت بایت‌به‌بایت نگهداری می‌شوند؛ فایل‌های مستقل LICENSE/LICENCE/COPYING و COMMERCIAL-LICENSE مطابق درخواست شما وارد نمی‌شوند. NOTICE، اشاره‌های مجوز در README و هدرهای حق نشر تغییر نمی‌کنند. پیش‌شرط استفاده، اجازهٔ حذف فایل مستقل مجوز نیز هست. متادیتای Git و checkoutهای ناسالم، symlink و submodule پشتیبانی نمی‌شوند و به‌صورت خاموش حذف نمی‌شوند. برای ZIP یا پوشهٔ بدون Git، شناسهٔ هش منبع ثبت می‌شود، نه commit تأییدشده.

## ساختار

- Assets/GDK/Skills/GDK/game-design-player-experience: نسخهٔ اصلی ۲.۳.۱ بدون تغییر.
- Assets/GDK/Skills/GDK/game-design-router: مدخل انتخاب مهارت و سه گردش‌کار Unity/GDK.
- ThirdParty/AgentSkills/awesome-gamedev-agent-skills و game-design-skills-bundle: بعد از نصب، Snapshot جداگانه هر مخزن، خارج از Assets؛ محتوای Godot/Unreal در صورت وجود فقط به‌صورت غیرفعال برای حفظ ساختار باقی می‌ماند.
- ThirdParty/AgentSkills/sources-manifest.json: شناسه منبع و SHA-256 تک‌تک فایل‌ها و لیست موارد مجوز مستثنی.
- Tools/GDKSkillRouter/catalog.json: کاتالوگ تولیدشده، وضعیت منابع خارجی، تشخیص تکرار دقیق/هم‌نام و هم‌پوشانی موضوعی.

## استفادهٔ عامل AI

```powershell
python Tools/GDKSkillRouter/router.py route "طراحی آموزش اولین تجربه بازی"
python Tools/GDKSkillRouter/router.py route "feedback on collecting coins" --max-external 0
python Tools/GDKSkillRouter/router.py route "game juice" --byte-budget 10000 --max-external 1
python Tools/GDKSkillRouter/router.py index
```

Router با امتیازدهی کلیدواژه‌ای انگلیسی/فارسی حداکثر دو موضوع را انتخاب می‌کند. به‌صورت پیش‌فرض حداکثر یک منبع خارجی پیشنهاد داده می‌شود. هیچ فایل خارجی اجرا نمی‌شود و عامل باید فقط فایل‌های انتخابی را بخواند. سقف حجمی بایت است نه تخمین قطعی توکن. تعریف موضوع‌ها در topics.json قابل توسعه است. فایل‌های ناشناخته یا چندموتوره نیاز به بازبینی دارند؛ تشخیص معنایی یا تناقض واقعی با LLM خودکار نشده است. AGENTS.md پس از اجرای activate_router.py بدون بازنویسی مابقی محتویات، با یک بخش قابل شناسایی به‌روزرسانی می‌شود.

برای تبدیل توصیه به وظایف، از workflow مرتبط و task_template.json استفاده کنید. عامل پس از بررسی Unity فایل JSON را تکمیل و با دستور زیر کنترل ساختاری می‌کند:
```powershell
python Tools/GDKSkillRouter/validate_tasks.py "path-to-task-plan.json"
```
این ابزار اجرای Unity یا موفقیت تست را تضمین نمی‌کند.

## تست

```powershell
cd Tools/GDKSkillRouter
python -m unittest -v test_router
```
پنج تست خودکار در محیط تولید با منابع مصنوعی گذرانده شدند. تست واردسازی دو مخزن اصلی و اجرای Unity روی سیستم واقعی انجام نشده است. در صورت تغییر فایل‌های imported، Router آنها را غیرقابل اعتماد می‌داند تا نصب معتبر مجدد انجام شود. برای بروزرسانی مخزن، ابتدا نسخه قبلی را پشتیبان بگیرید و از مسیر مقصد خارج کنید.
