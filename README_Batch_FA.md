# اجرای GDK از خط فرمان

پوشهٔ Assets را با پروژهٔ میزبان ادغام کنید. برای اجرای Batch همان پروژه را در Editor باز نگه ندارید. launcher به Python 3 و Unity نصب‌شده نیاز دارد. در PowerShell یا ترمینال، به‌ازای هر اجرا یک نام تازه برای فایل گزارش بدهید.

```text
python Tools/gdk_gateway.py --unity "<Unity executable>" --project "<Unity project folder>" --request Tools/requests/scan.json --log unity-scan.log
```

از درخواست‌های scan، search، preview و build به ترتیب استفاده کنید. هر درخواست اجرای جداگانهٔ Unity است. JSON نتیجه روی stdout و گزارش Unity در فایل log قرار می‌گیرد. خطای عملیات یا خطای اجرای Unity با کد خروج غیرصفر گزارش می‌شود. وضعیت‌های partial، planned و already_exists را در خود JSON بررسی کنید. Play Mode برای تأیید رفتار لازم است.

برای بررسی یک Asset، operation را inspect و assetKey را GUID:localFileId یا مسیر Asset بگذارید. برای ساخت Variant، scenePath و کلیدهای pickupKey، soundKey و effectKey را در previewPickup و buildPickup مشخص کنید. compareScenes دو مسیر scenePath و secondScenePath می‌گیرد. templates و validateDependencies هم قابل‌فراخوانی‌اند. پوشهٔ اختیاری scope در scan کاتالوگ جاری را با نتیجهٔ همان دامنه جایگزین می‌کند. scan کامل برای بازگرداندن پوشش کل پروژه اجرا شود. برای تولید پیش‌نمایش‌های گرافیکی، اسکن داخل Editor می‌تواند لازم باشد چون launcher از nographics استفاده می‌کند.

لانچر با فرایند شبیه‌ساز برای متن فارسی، پاسخ موفق، خطای عملیات و نبود پاسخ آزموده شد. کامپایل و اجرای واقعی Unity انجام نشده‌اند.
