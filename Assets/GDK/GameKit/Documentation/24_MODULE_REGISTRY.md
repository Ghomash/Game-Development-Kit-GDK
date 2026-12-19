# ۲۴ — رجیستری ماژول‌ها (مرحله ۱۶)

`GameModuleRegistry` فهرست فقط‌خواندنی از سیستم‌های موجود GDK است. هر ماژول این اطلاعات را دارد:

- `id`، `displayName`، `category`، `description`، `version`
- `dependencies`: ماژول‌هایی که باید باشند
- `templates`: شناسه‌ی Templateهای مرتبط
- `serviceTypes`: نام کلاس‌های Runtime که ماژول به آن‌ها نیاز دارد

## ماژول‌های ثبت‌شده

| id | وابستگی‌ها |
| --- | --- |
| core | — |
| currency | core |
| inventory | core |
| shop | core, currency, inventory |
| progression | core |
| missions | progression |
| achievements | progression |
| tutorial | core |
| localization | core |
| ui-flow | core |
| audio-feedback | core |
| analytics-liveops | core |
| monetization | core, currency |

## اعتبارسنجی

```csharp
PlanValidationResult result = GameModuleRegistry.Validate();
```

بررسی می‌کند: شناسه‌ی تکراری نباشد، وابستگی ناشناخته نباشد، چرخه‌ی وابستگی نباشد، و هر نام سرویس با `GameKitTypeResolver` در اسمبلی Runtime پیدا شود.

`ResolveWithDependencies` ماژول‌های انتخاب‌شده و همه‌ی وابستگی‌ها را برمی‌گرداند.
