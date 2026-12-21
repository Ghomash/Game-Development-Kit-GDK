# ۲۹ — راهنمای Setup پلتفرم Monetization، Ads و Consent (Stage 14)

## دامنه و وضعیت فعلی

این سند راهنمای عملی برای اتصال Provider تبلیغات در GDK، تفکیک محیط Test/Production، الزامات Consent/Privacy و چک‌لیست راه‌اندازی Android است. خلاصه‌ی وضعیت تأییدشده‌ی مخزن:

- لایه‌ی Runtime و `AdsFlowService` با `MockAdProvider` و Validator در Editor کامل و تست‌شده‌اند.
- Adapter `AdiveryAdProvider` در `Assets/GDK/GameKit/Integrations/Adivery` فقط در برابر Wrapper C# موجود در `Assets/GDK/Plugins/Adivery ADS` کامپایل می‌شود.
- **Native SDK (کلاس‌های Android مانند `com.adivery.sdk.plugins.unity.AdiveryUnity`) و فایل‌های Android Manifest/Gradle/Resolver مربوط به Adivery در این مخزن نصب یا تنظیم نشده‌اند.** طبق `Assets/GDK/Plugins/Adivery ADS/README_GDK.md`، Android plugin binary/manifest همراه Wrapper ارسالی وجود ندارد.
- `Assets/GameKit/Project/Data/Stages8_14/AdConfig_Production.asset` یک Placeholder با `providerKind=Adivery`، `environment=Production` و `appId` خالی است؛ Validator آن را با `missing_app_id` و `production_not_configured` رد می‌کند و گزارش Editor `productionReady=false` می‌دهد.
- هیچ تست واقعی روی دستگاه Android/Emulator، هیچ نمایش واقعی Rewarded/Interstitial/Banner و هیچ Callback واقعی Adivery انجام نشده است. تا زمانی که این موارد انجام نشوند، Production-Ready نیست.

## ۱. محیط تست (Editor و Play Mode بدون شبکه تبلیغاتی)

1. Asset `Assets/GameKit/Project/Data/Stages8_14/AdConfig_Test.asset` با `providerKind=Mock`، `environment=Test` و سه Placement (`rewarded_ad`، `interstitial_ad`، `banner_ad`) در پروژه هست و Validator آن را بدون خطا می‌بیند.
2. در صحنه/سرویس، `AdsFlowService` را با `AdConfig_Test` مقداردهی کنید (`Configure` یا فیلد Serialized)؛ Provider `Mock` به‌صورت خودکار ساخته می‌شود و برای اجرای Checkهای Edit Mode و تست‌های جریان تبلیغ نیازی به شبکه یا SDK واقعی نیست.
3. برای تست دستی، از `MockAdProvider` با گزینه‌های `AutoComplete`، `DuplicateNextCallback`، `DefaultRewardedOutcome`، `InitSucceeds`، `HoldInitCallback`/`CompleteHeldInitialization` و `EmitPendingRewarded`/`EmitPendingInterstitial` استفاده کنید (یا در Play Mode با Mock Config کار کنید).
4. منوی `Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration` را اجرا کنید؛ انتظار: Config تست `issueCount=0`، Config تولیدی دارای حداقل یک خطا تا زمان وارد کردن `appId` واقعی و `productionReady=false`.

## ۲. تفکیک Test و Production و مدیریت Secret

