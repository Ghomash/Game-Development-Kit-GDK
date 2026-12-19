# گزارش اجرای آزمایشی Asset Scanner روی پروژه

تعداد Assetهای اسکن‌شده: **3010**

## توزیع نوع Asset

- Texture/Sprite: 1230
- Prefab: 901
- Material: 248
- Shader: 240
- Audio: 175
- Other: 67
- ScriptableObject/Asset: 53
- SpriteAtlas: 33
- Scene: 30
- Font: 15
- Model: 8
- Texture: 5
- Animation: 3
- Animator Controller: 2

## توزیع کاربرد

- vfx: 1402
- ui: 1278
- graphics: 267
- scene: 41
- content: 22

- گروه‌های تکراری احتمالی: 9
- Assetهای بلااستفاده احتمالی: 0

## پوشه‌های مهم شناسایی‌شده

- `Assets/GDK/Assets/GUI Kit Casual Game` برای UI و عناصر رابط کاربری
- `Assets/GDK/Assets/Epic Toon FX` برای VFX، Material، Texture، Prefab و Audio
- `Assets/GDK/Plugins/Feel v5` برای Feedback، VFX، Audio، Animation و سیستم‌های کمکی
- `Assets/GDK/Plugins/DOTween` برای Tween و انیمیشن‌های زمان‌محور

## محدودیت تست

این گزارش خارج از Unity Editor و با خواندن فایل‌های پروژه تولید شده است. استخراج Componentهای Prefab از YAML و وابستگی‌های متنی انجام شده است. تولید Thumbnail واقعی با AssetPreview، اجرای PrefabUtility و اعتبارسنجی Compile باید داخل Unity 6000.6.4f1 اجرا شود.