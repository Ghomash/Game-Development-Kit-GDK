# بسته D
پوشه Assets را با پروژه ادغام کنید. پچ شامل A تا D است. در منوی Ghomash > GameKit > AI > Gateway ابتدا Scan Project، سپس Build Pickup Demo و Build Second Pickup Demo را اجرا کنید. Compare Pickup Demo Dependencies وابستگی‌های ایستای مشترک و اختصاصی را گزارش می‌دهد. صحنه‌ها را جداگانه در Play Mode باز کنید. انتظار می‌رود شمارنده در هر صحنه از صفر به یک برسد.

نمونهٔ دوم از Sprite دکمهٔ جمع‌آوری، Coins2 و ItemSparkleBlue موجود در همان آرشیو استفاده می‌کند. برای بازی با پکیج خارجی، پکیج را وارد و اسکن کنید و BuildPickupVariant را با مسیر جدید زیر Assets/GameKit/AI و کلیدهای صریح Sprite، AudioClip و Prefab فراخوانی کنید. برای مقایسهٔ زمان اسکن اول و دوم، scanElapsedMilliseconds و reusedRecordCount را در AssetScanReport.json ثبت کنید. زمان گزارش تا قبل از نوشتن خروجی اندازه‌گیری می‌شود.

کامپایل، Play Mode، مقایسهٔ خروجی Unity و آزمون پروژهٔ دوم با پکیج خارجی هنوز باقی است.
