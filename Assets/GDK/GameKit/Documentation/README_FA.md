# Ghomash Game Development Kit

نسخه‌ی ۱٫۲ کیت توسعه‌ی بازی برای Unity است. هدف کیت این است که بخش‌های تکرارشونده‌ی بازی‌ها یک‌بار در هسته ساخته شوند و در هر پروژه فقط Scene، Asset و Gameplay اختصاصی عوض شود.

## وضعیت این نسخه

این نسخه یک هسته‌ی قابل‌استفاده و قابل‌گسترش است. سیستم‌های محلی مانند ارز، موجودی، فروشگاه، پاداش، مأموریت، دستاورد، انرژی، XP، ذخیره‌سازی، چندزبانه، دیالوگ، صدا، فیدبک، Pool، Scene و UI template پیاده‌سازی شده‌اند. سیستم‌های وابسته به سرویس بیرونی مانند تبلیغات، خرید درون‌برنامه‌ای، پوش‌نوتیفیکیشن و لیدربورد به‌صورت Interface آماده شده‌اند تا در آینده به Unity Services، AdMob، Google Play، App Store یا Backend اختصاصی متصل شوند.

## نصب

1. پوشه‌ی `GDK/GameKit` را داخل پوشه‌ی `Packages` پروژه‌ی Unity کپی کنید.
2. اطمینان پیدا کنید که `DOTween` و `RTLTMPro` موجود در بسته‌ی همراه نیز در پروژه باشند.
3. در اولین Scene یک GameObject با نام `GameKit` بسازید.
4. روی آن `GameKitRuntime` و `GameKitBootstrap` را اضافه کنید. از منوی `Ghomash/GDK/Game Builder/Create Bootstrap in Scene` نیز می‌توان این کار را خودکار انجام داد.
5. سرویس‌های موردنیاز را به همان GameObject یا یک GameObject دائمی اضافه کنید؛ مانند `CurrencySystem`، `InventorySystem`، `SaveSystem`، `AudioManager` و `FeedbackManager`.
6. برای داده‌ها از منوی `Create/Ghomash/GameKit`، Asset بسازید و آن‌ها را به سرویس مربوط وصل کنید.

## معماری

- **هسته:** `GameKitRuntime` سرویس‌ها را پیدا و ثبت می‌کند. هر سیستم مستقل از Gameplay است.
- **داده:** Item، Shop، Wheel، Chest، Mission، Achievement، Dialog، Localization و Feedback به‌صورت `ScriptableObject` تعریف می‌شوند.
- **Gameplay:** هر بازی یک Assembly یا پوشه‌ی جدا دارد و فقط از API سرویس‌ها استفاده می‌کند.
- **ذخیره‌سازی:** هر سیستم قابل ذخیره‌سازی یک `IGameKitSaveParticipant` است. `SaveSystem` همه‌ی وضعیت‌ها را در Slotهای جدا و به‌صورت JSON ذخیره می‌کند.
- **فیدبک:** هر اکشن بازی می‌تواند صدا، افکت، لرزش دستگاه و Camera Shake را از طریق `FeedbackManager` درخواست کند.
- **فارسی:** متن‌های UI با `RTLTextMeshPro` نمایش داده می‌شوند و `LocalizedText` تغییر زبان را به‌صورت مرکزی دریافت می‌کند.
- **انیمیشن:** ترنزیشن Scene، Fade صدا و Camera Shake با `DOTween` انجام می‌شود.

## APIهای اصلی

```csharp
CurrencySystem currency = GameKitRuntime.Service<CurrencySystem>();
currency.Add("coin", 100);

InventorySystem inventory = GameKitRuntime.Service<InventorySystem>();
inventory.Add("potion", 1);

SaveSystem save = GameKitRuntime.Service<SaveSystem>();
save.SaveSlot(0);

FeedbackManager feedback = GameKitRuntime.Service<FeedbackManager>();
feedback.Play(FeedbackType.Success, transform.position);
```

