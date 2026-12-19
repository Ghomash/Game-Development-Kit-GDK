# تمپلیت‌های بررسی شناسایی دارایی‌ها
پوشهٔ Assets پچ را با پروژهٔ میزبان ادغام کنید. تعریف چهار نمونه در Assets/GDK/GameKit/Templates است. برای ساخت صحنه‌ها و بررسی در Unity، پروژه را در Editor ببندید و دستور زیر را اجرا کنید.

```
python Tools/gdk_template_suite.py --unity "<Unity>" --project "<Project>" --out gdk-templates-01 --play
```

صحنه‌های قابل‌ویرایش در Assets/GameKit/AI/Templates ساخته می‌شوند. در هر بار اجرا نام تازه‌ای برای out بدهید. اگر صحنه از قبل موجود باشد، همان صحنه اعتبارسنجی می‌شود. بدون --play فقط بررسی Edit Mode اجرا می‌شود.

دو نمونهٔ EmojiSheet برای انتخاب دو Sprite از یک PNG هستند. نمونه‌های PurpleCrystalTrial و StageGemTrial هرکدام سه آیتم، شمارنده و پیام پایان دارند. هر نمونه صدا و Prefab ذرات متفاوت دارد. گزارش TemplateVerificationReport.json مسیر، GUID و شناسهٔ زیر‌دارایی را با صحنهٔ ذخیره‌شده تطبیق می‌دهد و نتیجهٔ Play Mode را در صورت درخواست ثبت می‌کند. مسیرها و GUIDها از آرشیو مبنا و فایل‌های meta استخراج شده‌اند. تولید صحنه‌ها و کامپایل C# در Unity میزبان انجام می‌شوند.
