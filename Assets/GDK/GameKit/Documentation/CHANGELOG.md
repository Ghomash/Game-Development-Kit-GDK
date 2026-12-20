# Changelog

## Unreleased

- Stage 10: added tutorial steps, dialogue runner, and localization validation with Edit Mode checks, authoring assets, and documentation (`Stage10_TutorialDialogueLocalizationReport.json`).
- Stage 11: added UI Flow screens, `UIFlowManager` navigation/modal/focus handling, `GameSceneManager`, `GameStateManager`, panel-aware `AudioManager` pause sync, UI authoring tools, and the additive `Stage11UIFlowDemo` scene (`Stage11_UIFlowSceneManagementReport.json`).
- Stage 12: hardened `AudioManager` pooled voices/music crossfade/ambient/optional mixer fallback and diagnostics; `PlayerSettingsSystem` validation/restore/reduced-motion; `FeedbackManager` fallback cues, recursion guard, reduced motion, pooled VFX and tween cleanup; `HapticService` safe provider fallback; `ObjectPoolService` generation/release/lifecycle/teardown safety; Stage 12 authoring/validation tools and the additive `Stage12AudioFeedbackDemo` scene. Edit Mode verification passed 62 checks (`Stage12_AudioFeedbackPerformanceReport.json`); real audio listening, device haptics/vibration, Play Mode and VFX visuals remain unverified.
- Stage 09: repaired typed missions/achievements, UTC/ISO-week schedules, activation and state validation, idempotent event processing, transactional reward claims with failure rollback, save schema v2 migration, Editor validation/preview window, and comprehensive Edit Mode verification (`Stage09_MissionsAchievementsReport.json`).
- Stage 13: added consent-gated typed/versioned analytics with redaction, bounded persisted queue, retries, idempotent event IDs and injectable clock/ID providers; typed remote config schema validation/TTL/pending activation/local overrides; UTC LiveOps rollback guard, deterministic feature flags and clock-injected streak/income; and the Stage 13 diagnostics Editor window with redacted export. Edit Mode verification passed 49 checks (`Stage13_AnalyticsRemoteConfigLiveOpsReport.json`); no external analytics/remote/LiveOps backend was called.
- Stage 14: added provider-independent `IAdProvider` architecture, deterministic Mock and Unavailable providers, `AdsFlowService` with consent fail-closed, verified/idempotent rewarded grants, grant-failure rollback/retry, init/show timeouts, interstitial caps and duplicate suppression, banner lifecycle/scene cleanup, test/production config validation and Editor validation report; isolated Android-only Adivery adapter compiles against the local wrapper but native SDK/Gradle/manifest, real app IDs and device ad tests are not installed or verified (`Stage14_MonetizationAdsReport.json`, `Assets/GameKit/Documentation/29_MONETIZATION_PLATFORM_SETUP.md`).

## 1.3.0

- Stage 15: جست‌وجوی هوشمند Asset با امتیاز و دلیل، تشخیص گروه‌های تکراری بر اساس اثر انگشت محتوا، و گزارش تحلیلی `AssetIntelligenceReport.json` بدون تغییر اسکنر و گزارش قدیمی
- Stage 16: رجیستری ماژول‌ها، پریست‌ها، برنامه‌ساز آفلاین، اعتبارسنج برنامه، تولید ایمن با تأیید و Manifest و Rollback، و داشبورد Game Builder
- Stage 17: چک‌های آمادگی انتشار، مستندات ۱۸ تا ۲۸، به‌روزرسانی نسخه‌ی بسته و وابستگی‌ها در package.json
- Stage 8 تا 14: تکمیل پیشرفت، مأموریت، دستاورد، آموزش، دیالوگ، چندزبانه، UI Flow، صدا و فیدبک، Pool، LiveOps و تبلیغات با Interface و Adapter Mock و Adivery

## 1.2.0

- تکمیل Composer قابلیت‌ها با Resolve کردن Template، Asset، وابستگی‌ها و Serviceهای موردنیاز
- تکمیل UIFactory با اعتبارسنجی Serviceها و اضافه‌شدن نتیجه‌ی بولی برای Back در UIFlow
- پشتیبانی Feel از Move، Rotate، Fade و تغییر رنگ Sprite و Reset ایمن Profileهای Shader
- توقف هم‌زمان SFXهای دوبعدی و سه‌بعدی و رویداد تغییر Volume موسیقی
- متمرکزشدن تحویل Reward برای Wheel، Chest، Mission، Achievement، Daily Streak، Ads و IAP با جلوگیری از تراکنش تکراری
- افزودن SHA-256 به Save Envelope با حفظ خوانایی ذخیره‌های قدیمی
- افزودن Flush Provider برای Analytics و لایه‌ی Override محلی برای Remote Config

## 0.1.0

- اضافه‌شدن هسته‌ی GameKit و ثبت مرکزی سرویس‌ها
- اضافه‌شدن Save/Load چند Slot
- اضافه‌شدن Currency، Inventory، Shop، Wheel، Chest، XP، Energy و Income
- اضافه‌شدن Mission، Achievement، Player Profile و Scoreboard API
- اضافه‌شدن Localization، RTLTextMeshPro و Dialog API
- اضافه‌شدن Audio، Feedback، DOTween Scene Transition و Object Pool
- اضافه‌شدن Interfaceهای Ads، IAP، Notification و Leaderboard
- اضافه‌شدن UI componentهای Currency، Inventory، Shop و Progress
- اضافه‌شدن راهنمای فارسی و چک‌لیست توسعه

## 0.2.0

