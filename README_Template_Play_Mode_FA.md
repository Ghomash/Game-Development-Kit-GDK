# آزمون Play Mode تمپلیت‌ها در Unity Editor
پوشهٔ Assets پچ را با پروژهٔ میزبان ادغام کنید. صحنه‌های باز را ذخیره کنید و در Edit Mode از مسیر Ghomash > GameKit > Templates ابتدا Build and Verify Asset Templates و سپس Run Template Play Mode Checks را اجرا کنید.

آزمون هر صحنهٔ خروجی را به ترتیب وارد Play Mode می‌کند. رفتار برداشت، جلوگیری از برداشت تکراری، رویداد صدا، ایجاد افکت و در تمپلیت سه آیتمی متن CurrencyView و پیام پایان سنجیده می‌شوند. پس از پایان سری، چیدمان صحنه‌های قبلی بازیابی می‌شود و TemplatePlayModeReport.json در Assets/GameKit/AI نتیجهٔ جداگانهٔ هر صحنه را ثبت می‌کند. TemplateVerificationReport.json همچنان گزارش تطبیق شناسهٔ دارایی‌ها در Edit Mode است.

تأیید سازگاری و اجرای C# روی Unity 6000.6.4f1 هنوز باقی است.
