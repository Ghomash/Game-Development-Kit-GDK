# GameKit Runtime — Monetization و معماری Provider تبلیغات (Stage 14)

## نقش ماژول

پوشه‌ی `Runtime/Monetization` لایه‌ی مستقل از Provider برای تبلیغات و IAP فراهم می‌کند. Gameplay هرگز مستقیماً متدهای SDK تبلیغاتی را صدا نمی‌زند؛ همه‌ی درخواست‌ها از `AdsFlowService` (و برای Offerهای آماده از `MonetizationFlow`) عبور می‌کنند. `IAdProvider` قرارداد اصلی است و Adapterهای Provider در اسمبلی‌های جدا (`Integrations/Adivery`) ایزوله شده‌اند. نبود Provider، نبود SDK یا نبود Consent باعث توقف Gameplay نمی‌شود و همیشه نتیجه‌ی نوع‌دار برمی‌گردد.

## فایل‌های کلیدی

| فایل | نقش |
|---|---|
| `Runtime/Monetization/AdContracts.cs` | `AdFormat`، `AdStatus`، `AdOutcomeKind`، `AdResultCode`، `AdInitResult`، `AdProviderOutcome`، `AdShowResult`، `IAdProvider`، `UnavailableAdProvider`، `MockAdProvider`، `AdProviderKind`، `AdEnvironment`، `AdConfigValidator` |
| `Runtime/Monetization/AdProviderConfig.cs` | Asset تنظیمات Test/Production: `providerKind`، `environment`، `appId`، `enableLogging`، `placements` و `FindPlacement` |
| `Runtime/Monetization/AdPlacementDefinition.cs` | تعریف Placement: `id`، `placementId` (شناسه‌ی شبکه)، `format`/`rewarded`/`formatConfigured`/`EffectiveFormat`، `reward`، `requireConsent`، `minIntervalSeconds`، `maxPerMinute`، `maxPerSession`، `allowDuringLoading`، `bannerType`، `bannerPosition` |
| `Runtime/Monetization/MonetizationDefinitions.cs` | `IapProductDefinition`، `IapStoreService`، `LegacyAdsProviderAdapter`، `AdsFlowService` |
| `Runtime/Monetization/RewardedAdOffer.cs` | `RewardedAdOffer` (Asset) و `MonetizationFlow` |
| `Integrations/Adivery/AdiveryAdProvider.cs` | Adapter ایزوله‌ی `AdiveryAdProvider` و Bootstrap صحنه‌ای `AdiveryAdBootstrap` (اسمبلی `Ghomash.GameKit.Integrations.Adivery`) |
| `Editor/Stage14/Stage14AdAuthoringTools.cs` | Validation در Editor: منوی `Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration` و گزارش `Assets/GameKit/AI/Stage14_AdValidationReport.json` |
| `Assets/GameKit/Project/Data/Stages8_14/AdConfig_Test.asset` | Config تست با Provider نوع `Mock` و سه Placement |
| `Assets/GameKit/Project/Data/Stages8_14/AdConfig_Production.asset` | Config تولیدی با Provider نوع `Adivery`؛ **Placeholder** بدون `appId` تا زمان وارد کردن Credential واقعی |
| `Documentation/29_MONETIZATION_PLATFORM_SETUP.md` | راهنمای Setup پلتفرم، Consent/Privacy و محدودیت‌های Adivery |

## قرارداد Provider و چرخه‌ی حیات