- **هرگز** `appId`، Ad Unit/Placement ID حساس، Token یا Secret را در سورس کد Hard-Code نکنید. `appId` فقط از Asset محیط مربوطه خوانده می‌شود.
- Assetهای محیطی را جدا نگه دارید: `AdConfig_Test.asset` (`environment=Test`، `providerKind=Mock`) و `AdConfig_Production.asset` (`environment=Production`، `providerKind=Adivery`). `AdConfigValidator` استفاده از Mock در Production (`mock_in_production`)، نبود Provider در Test (`test_provider_missing`) و نبود `appId` برای Adivery (`missing_app_id`/`production_not_configured`) را تشخیص می‌دهد.
- `appId` و Placement IDهای واقعی Production را در Asset/Build Setting محیط Build واقعی وارد کنید و آن Asset حاوی مقدار واقعی را در مخزن عمومی Commit نکنید؛ از Secret Manager/CI یا Asset جداگانه‌ی محلی استفاده کنید.
- `AdPolicy` و Placementها را با `AdConfigValidator.Validate` بررسی کنید: شناسه‌ی تکراری Placement/شبکه، Capهای منفی، فرمت/پاداش ناسازگار، نبود پاداش برای Rewarded، وجود پاداش برای غیر Rewarded و غیرفعال بودن `requireConsent` خطا هستند.
- `banner_ad`، `interstitial_ad` و `rewarded_ad` هر کدام Placement جدا دارند؛ `EffectiveFormat` باید با `AdConfigValidator` و تست‌های Format مطابقت داشته باشد.

## ۳. الزامات Consent و Privacy

- پیش از هر نمایش تبلیغی که `requireConsent=true` دارد (پیش‌فرض امن)، باید Consent مربوط به `ConsentPurpose.Ads` در `ConsentSystem` برابر `true` باشد. در غیر این صورت `AdsFlowService` و `MonetizationFlow` نتیجه‌ی `ConsentRequired` می‌دهند و Provider اصلاً صدا زده نمی‌شود (Fail-Closed).
- `ConsentSystem` برای هر Purpose (`Ads`، `Analytics`، `Notifications`) وضعیت جدا نگه می‌دارد؛ Consent آنالیتیکس به‌صورت خودکار Consent تبلیغات را نمی‌دهد. `ConsentChanged` فقط در تغییر واقعی منتشر می‌شود و رویداد `consent_updated` از مسیر Analytics (پس از Consent معتبر Analytics) ثبت می‌شود.
- داده‌های ارسالی GDK به لایه‌ی تبلیغات محدود به شناسه‌ی Placement و نتیجه‌ی نمایش/پاداش است؛ GDK عمداً Device Fingerprint، Email، Phone، Password، Token یا محتوای کاربر جمع‌آوری نمی‌کند. خود SDK ثالث (Adivery) ممکن است طبق سیاست و مستندات خودش داده پردازش کند؛ سیاست حریم خصوصی بازی و رضایت کاربر باید پیش از فعال‌سازی SDK واقعی نهایی شود.
- در صورت رد Consent تبلیغات، بازی باید کامل قابل بازی باشد و تبلیغی نمایش داده نشود؛ UI باید مسیر تغییر Consent را در اختیار کاربر بگذارد (مسئولیت طراحی UI/سیاست محصول خارج از Runtime است).
- از `AnalyticsService` فقط با Consent `Analytics` داده ارسال می‌شود و Payloadهای حساس Redact می‌شوند؛ جزئیات در `Modules/Analytics.md` و `Modules/Platform.md`.

## ۴. چک‌لیست یکپارچه‌سازی Android و Adivery (انجام‌نشده در این مخزن)

قبل از افزودن هر وابستگی یا تغییر Native، این موارد را با **آخرین مستندات رسمی Adivery** و سازگاری با Unity `6000.6.4f1`/Android پروژه تأیید کنید:

