# ساخت و بررسی تمپلیت‌ها در Unity Editor
پوشهٔ Assets پچ را با پروژه ادغام کنید. بعد از تکمیل Import، در Edit Mode از مسیر Ghomash > GameKit > Templates گزینهٔ Build and Verify Asset Templates را بزنید. این فرمان کاتالوگ را اسکن می‌کند، چهار تمپلیت را بررسی می‌کند و صحنه‌های غایب را در Assets/GameKit/AI/Templates می‌سازد. اگر از قبل صحنه‌ای در مسیر باشد، فقط ارجاع‌های آن سنجیده می‌شوند.

فرمان Verify Saved Asset Templates ساختاری را که روی دیسک ذخیره شده است بررسی می‌کند و صحنهٔ غایب را خطا می‌گیرد. نتیجه، مسیر هر صحنه، شناسه‌های مورد انتظار و شناسه‌های واقعی در Assets/GameKit/AI/TemplateVerificationReport.json ثبت می‌شوند. نتیجهٔ passed_edit_mode یعنی مطابقت داده‌ها در Edit Mode تأیید شده است.

برای بررسی رفتار، صحنهٔ موردنظر را باز و Play کنید یا اسکریپت آزمون را با --play طبق README_Template_Suite_FA.md اجرا کنید. پچ سازگاری Asset Inventory و راهنمای آن نیز در ZIP حاضرند. کامپایل و اجرای Unity Editor در این محیط تأیید نشده است.
