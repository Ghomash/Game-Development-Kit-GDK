# ۱۹ — تست و تضمین کیفیت

## روش فعلی

تست‌ها اسکریپت‌های Editor هستند و از منوی `Ghomash/GameKit/Checks` (یا `unity command script eval`) اجرا می‌شوند. هر اجرا یک گزارش JSON در `Assets/GameKit/AI/` می‌نویسد.

| مرحله | دستور / منو | گزارش |
| --- | --- | --- |
| ۸ تا ۱۰ | `GameKitStage8To10Checks.RunAll()` | `Stage08` تا `Stage10` |
| ۱۱ تا ۱۴ | `GameKitStage11To14Checks.RunStage11()` تا `RunStage14()` | `Stage11` تا `Stage14` |
| ۱۲ | `GameKitStage11To14Checks.RunStage12()` | `Stage12_AudioFeedbackPerformanceReport.json` (آینه‌ی `Stage12_AudioFeedbackPoolingReport.json`) |
| ۱۳ | `GameKitStage11To14Checks.RunStage13()` | `Stage13_AnalyticsRemoteConfigLiveOpsReport.json` (آینه‌ی `Stage13_AnalyticsConsentRemoteLiveOpsReport.json`) |
| ۱۴ | `GameKitStage11To14Checks.RunStage14()` | `Stage14_MonetizationAdsReport.json` و `Stage14_AdValidationReport.json` |
| ۱۵ | منوی `Stage 15 - Asset Intelligence` | `Stage15_AssetIntelligenceReport.json` |
| ۱۷ | منوی `Stage 17 - Release Readiness` | `Stage17_ReleaseReadinessReport.json` |

## پوشش Stage 12

`RunStage12` در Edit Mode شامل گزارش تاریخی **۶۲ بررسی موفق و ۰ ناموفق** پیش از پاک‌سازی بود؛ نسخه فعلی نیازمند اجرای تازه است (اجرای تاریخی `2026-12-19T18:25:54Z`) و Audio/Feedback/Settings/Pooling را پوشش می‌دهد: اعتبارسنجی Cue/Catalog، ذخیره/بازیابی و Bounds/NaN تنظیمات، Fallback نبود Clip/Cue/Mixer، Pool صدا و اولویت/سرکوب، Music/Ambient/Loop، Pause/Resume/Focus/Application Pause، Haptics (پشتیبانی‌شده/نشده/null/خطادار/خاموش)، Reduced Motion و Guard بازگشتی، Fallback کتابخانه‌ی Feedback، پاک‌سازی Tween در Disable/Destroy/هندلر Scene Unload، Pool Generation/Double Release/Overflow/Clear/Owner Teardown، Smoke تست قطعی (۱۰۰۰ چرخه‌ی Pool و ۴۰۰ پخش صوتی) و اعتبارسنجی Assetهای پروژه.

**محدودیت‌ها:** پخش واقعی صدا شنیده نشده، `.mixer` واقعی وجود ندارد/تست نشده، لرزش فیزیکی دستگاه و ظاهر بصری Feel/VFX/Shake بررسی نشده، Play Mode و Build واقعی اجرا نشده و Callbackهای OS/Scene Unload/Audio Device Reset فقط در Edit Mode با فراخوانی مستقیم Handler تست شده‌اند. جزئیات در `Modules/Audio.md`، `Modules/Feedback.md`، `Modules/Pooling.md` و `Modules/Settings.md` آمده است.

## پوشش Stage 13

