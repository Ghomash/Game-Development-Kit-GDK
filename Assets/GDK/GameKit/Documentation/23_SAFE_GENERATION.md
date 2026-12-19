# ۲۳ — تولید ایمن و Rollback (مرحله ۱۶)

کد در `Assets/GDK/GameKit/Editor/Stage16/GameKitSafeGenerator.cs` است.

## قواعد ایمنی

- خروجی فقط داخل `Assets/GameKit/Generated/` مجاز است.
- مسیرهایی که `..`، `:`، `\`، فاصله یا `/` تکراری دارند رد می‌شوند.
- `DryRun` هیچ فایلی نمی‌نویسد.
- `Apply` بدون `approved=true` شکست می‌خورد و چیزی نمی‌نویسد.
- اگر فایل هدف از قبل وجود داشته باشد، `Apply` متوقف می‌شود و آن را بازنویسی نمی‌کند.
- هر Apply یک Manifest در `Assets/GameKit/AI/GameBuilder/<manifestId>.json` می‌نویسد که شامل مسیر، عمل، SHA-256 و وضعیت است.

## گردش کار

```csharp
GameFeatureRecipe recipe = new OfflineAiPlanProvider().CreatePlan("Build a gem shop");
GenerationPlan plan = GameKitSafeGenerator.DryRun(recipe, "Assets/GameKit/Generated/MyGame");
GenerationResult result = GameKitSafeGenerator.Apply(recipe, "Assets/GameKit/Generated/MyGame", true);
GenerationResult rollback = GameKitSafeGenerator.Rollback(result.manifestId);
```

`Rollback` فقط فایل‌هایی را حذف می‌کند که در همان Manifest و داخل همان پوشه‌ی خروجی ثبت شده‌اند. فایل‌های دیگر کاربر دست‌نخورده می‌مانند. اجرای دوباره‌ی Rollback روی Manifest بسته‌شده رد می‌شود.

## محدودیت

این ابزار فقط فایل‌های متنی برنامه و تنظیمات را می‌سازد. ساخت Asset، Prefab یا Scene در محدوده‌ی آن نیست و در Manifest هم ادعا نمی‌شود.
