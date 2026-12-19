# ۲۵ — قرارداد برنامه‌ی AI (مرحله ۱۶)

## Interface

```csharp
public interface IAiPlanProvider
{
    string ProviderId { get; }
    GameFeatureRecipe CreatePlan(string request);
}
```

پیاده‌سازی فعلی `OfflineAiPlanProvider` با شناسه‌ی `offline-keyword-v1` است:

- ورودی: متن درخواست غیرخالی. متن خالی یا فقط فاصله `ArgumentException` می‌دهد.
- خروجی: `GameFeatureRecipe` با مراحل یکتا و قابل تکرار.
- بدون شبکه، بدون کلید و بدون Secret.
- هر مرحله یکی از این نوع‌هاست: `EnableService`، `InstallTemplate`، `AddAsset`، `Configure`، `Validate`.

## اعتبارسنجی برنامه

`GameBuilderPlanValidator.Validate(recipe)` این موارد را بررسی می‌کند:

- برنامه null نباشد و `id` داشته باشد.
- حداقل یک مرحله وجود داشته باشد.
- `id` مراحل تکراری نباشد.
- `referenceId` خالی نباشد و `..` یا `/` یا `\` نداشته باشد.
- نوع مرحله معتبر باشد.
- نام سرویس در مرحله‌ی `EnableService` در Runtime پیدا شود.
- برنامه از Rollback پشتیبانی کند.

برای اضافه‌کردن ارائه‌دهنده‌ی دیگر (مثلاً یک سرویس بیرونی)، همان Interface را پیاده کنید و خروجی را قبل از Apply با `GameBuilderPlanValidator` بررسی کنید. هیچ کلید یا آدرس Secret نباید داخل کد یا گزارش ذخیره شود.