- `AdFormat`: `Rewarded`، `Interstitial`، `Banner`.
- `AdStatus`: `Unavailable`، `Initializing`، `Ready`، `Loading`، `Loaded`، `Showing`، `Completed`، `Closed`، `Failed`، `Rewarded`.
- `AdResultCode`: `CompletedWithReward`، `ClosedWithoutReward`، `Completed`، `Unavailable`، `Failed`، `Timeout`، `Cooldown`، `FrequencyCapped`، `ConsentRequired`، `Busy`، `NotReady`، `NotAllowedNow`، `InvalidPlacement`، `RewardGrantFailed`، `Cancelled`.
- `IAdProvider`: `ProviderName`، `IsSupported`، `IsInitialized`، `Initialize(appId, completed)`، `Dispose()`، `IsReady`، `Preload`، `ShowRewarded`، `ShowInterstitial`، `ShowBanner`، `HideBanner`، `DestroyBanner`.
- `UnavailableAdProvider` همیشه `IsSupported=false` است و `Unavailable` برمی‌گرداند؛ `MockAdProvider` برای Editor/تست `InitSucceeds`، `HoldInitCallback` (برای تست Timeout/Late Init با `CompleteHeldInitialization`)، `Ready`، `AutoComplete`، `DuplicateNextCallback`، `DefaultRewardedOutcome`، `DefaultInterstitialOutcome`، شمارنده‌ها و `EmitPendingRewarded`/`EmitPendingInterstitial` را دارد.
- **Initialize**: فقط یک‌بار روی هر Provider اجرا می‌شود؛ درخواست‌های هم‌زمان در `initWaiters` صف می‌شوند و همه با یک نتیجه پاسخ می‌گیرند. خطا یا Exception در Initialize گرفته و به `Failed` تبدیل می‌شود. اگر Provider هرگز Callback ندهد، `Tick()`/`Update()` پس از `ShowTimeoutSeconds` (پیش‌فرض ۳۰ ثانیه، قابل تنظیم) با `Timeout` پایان می‌دهد، `LastInitError` را ثبت می‌کند و Waitها را آزاد می‌کند. Callback دیرهنگام Init پس از Timeout با شمارنده‌ی نسل (`initAttempt`) نادیده گرفته می‌شود؛ اگر Provider بعداً واقعاً Initialized شود، درخواست بعدی می‌تواند موفق شود. برای تلاش مجدد پس از شکست، `Configure`/`SetProvider` دوباره صدا زده می‌شود.
- **انتخاب Provider**: `ResolveProvider()` به ترتیب `PlatformServices.AdProvider` (اگر ست باشد)، Provider صریح (`SetProvider`)، Provider ساخته‌شده مطابق `AdProviderConfig.providerKind` (`Mock` یا برای `Adivery` یک `UnavailableAdProvider` تا Bootstrap جدا آن را تزریق کند)، در نهایت `LegacyAdsProviderAdapter(platform.Ads)` یا `UnavailableAdProvider`. بنابراین کد Gameplay هیچ وابستگی مستقیمی به Adivery ندارد و نبود Adapter روی پلتفرم‌های غیر Android باعث خطا نمی‌شود.
- `AdConfigValidator.Validate(config, additionalPlacements)` خطاهای `missing_config`، `missing_app_id` برای Adivery، `test_provider_missing`، `mock_in_production`، `production_not_configured`، `null_placement`، `invalid_placement_id`، `duplicate_placement_id`، `missing_placement_network_id`، `duplicate_placement_network_id`، `invalid_interval`، `invalid_cap`، `format_mismatch`، `missing_reward`، `unexpected_reward`، `invalid_reward` و `consent_disabled` را گزارش می‌کند.

## Rewarded Ads