1. **تأیید مستندات رسمی و نسخه‌ها**: نسخه‌ی SDK پشتیبانی‌شده، مخزن Maven/AAR، حداقل SDK Android، مجوزها و کلاس‌های لازم را از منبع رسمی Adivery بررسی و مستند کنید. در این مخزن این تأیید انجام نشده و هیچ لایسنس/وابستگی جدیدی اضافه نشده است.
2. **افزودن Native SDK**: وابستگی Gradle/Maven یا AAR رسمی Adivery را طبق مستندات رسمی به پروژه‌ی Android اضافه کنید (مسیرهایی مثل `Assets/Plugins/Android/*.gradle`/`mainTemplate.gradle` و Resolver؛ بسته به ساختار فعلی پروژه). فایل‌های Native ارسالی Wrapper در این مخزن موجود نیستند.
3. **AndroidManifest**: Activity/Provider/Permission/Query موردنیاز SDK را طبق مستندات رسمی در Manifest پروژه اضافه کنید. در حال حاضر Manifest/تنظیمات Adivery در پروژه وجود ندارد.
4. **تنظیمات Build و ProGuard/R8**: `minSdk`/`compileSdk`/`targetSdk` و قواعد Keep/ProGuard پیشنهادی رسمی را بررسی و اعمال کنید.
5. **Config و Bootstrap صحنه**: در Boot Scene یک GameObject با `AdiveryAdBootstrap` (در `Integrations/Adivery/AdiveryAdProvider.cs`) قرار دهید و فیلد `config` آن را به Asset محیط Production (نه Test) وصل کنید. `AdiveryAdBootstrap` در `Awake` نمونه‌ی `AdiveryAdProvider` را در `PlatformServices.AdProvider` نصب و `AdsFlowService.Configure(config)` را صدا می‌زند. مطمئن شوید صحنه‌ی Demo/Test همچنان `Mock` می‌ماند.
6. **App ID و Placement ID واقعی**: `AdConfig_Production.asset` را با `appId` معتبر Android و Placementهای واقعی شبکه پر کنید (بدون Commit کردن Secret؛ `appId` در Asset محلی/CI). سپس `Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration` باید `productionReady=true` بدهد.
7. **تست واقعی روی دستگاه/Emulator Android**:
   - Initialize موفق/ناموفق/Timeout و رفتار روی پلتفرم غیر Android (`Unavailable`).
   - بارگذاری واقعی `PrepareRewardedAd`/`PrepareInterstitialAd` و بررسی `IsLoaded` پیش از `Show`.
   - بسته شدن Rewarded با `IsRewarded=true/false` و اطمینان از اعطای یک‌بار پاداش؛ تست Callback تکراری و دیرهنگام.
   - نمایش/مخفی/تخریب Banner، چرخش صفحه/Safe Area و `sceneUnloaded` واقعی.
   - بررسی آفلاین/شبکه‌ی ضعیف، Pause/Resume برنامه و Kill شدن اجباری.
   - تست واقعی Production فقط پس از تأیید Test و در محیط Staging/Internal.
8. تا تکمیل مراحل بالا، ادعای Production-Ready یا «یکپارچه‌سازی Adivery انجام شد» نکنید و این محدودیت را در گزارش‌ها حفظ کنید.

## ۵. پلتفرم‌های غیر Android (iOS و ...)

- Wrapper فعلی Adivery فقط Android را پشتیبانی می‌کند (`IsSupported=false` روی پلتفرم‌های دیگر). بنابراین روی iOS/Editor/دسکتاپ، `AdiveryAdProvider` درخواست‌ها را `Unavailable` برمی‌گرداند و `AdsFlowService`/`MonetizationFlow` بدون شکستن Gameplay مسیر No-Op دارند.
- اگر iOS یا Provider دیگری لازم است، یک Adapter جدید در اسمبلی جدا که `IAdProvider` را پیاده‌سازی می‌کند اضافه کنید و از طریق `PlatformServices.AdProvider` یا Bootstrap تزریق کنید؛ لایه‌ی `AdsFlowService` و Gameplay نباید تغییر کند. هیچ Provider دیگری در Stage 14 پیاده‌سازی/تأیید نشده است.

## ۶. Verify و گزارش‌ها

- تست‌های Edit Mode: `GameKitStage11To14Checks.RunStage14()` در `Assets/GDK/GameKit/Editor/GameKitStage11To14Checks.cs` (گزارش `Assets/GameKit/AI/Stage14_MonetizationAdsReport.json`).
- Validation در Editor: `Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration` → `Assets/GameKit/AI/Stage14_AdValidationReport.json`.
- Diagnostics مرتبط Stage 13: `Ghomash/GDK/Gameplay Systems/Analytics & Remote Config Diagnostics` → Export در `Assets/GameKit/AI/Stage13_DiagnosticsExport.json` (برای بررسی وضعیت Provider/Consent؛ جزئیات در `Modules/Analytics.md`).
- گزارش‌های فوق فقط شواهد Edit Mode با Provider `Mock` هستند و جای تست دستگاه/android build را نمی‌گیرند.