`RunStage13` در Edit Mode شامل **۴۹ بررسی موفق و ۰ ناموفق** است (اجرای `2026-12-19T19:03:19Z`) و Consent/Analytics/Remote Config/LiveOps/Feature Flags/Streak/Income را پوشش می‌دهد: مسدودسازی پیش از Consent، Redaction پارامترهای حساس، اعتبارسنجی Event، Idempotency با `eventId` و سرکوب تکراری، Queue محدود و Persistence/بازیابی فایل صف، Retry/Backoff، خطای Provider و Flush، `IAnalyticsIdProvider` قطعی، چرخه‌ی Session (`session_start`/`app_pause`/`app_resume`/`session_end`) با Handlerهای مستقیم، Schema/TTL/Pending/Local Override، رد مقدار خارج از بازه، اعتبارسنجی/بازیابی State، Clock Rollback، Flagهای قطعی، Claimهای وابسته به Clock تزریق‌شده، و پنجره‌ی `Ghomash/GDK/Gameplay Systems/Analytics & Remote Config Diagnostics` با Export قرمز‌شده (`Stage13_DiagnosticsExport.json`) که Payloadهای Analytics را حذف می‌کند.

**محدودیت‌ها:** هیچ Backend خارجی Analytics/Remote Config/LiveOps فراخوانی نشده و فقط Providerهای Mock/محلی استفاده شده‌اند؛ Play Mode، Build، Android/iOS و رفتار واقعی Session/Pause/Focus بررسی نشده است. پنجره‌ی Diagnostics در Edit Mode ساخته و منطق Build/Export آن تست شده، اما تعامل گرافیکی آن در Play Mode/دستگاه بررسی نشده است. جزئیات در `Modules/Analytics.md`، `Modules/LiveOps.md` و `Modules/Platform.md` آمده است.

## پوشش Stage 14

`RunStage14` در Edit Mode شامل **۴۷ بررسی موفق و ۰ ناموفق** است (اجرای `2026-12-19T19:03:19Z`) و Provider Abstraction، Config Test/Production، Validation، Consent Fail-Closed، Rewarded/Interstitial/Banner، Callback تکراری/دیرهنگام، Timeout نمایش و Timeout/شکست/Late Init، شکست Grant و Rollback + تلاش مجدد، Frequency Cap (دقیقه‌ای و Session)، درخواست هم‌زمان Interstitial (`Busy`)، Cooldown Offer، Pause/Scene Guard، پاک‌سازی Banner در Unload صحنه، Fallback نبود/عدم پشتیبانی Provider و Adapter سازگاری را پوشش می‌دهد. منوی `Ghomash/GDK/QA & Validation/Gameplay/Validate Ad Provider Configuration` گزارش `Stage14_AdValidationReport.json` را می‌نویسد (`productionReady=false` تا زمان وارد کردن Credential واقعی).

**محدودیت‌ها:** Adapter محلی Adivery فقط Compile می‌شود؛ Native SDK (`com.adivery:sdk`)، AndroidManifest/Gradle، AppId/Placement واقعی و رندر/کالبک روی دستگاه اضافه یا تست نشده است. `AdConfig_Production.asset` Placeholder است و با `missing_app_id` رد می‌شود. جزئیات و راهنمای Setup در `Modules/Monetization.md` و `29_MONETIZATION_PLATFORM_SETUP.md` آمده است.

## ترتیب درست اجرا

1. اجرای چک‌های ۸ تا ۱۴ (از جمله `RunStage12`، `RunStage13` و `RunStage14`).
2. اجرای چک ۱۵ (فقط کاتالوگ موجود را می‌خواند؛ اسکن کامل انجام نمی‌دهد).
3. اجرای چک ۱۷ (به گزارش‌های مراحل قبلی از جمله `Stage12_AudioFeedbackPerformanceReport.json` و `Stage13_AnalyticsRemoteConfigLiveOpsReport.json` نیاز دارد).

## محدودیت‌ها

- هنوز NUnit test assembly استاندارد برای GDK وجود ندارد؛ چک‌ها اسکریپت Editor هستند و به‌صورت دستی اجرا می‌شوند.
- CI پیکربندی نشده است.
- گزارش یک تست، فقط همان چیزی را نشان می‌دهد که تست واقعاً بررسی کرده است. Play Mode، Build و دستگاه واقعی پوشش داده نشده‌اند.

آزمون Windows Player fresh/relaunch قبلی و بررسی Hook اختصاصی Pool حذف شده‌اند. گزارش‌های تاریخی به معنی تأیید نسخه پاک‌سازی‌شده نیستند.