## اتصال سیستم‌های بیرونی

کیت عمداً به SDK یک شرکت خاص قفل نشده است. برای اتصال سرویس واقعی، یک کلاس در پروژه‌ی بازی بسازید که یکی از Interfaceهای زیر را پیاده کند و آن را به `PlatformServices` بدهد:

- `IAdsService` برای Rewarded و Interstitial
- `IIapService` برای خرید درون‌برنامه‌ای
- `INotificationService` برای اعلان محلی یا Push
- `ILeaderboardProvider` برای لیدربورد آنلاین

این روش باعث می‌شود هسته‌ی بازی بدون تغییر بین پلتفرم‌ها و سرویس‌دهنده‌ها قابل استفاده بماند.

## الگوی ساخت هر بازی جدید

1. یک پروژه‌ی Unity جدید از Template اصلی بسازید.
2. پکیج‌های مشترک را وارد کنید.
3. Scene راه‌اندازی و سرویس‌ها را از Template نگه دارید.
4. Assetهای همان بازی را بسازید: آیتم، فروشگاه، دیالوگ، مأموریت، دستاورد و زبان‌ها.
5. Gameplay اختصاصی را در یک Assembly جدا بنویسید.
6. Gameplay فقط از Interface و Serviceهای GameKit استفاده کند و به جزئیات ذخیره‌سازی یا UI وابسته نشود.
7. UI Templateها را به Prefab تبدیل کنید و ظاهر هر بازی را با Theme همان پروژه تغییر دهید.
8. تست Play Mode، تست پاک‌کردن و بارگذاری Slotها، تست آفلاین و تست تغییر زبان را انجام دهید.

## چک‌لیست توسعه

### هسته و زیرساخت

- [x] ثبت مرکزی سرویس‌ها با `GameKitRuntime`
- [x] Event Bus عمومی و strongly typed
- [x] Runtime Settings قابل تنظیم با ScriptableObject
- [x] Logger سطح‌بندی‌شده با Category و Context
- [x] Bootstrap مشترک برای Scene نخست
- [x] State Manager برای Boot، Menu، Playing، Pause و Results
- [x] Scene Manager با Fade و DOTween
- [x] Object Pool پایه
- [ ] ثبت وابستگی‌ها با Installer قابل پیکربندی در Inspector
- [ ] تست خودکار Runtime و Edit Mode
- [x] ثبت Log سطح‌بندی‌شده برای خطاهای تولید

### اقتصاد و پیشرفت

- [x] Currency و چند نوع ارز
- [x] Inventory و Stack آیتم
- [x] Shop و Offer
- [x] Wheel of Fortune با وزن احتمالات
- [x] Chest با چند Roll
- [x] XP و Level
- [x] Energy و Recharge آفلاین
- [x] درآمد روزانه و هفتگی
- [ ] محدودیت ضدتقلب برای اقتصاد آنلاین
- [ ] جدول Balance و ابزار ویرایش گروهی Assetها

### محتوا و کاربر

- [x] Mission و Progress
- [x] Achievement
- [x] Player Profile
- [x] Dialog قابل اتصال به UI
- [x] Localization Table
- [x] `RTLTextMeshPro` برای فارسی و عربی
- [ ] فونت و Fallback برای همه‌ی زبان‌های هدف
- [ ] ابزار Import/Export ترجمه به CSV

### ذخیره‌سازی و حساب

- [x] Save/Load با JSON
- [x] چند Save Slot
- [x] Player Profile
- [ ] رمزنگاری یا امضای داده برای بازی آنلاین
- [ ] Cloud Save Adapter
- [ ] Migration نسخه‌های قدیمی Save
- [ ] نمایش فضای ذخیره و مدیریت Slot از UI

### تجربه‌ی کاربر و فیدبک