- **پاداش فقط از Callback تأییدشده‌ی Provider** (`AdOutcomeKind.Rewarded`) اعطا می‌شود؛ `Completed`/`Closed` بودن تبلیغ به‌تنهایی پاداش نمی‌دهد. بسته شدن بدون پاداش نتیجه‌ی `ClosedWithoutReward` با `RewardGranted=false` است.
- برای هر Show یک `requestId` یکتا و یک `transactionId = "ad:reward:<placementId>:<requestId>"` ساخته می‌شود و پاداش از طریق `RewardGrantService.Grant(transactionId, reward)` اعطا می‌شود. Idempotency بر عهده‌ی `RewardGrantService` است؛ Callback تکراری Provider (`DuplicateCallbackIgnored`/`LateCallbackIgnored`) و درخواست هم‌زمان (`Busy`) اجازه‌ی اعطای دوباره یا Overlap نمی‌دهند.
- اگر `RewardGrantService` وجود نداشته باشد یا Grant شکست بخورد/Exception بدهد، نتیجه `RewardGrantFailed` با `RewardGranted=false` است و `RewardGrantService` تغییرات را Rollback می‌کند؛ درخواست بعدی با `transactionId` جدید می‌تواند دوباره تلاش کند.
- **Consent**: اگر Placement دارای `requireConsent=true` (پیش‌فرض) باشد، نبود `ConsentSystem` یا `ConsentPurpose.Ads` خاموش نتیجه‌ی `ConsentRequired` می‌دهد (Fail-Closed) و Provider اصلاً صدا زده نمی‌شود. `MonetizationFlow` نیز پیش از واگذاری Offer به `AdsFlowService` همین شرط را در صورت `offer.requireConsent` بررسی می‌کند.
- **Pause/Loading**: `GameStateManager` هنگام Pause (`Current == Paused` یا `IsPaused`) نمایش هر Ads را با `NotAllowedNow` رد می‌کند؛ در وضعیت Loading فقط Placement دارای `allowDuringLoading=true` مجاز است.
- **Timeout/Close**: پس از `ShowTimeoutSeconds`، `Tick()` درخواست را با `Timeout` تمام می‌کند؛ Callback دیرهنگام بعد از Timeout نادیده گرفته می‌شود. Killed شدن برنامه تضمینی برای Callback یا اعطای پاداش ندارد و همه‌چیز Best-Effort است.
- `AdShowResult` شامل `Code`، `RewardGranted`، `Format`، `PlacementId`، `RequestId`، `Error`، `IsSuccess` و `HasReward` است تا Gameplay بین «تکمیل با پاداش»، «بسته‌شده بدون پاداش»، «Unavailable» و «Failed» تفاوت بگذارد.

## Interstitial Ads

- فقط Placement با `EffectiveFormat == Interstitial` پذیرفته می‌شود.
- **Frequency Policy** با `IGameClock` تزریق‌شده در `AdsFlowService` محاسبه می‌شود: `minIntervalSeconds` (نتیجه `Cooldown`)، `maxPerMinute` (پنجره‌ی ۶۰ ثانیه‌ی لغزان، نتیجه `FrequencyCapped`) و `maxPerSession` (شمارش در طول عمر سرویس، نتیجه `FrequencyCapped`). تاریخچه پیش از `Show` و در `ContinueShow` دوباره بررسی می‌شود.
- درخواست تکراری هم‌زمان در حین Pending بودن یا نمایش (Overlap) با `Busy` رد می‌شود. Callback تکراری Provider فقط یک‌بار نتیجه می‌دهد.

## Banner Ads

- `ShowBanner` فقط برای Placement از نوع Banner است؛ Consent و پشتیبانی Provider بررسی می‌شوند و در صورت موفقیت `ActiveBannerPlacementId` ثبت می‌شود.
- `HideBanner` فقط روی Banner فعال Provider را صدا می‌زند (Banner مخفی بدون منبع/مصرف باقی نمی‌ماند). `DestroyBanner` Provider را Destroy و `ActiveBannerPlacementId` را پاک می‌کند.
- `AdsFlowService` به `SceneManager.sceneUnloaded` گوش می‌دهد و با تغییر/Unload شدن صحنه، Banner فعال را Destroy و شناسه‌اش را پاک می‌کند. در `OnDestroy` نیز Scene Hook برداشته می‌شود، درخواست‌های Pending پاک و Provider ساخته‌شده Dispose می‌شود.
- در صورت نبود Provider یا عدم پشتیبانی پلتفرم، نتیجه `Unavailable` است (No-Op امن).

## IAP و Offerها

- `IapStoreService` روی `PlatformServices.Purchases` (`IIapService`) کار می‌کند و در صورت موفقیت خرید، Rewards را با `transactionId` یکتا از طریق `RewardGrantService` می‌دهد؛ `InitializeStore`، `Purchase`، `IsOwned`، `RestorePurchases` و رویداد `PurchaseCompleted` را دارد. جزئیات Store واقعی/Package خارج از محدوده‌ی Stage 14 است.
- `RewardedAdOffer` دارای `id`، `placementId`، `reward`، `cooldownSeconds` و `requireConsent` است. `MonetizationFlow.ShowRewarded(offer, Action<bool>)` یا `Action<AdShowResult>` در صورت نبود Placement در Config، یک Placement موقت می‌سازد و پس از اتمام آن را پاک می‌کند؛ Cooldown روی کلید Offer اعمال می‌شود و پاداش فقط یک‌بار در هر Show معتبر داده می‌شود.

## Adivery Adapter و وضعیت واقعی

