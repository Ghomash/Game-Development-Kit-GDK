# قرارداد شناسایی هوشمند Assetها برای AI

## هدف

هوش مصنوعی باید بتواند قبل از تولید کد، کتابخانه‌ی GDK را مانند یک Catalog قابل جست‌وجو تحلیل کند. مسیر و نام فایل به‌تنهایی کافی نیست. هر Asset باید از نظر نوع، نقش، ورودی، خروجی، سبک بصری، محل استفاده و وابستگی توصیف شود.

## دسته‌بندی اصلی

| دسته | منابع پروژه | کاربرد |
|---|---|---|
| UI | `Assets/GUI Kit Casual Game/Prefabs` | Menu، Shop، Inventory، HUD، Popup و Pass |
| VFX | `Assets/Epic Toon FX/Prefabs` | Combat، Environment، Interactive و 2D |
| Shader | `Plugins/AllIn1SpriteShader` | Sprite، UI، Outline، Glow، Dissolve و Distortion |
| Camera FX | `Plugins/Camera Filter Pack` | Blur، Color، Distortion، Edge و Retro |
| Feel | `Plugins/Feel v5/MMFeedbacks` | Sequenceهای Feedback و حس بازی |
| Tween | `Plugins/DOTween` | حرکت، Fade، Scale، Punch و Transition |
| Audio | `Assets/Epic Toon FX/Sound` و Audioهای پروژه | SFX، Music، Impact و UI Sound |
| RTL | `Plugins/RTLTMPro` | متن فارسی، عربی و راست‌به‌چپ |
| GameKit Data | `GameKit/Runtime` | Currency، Item، Level، Shop، Reward و Localization |

## مدل پیشنهادی Catalog

هر Asset در Catalog آینده باید اطلاعاتی شبیه مدل زیر داشته باشد.

```json
{
  "id": "fx.combat.explosion.fireball.blue",
  "path": "Assets/Epic Toon FX/Prefabs/Combat/Explosions/FireballExplosion/ExplosionFireballBlue.prefab",
  "assetType": "Prefab",
  "domain": "VFX",
  "tags": ["combat", "explosion", "fireball", "blue", "impact"],
  "recommendedUse": ["enemy_hit", "boss_defeat", "projectile_collision"],
  "supports2D": false,
  "supports3D": true,
  "hasAudio": true,
  "poolable": true,
  "style": "toon",
  "dependencies": ["Epic Toon FX Materials"],
  "confidence": 0.94
}
```

## قواعد انتخاب Asset

1. ابتدا Domain و Use Case را مشخص کن.
2. سپس Platform و Dimension را بررسی کن.
3. بعد Style، Color، Scale و شدت اثر را تطبیق بده.
4. وابستگی‌های Material، Shader، Audio و Package را کنترل کن.
5. Assetهای مشابه را رتبه‌بندی کن.
6. دلیل انتخاب هر Asset را در خروجی بنویس.
7. اگر اطمینان کافی وجود ندارد، چند گزینه‌ی رتبه‌بندی‌شده ارائه کن.

## داده‌هایی که باید استخراج شوند

- نام فایل و مسیر کامل
- نوع Asset
- Prefab Componentها
- Material و Shader استفاده‌شده
- Texture و Sprite وابسته
- AudioClipهای متصل
- Particle System و مدت اجرا
- امکان Loop بودن
- امکان Pool شدن
- مناسب بودن برای 2D یا 3D
- رنگ و سبک بصری
- دسته‌ی Gameplay
- Templateهای سازگار
- محدودیت‌های Runtime

## خروجی Asset Resolver

```text
Asset Resolver Result
- Primary Asset
- Alternative Assets
- Reason for selection
- Required packages
- Required Inspector references
- Pool recommendation
- Performance notes
- Missing dependencies
```

## اصل مهم

هوش مصنوعی نباید فقط بر اساس شباهت نام فایل تصمیم بگیرد. مسیر، Componentهای داخل Prefab، Material، Shader، Texture، Audio و کاربرد عملی باید هم‌زمان بررسی شوند.