- [x] Feedback Profile
- [x] Sound Effect
- [x] Particle/Hit Effect
- [x] Camera Shake با DOTween
- [x] FeelPreset و Sequenceهای داده‌محور DOTween
- [x] VFX Service با Object Pool
- [x] Shader Material Controller با MaterialPropertyBlock
- [x] Vibration موبایل
- [x] Audio Manager برای موسیقی و SFX
- [x] پخش تصادفی Pitch و Volume
- [x] پخش SFX سه‌بعدی در مختصات جهان

### AI و کیفیت

- [x] قرارداد Plan، DryRun و Execute برای AI
- [x] Export زمینه پروژه برای Unity MCP
- [x] Quality Gate و گزارش JSON
- [x] Vertical Slice شامل Shop، Inventory و Save/Load
- [x] UI Template برای Currency، Inventory و Shop
- [ ] Toast، Popup، Loading و Confirmation Template
- [ ] Accessibility برای اندازه‌ی متن، لرزش و صدا

### Asset، Template و UI هوشمند

- [x] AssetMetadata و AssetCatalog
- [x] جست‌وجوی Runtime برای Asset و Template
- [x] Templateهای استاندارد UI، Shop و Inventory
- [x] UIThemeElement و UIStateView
- [x] وضعیت خرید و ظرفیت Inventory در UI

### سرویس‌های بیرونی

- [x] Interface تبلیغات
- [x] Interface خرید درون‌برنامه‌ای
- [x] Interface اعلان
- [x] Interface لیدربورد
- [ ] Adapter واقعی برای Unity Ads یا AdMob
- [ ] Adapter واقعی برای Unity IAP
- [ ] Adapter واقعی برای Local/Push Notification
- [ ] Adapter واقعی برای Backend Leaderboard
- [ ] Analytics و Crash Reporting

### کیفیت و انتشار

- [ ] نمونه‌ی Demo Scene برای نمایش همه‌ی سیستم‌ها
- [ ] تست روی Android و iOS
- [ ] تست RTL روی رزولوشن‌های مختلف
- [ ] تست قطع و وصل اینترنت
- [ ] تست بازگشت از Background
- [ ] تست عملکرد Pool و Memory
- [ ] مستندسازی API با مثال فارسی و انگلیسی
- [ ] نسخه‌بندی Semantic و Changelog
- [ ] ساخت CI برای بررسی Compile و Package

## قرارداد استفاده از هوش مصنوعی در توسعه

هوش مصنوعی باید از APIهای همین کیت استفاده کند؛ برای هر بازی جدید ابتدا Asset و نیازمندی Gameplay را تولید کند و فقط در صورت نبود قابلیت، سیستم جدیدی به‌صورت ماژولار اضافه کند. کد تولیدشده باید در پوشه‌ی Gameplay پروژه بماند و به هسته‌ی مشترک وابستگی معکوس نداشته باشد. هر خروجی AI باید با این موارد بازبینی شود: مدیریت Null، ذخیره‌سازی، تکرارپذیری پاداش تصادفی، مصرف حافظه، عملکرد موبایل، RTL و رفتار در حالت آفلاین.

## ساختار پیشنهادی پروژه‌ی بازی

```text
Assets/
  Game/
    Gameplay/
    Scenes/
    Prefabs/
    ScriptableObjects/
    Audio/
    VFX/
    UI/
  Tests/
GDK/
  GameKit/
  utility/
  Demigiant/
  RTLTMPro/
```

## گام بعدی پیشنهادی

نسخه‌ی بعدی باید یک Demo Scene کامل داشته باشد که در آن بازیکن بتواند ارز بگیرد، آیتم بخرد، صندوق باز کند، چرخ را بچرخاند، مأموریت را تکمیل کند، زبان را عوض کند و Slot ذخیره را جابه‌جا کند. بعد از تأیید این Demo، Adapterهای تبلیغات، IAP، Notification و Leaderboard بر اساس پلتفرم هدف نوشته شوند.

## امکانات اضافه‌شده در نسخه‌ی 0.2

