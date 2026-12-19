# گزارش ارتقای Utility و TaskManager

## نقاط قوت Utility

- مجموعه‌ای از ابزارهای عمومی برای Pool، Singleton، State Machine، Path، UI، Vibration و Event Handler
- وجود Assembly Definition برای Runtime و Editor
- وجود ابزارهای قابل استفاده در چند پروژه‌ی Unity

## نقاط ضعف Utility قبل از ارتقا

- `Pool<T>` امکان آزادسازی تکراری داشت و از `async void` و Thread Delay برای شیءهای Unity استفاده می‌کرد.
- `PoolsManager` دیکشنری داخلی را مقداردهی نکرده بود و فقط با `Pool<Component>` کار می‌کرد.
- بعضی نام‌گذاری‌ها و APIها قدیمی یا دارای غلط تایپی بودند.
- ابزار عمومی ذخیره‌سازی JSON و مدیریت خطای فایل وجود نداشت.
- نسخه‌ی پکیج برای Unity قدیمی ثبت شده بود.

## ارتقاهای Utility

- جلوگیری از ورود چندباره‌ی یک شیء به Pool
- اضافه‌شدن `Count` و بررسی Null
- جایگزینی تأخیر Thread با Scheduler مبتنی بر Coroutine
- اصلاح `PoolsManager` برای ثبت و دریافت Poolهای Typed
- اضافه‌شدن `SafeJsonFile` برای ذخیره‌سازی اتمیک و مدیریت خطای JSON
- ارتقای نسخه و توضیحات Package

## نقاط قوت TaskManager

- مدل داده‌ی نسبتاً کامل برای Board، List، Card، Checklist، Label، Comment، Attachment و Dependency
- ذخیره‌سازی Debounced و ساخت Backup
- Migration نسخه‌ی داده
- Template، Workspace Profile، Activity History و اتصال به Unity Objectها
- پنجره‌های Editor برای Dashboard، Board، Quick Capture و Planning

## نقاط ضعف TaskManager قبل از ارتقا

- ابزار رسمی برای Export و Import داده وجود نداشت.
- اعتبارسنجی شناسه‌های تکراری و Dependencyهای نادرست در دسترس نبود.
- Package metadata و نسخه‌ی مستقل نداشت.
- ابزار تعمیر و بازکردن پوشه‌ی داده در منوی مشخص وجود نداشت.

## ارتقاهای TaskManager

- اضافه‌شدن JSON Export و Import با تأیید کاربر
- اضافه‌شدن Data Validator برای Board، List، Card و Dependency
- اضافه‌شدن منوهای Editor برای Validation، Export، Import و Open Data Folder
- اضافه‌شدن Package metadata و Assembly Definition
- حفظ ساختار قبلی داده و سازگاری با Migration موجود

## امکانات پیشنهادی مرحله‌ی بعد

- جست‌وجوی Full-Text با Index داخلی
- گزارش زمان برنامه‌ریزی‌شده و زمان واقعی
- اتصال Task به Git Commit و Branch
- Export به CSV و Markdown
- داشبورد وابستگی‌ها و مسیر بحرانی
- تست خودکار Editor و Migration
- پشتیبان‌گیری زمان‌بندی‌شده و نگهداری چند نسخه

## امکانات جدید نسخه‌ی بعد

- `ValidationIssue`، `IValidatable` و `Validation` برای اعتبارسنجی مشترک Utility
- `TimerScheduler` با `TimerHandle` و قابلیت Cancel
- جست‌وجوی Task با Queryهایی مانند `type:bug priority:high assignee:amir`
- Command Palette برای دسترسی سریع به ابزارهای TaskManager
