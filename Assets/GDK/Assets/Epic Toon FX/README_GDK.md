# Epic Toon FX — مستندات Asset

## نقش در پروژه

این بخش یک کتابخانه‌ی آماده‌ی VFX برای Unity است و منطق Gameplay یا سرویس Runtime مرکزی ندارد. محتوا شامل Particle System، Material، Texture، Mesh، Audio و Prefab برای افکت‌های Combat، Environment، Interactive و 2D است.

## ساختار

- `Prefabs/Combat`: افکت گلوله، جادو، ضربه، انفجار، مرگ، خون، Flamethrower و Missile.
- `Prefabs/Environment`: آتش، آب، ابر، گردوغبار، برف، باد و افکت‌های غیرتعاملی محیط.
- `Prefabs/Interactive`: افکت‌هایی که بعد از تعامل یا رویداد مشخص Spawn می‌شوند.
- `Prefabs 2D`: نمونه‌های طراحی‌شده برای بازی دوبعدی و Colliderهای 2D.
- `Materials`: مواد دسته‌بندی‌شده مانند Fire، Magic، Water، Glows، Geometric، Text، Emoticons، Hearts، Portals و Misc.
- `Models`, `Textures`, `Sound`: منابع خام Prefabها.
- `Scripts`: سه Helper ساده‌ی `ETFXLightFade`، `ETFXPitchRandomizer` و `ETFXRotation`.

## استفاده

می‌توان Prefab را مستقیم به Scene کشید یا با `Instantiate` ایجاد کرد:

```csharp
var rotation = Quaternion.FromToRotation(Vector3.up, effectNormal);
Instantiate(effectPrefab, transform.position, rotation);
```

برای افکت‌هایی با Particle Renderer نوع `Stretched Billboard`، بعد از Scale کردن، `Length Scale` نیز باید متناسب تنظیم شود. Point Light، Trail Renderer و Audio Source ممکن است بعد از Scale نیاز به تنظیم دستی داشته باشند.

## Helperهای موجود

- `ETFXLightFade`: کاهش تدریجی شدت Light، مناسب انفجار و افکت‌های کوتاه.
- `ETFXPitchRandomizer`: تغییر تصادفی Pitch صوت برای جلوگیری از تکرار مصنوعی.
- `ETFXRotation`: چرخش ثابت Transform.

## قرارداد ادغام با GameKit

افکت‌ها را مستقیماً داخل Gameplay Instantiate نکنید اگر همان رویداد با `FeedbackCue` قابل توصیف است. در حالت استاندارد، Prefab را در `FeedbackCue.effectPrefab` قرار دهید و از `FeedbackManager.Play` با شناسه‌ی Feedback استفاده کنید. افکت‌های کاملاً اختصاصی محیط می‌توانند مستقیماً از Gameplay مدیریت شوند.

## نکات محدودیت

این بسته سیستم Pool داخلی مشترک برای تمام Prefabها تعریف نمی‌کند. برای Spawn مکرر از `GameKit.ObjectPoolService` یا `Utility.Pool` استفاده کنید. تغییر Material یا Particle System ممکن است روی چند Prefab مشترک اثر بگذارد، پس قبل از ویرایش، نمونه‌ی اختصاصی بسازید.
