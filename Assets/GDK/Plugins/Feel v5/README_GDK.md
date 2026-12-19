# Feel v5 — مستندات وابستگی

## نقش

Feel v5 مجموعه‌ی More Mountains برای افزایش حس و بازخورد بازی است. در فایل ارسالی سه بخش اصلی دیده می‌شود: `MMFeedbacks`، `MMTools` و `NiceVibrations`، همراه Demoهای Built-in/URP/HDRP و منابع صدا، Haptic، Prefab و Material.

## بخش‌ها

- `MMFeedbacks`: سیستم Sequencer برای زنجیره‌ی Feedbackها؛ شامل صدا، Animation، Camera Shake، Flash، Particles، UI، Physics، Post-Processing و اتصال‌های اختیاری.
- `MMTools`: Helperها، Attributeها، Poolهای کوچک، ابزار Inspector و Utilityهای عمومی.
- `NiceVibrations`: Haptic موبایل و فایل‌های `.haptic` با اسمبلی `Lofelt.NiceVibrations`.
- `FeelDemos*`: Sceneهای نمونه برای یادگیری و تست، نه بخشی از منطق محصول.

## نقطه‌ی اتصال با پروژه

کامپوننت اصلی Feedback در v5 معمولاً `MMF_Player` است. یک Player، Feedbackهای پشت‌سرهم را نگه می‌دارد و با Play/Stop و Timing اجرا می‌کند. برای توسعه‌ی پروژه، Feedbackهای Feel را داخل `FeedbackCue` یا `FeedbackRelay` گیم‌کیت به‌عنوان Target/Effect قرار دهید و Lifecycle آن را کنترل کنید.

## وابستگی‌های شرطی

Assembly `MoreMountains.Tools` بر اساس نصب بودن Input System، Cinemachine، TextMeshPro، URP، HDRP، Post Processing، VFX Graph و UGUI Symbol تعریف می‌کند. قبل از استفاده از Feedbackهای خاص، وجود Package مربوط را بررسی کنید.

## نکات عملکرد و ادغام

- Demoها ممکن است وابستگی‌های اختیاری نصب‌نشده داشته باشند. برای Compile مستقل از Minimal Demo و فقط Featureهای موردنیاز استفاده کنید.
- زنجیره‌های Feedback را به Event Gameplay وصل کنید، نه به Polling سنگین در `Update`.
- Haptic و Camera Shake باید با تنظیمات Player و Platform قابل خاموش شدن باشند.
- منطق اقتصاد، Save، Reward و Analytics را در GameKit نگه دارید و Feel را برای Presentation/Feedback مصرف کنید.