برای اینکه پروژه‌ی کژوال از یک نمونه‌ی گیم‌پلی به یک محصول آماده‌ی انتشار تبدیل شود، این لایه‌ها نیز به کیت اضافه شده‌اند:

- `GameKitProjectDefinition` برای تعریف هویت، نسخه، زبان، Theme، Feedback Library، Tutorial، Feature Flag و Levelهای هر بازی در یک Asset مرکزی.
- `FeedbackCue` و `FeedbackLibrary` برای اتصال صدا، افکت، لرزش، Camera Shake و انیمیشن هدف به یک شناسه‌ی ساده.
- `FeedbackButton` برای اینکه دکمه بدون کدنویسی جداگانه صدای کلیک و انیمیشن بازخورد بگیرد.
- `AudioCatalog` و `UITheme` برای مدیریت متمرکز صداها، فونت‌ها، رنگ‌ها و Spriteهای رابط کاربری.
- `UIFlowManager` و `UIScreen` برای Navigation، Back و مدیریت Screenهای اصلی و Popupها.
- `TutorialSystem` برای Onboarding و آموزش مرحله‌ای بازیکن.
- `LevelProgressionSystem` برای بازشدن مرحله‌ها، امتیاز، ستاره و رکورد هر مرحله.
- `DailyStreakSystem` و `RewardedAdOffer` برای بازگشت روزانه و جریان پاداش تبلیغاتی.
- `FeatureFlagSystem` برای فعال یا غیرفعال‌کردن قابلیت‌ها بدون تغییر Gameplay.
- `AnalyticsService` برای ثبت رویدادها و اتصال بعدی به Firebase، Unity Analytics یا Backend.
- `PlayerSettingsSystem` برای زبان، صدا، لرزش و اعلان‌ها.

## روش ساخت Feedback Asset برای صدای کلیک

1. از مسیر `Create/Ghomash/GameKit/Audio Cue` یک `AudioCue` بسازید.
2. برای آن یک `id` مانند `ui_click` تعیین کنید و فایل صوتی کلیک را در فیلد `clip` قرار دهید.
3. از مسیر `Create/Ghomash/GameKit/Feedback Cue` یک `FeedbackCue` بسازید.
4. مقدار `id` را `ui_button_click` و نوع را `Click` قرار دهید.
5. `AudioCue` ساخته‌شده را در فیلد `sound` قرار دهید.
6. در صورت نیاز، Prefab افکت، Camera Shake، Haptic و Target Animation را تنظیم کنید.
7. از مسیر `Create/Ghomash/GameKit/Feedback Library` یک Library بسازید و Cue را به فهرست آن اضافه کنید.
8. Library را به `FeedbackManager` متصل کنید.
9. روی هر Button کامپوننت `FeedbackButton` را اضافه کنید و مقدار `clickCueId` را `ui_button_click` بگذارید.

از این پس اسکریپت Gameplay لازم نیست فایل صوتی یا افکت را مستقیماً بشناسد؛ فقط با شناسه‌ی Feedback کار می‌کند. همین الگو برای `ui_error`، `reward_collect`، `chest_open`، `hit_enemy`، `level_complete` و `wheel_spin` قابل استفاده است.

## امکاناتی که هنوز باید در مسیر انتشار تکمیل شوند

- Demo Scene کامل برای بررسی همه‌ی سیستم‌ها در یک جریان واقعی
- اتصال واقعی Ads، IAP، Notification، Authentication، Cloud Save و Leaderboard
- سیستم رضایت‌نامه و Privacy برای تبلیغات و Analytics
- Addressables و مدیریت نسخه‌ی Assetها
- Remote Config و اتصال Feature Flagها به سرور
- ابزار Editor برای ساخت خودکار Assetهای استاندارد هر بازی
- تست خودکار، تست عملکرد موبایل و بررسی Memory Leak
- Crash Reporting، لاگ تولید و گزارش خطا
- سیستم A/B Test برای قیمت‌ها، آموزش و ترتیب نمایش پیشنهادها
- Level Editor یا Import مرحله از JSON/CSV برای تولید سریع محتوا
- ابزار Reset، Debug Panel و شبیه‌ساز زمان برای تست Daily Reward و Energy

