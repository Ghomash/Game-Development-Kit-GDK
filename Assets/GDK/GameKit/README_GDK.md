# GameKit — مستندات پکیج

## شناسنامه

- نام Unity Package: `net.ghomash.gdk`
- نسخه‌ی موجود در فایل: `1.2.0`
- حداقل Unity اعلام‌شده: `2020.3.0f1`
- اسمبلی Runtime: `Ghomash.GameKit`
- اسمبلی Editor: `Ghomash.GameKit.Editor`
- Namespace اصلی: `Ghomash.GameKit`
- وابستگی مستقیم اعلام‌شده در `package.json`: ندارد
- وابستگی‌های واقعی اسمبلی: `RTLTMPro`، `Unity.TextMeshPro`، `Unity.InputSystem` و DLL `DOTween`

## هدف

`GameKit` لایه‌ی مشترک تولید بازی‌های کژوال است. این پکیج چرخه‌ی عمر بازی، سرویس‌های اقتصاد و پیشرفت، ذخیره‌سازی، UI، صدا، Feedback، Localization، LiveOps و Adapterهای سرویس‌های بیرونی را فراهم می‌کند تا Gameplay هر بازی فقط منطق اختصاصی خودش را نگه دارد.

## راه‌اندازی

1. پوشه‌ی `GameKit` را به‌صورت Package در پروژه‌ی Unity قرار دهید.
2. `DOTween` و `RTLTMPro` همراه پروژه باید قابل کامپایل باشند.
3. در Scene اولیه یک GameObject با `GameKitBootstrap` قرار دهید. این کامپوننت `GameKitRuntime.Ensure()` را صدا می‌زند و سرویس‌های Scene را پیدا و Initialize می‌کند.
4. سرویس‌های موردنیاز را به GameObjectهای همان Scene اضافه کنید. هر سرویس باید `GameKitServiceBehaviour` یا `IGameKitService` باشد.
5. از `GameKitRuntime.Service<T>()` برای گرفتن سرویس استفاده کنید. از ساخت نمونه‌ی دوم برای سرویس‌های مرکزی خودداری کنید.
6. Assetهای `ScriptableObject` را از منوهای `Create/Ghomash/GameKit` بسازید و به سرویس مربوط بدهید.

## چرخه‌ی ثبت سرویس

`GameKitRuntime` یک Singleton دائمی است. در `Awake`، سرویس‌ها از Scene پیدا می‌شوند و `Initialize` می‌گیرند. `Register` نمونه را هم با نوع Concrete و هم Interfaceهای مهم در دیکشنری ثبت می‌کند. سرویس‌هایی که `IGameKitSaveParticipant` هستند، وارد فهرست Save می‌شوند.

```csharp
var currency = GameKitRuntime.Service<CurrencySystem>();
if (currency != null) currency.Add("coin", 100);

var save = GameKitRuntime.Service<SaveSystem>();
if (save != null) save.SaveSlot(0);
```

## قراردادهای اصلی

| قرارداد | کاربرد |
|---|---|
| `IGameKitService` | Initialize شدن در Runtime مرکزی |
| `IGameKitSaveParticipant` | معرفی `SaveKey` و Capture/Restore JSON |
| `GameKitServiceBehaviour` | پایه‌ی MonoBehaviour برای سرویس‌ها و دسترسی `GetService<T>()` |
| `GameKitEvents` | رویدادهای سراسری تغییر ارز، آیتم، Mission، Achievement و Feedback |

## دسته‌بندی Runtime

