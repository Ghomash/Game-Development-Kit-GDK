# AllIn1 Sprite Shader — مستندات

## نقش

این Asset یک Shader و ابزار Editor برای Sprite، UI، Mesh و Materialهای VFX است. اسمبلی آن `AllIn1SpriteShaderAssembly` است. فایل‌های Shader برای Built-in، URP و HDRP و نسخه‌های مختلف Unity در پوشه‌ی `Shaders` قرار دارند.

## اجزای اصلی

- `AllIn1Shader.cs`: کامپوننت Runtime برای تنظیم Properties و نوع Shader.
- `AllIn1ShaderWindow.cs`: پنجره/ابزار ساخت یا آماده‌سازی Texture/Material.
- `All1CreateUnifiedOutline.cs`: تولید Outline مشترک.
- `SetAtlasUvs.cs`: تنظیم UVهای Atlas.
- `SetGlobalTime.cs`: انتقال زمان به Shader.
- `RandomSeed.cs`: Seed تصادفی برای افکت‌های Shader.
- `TrueShadowCompatibility.cs`: سازگاری با سیستم True Shadow.
- پوشه‌ی `Scripts/Editor`: Importer، Material Inspector، Gradient Drawer، Pipeline Checker و Property Editor.

## جریان انتخاب Shader

1. Texture یا Sprite را انتخاب کنید.
2. Material مناسب AllIn1 را بسازید یا Import کنید.
3. در Inspector Properties مانند Color، Outline، Dissolve، Glow، Distortion، UV، Flipbook و زمان را تنظیم کنید.
4. Pipeline پروژه را با فایل Shader هماهنگ کنید.
5. در صورت تغییر Unity/URP/HDRP، `RenderPipelineChecker` و Importer را بررسی کنید.

## Shaderهای Lit

فایل‌های `BetterShader` در قالب `.txt` نسخه‌ی pipeline-specific منبع Shader هستند. در صورت داشتن Better Shaders می‌توان منبع را ویرایش کرد. بدون آن، نسخه‌ی precompiled متناسب با Pipeline استفاده می‌شود.

## نکات ادغام

- برای UI و Sprite مناسب است، اما استفاده در Mesh و VFX نیز ممکن است.
- Materialهای نمونه را به‌جای تغییر مستقیم، Duplicate کنید.
- اگر Shader صورتی یا Missing شد، Pipeline/نسخه‌ی Unity و فایل Import شده را بررسی کنید.
- این Asset منطق Gameplay یا مدیریت Effect را فراهم نمی‌کند. برای زمان‌بندی و Pool از GameKit/Utility استفاده کنید.
