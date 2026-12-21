# ۲۲ — سازنده‌ی بازی (مرحله ۱۶)

داشبورد از منوی `Ghomash/GDK/Game Builder/Open Game Builder Dashboard` باز می‌شود.

## بخش‌های داشبورد

1. **Modules:** فهرست ماژول‌های ثبت‌شده در `GameModuleRegistry`.
2. **Presets:** پنج پریست آماده در `GameBuilderPresets`: `casual_core`، `shop_pack`، `onboarding_pack`، `monetization_pack`، `missions_pack`.
3. **Request:** متن درخواست. `Preview Plan` برنامه را می‌سازد و اعتبارسنجی می‌کند.
4. **Dry Run:** فهرست فایل‌های پیشنهادی را نشان می‌دهد و هیچ فایلی نمی‌نویسد.
5. **Apply:** فقط وقتی تیک تأیید زده شده باشد کار می‌کند.
6. **Rollback:** فایل‌های ساخته‌شده با همان Manifest را حذف می‌کند.

## برنامه‌ساز آفلاین

`OfflineAiPlanProvider` با کلیدواژه‌های انگلیسی و فارسی ماژول‌ها را انتخاب می‌کند. اگر هیچ کلیدواژه‌ای پیدا نشود، پریست `casual_core` استفاده می‌شود. خروجی یک `GameFeatureRecipe` با مراحل `EnableService`، `InstallTemplate`، `Configure` و `Validate` است. این برنامه‌ساز به شبکه و کلید Secret نیاز ندارد و خروجی آن تکرارپذیر است.

## نکته‌ی مهم

برنامه یک «نقشه‌ی کار» است. این نسخه Scene یا Prefab نمی‌سازد؛ فایل‌های برنامه، recipe و config را در `Assets/GameKit/Generated/` می‌نویسد. برای ساخت واقعی Scene از ابزارهای مرحله ۱۱ و ۱۲ و Builderهای موجود استفاده کنید.
