# Adivery ADS — مستندات اتصال

## نقش

این پوشه یک Wrapper C# برای SDK تبلیغات Adivery در Android است. Namespace اصلی `AdiveryUnity` است. کد روی پلتفرم‌های غیر Android با بررسی `Application.platform` بدون عملیات native برمی‌گردد.

## APIهای اصلی

### `Adivery`

- `Configure(string appId)` راه‌اندازی SDK و Event Executor.
- `SetLoggingEnabled(bool enabled)` فعال/غیرفعال کردن Log.
- `SetUserId(string userId)` تعیین شناسه‌ی کاربر.
- `PrepareInterstitialAd(string placementId)`، `PrepareRewardedAd`، `PrepareOfferWallAd` آماده‌سازی تبلیغ.
- `Show(string placement)` نمایش Placement آماده.
- `IsLoaded(string placementId)` وضعیت آماده بودن.

### کلاس‌های تبلیغ

- `BannerAd(placementId, bannerType, bannerPosition)`، `LoadAd`، `Show`، `Hide`، `Destroy` و Eventهای Load/Error/Click.
- `NativeAd(placementId)`، `LoadAd`، `IsLoaded`، `Destroy`، خواندن Headline/Description/Advertiser/CTA و Textureهای Image/Icon، و `RecordClick`.
- `AdiveryListener` Eventهای Loaded، Shown، Clicked، Closed و Error برای Interstitial، Rewarded و Offer Wall.

ثابت‌های Banner در `BannerAd` شامل `POSITION_TOP`، `POSITION_BOTTOM` و نوع‌های Banner، Large Banner و Medium Rectangle هستند.

## Threading

Callbackهای Java با `AdiveryEventExecutor` به صف Main Thread منتقل می‌شوند. `AdiveryEventExecutor.Initialize` یک GameObject دائمی مخفی می‌سازد و Eventها در `Update` اجرا می‌شوند.

## جریان Rewarded

1. `Adivery.Configure` را یک‌بار در شروع بازی اجرا کنید.
2. Listener را بسازید و Event `OnRewardedAdClosed` را ثبت کنید.
3. `PrepareRewardedAd(placementId)` را صدا بزنید.
4. فقط زمانی که `IsLoaded` درست است `Show(placementId)` را اجرا کنید.
5. پاداش را تنها بر اساس Event و وضعیت `AdiveryReward.IsRewarded` بدهید.
6. برای اتصال به GameKit، پاداش را از `RewardedAdOffer` یا `RewardService` عبور دهید.

## محدودیت‌ها

- در فایل ارسالی Android plugin binary/manifest همراه این پوشه دیده نمی‌شود. برای Build Android باید SDK native و تنظیمات Gradle/Manifest واقعی پروژه‌ی مقصد موجود باشد.
- این Wrapper خودش Consent، محدودیت دفعات، Retry و Analytics را مدیریت نمی‌کند.
- `Show` روی Placement نامعتبر یا Load نشده می‌تواند به رفتار SDK native وابسته باشد، بنابراین قبل از نمایش وضعیت را بررسی کنید.