- `AdiveryAdProvider` در اسمبلی/پوشه‌ی جدا `Assets/GDK/GameKit/Integrations/Adivery` قرار دارد و فقط از Wrapper موجود `AdiveryUnity` (`Adivery.Configure/Show/PrepareRewardedAd/PrepareInterstitialAd/IsLoaded`، `AdiveryListener` با `IsRewarded`، `BannerAd`) استفاده می‌کند. `AdiveryAdBootstrap` در صحنه Adapter را در `PlatformServices.AdProvider` نصب و Config را به `AdsFlowService` می‌دهد.
- فقط Android (`Application.platform == RuntimePlatform.Android`) پشتیبانی می‌شود؛ روی پلتفرم دیگر `IsSupported=false` است و درخواست‌ها `Unavailable` می‌شوند. پاداش فقط وقتی داده می‌شود که `AdiveryReward.IsRewarded` تأیید شده باشد.
- **مهم — وضعیت تأییدشده:** Adapter فقط در برابر Wrapper موجود پروژه Compile می‌شود و در Edit Mode تست ساختاری دارد. Native SDK (`com.adivery:sdk`) به Gradle/AndroidManifest/Resolver اضافه نشده، `appId` و Placement IDهای واقعی در Config نیستند و هیچ تبلیغ واقعی روی دستگاه Android/دستگاه تست نشده است. `AdConfig_Production.asset` با `missing_app_id` توسط Validator رد می‌شود و `productionReady` در گزارش Editor برابر `false` است. تا تکمیل Setup و تست روی دستگاه، **Production-Ready اعلام نشود**. راهنمای کامل در `29_MONETIZATION_PLATFORM_SETUP.md`.

## Authoring و Validation در Editor

- منوی `Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration` هر دو Config تست و Production را بررسی و گزارش را در `Assets/GameKit/AI/Stage14_AdValidationReport.json` می‌نویسد. Config تست پاک است و Config تولیدی به‌خاطر `missing_app_id` (و `production_not_configured`) علامت می‌خورد.
- هیچ `appId` یا Secret در سورس Hard-Code نشده است؛ `appId` فقط از Asset مربوط به محیط خوانده می‌شود. `AdConfig_Test` با `providerKind=Mock` و `environment=Test` از اجرای Play Mode بدون شبکه امن است و `mock_in_production` مانع استفاده از Mock در Config تولیدی می‌شود.
- تست‌ها در `Assets/GDK/GameKit/Editor/GameKitStage11To14Checks.cs` (`RunStage14`) قرار دارند و گزارش در `Assets/GameKit/AI/Stage14_MonetizationAdsReport.json` نوشته می‌شود.

## پوشش تست و محدودیت‌ها

- تست‌های Edit Mode (۴۷ بررسی) پوشش می‌دهند: Configهای Test/Production و Validator، عدم وجود AppId Hard-Code، Fail-Closed بودن Consent در دو لایه، اعطای یک‌بار پاداش با Transaction ID یکتا، Callback تکراری، بسته شدن بدون پاداش، خطای Provider، شکست Grant و Rollback + تلاش مجدد موفق، Timeout و Callback دیرهنگام، `Busy` برای درخواست هم‌زمان، Pause، Format اشتباه، Interval/سقف دقیقه‌ای/سقف Session، Overlap و Callback تکراری Interstitial، چرخه‌ی Banner و پاک‌سازی Scene Unload (فراخوانی مستقیم Handler)، Cooldown Offer، Unavailable بودن Adivery بدون Bootstrap، Adapter قدیمی IAdsService، شکست/Timeout/Late Init و Fallback نبود/عدم پشتیبانی Provider، و گزارش Validation در Editor.
- **محدودیت‌ها:** فقط `MockAdProvider` در Edit Mode اجرا شده است. Play Mode، رندر واقعی Banner/Interstitial/Rewarded، Callbackهای واقعی Adivery، Initialize/Show واقعی روی Android/iOS، تغییر واقعی Scene یا رویداد واقعی `sceneUnloaded`، رفتار پس از Kill/Background واقعی دستگاه، IAP واقعی و انتشار Production بررسی نشده‌اند. Native SDK نصب نشده و `AdConfig_Production.asset` فقط Placeholder است.
