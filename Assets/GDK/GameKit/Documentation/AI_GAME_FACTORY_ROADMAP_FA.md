# نقشه‌ی توسعه‌ی GDK برای تولید بازی با هوش مصنوعی

## فاز صفر، قرارداد و Catalog

- تکمیل مستندات AI
- ساخت Asset Catalog
- استخراج Metadata از Prefab، Material، Shader، Audio و Texture
- تعریف Tag و Domain
- تعریف Template ID و نسخه
- تعریف قرارداد خروجی AI

## فاز یک، تولید Template

- Templateهای Main Menu، HUD، Shop و Inventory
- Templateهای Reward، Mission، Level Map و Tutorial
- Variantهای سبک بصری
- اتصال Template به UITheme و Localization
- Demo Scene برای هر Template

## فاز دو، اتصال Feedback

- کتابخانه‌ی استاندارد Feedback Cue
- اتصال Feel Player به Cueها
- Sequenceهای استاندارد DOTween
- VFX و Audio Variant
- Pool برای Feedbackهای پرتکرار
- تنظیم شدت Feedback بر اساس Platform

## فاز سه، AI Planner و Generator

- تحلیل متن ایده‌ی بازی
- تولید Feature Graph
- انتخاب Template و Asset
- تولید ScriptableObject
- تولید Prefab Variant
- تولید کد Gameplay
- تولید Scene و Demo
- اجرای Validation

## فاز چهار، کنترل کیفیت

- Compile Check
- Asset Reference Check
- Missing Dependency Check
- UI Layout Check
- RTL Check
- Performance Budget Check
- Save/Load Check
- Feedback Trigger Check
- گزارش موارد ناقص

## فاز پنج، انتشار و LiveOps

- Addressables
- Remote Config
- Cloud Save
- Ads و IAP Adapter
- Analytics Provider
- Crash Reporting
- Feature Flag از سرور
- Event و Mission زمان‌دار
- Economy Monitoring

## معیار موفقیت

یک درخواست ساده باید بتواند در مدت کوتاه این خروجی را بسازد.

- یک Demo Scene قابل اجرا
- حداقل یک حلقه‌ی Gameplay
- UI متصل به داده
- Shop و Inventory قابل تست
- Feedback صوتی و تصویری
- Animation با DOTween
- Feedback با Feel
- Localization آماده
- Save و Load فعال
- گزارش Assetها و وابستگی‌ها