| ماژول | مسئولیت | کلاس‌های شاخص |
|---|---|---|
| `Analytics` | ثبت رویداد محلی و اتصال به Provider بیرونی | `AnalyticsService` |
| `Audio` | پخش موسیقی و SFX با Cue و Fade مبتنی بر DOTween | `AudioManager` |
| `Content` | کاتالوگ صوتی و UI Theme به‌صورت ScriptableObject | `AudioCatalog`, `UIThemeSystem` |
| `Core` | Runtime مرکزی، Bootstrap، قرارداد سرویس و Diagnostics | `GameKitBootstrap`, `GameKitDiagnostics`, `GameKitEvents`, `GameKitRuntime`, `IGameKitService` |
| `Debug` | Overlay و کنترلر Demo برای تست سریع سرویس‌ها | `GameKitDebugOverlay`, `GameKitDemoController` |
| `Dialog` | تعریف و اجرای خط‌های دیالوگ و رویداد تکمیل | `DialogSystem` |
| `Economy` | ارز، Energy و XP | `CurrencySystem`, `EnergySystem`, `XpSystem` |
| `Feedback` | ترکیب صدا، VFX، لرزش، Shake و Animation Target | `FeedbackCue`, `FeedbackManager`, `FeedbackProfile` |
| `Game` | State، Session و Scene transition | `GameSceneManager`, `GameSessionManager`, `GameStateManager` |
| `Inventory` | تعریف آیتم، مقدار و موجودی ذخیره‌شونده | `InventorySystem` |
| `Levels` | تعریف مرحله، Unlock، نتیجه و ستاره | `LevelProgressionSystem` |
| `LiveOps` | Streak روزانه، درآمد دوره‌ای و Feature Flag | `DailyStreakSystem`, `FeatureFlagSystem`, `IncomeSystem` |
| `Localization` | جدول زبان و اتصال LocalizedText به RTLTMPro | `LocalizationSystem` |
| `Monetization` | تعریف IAP و Ad و جریان‌های خرید/تبلیغ | `MonetizationDefinitions`, `RewardedAdOffer` |
| `Onboarding` | Tutorial و مراحل آموزش ذخیره‌شونده | `TutorialSystem` |
| `Platform` | Cloud، Auth، Remote Config، Consent، Content، Notification و Interfaceهای پلتفرم | `CloudAndRemoteServices`, `ConsentAndContentServices`, `NotificationScheduler`, `PlatformServices` |
| `Pooling` | استخر Object و چرخه‌ی Prewarm/Get/Release | `ObjectPoolService` |
| `Profile` | پروفایل بازیکن، نام نمایشی و Avatar | `PlayerProfile` |
| `Progression` | Achievement و Mission با Progress و Reward | `AchievementSystem`, `MissionSystem` |
| `Project` | تنظیمات مرکزی پروژه و اعمال Theme/Audio/Localization | `GameKitProjectDefinition` |
| `Rewards` | تحویل مرکزی Reward، Wheel و Chest | `RewardModels`, `RewardService`, `RewardGrantService` |
| `Save` | Save Slot، AutoSave و Migration | `AutoSaveSystem`, `SaveMigration`, `SaveSystem` |
| `Score` | Scoreboard محلی یا Provider بیرونی | `ScoreboardService` |
| `Settings` | تنظیمات بازیکن و اتصال به Audio/Localization | `PlayerSettingsSystem` |
| `Shop` | Offer، خرید با ارز و آیتم یک‌بارمصرف | `ShopSystem` |
| `UI` | Viewهای واکنشی، Factory و Navigation/Screen Flow | `CurrencyView`, `FeedbackButton`, `FeedbackRelay`, `UIFactory`, `UIFlowManager`, `InventoryItemView`, `ProgressView`, `ShopItemView` |

## APIهای سطح سرویس

### اقتصاد و موجودی

- `CurrencySystem.Get/Set/Add/CanSpend/Spend` برای ارزهای شناسه‌دار. مقدار ارز `long` است.
- `InventorySystem.Get/Has/Add/Remove/Set` برای آیتم‌های Stack شونده. مقدار آیتم `int` است.
- `EnergySystem.TrySpend/Add/TimeToNextRecharge` برای انرژی با Recharge مبتنی بر زمان UTC.
- `XpSystem.AddXp` سطح و XP را به‌روزرسانی می‌کند و رویداد `Changed` دارد.

### Save و بازی

- `SaveSystem` هر Slot را به‌صورت `SaveEnvelope` شامل `SaveChunk`های سرویس‌ها در `Application.persistentDataPath` ذخیره می‌کند. ابتدا فایل موقت نوشته و سپس جایگزین می‌شود.
- `AutoSaveSystem` بر اساس Interval، Pause و Quit ذخیره می‌کند.
- `GameSessionManager.StartLevel/Pause/Resume/Complete/Fail/Retry/EndSession` چرخه‌ی مرحله را مدیریت می‌کند.
- `GameSceneManager.Load` برای Load کردن Scene با Fade طراحی شده است.

### محتوا و رابط کاربر

- `AudioCue`، `AudioCatalog` و `AudioManager` صدا را با شناسه از Gameplay جدا می‌کنند.
- `FeedbackCue` و `FeedbackLibrary` تعریف ترکیبی صدا، افکت، Haptic، Camera Shake و Animation را نگه می‌دارند.
- `UITheme` رنگ، فونت و Spriteهای مشترک را نگه می‌دارد.
- `LocalizationTable` و `LocalizedText` متن را با کلید و زبان تغییر می‌دهند. برای فارسی از `RTLTextMeshPro` استفاده می‌شود.
- `UIFlowManager`، `UIScreen` و Viewهای `CurrencyView`، `InventoryItemView`، `ShopItemView` و `ProgressView` لایه‌ی UI آماده را تشکیل می‌دهند.