## اولویت پیشنهادی برای رساندن بازی‌های فعلی به انتشار

1. ساخت Project Definition و اتصال سرویس‌های مشترک.
2. ساخت Feedback Library و تکمیل صدای تمام دکمه‌ها و اکشن‌های اصلی.
3. ساخت UI Theme و یکپارچه‌سازی همه‌ی Screenها.
4. تکمیل Onboarding، Settings، Pause، Results و Level Progression.
5. افزودن Daily Reward، Mission، Achievement و Store.
6. اتصال Analytics و ثبت Funnelهای شروع بازی، پایان مرحله، شکست و خرید.
7. اتصال Ads و IAP با جریان‌های خطادار و حالت آفلاین.
8. ساخت Demo Build و اجرای تست دستگاه واقعی.
9. آماده‌سازی Privacy، Store Metadata، Icon، Screenshot و ویدیوی معرفی.
10. انتشار Soft Launch و بررسی داده‌ها قبل از انتشار عمومی.

## قرارداد پیشنهادی برای استفاده از هوش مصنوعی

برای گرفتن خروجی پایدار از AI، هر درخواست توسعه‌ی Gameplay باید این اطلاعات را مشخص کند: نام Scene، وضعیت‌های ورودی و خروجی، IDهای Asset، رویدادهای Analytics، Feedback Cueهای موردنیاز، شرایط ذخیره‌سازی، هزینه‌ی Energy، پاداش، Mission و رفتار آفلاین. هوش مصنوعی نباید برای یک بازی سرویس تکراری بسازد؛ باید از `GameKitRuntime.Service<T>()` و Assetهای موجود استفاده کند.

قانون عملی این است: **داده در ScriptableObject، منطق مشترک در GameKit، و منطق مخصوص بازی در Gameplay همان پروژه قرار می‌گیرد.**


## امکانات نسخه‌ی ۰٫۳ برای شروع سریع پروژه

- منوی `Ghomash/GDK/Game Builder/Create Project Template` ساختار پوشه‌ها، Assetهای پایه و Prefab ریشه‌ی GameKit را خودکار می‌سازد.
- منوی `Ghomash/GDK/QA & Validation/Project/Validate Project` شناسه‌های تکراری، Feedbackهای ناقص و پیکربندی مرکزی را بررسی می‌کند.
- `AutoSaveSystem` هنگام خروج، رفتن برنامه به Background و در بازه‌ی زمانی مشخص Save می‌گیرد.
- `GameKitDebugOverlay` در Buildهای توسعه با کلید `F1` برای افزودن ارز و انرژی، Save/Load و بررسی FPS در دسترس است.

پس از نصب پکیج، از منوی ساخت Template استفاده کنید. سپس فایل‌های صوتی واقعی را به `AudioCue`ها و افکت‌های واقعی را به `FeedbackCue`ها وصل کنید. Prefab ساخته‌شده را در Scene نخست قرار دهید و فقط Gameplay اختصاصی بازی را به آن اضافه کنید.

## ترتیب آماده‌سازی یک بازی قدیمی برای انتشار

1. اجرای `Create Project Template` و ایجاد یک Project Definition مستقل.
2. انتقال صداها و افکت‌ها به AudioCue و FeedbackCue.
3. اتصال Prefab `GameKitRoot` به Scene نخست.
4. اتصال Screenهای منو، Shop، Inventory، Tutorial و Results به UIFlowManager.
5. تعریف Levelها، مأموریت‌ها، دستاوردها و پاداش‌ها به‌صورت Asset.
6. افزودن FeedbackButton به تمام دکمه‌های مهم.
7. فعال‌کردن AutoSave و بررسی Save Slotها با Debug Overlay.
8. اجرای Validate Project و رفع تمام خطاهای Console.
9. اتصال Providerهای Analytics، Ads، IAP و Leaderboard.
10. ساخت Demo Build روی دستگاه واقعی و بررسی مسیر کامل ورود، بازی، شکست، پاداش و خروج.

