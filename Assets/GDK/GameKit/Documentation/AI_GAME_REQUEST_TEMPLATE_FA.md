# قالب درخواست ساخت بازی برای هوش مصنوعی

این قالب ورودی استاندارد AI برای تولید Feature یا بازی جدید است.

## مشخصات محصول

```text
نام بازی:
ژانر:
پلتفرم هدف:
2D یا 3D:
سبک گرافیکی:
مخاطب:
زبان‌های موردنیاز:
حالت آفلاین یا آنلاین:
```

## حلقه‌ی اصلی Gameplay

```text
بازیکن در هر دور چه کاری انجام می‌دهد؟
هدف کوتاه‌مدت چیست؟
هدف بلندمدت چیست؟
شرایط موفقیت چیست؟
شرایط شکست چیست؟
مدت متوسط هر دور چقدر است؟
```

## سیستم‌های موردنیاز

```text
Currency:
Inventory:
Shop:
Energy:
XP و Level:
Mission:
Achievement:
Daily Reward:
Tutorial:
Leaderboard:
Ads:
IAP:
Cloud Save:
Notification:
```

## تجربه‌ی بصری و صوتی

```text
رنگ غالب:
سبک UI:
سبک VFX:
شدت Feedback:
نوع موسیقی:
نوع SFX:
نیاز به Haptic:
نیاز به Camera Filter:
نیاز به Shader Sprite:
```

## خروجی مورد انتظار

```text
Sceneهای لازم:
Screenهای UI:
Prefabهای لازم:
Templateهای قابل استفاده:
Assetهای پیشنهادی:
Feedback Cueهای لازم:
Tweenهای لازم:
Eventهای Analytics:
داده‌های ScriptableObject:
مراحل تست:
```

## دستور استاندارد به AI

```text
این بازی را با استفاده از GameKit توسعه بده.
ابتدا Featureها، Sceneها، Templateها و Assetهای مناسب را فهرست کن.
برای UI از Templateهای موجود استفاده کن.
برای Feedback از FeedbackCue، Feel و DOTween استفاده کن.
برای VFX از Epic Toon FX و در صورت نیاز AllIn1SpriteShader استفاده کن.
برای متن فارسی از LocalizationManager و RTLTMPro استفاده کن.
برای داده‌ها ScriptableObject بساز.
برای Save از GameKit SaveSystem استفاده کن.
کد اختصاصی را فقط در Assets/Game/Gameplay قرار بده.
در پایان وابستگی‌های Inspector، مسیر Assetها، مراحل تست و موارد ناقص را ارائه کن.
```