### اتصال سرویس‌های بیرونی

کد هسته به SDK شرکت خاصی قفل نشده است. برای اتصال واقعی، Interfaceهای زیر را در پروژه‌ی بازی پیاده‌سازی و به سرویس مربوط بدهید:

- `IAdsService`
- `IIapService` و `IIapRestoreService`
- `INotificationService`
- `ILeaderboardProvider`
- `ICloudSaveProvider`
- `IAuthProvider`
- `IRemoteConfigProvider`

## ابزارهای Editor

| ابزار | مسیر دسترسی | کار |
|---|---|---|
| ساخت Bootstrap | `Ghomash/GDK/Game Builder/Create Bootstrap in Scene` | ساخت Runtime و سرویس‌های پایه در Scene |
| ساخت Template پروژه | `Ghomash/GDK/Game Builder/Create Project Template` | ساخت پوشه‌ها و Assetهای مرکزی پروژه |
| اعتبارسنجی | `Ghomash/GDK/QA & Validation/Project/Validate Project` | بررسی اتصال Assetها، IDها، Audio، Feedback و Level |
| ساخت Demo | `Ghomash/GDK/Samples & Demos/Create Demo Scene` | ساخت Scene نمایشی و UI تست |
| Build Profile | منوی `Ghomash/GameKit/Build Profile` | ساخت، Apply و Build بر اساس Profile |

## الگوی افزودن سرویس جدید

1. سرویس را در یک پوشه‌ی دامنه‌ای مستقل در `Runtime` قرار دهید.
2. از `GameKitServiceBehaviour` ارث‌بری کنید.
3. تمام وابستگی‌ها را در `Initialize` یا `GetService<T>()` حل کنید.
4. اگر وضعیت باید ذخیره شود، `IGameKitSaveParticipant` را پیاده کنید و `SaveKey` یکتا بدهید.
5. تغییرات قابل مشاهده را با Event محلی یا `GameKitEvents` اعلام کنید.
6. Assetهای داده‌ای را `ScriptableObject` نگه دارید.
7. Adapter سرویس بیرونی را در `Platform` یا پروژه‌ی بازی بنویسید، نه داخل منطق دامنه.

## جریان‌های مرجع

### خرید فروشگاه

`ShopItemView` → `ShopSystem.Buy` → `CurrencySystem.Spend` → `InventorySystem.Add` → `ShopSystem.Purchased` → Save

### بازخورد

`FeedbackButton/FeedbackRelay` → `FeedbackManager.Play(id)` → `FeedbackLibrary.Find` → Audio/VFX/Haptic/Shake/Animation

### شروع مرحله

`LevelProgressionSystem.Find/IsUnlocked` → `EnergySystem.TrySpend` → `GameSessionManager.StartLevel` → Gameplay → `Complete/Fail` → Reward/Progress/Analytics/Save

## نکات مهم پیاده‌سازی

- IDهای Asset باید یکتا باشند. APIهای شناسه‌محور در صورت ID خالی یا Asset مفقود، معمولاً بدون Exception برمی‌گردند.
- `SaveSystem` از `JsonUtility` استفاده می‌کند و برای داده‌های پیچیده‌تر باید مدل Serializable محدود به Unity انتخاب شود.
- `ScoreboardService` و Providerهای Platform در حالت بدون Adapter، رفتار محلی یا Editor-safe دارند و آنلاین بودن را تضمین نمی‌کنند.
- `GameKitDiagnostics` سرویس‌های ضروری را بررسی می‌کند اما جای تست کامل Build را نمی‌گیرد.
- `DOTween` برای Fade صدا، Scene Transition و برخی Feedbackها لازم است و باید قبل از Compile در پروژه موجود باشد.

## فایل‌های مرجع موجود

- `Documentation/README_FA.md` راهنمای فارسی موجود در خود پکیج.
- `Documentation/ASSET_AUTHORING_FA.md` قرارداد ساخت Asset.
- `Documentation/AI_WORKFLOW_FA.md` قرارداد استفاده از هوش مصنوعی در Gameplay.
- `Documentation/CHANGELOG.md` تاریخچه‌ی نسخه‌های 0.1 تا 0.6.

## خارج از محدوده‌ی این پکیج

پیاده‌سازی واقعی تبلیغات، IAP، Push Notification، Backend، Authentication، Cloud Save و Leaderboard در کد فعلی Adapter کامل ندارد. این بخش‌ها باید در پروژه‌ی مقصد و با رعایت SDK و Privacy پلتفرم نوشته شوند.
