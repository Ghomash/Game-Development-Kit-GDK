# ممیزی پروژه GDK

## وضعیت بررسی

این ممیزی بر اساس ساختار بسته‌ی `GDK` و فایل‌های موجود در نسخه‌ی فعلی انجام شده است. پروژه یک Unity Package قابل‌استفاده‌ی مجدد است و پوشه‌ی مستقل `ProjectSettings` یا یک بازی نمونه‌ی کامل در ریشه‌ی بسته ندارد.

## ساختار فعلی

| بخش | مسیر | وضعیت |
|---|---|---|
| Runtime اصلی | `GameKit/Runtime` | فعال و دارای ماژول‌های متعدد |
| ابزارهای Editor | `GameKit/Editor` | فعال، شامل Wizard، Validator و Build Profile |
| مستندات | `GameKit/Documentation` و `Documentation` | فعال و فارسی‌سازی‌شده |
| Skillها | `Skills` | فعال، شامل Unity، MCP و Skillهای اختصاصی GDK |
| Assetهای نمونه | `Assets/GUI Kit Casual Game` و `Assets/Epic Toon FX` | موجود |
| Pluginها | `Plugins` | DOTween، Feel، Shader، Camera FX و RTLTMPro |
| ابزار کمکی | `Utility` و `TaskManager` | موجود |

## Package و Namespace

- نام Package برابر `net.ghomash.gdk` است.
- Namespace اصلی `Ghomash.GameKit` است.
- Assembly Runtime برابر `Ghomash.GameKit` است.
- Assembly Editor برابر `Ghomash.GameKit.Editor` است.
- وابستگی‌های صریح Runtime شامل `RTLTMPro`، `Unity.TextMeshPro`، `Unity.InputSystem` و `DOTween.dll` هستند.
- حداقل نسخه‌ی اعلام‌شده‌ی Unity برابر 2020.3 است.

## قابلیت‌های موجود

- ثبت سرویس‌ها از طریق `GameKitRuntime` و `GameKitServiceBehaviour`
- Eventهای موجود برای Currency، Inventory، Mission، Achievement و Feedback
- Save/Load چند Slot با Migration Registry
- Currency، Energy، XP، Inventory، Shop، Rewards و Progression
- Audio Catalog و Audio Manager
- Feedback Library و اتصال به DOTween و Feel
- UI Flow، Localization، RTL و UI Theme
- Analytics، Ads، IAP، Consent، Cloud Save و Remote Config Adapter
- Debug Overlay، Diagnostics و Project Validator

## نقاط قوت

1. سرویس‌های بازی از Gameplay و UI جدا شده‌اند.
2. داده‌های مهم با ScriptableObject قابل تنظیم هستند.
3. Save Participant امکان اضافه‌کردن داده‌ی سیستم‌های جدید را فراهم می‌کند.
4. Assetهای UI، VFX، Shader، Audio، Feel و DOTween در همان بسته قابل دسترسی هستند.
5. مستندات مخصوص تولید بازی با AI و قرارداد Asset و Template وجود دارد.

## خلأهای اولویت‌دار

1. Event Bus عمومی و strongly typed برای Featureهای جدید وجود نداشت.
2. Logging ساختاریافته با Category، سطح گزارش و Context وجود نداشت.
3. تنظیمات Runtime در یک ScriptableObject مستقل و قابل تزریق متمرکز نبود.
4. مرز استاندارد پوشه‌های جدید برای Service، Input و Graphics در مستندات ثبت نشده بود.
5. گزارش ممیزی و وضعیت تست به‌صورت یک سند رسمی در Package وجود نداشت.

## تصمیم مرحله‌های صفر تا دو

- APIهای موجود حفظ می‌شوند تا Callerهای فعلی آسیب نبینند.
- Event Bus، Logger و Runtime Settings به Core اضافه می‌شوند.
- ساختار فعلی ماژول‌ها جابه‌جا نمی‌شود، چون مسیرها و Assembly فعلی به آن وابسته‌اند.
- پوشه‌های توسعه‌ی آینده با README قراردادی مشخص می‌شوند تا Unity و Package Manager با مسیرهای فعلی سازگار بمانند.

## وضعیت نهایی این ممیزی

مرحله صفر تکمیل شد. مرحله یک با سند معماری و قرارداد پوشه‌ها و مرحله دو با هسته‌ی Runtime تکمیل می‌شوند.