- اضافه‌شدن `GameKitProjectDefinition` و `ProjectSettingsSystem`
- اضافه‌شدن `FeedbackCue`، `FeedbackLibrary`، `FeedbackButton` و `FeedbackRelay`
- اضافه‌شدن `AudioCatalog` و `UITheme`
- اضافه‌شدن UI Flow و Navigation با `UIScreen` و `UIFlowManager`
- اضافه‌شدن Tutorial، Level Progression، Daily Streak و Rewarded Ad Offer
- اضافه‌شدن Feature Flags، Analytics Service و Player Settings
- اضافه‌شدن Asset Authoring Guide و قرارداد استفاده از AI

## 0.3.0

- اضافه‌شدن `Create Project Template` برای ساخت خودکار Assetها، پوشه‌ها و Prefab ریشه
- اضافه‌شدن `Validate Project` برای بررسی شناسه‌ها و اتصال Assetها
- اضافه‌شدن AutoSave هنگام خروج، Background و Interval
- اضافه‌شدن Debug Overlay برای تست سریع ارز، انرژی، Save/Load و FPS
- اضافه‌شدن راهنمای آماده‌سازی بازی‌های موجود برای انتشار

## 0.4.0

- اضافه‌شدن Demo Scene Generator با جریان ارز، آیتم، XP، Save، Load و Feedback
- اضافه‌شدن Cloud Save Provider، Authentication Provider و Remote Config Provider
- اضافه‌شدن Save Migration Registry برای نسخه‌های قدیمی ذخیره‌ها

## 0.5.0

- اضافه‌شدن IAP Product Definition و IAP Store Service
- اضافه‌شدن Ad Placement Definition و Ads Flow Service
- اضافه‌شدن Consent System برای Ads، Analytics و Notifications
- اضافه‌شدن Content Provider قابل‌تعویض برای Resources و Addressables
- اضافه‌شدن Build Profile و منوهای Apply و Build

## 0.6.0

- اضافه‌شدن `GameSessionManager` برای چرخه‌ی کامل شروع، توقف، شکست، تکرار و پایان مرحله
- اضافه‌شدن اتصال مرکزی Localization، Audio Catalog و UI Theme به Project Definition
- اضافه‌شدن `NotificationScheduler`
- اضافه‌شدن `GameKitDiagnostics` برای بررسی سرویس‌های ضروری
- مقاوم‌ترشدن Save با نوشتن موقت و مدیریت خطای Load
- اضافه‌شدن قرارداد توسعه‌ی Gameplay با هوش مصنوعی

## 0.7.0

- تکمیل ممیزی رسمی پروژه و ثبت وضعیت Package، Assembly، Asset و Pluginها
- اضافه‌شدن معماری استاندارد مسیرهای Core، Services، Input و Graphics
- اضافه‌شدن `GameKitEventBus` برای Eventهای strongly typed
- اضافه‌شدن Eventهای چرخه‌ی Runtime، ثبت Service و آماده‌شدن Serviceهای Scene
- اضافه‌شدن `GameKitLogger` با Category، Context و سطح گزارش
- اضافه‌شدن `GameKitRuntimeSettings` برای تنظیمات Logging، FPS، زبان و چرخه‌ی Runtime
- اضافه‌شدن بررسی امن Service با `TryGet<T>` و `Has<T>`
- اتصال Runtime Settings به Project Template Wizard

## 0.8.0

- اضافه‌شدن AssetMetadata و AssetCatalog برای شناسایی و جست‌وجوی Assetها
- اضافه‌شدن ContentCatalogService برای دسترسی Runtime به Asset و Template Catalog
- اضافه‌شدن Builder اسکن Asset از منوی Unity Editor
- اضافه‌شدن TemplateDefinition و TemplateLibrary
- اضافه‌شدن Builder برای Templateهای استاندارد Main Menu، HUD، Shop و Inventory
- توسعه‌ی UITheme با Tokenهای رنگ، Font، Safe Area و تنظیمات انیمیشن
- اضافه‌شدن UIThemeElement و UIStateView برای Theme و حالت‌های Loading، Error و Empty
- توسعه‌ی ItemDefinition با Description و Category
- اضافه‌شدن بررسی ظرفیت Stack در Inventory
- اضافه‌شدن CanBuy، TryBuy، Purchase Count و Failure Reason به Shop
- اتصال ShopItemView به وضعیت واقعی خرید و Localization

## 0.9.0

- اضافه‌شدن FeelPreset و FeelService برای Sequenceهای داده‌محور DOTween
- اتصال اختیاری Feel v5 از طریق `PlayFeedbacks`
- اضافه‌شدن ShaderMaterialProfile و کنترل Material با MaterialPropertyBlock
- اضافه‌شدن AnimateDissolve و AnimateHitFlash
- اضافه‌شدن VfxDefinition و VfxService با Object Pool
- توسعه AudioCue با Random Pitch، Random Volume، Mixer Group، Bus و Spatial Blend
- اضافه‌شدن پخش سه‌بعدی SFX در مختصات جهان
- اضافه‌شدن رویدادهای SfxPlayed و MusicStarted
- ساخت خودکار AudioSourceهای Music و SFX در Runtime

## 1.0.0

- اضافه‌شدن GameKitAiOperation با Plan، DryRun و Execute
- اضافه‌شدن Audit Record و GameKitAiWorkflow
- اضافه‌شدن Exporter زمینه پروژه برای AI و Unity MCP
- توسعه Quality Gate با Severity، Code، Path و گزارش JSON
- اضافه‌شدن بررسی IDها، Referenceها، Catalogها، Templateها و Root Prefab
- توسعه Demo Scene به Vertical Slice با دریافت آیتم، خرید Shop، Feedback و Save/Load
- اضافه‌شدن داده‌های DemoItem، DemoShop و DemoOffer به Project Template
- اضافه‌شدن Skillهای AI Context، Quality Gate و Vertical Slice