## امکانات نسخه‌ی ۰٫۴ برای Demo و زیرساخت انتشار

- منوی `Ghomash/GDK/Samples & Demos/Create Demo Scene` یک Scene قابل‌اجرا می‌سازد که ارز، آیتم، XP، Save، Load و Feedback را نمایش می‌دهد.
- `CloudSaveService` برای اتصال Save به سرویس ابری.
- `AuthenticationService` برای اتصال ورود مهمان یا حساب کاربری.
- `RemoteConfigService` برای دریافت مقادیر اقتصادی و Feature Flag از سرور.
- `SaveMigrationRegistry` برای تبدیل Saveهای نسخه‌های قدیمی.

برای ساخت Demo ابتدا `Create Project Template` و سپس `Create Demo Scene` را اجرا کنید.


## امکانات نسخه‌ی ۰٫۵ برای انتشار و درآمدزایی

- `IapProductDefinition` و `IapStoreService` برای تعریف محصول، قیمت نمایشی، خرید و اعمال پاداش.
- `AdPlacementDefinition` و `AdsFlowService` برای تبلیغ جایزه‌ای و تبلیغ بینابینی.
- `ConsentSystem` برای ثبت رضایت تبلیغات، Analytics و اعلان‌ها.
- `ContentService` با Provider قابل‌تعویض برای Resources، Addressables یا Backend.
- `BuildProfileDefinition` برای نسخه، شناسه برنامه، Target، Sceneها و مسیر خروجی Build.
- منوهای `Create Build Profile`، `Apply Selected Build Profile` و `Build Selected Profile`.

SDKهای تبلیغات و خرید باید در پروژه‌ی بازی به Interfaceهای `IAdsService` و `IIapService` متصل شوند. مقادیر واقعی محصول، Placement و پاداش داخل ScriptableObject باقی می‌مانند.


## بازنگری معماری در نسخه‌ی ۰٫۶

مسیر انتخاب‌شده برای هدف پروژه مناسب است، چون Gameplay از سرویس‌های مشترک جدا شده و داده‌ها به‌صورت ScriptableObject مدیریت می‌شوند. برای کامل‌شدن چرخه‌ی تولید، `GameSessionManager` اکنون شروع، توقف، شکست، تکرار و پایان مرحله را کنترل می‌کند. `GameKitDiagnostics` سرویس‌های ضروری را پس از راه‌اندازی بررسی می‌کند. Save به‌صورت فایل موقت نوشته می‌شود تا قطع‌شدن عملیات احتمال خراب‌شدن فایل قبلی را کاهش دهد.

راهنمای توسعه با هوش مصنوعی در فایل `AI_WORKFLOW_FA.md` قرار دارد.


## نسخه‌ی 1.3.0

- مرحله ۱۵: هوش Asset نسخه ۲ — جست‌وجوی هوشمند، تحلیل تکراری‌ها و گزارش. راهنما در `21_ASSET_INTELLIGENCE_V2.md`.
- مرحله ۱۶: سازنده‌ی بازی در Editor — ماژول‌ها، پریست‌ها، تولید ایمن با تأیید و Rollback، داشبورد. راهنما در `22_GAME_BUILDER.md` تا `25_AI_PLAN_CONTRACT.md`.
- مرحله ۱۷: چک‌های آمادگی انتشار و مستندات `18_RELEASE_OVERVIEW.md` تا `28_EDITOR_TOOLS.md`.
- محدودیت‌های واقعی (Build اندروید و تست دستگاه انجام نشده) در `27_RELEASE_CHECKLIST.md` و `Stage17_ReleaseReadinessReport.json` ثبت شده‌اند.
