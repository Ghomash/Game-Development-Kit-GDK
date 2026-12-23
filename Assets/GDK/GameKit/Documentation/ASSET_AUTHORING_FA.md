# راهنمای ساخت Assetهای GameKit

## Assetهای ضروری هر بازی

| Asset | کاربرد | نمونه |
|---|---|---|
| `GameKitProjectDefinition` | تنظیمات مرکزی بازی | نام، نسخه، زبان، Theme، Levelها |
| `AudioCue` | اتصال فایل صوتی به شناسه | صدای کلیک، برد، خطا |
| `AudioCatalog` | فهرست صداها | بانک صوتی بازی |
| `FeedbackCue` | ترکیب صدا، افکت، لرزش و انیمیشن | `ui_button_click` |
| `FeedbackLibrary` | فهرست Feedbackها | همه‌ی بازخوردهای بازی |
| `UITheme` | رنگ، فونت و Sprite مشترک | تم منوی اصلی |
| `LocalizationTable` | متن چندزبانه | فارسی، انگلیسی، عربی |
| `ItemDefinition` | تعریف آیتم | سکه، انرژی، بوستر |
| `ShopDefinition` | تعریف فروشگاه | بسته‌ی سکه یا آیتم |
| `LevelDefinition` | تعریف مرحله | Scene، هزینه انرژی، ستاره |
| `TutorialDefinition` | مراحل آموزش | اشاره به دکمه‌ها و عناصر UI |
| `FeatureFlagSet` | قابلیت‌های قابل فعال‌سازی | فروشگاه جدید، رویداد ویژه |

## زنجیره‌ی اتصال Feedback

```text
AudioClip → AudioCue → FeedbackCue → FeedbackLibrary → FeedbackManager → FeedbackButton
```

هر فایل واقعی فقط یک‌بار به Asset مناسب متصل می‌شود. Gameplay فقط شناسه‌ای مانند `ui_button_click` را صدا می‌زند. بنابراین تعویض صدای کلیک یا افکت بدون تغییر کد انجام می‌شود.

## نام‌گذاری پیشنهادی

- صدا: `ui_click_soft`, `ui_click_confirm`, `ui_error`
- بازخورد: `ui_button_click`, `reward_collect`, `level_complete`
- افکت: `fx_coin_collect`, `fx_hit_small`, `fx_chest_open`
- آیتم: `currency_coin`, `booster_hammer`
- مرحله: `level_001`, `level_002`
- رویداد Analytics: `level_started`, `level_completed`, `rewarded_ad_completed`

## ساختار پیشنهادی پوشه‌ها

```text
Assets/GameKit/
  Project/
  Audio/Cues/
  Audio/Clips/
  Feedback/Cues/
  Feedback/Effects/
  UI/Theme/
  Localization/
  Economy/
  Levels/
  Tutorials/
  LiveOps/
```

## ساخت خودکار Template

از منوی Unity مسیر `Ghomash/GDK/Samples & Demos/Create Project Template` را اجرا کنید. این دستور پوشه‌ی `Assets/GameKit`، Project Definition، Feedback Library، Audio Catalog، UI Theme، Localization Table، Feature Flag، Tutorial و Prefab `GameKitRoot` را ایجاد می‌کند.

پس از اتصال فایل‌های واقعی، مسیر `Ghomash/GDK/QA & Validation/Project/Validate Project` را اجرا کنید تا شناسه‌های تکراری و Assetهای ناقص در Console مشخص شوند.

## Assetهای درآمدزایی و انتشار

- `IapProductDefinition` برای هر محصول خرید درون‌برنامه‌ای
- `AdPlacementDefinition` برای هر جایگاه تبلیغات
- `BuildProfileDefinition` برای تنظیمات خروجی Android یا iOS
- `ConsentSystem` برای کنترل رضایت Ads، Analytics و Notifications

## Assetهای چرخه‌ی مرحله و انتشار

- `LevelDefinition` مرحله، Scene، هزینه‌ی Energy و ستاره‌ها را تعیین می‌کند.
- `NotificationDefinition` متن و زمان اعلان را مشخص می‌کند.
- `IapProductDefinition` محصول و پاداش خرید را نگه می‌دارد.
- `AdPlacementDefinition` جایگاه تبلیغ و پاداش آن را مشخص می‌کند.
- `BuildProfileDefinition` تنظیمات خروجی هر پلتفرم را ذخیره می‌کند.
